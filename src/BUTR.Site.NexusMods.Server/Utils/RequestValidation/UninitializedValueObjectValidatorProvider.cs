using Microsoft.AspNetCore.Mvc.ModelBinding.Metadata;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;

using System;
using System.CodeDom.Compiler;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Reflection;

namespace BUTR.Site.NexusMods.Server.Utils.RequestValidation;

/// <summary>
/// A request model property of a Vogen value-object type that the body or query left out stays uninitialized, and
/// reading it later throws. This reports it as a 400 model error naming the field instead.
/// </summary>
internal sealed class UninitializedValueObjectValidatorProvider : IMetadataBasedModelValidatorProvider
{
    private static readonly ConcurrentDictionary<Type, MethodInfo?> IsInitializedMethods = new();

    internal static MethodInfo? IsInitializedMethod(Type type) => IsInitializedMethods.GetOrAdd(type, static t =>
        t.IsValueType && t.GetCustomAttribute<GeneratedCodeAttribute>()?.Tool == "Vogen"
            ? t.GetMethod("IsInitialized", BindingFlags.Public | BindingFlags.Instance, Type.EmptyTypes) is { ReturnType: var r } m && r == typeof(bool) ? m : null
            : null);

    public bool HasValidators(Type modelType, IList<object> validatorMetadata) => IsInitializedMethod(modelType) is not null;

    public void CreateValidators(ModelValidatorProviderContext context)
    {
        // Record bodies are validated through their constructor parameters, so both kinds are covered.
        if (context.ModelMetadata.MetadataKind is not (ModelMetadataKind.Property or ModelMetadataKind.Parameter))
            return;
        if (IsInitializedMethod(context.ModelMetadata.ModelType) is not { } isInitialized)
            return;

        context.Results.Add(new ValidatorItem
        {
            Validator = new Validator(isInitialized),
            IsReusable = true,
        });
    }

    private sealed class Validator(MethodInfo isInitialized) : IModelValidator
    {
        public IEnumerable<ModelValidationResult> Validate(ModelValidationContext context)
        {
            if (context.Model is null || isInitialized.Invoke(context.Model, null) is true)
                return [];

            return [new ModelValidationResult(string.Empty, $"'{context.ModelMetadata.GetDisplayName()}' is required.")];
        }
    }
}
