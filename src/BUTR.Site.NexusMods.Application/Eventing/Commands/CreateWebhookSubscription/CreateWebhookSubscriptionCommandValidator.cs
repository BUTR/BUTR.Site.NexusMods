using BUTR.Site.NexusMods.Application.Eventing.Options;
using BUTR.Site.NexusMods.DependencyInjection;

using FluentValidation;

using Microsoft.Extensions.Options;

using System;
using System.Linq;

namespace BUTR.Site.NexusMods.Application.Eventing.Commands.CreateWebhookSubscription;

[ScopedService<IValidator<CreateWebhookSubscriptionCommand>>]
internal sealed class CreateWebhookSubscriptionCommandValidator : AbstractValidator<CreateWebhookSubscriptionCommand>
{
    private const int MinSecretLength = 16;

    public CreateWebhookSubscriptionCommandValidator(IOptions<EventingOptions> options)
    {
        var allowInsecure = options.Value.AllowInsecureWebhookUrls;

        RuleFor(x => x.Name).IsValidWebhookName();
        RuleFor(x => x.Url).IsValidWebhookUrl(allowInsecure);

        When(x => !string.IsNullOrEmpty(x.Secret), () =>
            RuleFor(x => x.Secret!)
                .MinimumLength(MinSecretLength).WithMessage($"Secret must be at least {MinSecretLength} characters.")
                .MaximumLength(WebhookRules.MaxSecretLength).WithMessage($"Secret cannot be longer than {WebhookRules.MaxSecretLength} characters.")
                .Must(WebhookRules.HasNoControlCharacters).WithMessage("Secret cannot contain control characters."));

        RuleFor(x => x.EventTypes).IsKnownEventTypes();
    }
}

internal static class WebhookRules
{
    public const int MaxNameLength = 256;
    public const int MaxUrlLength = 2048;
    public const int MaxSecretLength = 256;
    public const int MaxSubscriptionsPerUser = 25;

    public static string NormalizeName(string name) => name.Trim();

    public static string NormalizeUrl(string url) => url.Trim();

    public static bool HasNoControlCharacters(string? value) => value is null || !value.Any(char.IsControl);

    public static bool IsValidUrl(string url, bool allowInsecure)
    {
        if (!Uri.TryCreate(NormalizeUrl(url), UriKind.Absolute, out var uri))
            return false;
        // Credentials in the URL would be stored and shown in plain text.
        if (uri.UserInfo.Length > 0)
            return false;
        return allowInsecure
            ? uri.Scheme is "http" or "https"
            : uri.Scheme == "https";
    }
}

internal static class WebhookRuleExtensions
{
    public static IRuleBuilderOptions<T, string> IsValidWebhookName<T>(this IRuleBuilderInitial<T, string> ruleBuilder) =>
        ruleBuilder
            .Cascade(CascadeMode.Stop)
            .NotEmpty().WithMessage("Name cannot be empty.")
            .Must(name => WebhookRules.NormalizeName(name).Length <= WebhookRules.MaxNameLength)
            .WithMessage($"Name cannot be longer than {WebhookRules.MaxNameLength} characters.")
            .Must(WebhookRules.HasNoControlCharacters).WithMessage("Name cannot contain control characters.");

    public static IRuleBuilderOptions<T, string> IsValidWebhookUrl<T>(this IRuleBuilderInitial<T, string> ruleBuilder, bool allowInsecure) =>
        ruleBuilder
            .Cascade(CascadeMode.Stop)
            .NotEmpty().WithMessage("Url cannot be empty.")
            .Must(url => WebhookRules.NormalizeUrl(url).Length <= WebhookRules.MaxUrlLength)
            .WithMessage($"Url cannot be longer than {WebhookRules.MaxUrlLength} characters.")
            .Must(url => WebhookRules.IsValidUrl(url, allowInsecure))
            .WithMessage(allowInsecure ? "Url must be an absolute http(s) URL without credentials." : "Url must be an absolute https URL without credentials.");

    public static IRuleBuilderOptions<T, string[]?> IsKnownEventTypes<T>(this IRuleBuilder<T, string[]?> ruleBuilder) =>
        ruleBuilder
            .Must(types => types is null || types.All(KnownEventTypes.IsKnown))
            .WithMessage($"Event types must be a subset of: {string.Join(", ", KnownEventTypes.All)}.");
}