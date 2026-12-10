using BUTR.Site.NexusMods.DependencyInjection;

using Fluid;

using Microsoft.Extensions.Logging;

using Mjml.Net;

using System.Collections.Concurrent;
using System.Reflection;
using System.Text.Encodings.Web;

namespace BUTR.Site.NexusMods.Application.Shared.Services;

[SingletonService<IEmailTemplateRenderer>]
internal sealed class MjmlEmailTemplateRenderer(ILogger<MjmlEmailTemplateRenderer> logger) : IEmailTemplateRenderer
{
    private const string ResourcePrefix = "BUTR.Site.NexusMods.Application.Shared.Services.EmailTemplates.";

    private static readonly Assembly Assembly = typeof(MjmlEmailTemplateRenderer).Assembly;
    private static readonly MjmlOptions MjmlOptions = new() { Beautify = false };

    private readonly MjmlRenderer _mjml = new();
    private readonly FluidParser _parser = new();
    private readonly ConcurrentDictionary<string, IFluidTemplate> _templates = new();

    public async Task<string> RenderAsync(string templateName, IReadOnlyDictionary<string, string> values, CancellationToken ct)
    {
        var document = await RenderFluidAsync(templateName, values);

        var (html, errors) = _mjml.Render(document, MjmlOptions);
        foreach (var error in errors)
            logger.LogWarning("MJML template '{Template}' at {Position}: {Message}", templateName, error.Position, error.Error);

        return html;
    }

    private async Task<string> RenderFluidAsync(string name, IReadOnlyDictionary<string, string> values)
    {
        var template = _templates.GetOrAdd(name, ParseTemplate);

        var context = new TemplateContext();
        foreach (var (key, value) in values)
            context.SetValue(key, value);

        await using var writer = new StringWriter();
        await template.RenderAsync(writer, HtmlEncoder.Default, context);
        return writer.ToString();
    }

    private IFluidTemplate ParseTemplate(string name)
    {
        using var stream = Assembly.GetManifestResourceStream($"{ResourcePrefix}{name}.mjml")
                           ?? throw new InvalidOperationException($"Email template '{name}.mjml' was not found as an embedded resource.");
        using var reader = new StreamReader(stream);
        var source = reader.ReadToEnd();

        return _parser.TryParse(source, out var template, out var error)
            ? template
            : throw new InvalidOperationException($"Failed to parse email template '{name}.mjml': {error}");
    }
}