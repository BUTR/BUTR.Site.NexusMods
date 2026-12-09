using System;

namespace BUTR.Site.NexusMods.Shared.Helpers;

public static class UrlHostUtils
{
    public static bool IsHostOrSubdomainOf(string host, string domain) =>
        host.Equals(domain, StringComparison.OrdinalIgnoreCase) ||
        host.EndsWith($".{domain}", StringComparison.OrdinalIgnoreCase);
}