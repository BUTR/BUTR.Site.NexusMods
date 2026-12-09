using Microsoft.AspNetCore.Mvc.ModelBinding;

using System.Globalization;
using System.Threading.Tasks;

namespace BUTR.Site.NexusMods.Server.Utils.Kebab;

public sealed class KebabQueryValueProviderFactory : IValueProviderFactory
{
    public Task CreateValueProviderAsync(ValueProviderFactoryContext context)
    {
        var q = context.ActionContext.HttpContext.Request.Query;
        if (q.Count == 0) return Task.CompletedTask;

        context.ValueProviders.Insert(0, new KebabQueryValueProvider(BindingSource.Query, q, CultureInfo.InvariantCulture));
        return Task.CompletedTask;
    }
}