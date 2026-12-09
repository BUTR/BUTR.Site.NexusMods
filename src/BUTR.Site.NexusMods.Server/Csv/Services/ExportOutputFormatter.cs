using CsvHelper;

using Microsoft.AspNetCore.Mvc.Formatters;
using Microsoft.Net.Http.Headers;

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net.Mime;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace BUTR.Site.NexusMods.Server.Csv.Services;

internal class ExportOutputFormatter<TCsvFile> : TextOutputFormatter where TCsvFile : ICsvFile
{
    private static string ContentType => "text/csv";

    public ExportOutputFormatter()
    {
        SupportedMediaTypes.Add(MediaTypeHeaderValue.Parse(ContentType));

        SupportedEncodings.Add(Encoding.UTF8);
        SupportedEncodings.Add(Encoding.Unicode);
    }

    protected override bool CanWriteType(Type? type)
    {
        if (typeof(TCsvFile).IsAssignableFrom(type) || typeof(IEnumerable<TCsvFile>).IsAssignableFrom(type))
            return base.CanWriteType(type);
        return false;
    }

    public override async Task WriteResponseBodyAsync(OutputFormatterWriteContext context, Encoding selectedEncoding)
    {
        var response = context.HttpContext.Response;
        var ct = context.HttpContext.RequestAborted;

        response.Headers.ContentDisposition = new ContentDisposition
        {
            FileName = TCsvFile.GenerateFilename(),
            Inline = false,
        }.ToString();

        switch (context.Object)
        {
            case TCsvFile entry:
                await WriteCsvEnumerableAsync(response.Body, [entry], selectedEncoding, ct);
                break;
            case IEnumerable<TCsvFile> enumerable:
                await WriteCsvEnumerableAsync(response.Body, enumerable, selectedEncoding, ct);
                break;
            case IAsyncEnumerable<TCsvFile> asyncEnumerable:
                await WriteCsvAsyncEnumerableAsync(response.Body, asyncEnumerable, selectedEncoding, ct);
                break;
            default:
                throw new InvalidOperationException("Invalid csv data type!");
        }
    }

    private static async Task WriteCsvEnumerableAsync(Stream stream, IEnumerable<TCsvFile> entries, Encoding selectedEncoding, CancellationToken ct)
    {
        await using var csv = new CsvWriter(new StreamWriter(stream, selectedEncoding), CultureInfo.InvariantCulture, true);

        csv.WriteHeader<TCsvFile>();
        await csv.NextRecordAsync();
        await csv.WriteRecordsAsync(entries, ct);
    }

    private static async Task WriteCsvAsyncEnumerableAsync(Stream stream, IAsyncEnumerable<TCsvFile> entries, Encoding selectedEncoding, CancellationToken ct)
    {
        await using var csv = new CsvWriter(new StreamWriter(stream, selectedEncoding), CultureInfo.InvariantCulture, true);

        csv.WriteHeader<TCsvFile>();
        await csv.NextRecordAsync();
        await csv.WriteRecordsAsync(entries, ct);
    }
}