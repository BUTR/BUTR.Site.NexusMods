namespace BUTR.Site.NexusMods.Application.Shared.Services;

public interface IEmailTemplateRenderer
{
    Task<string> RenderAsync(string templateName, IReadOnlyDictionary<string, string> values, CancellationToken ct);
}