using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging;

using System;
using System.Collections;
using System.Data.Common;
using System.Globalization;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace BUTR.Site.NexusMods.Server.Persistence.Interceptors;

/// <summary>
/// Logs a warning for any command slower than <see cref="ThresholdMs"/>, or that fails, including the
/// full SQL and its parameters. The per-command "executing" line stays truncated because it fires for
/// every query; correlate the two by <c>CommandId</c>.
/// </summary>
public sealed class SlowCommandInterceptor : DbCommandInterceptor
{
    private const int ThresholdMs = 500;
    private const int MaxSqlLength = 200;
    private const int MaxParameterValueLength = 200;
    private const int MaxParameterCount = 50;
    private const int MaxCollectionElements = 20;

    private readonly ILogger<SlowCommandInterceptor> _logger;

    public SlowCommandInterceptor(ILogger<SlowCommandInterceptor> logger)
    {
        _logger = logger;
    }

    public override InterceptionResult<DbDataReader> ReaderExecuting(DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result)
    {
        LogExecuting(command, eventData);
        return result;
    }

    public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
    {
        LogExecuting(command, eventData);
        return new ValueTask<InterceptionResult<DbDataReader>>(result);
    }

    public override InterceptionResult<object> ScalarExecuting(DbCommand command, CommandEventData eventData, InterceptionResult<object> result)
    {
        LogExecuting(command, eventData);
        return result;
    }

    public override ValueTask<InterceptionResult<object>> ScalarExecutingAsync(DbCommand command, CommandEventData eventData, InterceptionResult<object> result, CancellationToken cancellationToken = default)
    {
        LogExecuting(command, eventData);
        return new ValueTask<InterceptionResult<object>>(result);
    }

    public override InterceptionResult<int> NonQueryExecuting(DbCommand command, CommandEventData eventData, InterceptionResult<int> result)
    {
        LogExecuting(command, eventData);
        return result;
    }

    public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(DbCommand command, CommandEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        LogExecuting(command, eventData);
        return new ValueTask<InterceptionResult<int>>(result);
    }

    public override DbDataReader ReaderExecuted(DbCommand command, CommandExecutedEventData eventData, DbDataReader result)
    {
        LogIfSlow(command, eventData);
        return result;
    }

    public override ValueTask<DbDataReader> ReaderExecutedAsync(DbCommand command, CommandExecutedEventData eventData, DbDataReader result, CancellationToken cancellationToken = default)
    {
        LogIfSlow(command, eventData);
        return new ValueTask<DbDataReader>(result);
    }

    public override object? ScalarExecuted(DbCommand command, CommandExecutedEventData eventData, object? result)
    {
        LogIfSlow(command, eventData);
        return result;
    }

    public override ValueTask<object?> ScalarExecutedAsync(DbCommand command, CommandExecutedEventData eventData, object? result, CancellationToken cancellationToken = default)
    {
        LogIfSlow(command, eventData);
        return new ValueTask<object?>(result);
    }

    public override int NonQueryExecuted(DbCommand command, CommandExecutedEventData eventData, int result)
    {
        LogIfSlow(command, eventData);
        return result;
    }

    public override ValueTask<int> NonQueryExecutedAsync(DbCommand command, CommandExecutedEventData eventData, int result, CancellationToken cancellationToken = default)
    {
        LogIfSlow(command, eventData);
        return new ValueTask<int>(result);
    }

    public override void CommandFailed(DbCommand command, CommandErrorEventData eventData)
    {
        _logger.LogWarning(
            "DB command {CommandId} failed after {ElapsedMs}ms.\nSQL: {Sql}\nParameters: {Parameters}",
            eventData.CommandId,
            (int) eventData.Duration.TotalMilliseconds,
            command.CommandText,
            FormatParameters(command));
    }

    public override Task CommandFailedAsync(DbCommand command, CommandErrorEventData eventData, CancellationToken cancellationToken = default)
    {
        CommandFailed(command, eventData);
        return Task.CompletedTask;
    }

