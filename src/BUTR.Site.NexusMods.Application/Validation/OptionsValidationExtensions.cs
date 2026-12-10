using FluentValidation;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

using System.Collections.Immutable;
using System.Linq;

namespace BUTR.Site.NexusMods.Application.Validation;

public static class OptionsValidationExtensions
{
    /// <summary>
    /// Binds <paramref name="section"/> and validates it on start; failures name the configuration keys and env vars.
    /// </summary>
    public static OptionsBuilder<TOptions> AddValidatedOptions<TOptions, TOptionsValidator>(this IServiceCollection services, IConfigurationSection section)
        where TOptions : class
        where TOptionsValidator : class, IValidator<TOptions>
    {
        services.AddTransient<TOptionsValidator>();
        services.TryAddEnumerable(ServiceDescriptor.Transient<IValidator<TOptions>, TOptionsValidator>(sp => sp.GetRequiredService<TOptionsValidator>()));
        services.AddTransient<IValidateOptions<TOptions>>(sp => new FluentValidateOptions<TOptions>(sp.GetServices<IValidator<TOptions>>(), section));

        return services.AddOptions<TOptions>().Bind(section).ValidateOnStart();
    }
}

internal sealed class FluentValidateOptions<TOptions> : IValidateOptions<TOptions> where TOptions : class
{
    private readonly IEnumerable<IValidator<TOptions>> _validators;
    private readonly IConfigurationSection _section;

    public FluentValidateOptions(IEnumerable<IValidator<TOptions>> validators, IConfigurationSection section)
    {
        _validators = validators;
        _section = section;
    }

    public ValidateOptionsResult Validate(string? name, TOptions options)
    {
        var failures = _validators
            .SelectMany(validator => validator.Validate(options).Errors)
            .Select(failure => Describe(_section.Path, failure.PropertyName, failure.ErrorMessage))
            .ToImmutableArray();

        if (failures.Length == 0)
            return ValidateOptionsResult.Success;

        if (!_section.Exists())
            failures = failures.Insert(0, $"Required configuration section '{_section.Path}' is missing (appsettings section or '{_section.Path}__*' environment variables)");

        return ValidateOptionsResult.Fail(failures);
    }

    private static string Describe(string sectionPath, string propertyName, string errorMessage)
    {
        var key = string.IsNullOrEmpty(propertyName) ? sectionPath : $"{sectionPath}:{propertyName.Replace('.', ':')}";
        return $"{key} (env {key.Replace(":", "__", StringComparison.Ordinal)}): {errorMessage}";
    }
}
