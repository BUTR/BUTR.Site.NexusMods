using NodaTime;

namespace BUTR.Site.NexusMods.Application.GitHub.Models;

public sealed record GitHubPullRequestModel(int Number, string Title, string? Body, Instant? MergedAt);