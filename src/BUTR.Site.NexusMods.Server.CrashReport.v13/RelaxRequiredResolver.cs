using System;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace BUTR.Site.NexusMods.Server.CrashReport.v13;

internal sealed class RelaxRequiredResolver(IJsonTypeInfoResolver inner) : IJsonTypeInfoResolver
{
    public JsonTypeInfo? GetTypeInfo(Type type, JsonSerializerOptions options)
    {
        var ti = inner.GetTypeInfo(type, options);
        if (ti is null) return null;

        foreach (var p in ti.Properties)
            p.IsRequired = false;

        return ti;
    }
}