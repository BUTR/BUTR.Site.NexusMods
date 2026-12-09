using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using System.Text;

namespace BUTR.Site.NexusMods.DependencyInjection;

[Generator(LanguageNames.CSharp)]
[ExcludeFromCodeCoverage]
public sealed class SourceGenerator : IIncrementalGenerator
{
    private const string IToRegisterName = "IToRegister";
    private const string IToRegisterNamespace = "BUTR.Site.NexusMods.DependencyInjection";

    private static readonly DiagnosticDescriptor UnsupportedAttribute = new(
        id: "BUTRDI001",
        title: "Unsupported registration attribute",
        messageFormat: "Type '{0}' is marked with '{1}', which implements IToRegister but maps to no known service lifetime",
        category: "DependencyInjection",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    private static readonly SymbolDisplayFormat FullyQualified = SymbolDisplayFormat.FullyQualifiedFormat;

    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var models = context.SyntaxProvider.CreateSyntaxProvider(
                predicate: static (node, _) => node is ClassDeclarationSyntax { AttributeLists.Count: > 0 },
                transform: static (ctx, ct) => GetModel(ctx, ct))
            .Where(static m => m is not null)
            .Select(static (m, _) => m!.Value)
            .Collect();

        var source = context.CompilationProvider
            .Select(static (c, _) => c.AssemblyName ?? "error")
            .Combine(models);

        context.RegisterSourceOutput(source, static (spc, pair) => Execute(spc, pair.Left, pair.Right));
    }

    private static Model? GetModel(GeneratorSyntaxContext ctx, CancellationToken ct)
    {
        if (ctx.Node is not ClassDeclarationSyntax cds) return null;
        if (ctx.SemanticModel.GetDeclaredSymbol(cds, ct) is not { TypeKind: TypeKind.Class, IsAbstract: false } typeSymbol) return null;

        var attr = typeSymbol.GetAttributes().FirstOrDefault(a => ImplementsIToRegister(a.AttributeClass));
        if (attr?.AttributeClass is null) return null;

        var implFqn = typeSymbol.ToDisplayString(FullyQualified);

        var methodName = TryGetMethodName(attr.AttributeClass.Name);
        if (methodName is null)
        {
            var location = attr.ApplicationSyntaxReference?.GetSyntax(ct).GetLocation() ?? Location.None;
            return Model.ForDiagnostic(new DiagnosticInfo(implFqn, attr.AttributeClass.ToDisplayString(), location));
        }

        if (methodName == "AddHostedService")
            return Model.ForRegistration(new RegistrationInfo(methodName, implFqn, EquatableArray<string>.Empty, IsHostedService: true));

        var interfaces = attr.AttributeClass!.TypeArguments
            .OfType<INamedTypeSymbol>()
            .Distinct(SymbolEqualityComparer.Default)
            .Select(static i => i!.ToDisplayString(FullyQualified))
            .ToImmutableArray();

        return Model.ForRegistration(new RegistrationInfo(methodName, implFqn, new EquatableArray<string>(interfaces), IsHostedService: false));
    }

    private static void Execute(SourceProductionContext spc, string assemblyName, ImmutableArray<Model> models)
    {
        foreach (var model in models)
        {
            if (model.Diagnostic is { } di)
                spc.ReportDiagnostic(Diagnostic.Create(UnsupportedAttribute, di.Location, di.TypeName, di.AttributeName));
        }

        var registrations = models
            .Where(static m => m.Registration is not null)
            .Select(static m => m.Registration!.Value)
            .Distinct()
            // Deterministic output avoids spurious rebuilds and noisy diffs.
            .OrderBy(static r => r.ImplFqn, StringComparer.Ordinal)
            .ToImmutableArray();

        var ns = assemblyName;
        var nsNormalized = ns.Replace(".", "_");

        var sb = new StringBuilder();

        sb.AppendLine($$"""
            using System;
            using System.Diagnostics.CodeAnalysis;
            using System.Threading.Tasks;
            using Microsoft.Extensions.DependencyInjection;

            namespace {{ns}};

            [ExcludeFromCodeCoverage]
            public static class ServiceCollectionExtensions
            {
                public static void ConfigureServices_{{nsNormalized}}(this IServiceCollection services)
                {
            """);

        foreach (var reg in registrations)
        {
            // Hosted services are special
            if (reg.IsHostedService)
            {
                sb.AppendLine($"        services.AddHostedService<{reg.ImplFqn}>();");
                sb.AppendLine();
                continue;
            }

            switch (reg.Interfaces.Count)
            {
                case 0:
                    sb.AppendLine($"        services.{reg.MethodName}<{reg.ImplFqn}>();");
                    break;

                case 1:
                    // Single interface -> standard mapping (no factory)
                    sb.AppendLine($"        services.{reg.MethodName}<{reg.Interfaces[0]}, {reg.ImplFqn}>();");
                    break;

                default:
                    // Multiple interfaces -> register impl once, forward interfaces to the same instance.
                    // Only sound for shared-instance lifetimes (Scoped/Singleton), which is why no multi-interface
                    // Transient attribute is offered.
                    sb.AppendLine($"        services.{reg.MethodName}<{reg.ImplFqn}>();");
                    foreach (var ifaceFqn in reg.Interfaces)
                        sb.AppendLine($"        services.{reg.MethodName}<{ifaceFqn}>(sp => sp.GetRequiredService<{reg.ImplFqn}>());");
                    break;
            }

            sb.AppendLine();
        }

        sb.AppendLine("""
                }
            }
            """);

        spc.AddSource("AutoGeneratedServicesRegistration.g.cs", SourceText.From(sb.ToString(), Encoding.UTF8));
    }

    private static bool ImplementsIToRegister(INamedTypeSymbol? attributeClass) =>
        attributeClass is not null && attributeClass.AllInterfaces.Any(static i =>
            i.Name == IToRegisterName && i.ContainingNamespace?.ToDisplayString() == IToRegisterNamespace);

    private static string? TryGetMethodName(string attributeName) => attributeName switch
    {
        _ when attributeName.StartsWith("TransientService", StringComparison.Ordinal) => "AddTransient",
        _ when attributeName.StartsWith("ScopedService", StringComparison.Ordinal) => "AddScoped",
        _ when attributeName.StartsWith("SingletonService", StringComparison.Ordinal) => "AddSingleton",
        _ when attributeName.StartsWith("HostedService", StringComparison.Ordinal) => "AddHostedService",
        _ => null,
    };

    private readonly record struct Model(RegistrationInfo? Registration, DiagnosticInfo? Diagnostic)
    {
        public static Model ForRegistration(RegistrationInfo registration) => new(registration, null);
        public static Model ForDiagnostic(DiagnosticInfo diagnostic) => new(null, diagnostic);
    }

    private readonly record struct RegistrationInfo(string MethodName, string ImplFqn, EquatableArray<string> Interfaces, bool IsHostedService);

    private readonly record struct DiagnosticInfo(string TypeName, string AttributeName, Location Location);
}