using Microsoft.AspNetCore.Routing;

namespace BUTR.Site.NexusMods.Server.Utils.Kebab;

internal class ToKebabParameterTransformer : IOutboundParameterTransformer
{
    public string? TransformOutbound(object? value)
    {
        if (value is not string s) return null;
        return KebabUtils.ToKebab(s);
    }
}