using Microsoft.AspNetCore.Mvc.ApiExplorer;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace BUTR.Site.NexusMods.Server.Utils.Kebab;

internal sealed class KebabCaseApiDescriptionProvider : IApiDescriptionProvider
{
    // Run after the default providers
    public int Order => 1000;

    public void OnProvidersExecuting(ApiDescriptionProviderContext context) { }

    public void OnProvidersExecuted(ApiDescriptionProviderContext context)
    {
        foreach (var desc in context.Results)
        {
            foreach (var p in desc.ParameterDescriptions)
            {
                if (p.Source != BindingSource.Query) continue;

                // Only the exposed name changes; binding still uses the original.
                var original = p.Name;
                var kebab = KebabUtils.ToKebab(original);
                if (kebab == original) continue;

                p.Name = kebab;

                // Route info is rebuilt as well for generators that read it.
                p.RouteInfo = p.RouteInfo is not null
                    ? new ApiParameterRouteInfo
                    {
                        Constraints = p.RouteInfo.Constraints,
                        DefaultValue = p.RouteInfo.DefaultValue,
                        IsOptional = p.RouteInfo.IsOptional,
                    } : null;

                // BinderModelName is left alone so JSON body binding is unaffected.
            }
        }
    }
}