    private void LogExecuting(DbCommand command, CommandEventData eventData)
    {
        if (!_logger.IsEnabled(LogLevel.Information))
            return;

        _logger.LogInformation("DB command {CommandId} executing: {Sql}", eventData.CommandId, Summarize(command.CommandText));
    }

    private void LogIfSlow(DbCommand command, CommandExecutedEventData eventData)
    {
        if (eventData.Duration.TotalMilliseconds < ThresholdMs)
            return;

        _logger.LogWarning(
            "DB command {CommandId} slow: {ElapsedMs}ms.\nSQL: {Sql}\nParameters: {Parameters}",
            eventData.CommandId,
            (int) eventData.Duration.TotalMilliseconds,
            command.CommandText,
            FormatParameters(command));
    }

    private static string Summarize(string sql)
    {
        var singleLine = sql.Replace('\r', ' ').Replace('\n', ' ').Trim();
        while (singleLine.Contains("  "))
            singleLine = singleLine.Replace("  ", " ");
        return singleLine.Length > MaxSqlLength ? string.Concat(singleLine.AsSpan(0, MaxSqlLength), "…") : singleLine;
    }

    private static string FormatParameters(DbCommand command)
    {
        if (command.Parameters.Count == 0)
            return "(none)";

        var sb = new StringBuilder();
        var index = 0;
        foreach (DbParameter parameter in command.Parameters)
        {
            if (index == MaxParameterCount)
            {
                sb.Append(CultureInfo.InvariantCulture, $", …{command.Parameters.Count - index} more");
                break;
            }

            if (index > 0)
                sb.Append(", ");

            // Npgsql already carries the '@' marker on the name; don't double it.
            if (!parameter.ParameterName.StartsWith('@'))
                sb.Append('@');
            sb.Append(parameter.ParameterName).Append('=');
            sb.Append(IsSensitive(parameter.ParameterName) ? "<redacted>" : FormatValue(parameter.Value));
            index++;
        }
        return sb.ToString();
    }

    // Command text is written verbatim, but parameter values are not: a failing write against the
    // integration tables would otherwise put access/refresh tokens straight into the log.
    private static bool IsSensitive(string name) =>
        name.Contains("token", StringComparison.OrdinalIgnoreCase)
        || name.Contains("secret", StringComparison.OrdinalIgnoreCase)
        || name.Contains("password", StringComparison.OrdinalIgnoreCase)
        || name.Contains("apikey", StringComparison.OrdinalIgnoreCase);

    private static string FormatValue(object? value) => value switch
    {
        null or DBNull => "NULL",
        string s => $"'{Truncate(s)}'",
        byte[] bytes => $"<{bytes.Length} bytes>",
        IEnumerable enumerable => FormatCollection(enumerable),
        IFormattable formattable => Truncate(formattable.ToString(null, CultureInfo.InvariantCulture)),
        _ => Truncate(value.ToString() ?? string.Empty),
    };

    // Array parameters carry the interesting context for this codebase (visible module ids, mod pairs,
    // id batches), so show the head of the collection and its size rather than "System.String[]".
    private static string FormatCollection(IEnumerable enumerable)
    {
        var sb = new StringBuilder("[");
        var count = 0;
        foreach (var item in enumerable)
        {
            if (count == MaxCollectionElements)
            {
                sb.Append(", …");
                break;
            }
            if (count > 0)
                sb.Append(", ");
            sb.Append(item switch
            {
                null => "NULL",
                string s => $"'{Truncate(s)}'",
                IFormattable f => f.ToString(null, CultureInfo.InvariantCulture),
                _ => item.ToString(),
            });
            count++;
        }

        var total = enumerable is ICollection collection ? collection.Count : count;
        return sb.Append(CultureInfo.InvariantCulture, $"] ({total} items)").ToString();
    }

    private static string Truncate(string value) =>
        value.Length > MaxParameterValueLength ? string.Concat(value.AsSpan(0, MaxParameterValueLength), "…") : value;
}