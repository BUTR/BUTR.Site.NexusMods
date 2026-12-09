using BUTR.Site.NexusMods.Shared.Helpers;

using Vogen;

namespace BUTR.Site.NexusMods.Domain.Primitives;

using TType = GitHubRepositoryId;
using TValueType = String;

[ValueObject<TValueType>]
public readonly partial record struct GitHubRepositoryId : IHasDefaultValue<TType>, IHasMaxLength
{
    public static readonly TType None = new(string.Empty);

    public static TType DefaultValue => None;

    public static int MaxLength => 256;

    private static TValueType NormalizeInput(TValueType value) => value.ToLowerInvariant();

    private static Validation Validate(TValueType value) => VogenValidations.MaxLength(value, MaxLength);

    public static bool IsNumeric(string? value) => !string.IsNullOrEmpty(value) && value.AsSpan().IndexOfAnyExceptInRange('0', '9') < 0;

    public static bool TryParseUrl(string? urlRaw, out TType repositoryId)
    {
        repositoryId = DefaultValue;

        if (!Uri.TryCreate(urlRaw, UriKind.Absolute, out var url))
            return false;

        if (!UrlHostUtils.IsHostOrSubdomainOf(url.Host, "github.com"))
            return false;

        if (url.LocalPath.Split('/', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries) is not [var owner, var repo, ..])
            return false;

        repositoryId = From($"{owner}/{repo}");
        return true;
    }
}