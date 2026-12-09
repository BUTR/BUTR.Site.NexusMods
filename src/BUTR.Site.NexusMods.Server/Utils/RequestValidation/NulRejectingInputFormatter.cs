using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ApiExplorer;
using Microsoft.AspNetCore.Mvc.Formatters;

using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace BUTR.Site.NexusMods.Server.Utils.RequestValidation;

/// <summary>
/// Wraps the JSON input formatter so a NUL in any request string (plain or value-object) is a 400 model error.
/// Only request bodies bound by MVC pass through it; responses and outbound clients are unaffected.
/// </summary>
internal sealed class NulRejectingInputFormatter(IInputFormatter inner) : IInputFormatter, IApiRequestFormatMetadataProvider
{
    public const string Message = "Text values cannot contain the NUL character (\\u0000).";

    public static void Install(MvcOptions options)
    {
        for (var i = 0; i < options.InputFormatters.Count; i++)
        {
            if (options.InputFormatters[i] is SystemTextJsonInputFormatter json)
                options.InputFormatters[i] = new NulRejectingInputFormatter(json);
        }
    }

    public bool CanRead(InputFormatterContext context) => inner.CanRead(context);

    public async Task<InputFormatterResult> ReadAsync(InputFormatterContext context)
    {
        var request = context.HttpContext.Request;
        var original = request.Body;
        request.Body = new NulEscapeDetectingStream(original);
        try
        {
            return await inner.ReadAsync(context);
        }
        catch (Exception e) when (e is NulCharacterInJsonException || e.InnerException is NulCharacterInJsonException)
        {
            context.ModelState.TryAddModelError(context.ModelName, Message);
            return await InputFormatterResult.FailureAsync();
        }
        finally
        {
            request.Body = original;
        }
    }

    public IReadOnlyList<string>? GetSupportedContentTypes(string? contentType, Type objectType) =>
        (inner as IApiRequestFormatMetadataProvider)?.GetSupportedContentTypes(contentType, objectType);
}
