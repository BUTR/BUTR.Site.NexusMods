using BUTR.Site.NexusMods.Application.Validation;

using FluentValidation;

namespace BUTR.Site.NexusMods.Application.GitHub.Options;

public sealed class GitHubOptionsValidator : AbstractValidator<GitHubOptions>
{
    public GitHubOptionsValidator(HttpClient client)
    {
        RuleFor(x => x.ClientId).NotEmpty();
        RuleFor(x => x.ClientSecret).NotEmpty();
        RuleFor(x => x.RedirectUri).NotEmpty().IsUri();
    }
}

public sealed record GitHubOptions
{
    public required string ClientId { get; init; }
    public required string ClientSecret { get; init; }
    public required string RedirectUri { get; init; }

    public string? WebhookSecret { get; init; }
}