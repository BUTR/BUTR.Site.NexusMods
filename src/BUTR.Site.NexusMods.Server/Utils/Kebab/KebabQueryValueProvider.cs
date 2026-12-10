using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.ModelBinding;

using System;
using System.Globalization;
using System.Linq;

namespace BUTR.Site.NexusMods.Server.Utils.Kebab;

public sealed class KebabQueryValueProvider : QueryStringValueProvider
{
    private readonly ILookup<string, string> _aliases;

    public KebabQueryValueProvider(BindingSource bindingSource,
        IQueryCollection values, CultureInfo culture)
        : base(bindingSource, values, culture)
    {
        var byKebab = values.ToDictionary(kv => kv.Key, kv => kv.Value, StringComparer.OrdinalIgnoreCase);

        // Maps each query key's kebab form back to the key as sent, so Pascal/camel lookups find kebab query keys.
        _aliases = byKebab.Keys.ToLookup(Normalize, k => k, StringComparer.OrdinalIgnoreCase);
    }

    // Normalizes both "MyParam" and "my-param" to the same token.
    private static string Normalize(string key) => KebabUtils.ToKebab(key);

    public override bool ContainsPrefix(string prefix)
    {
        if (base.ContainsPrefix(prefix)) return true;
        var n = Normalize(prefix);
        return _aliases.Contains(n);
    }

    public override ValueProviderResult GetValue(string key)
    {
        var direct = base.GetValue(key);
        if (direct != ValueProviderResult.None) return direct;

        var n = Normalize(key);
        foreach (var actual in _aliases[n])
        {
            var v = base.GetValue(actual);
            if (v != ValueProviderResult.None) return v;
        }
        return ValueProviderResult.None;
    }
}