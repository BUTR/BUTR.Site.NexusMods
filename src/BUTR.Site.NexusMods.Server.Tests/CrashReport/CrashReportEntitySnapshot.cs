using BUTR.Site.NexusMods.Domain.Entities;

using System.Text;
using System.Text.Json;

namespace BUTR.Site.NexusMods.Server.Tests.CrashReport;

// Every stored value of a parsed crash report's entity graph, as text: two parses map to the same rows exactly when
// their snapshots are equal. JSON documents are written as their raw text, so byte differences show. CRLF in
// text is written as LF, so a snapshot taken on Windows matches one taken on Linux.
internal static class CrashReportEntitySnapshot
{
    public static string Describe(CrashReportEntity? entity)
    {
        if (entity is null)
            return "<none>";

        var sb = new StringBuilder();
        void Line(string name, object? value) => sb.Append(name).Append(" = ").Append(Format(value)).Append('\n');

        Line("Report.TenantId", entity.TenantId);
        Line("Report.Id", entity.Id);
        Line("Report.Version", entity.Version);
        Line("Report.GameVersion", entity.GameVersion);
        Line("Report.Url", entity.Url);
        Line("Report.CreatedAt", entity.CreatedAt);
        Line("Report.Exception", entity.Exception);
        Line("Report.DomainEvents", string.Join(",", entity.DomainEvents.Select(x => x.GetType().Name)));

        var metadata = entity.Metadata;
        Line("Metadata", metadata is null ? null : "present");
        if (metadata is not null)
        {
            Line("Metadata.TenantId", metadata.TenantId);
            Line("Metadata.CrashReportId", metadata.CrashReportId);
            Line("Metadata.ApplicationName", metadata.ApplicationName);
            Line("Metadata.ApplicationVersion", metadata.ApplicationVersion);
            Line("Metadata.LoaderPluginProviderName", metadata.LoaderPluginProviderName);
            Line("Metadata.LoaderPluginProviderVersion", metadata.LoaderPluginProviderVersion);
            Line("Metadata.LauncherType", metadata.LauncherType);
            Line("Metadata.LauncherVersion", metadata.LauncherVersion);
            Line("Metadata.Runtime", metadata.Runtime);
            Line("Metadata.OperatingSystemType", metadata.OperatingSystemType);
            Line("Metadata.OperatingSystemVersion", metadata.OperatingSystemVersion);
            Line("Metadata.AdditionalData", Raw(metadata.AdditionalData));
        }

        foreach (var file in entity.Files)
            Line("File", $"{file.TenantId}|{file.CrashReportId}|{file.FileId}");

        foreach (var exception in entity.Exceptions)
        {
            Line($"Exception[{exception.OrderIndex}]", $"{exception.TenantId}|{exception.CrashReportId}|{Format(exception.ExceptionTypeId)}|{Format(exception.InvolvedModuleId)}");
            Line($"Exception[{exception.OrderIndex}].ExceptionType", $"{exception.ExceptionType.TenantId}|{Format(exception.ExceptionType.ExceptionTypeId)}");
            Line($"Exception[{exception.OrderIndex}].InvolvedModule", exception.InvolvedModule is { } module ? $"{module.TenantId}|{module.ModuleId}" : null);
        }

        foreach (var module in entity.Modules)
        {
            var prefix = $"Module[{module.OrderIndex}]";
            Line(prefix, $"{module.TenantId}|{module.CrashReportId}|{Format(module.ModuleId)}|{Format(module.ModuleVersion)}|{Format(module.InvolvedIndex)}");
            Line(prefix + ".Provider", $"{Format(module.ModProviderType)}|{Format(module.ModId)}");
            Line(prefix + ".Listing", module.Listing is { } listing
                ? $"{listing.TenantId}|{listing.ModProviderType}|{listing.ProviderModId}|{Format(listing.ModId)}|{listing.LinkType}|{Format(listing.Name)}"
                : null);
            Line(prefix + ".Module", $"{module.Module.TenantId}|{module.Module.ModuleId}");
            Line(prefix + ".ManifestHash", module.ManifestHash);
            var manifest = module.Manifest;
            Line(prefix + ".Manifest", $"{manifest.TenantId}|{manifest.Hash}|{Format(manifest.ModuleId)}|{Format(manifest.ModuleVersion)}|{manifest.Module.ModuleId}");
            Line(prefix + ".Manifest.Generic", Raw(manifest.GenericManifest));
            Line(prefix + ".Manifest.Full", Raw(manifest.FullManifest));
        }

        return sb.ToString();
    }

    private static string Raw(JsonDocument document) => document.RootElement.GetRawText();

    private static string Format(object? value) => value switch
    {
        null => "<null>",
        // Legacy HTML call stacks are joined with Environment.NewLine.
        string text => JsonSerializer.Serialize(text.Replace("\r\n", "\n")),
        _ => value.ToString() ?? "<null>",
    };
}
