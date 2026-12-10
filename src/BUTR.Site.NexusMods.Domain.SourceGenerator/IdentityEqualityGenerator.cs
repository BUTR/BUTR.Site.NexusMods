using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Text;

namespace BUTR.Site.NexusMods.Domain.SourceGenerator;

[Generator(LanguageNames.CSharp)]
public sealed class IdentityEqualityGenerator : IIncrementalGenerator
{
    private const string AttributeShortName = "IsIdentity";
    private const string AttributeFullName = "BUTR.Site.NexusMods.Domain.Attributes.IsIdentityAttribute";

    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        // Pick partial classes only (records are classes too when "record class")
        var candidates = context.SyntaxProvider.CreateSyntaxProvider(
            predicate: static (node, _) =>
                node is TypeDeclarationSyntax tds and ClassDeclarationSyntax
                && tds.Modifiers.Any(m => m.IsKind(SyntaxKind.PartialKeyword)),
            transform: static (ctx, _) => (TypeDeclarationSyntax) ctx.Node);

        // Group by containing compilation
        var models = context.CompilationProvider.Combine(candidates.Collect());

        context.RegisterSourceOutput(models, static (spc, pair) =>
        {
            var (compilation, decls) = (pair.Left, pair.Right);
            var seenTypes = new HashSet<INamedTypeSymbol>(SymbolEqualityComparer.Default);
            foreach (var decl in decls)
            {
                var model = compilation.GetSemanticModel(decl.SyntaxTree);
                if (model.GetDeclaredSymbol(decl) is not { } type)
                    continue;

                // A partial class split across files yields one decl per file but a single symbol. AddSource throws
                // on a duplicate hint name, which drops the generator's entire output and reverts every entity to
                // reference equality.
                if (!seenTypes.Add(type))
                    continue;

                if (type.TypeKind is not (TypeKind.Class or TypeKind.Struct))
                    continue;

                if (OverridesEqualityAlready(type))
                    continue;

                var identityMembers = CollectIdentityMembers(type);
                if (identityMembers.Length == 0)
                    continue;

                var source = GenerateEquality(compilation, type, decl, identityMembers);
                if (source.Length == 0) continue;

                var hint = type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat)
                               .Replace("global::", "")
                               .Replace('<', '_').Replace('>', '_').Replace('.', '_')
                               + ".IdentityEquality.g.cs";

                spc.AddSource(hint, source);
            }
        });
    }

    private static ImmutableArray<ISymbol> CollectIdentityMembers(INamedTypeSymbol type)
    {
        var ret = new List<ISymbol>();
        var seen = new HashSet<string>(StringComparer.Ordinal);

        for (var t = type; t is not null; t = t.BaseType)
        {
            foreach (var m in t.GetMembers())
            {
                if (m.IsStatic) continue;
                if (m.Kind is not (SymbolKind.Property or SymbolKind.Field)) continue;
                if (!IsAccessibleFromType(m, type)) continue;

                if (!HasIdentityAttribute(m)) continue;
                if (seen.Add(m.Name))
                    ret.Add(m);
            }
        }

        return ret.ToImmutableArray();
    }

    private static bool HasIdentityAttribute(ISymbol member)
    {
        foreach (var a in member.GetAttributes())
        {
            var c = a.AttributeClass;
            if (c is null) continue;

            // accept fully-qualified or short form
            var name = c.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
            if (name.EndsWith("." + AttributeShortName + "Attribute") || name == AttributeFullName)
                return true;

            if (c.Name is AttributeShortName or (AttributeShortName + "Attribute"))
                return true;
        }
        return false;
    }

    private static bool IsAccessibleFromType(ISymbol member, INamedTypeSymbol accessingType) => member.DeclaredAccessibility switch
    {
        Accessibility.Private => SymbolEqualityComparer.Default.Equals(member.ContainingType, accessingType),
        Accessibility.Internal => SymbolEqualityComparer.Default.Equals(member.ContainingAssembly, accessingType.ContainingAssembly),
        Accessibility.ProtectedAndInternal => SymbolEqualityComparer.Default.Equals(member.ContainingAssembly, accessingType.ContainingAssembly),
        Accessibility.Protected => true,
        Accessibility.ProtectedOrInternal => true,
        Accessibility.Public => true,
        _ => false,
    };

    private static bool OverridesEqualityAlready(INamedTypeSymbol type)
    {
        // Equals(object) override?
        if (type.GetMembers("Equals").OfType<IMethodSymbol>()
            .Any(m => m.IsOverride && m.Parameters.Length == 1 && m.Parameters[0].Type.SpecialType == SpecialType.System_Object))
            return true;

        // GetHashCode override?
        if (type.GetMembers("GetHashCode").OfType<IMethodSymbol>()
            .Any(m => m.IsOverride && m.Parameters.Length == 0))
            return true;

        // IEquatable<T>?
        if (type.AllInterfaces.Any(i => i.Name == nameof(IEquatable<object>) && i.IsGenericType &&
                                        SymbolEqualityComparer.Default.Equals(i.TypeArguments[0], type)))
            return true;

        // operator ==
        if (type.GetMembers("op_Equality").OfType<IMethodSymbol>().Any())
            return true;

        return false;
    }

    private static string GenerateEquality(
        Compilation compilation,
        INamedTypeSymbol type,
        TypeDeclarationSyntax decl,
        ImmutableArray<ISymbol> identityMembers)
    {
        var ns = type.ContainingNamespace?.IsGlobalNamespace == true ? null : type.ContainingNamespace?.ToDisplayString();
        var tName = type.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat);
        var access = type.DeclaredAccessibility switch
        {
            Accessibility.Public => "public",
            Accessibility.Internal => "internal",
            Accessibility.Private => "private",
            Accessibility.Protected => "protected",
            Accessibility.ProtectedOrInternal => "protected internal",
            Accessibility.ProtectedAndInternal => "private protected",
            _ => "internal",
        };
        var isSealed = type.IsSealed;

        var memberInfos = identityMembers.Select(m =>
        {
            ITypeSymbol t = m switch
            {
                IPropertySymbol p => p.Type,
                IFieldSymbol f => f.Type,
                _ => compilation.GetSpecialType(SpecialType.System_Object)
            };
            return (Name: m.Name, Type: t, Access: $"this.{m.Name}");
        }).ToArray();

        var eqExpr = memberInfos.Length == 0
            ? "true"
            : string.Join(" && ", memberInfos.Select(mi => BuildEquality(mi.Type, mi.Access, $"other.{mi.Name}")));

        var hashExpr = BuildHash(memberInfos.Select(mi => (mi.Access, mi.Type)).ToArray());

        var implementsEquatable = type.AllInterfaces.Any(i =>
            i.Name == "IEquatable" && i.IsGenericType && SymbolEqualityComparer.Default.Equals(i.TypeArguments[0], type));

        var sb = new StringBuilder(512);
        sb.AppendLine("// <auto-generated/>");
        sb.AppendLine("// Generated by IdentityEqualityGenerator");
        sb.AppendLine("#nullable enable");
        sb.AppendLine("using System;");
        if (!string.IsNullOrEmpty(ns)) sb.Append("namespace ").Append(ns).AppendLine(";").AppendLine();

        sb.Append("[System.CodeDom.Compiler.GeneratedCode(\"IdentityEqualityGenerator\",\"2.1.0\")]").AppendLine();
        sb.Append(access).Append(' ').Append("partial ").Append(type.IsRecord ? "record class " : "class ").Append(tName);
        if (!implementsEquatable) sb.Append(" : global::System.IEquatable<").Append(tName).Append('>');
        sb.AppendLine();
        sb.AppendLine("{");

        // Equals(T)
        sb.Append("    public ").Append(isSealed ? "" : "virtual ").Append("bool Equals(").Append(tName).AppendLine("? other)");
        sb.AppendLine("    {");
        sb.AppendLine("        if (ReferenceEquals(null, other)) return false;");
        sb.AppendLine("        if (ReferenceEquals(this, other)) return true;");
        sb.Append("        return ").Append(eqExpr).AppendLine(";");
        sb.AppendLine("    }").AppendLine();

        // Equals(object)
        sb.AppendLine("    public override bool Equals(object? obj)");
        sb.AppendLine("    {");
        sb.Append("        return obj is ").Append(tName).AppendLine(" other && Equals(other);");
        sb.AppendLine("    }").AppendLine();

        // GetHashCode
        sb.AppendLine("    public override int GetHashCode()");
        sb.AppendLine("    {");
        sb.AppendLine(hashExpr);
        sb.AppendLine("    }").AppendLine();

        // Operators
        sb.Append("    public static bool operator ==(").Append(tName).Append("? left, ").Append(tName).AppendLine("? right)")
          .AppendLine("        => ReferenceEquals(left, right) || (left?.Equals(right) ?? false);").AppendLine();
        sb.Append("    public static bool operator !=(").Append(tName).Append("? left, ").Append(tName).AppendLine("? right)")
          .AppendLine("        => !(left == right);");

        sb.AppendLine("}");
        sb.AppendLine("#nullable restore");
        return sb.ToString();

        static string BuildEquality(ITypeSymbol type, string left, string right)
        {
            // EqualityComparer<T>.Default is null-safe and needs no user-defined operator==. Plain `left == right`
            // is silent reference equality for an operator-less reference member (nav property, List<T>) and fails
            // to compile for an operator-less struct; it also handles Nullable<T> and floating types (bitwise, so
            // NaN == NaN) uniformly.
            var fqn = type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
            return $"global::System.Collections.Generic.EqualityComparer<{fqn}>.Default.Equals({left}, {right})";
        }

        static string BuildHash(IReadOnlyList<(string expr, ITypeSymbol type)> terms)
        {
            return terms.Count switch
            {
                0 => "        return 0;",
                // HashCode.Combine is null-safe, unlike expr.GetHashCode() on a null reference member.
                1 => $"        return global::System.HashCode.Combine({terms[0].expr});",
                _ => string.Join("\n", new[]
                {
                    "        var hc = new global::System.HashCode();",
                    string.Join("\n", terms.Select(t => $"        hc.Add({t.expr});")),
                    "        return hc.ToHashCode();"
                })
            };
        }
    }
}