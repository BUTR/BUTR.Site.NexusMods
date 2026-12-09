using BUTR.Site.NexusMods.Domain.Primitives;

using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;

namespace BUTR.Site.NexusMods.Server.Utils.Quartz;

public sealed record JobRunLogLine
{
    public required int Number { get; init; }
    public required DateTimeOffset Timestamp { get; init; }
    public required string Level { get; init; }
    public string? Category { get; init; }
    public required string Message { get; init; }
}

[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(JobRunLogLine))]
internal sealed partial class JobRunLogJsonContext : JsonSerializerContext;

/// <summary>
/// The log of one running Quartz job: JSON lines appended to a file, so the live view can read it while the job runs.
/// The job's async flow carries it in <see cref="Current"/>.
/// </summary>
public sealed class JobRunLog
{
    public const int MaxLines = 10_000;
    public const int MaxMessageLength = 8_000;
    public const long MaxBytes = 4 * 1024 * 1024;

    private static readonly AsyncLocal<JobRunLog?> CurrentRun = new();

    public static JobRunLog? Current
    {
        get => CurrentRun.Value;
        set => CurrentRun.Value = value;
    }

    private readonly Lock _lock = new();
    private StreamWriter? _writer;
    private int _lineCount;
    private long _bytes;

    public TenantId TenantId { get; }
    public string RunInstanceId { get; }
    public DateTimeOffset FireTimeUtc { get; }
    public string FilePath { get; }
    public int LineCount => Volatile.Read(ref _lineCount);
    public bool IsTruncated { get; private set; }

    private JobRunLog(TenantId tenantId, string runInstanceId, DateTimeOffset fireTimeUtc, string filePath, StreamWriter? writer)
    {
        TenantId = tenantId;
        RunInstanceId = runInstanceId;
        FireTimeUtc = fireTimeUtc;
        FilePath = filePath;
        _writer = writer;
    }

    /// <summary>A run whose file cannot be created still runs; it just logs nothing here.</summary>
    public static JobRunLog Open(string directory, TenantId tenantId, string runInstanceId, DateTimeOffset fireTimeUtc)
    {
        var filePath = Path.Combine(directory, $"{fireTimeUtc.UtcTicks}-{Uri.EscapeDataString(runInstanceId)}.jsonl");
        StreamWriter? writer = null;
        try
        {
            Directory.CreateDirectory(directory);
            var stream = new FileStream(filePath, FileMode.Create, FileAccess.Write, FileShare.Read | FileShare.Delete);
            writer = new StreamWriter(stream, new UTF8Encoding(false));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }

        return new JobRunLog(tenantId, runInstanceId, fireTimeUtc, filePath, writer);
    }

    public void Write(DateTimeOffset timestamp, string level, string? category, string message)
    {
        lock (_lock)
        {
            if (_writer is null)
                return;

            if (_lineCount >= MaxLines)
            {
                IsTruncated = true;
                return;
            }

            var line = new JobRunLogLine
            {
                Number = _lineCount + 1,
                Timestamp = timestamp,
                Level = level,
                Category = category,
                Message = message.Length > MaxMessageLength ? string.Concat(message.AsSpan(0, MaxMessageLength), "…") : message,
            };
            var text = JsonSerializer.Serialize(line, JobRunLogJsonContext.Default.JobRunLogLine);
            if (_bytes + text.Length > MaxBytes)
            {
                IsTruncated = true;
                return;
            }

            _writer.WriteLine(text);
            // Line by line, so the live view never waits on a buffer.
            _writer.Flush();
            _bytes += text.Length + 1;
            Volatile.Write(ref _lineCount, _lineCount + 1);
        }
    }

    /// <summary>Stops writing and returns the whole log gzipped.</summary>
    public byte[] Close()
    {
        lock (_lock)
        {
            _writer?.Dispose();
            _writer = null;
        }

        using var output = new MemoryStream();
        using (var gzip = new GZipStream(output, CompressionLevel.SmallestSize, leaveOpen: true))
        {
            try
            {
                using var file = new FileStream(FilePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                file.CopyTo(gzip);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        }
        return output.ToArray();
    }

    public void Delete()
    {
        try { File.Delete(FilePath); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    /// <summary>The lines after <paramref name="after"/>, while the run still writes them.</summary>
    public List<JobRunLogLine> ReadLive(int after, int max)
    {
        try
        {
            using var file = new FileStream(FilePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            return ReadLines(file, after, max);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }

    public static List<JobRunLogLine> ReadStored(byte[] content, int after, int max)
    {
        using var gzip = new GZipStream(new MemoryStream(content), CompressionMode.Decompress);
        return ReadLines(gzip, after, max);
    }

    private static List<JobRunLogLine> ReadLines(Stream stream, int after, int max)
    {
        var lines = new List<JobRunLogLine>();
        using var reader = new StreamReader(stream, Encoding.UTF8);
        while (lines.Count < max && reader.ReadLine() is { } text)
        {
            JobRunLogLine? line;
            try
            {
                line = JsonSerializer.Deserialize(text, JobRunLogJsonContext.Default.JobRunLogLine);
            }
            catch (JsonException)
            {
                // The line the job is writing right now; the next read gets it whole.
                break;
            }

            if (line is not null && line.Number > after)
                lines.Add(line);
        }
        return lines;
    }
}
