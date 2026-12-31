using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Project.Domain.Services;

namespace Project.Infrastructure.Interceptors;

/// <summary>
/// Writes slow queries to the log. It works for every query of all three databases, and the code that runs them does not change.
/// </summary>
public class DatabasePerformanceInterceptor(ILoggingService logger) : DbCommandInterceptor
{
    private const int SlowQueryMs = 1000;
    private const int CriticalQueryMs = 2000;

    // EF Core lists all columns first, so a shorter limit would cut off the WHERE part.
    private const int MaxSqlLength = 1000;

    public override ValueTask<DbDataReader> ReaderExecutedAsync(
        DbCommand command,
        CommandExecutedEventData eventData,
        DbDataReader result,
        CancellationToken cancellationToken = default)
    {
        LogIfSlow(command, eventData);
        return base.ReaderExecutedAsync(command, eventData, result, cancellationToken);
    }

    public override ValueTask<int> NonQueryExecutedAsync(
        DbCommand command,
        CommandExecutedEventData eventData,
        int result,
        CancellationToken cancellationToken = default)
    {
        LogIfSlow(command, eventData);
        return base.NonQueryExecutedAsync(command, eventData, result, cancellationToken);
    }

    private void LogIfSlow(DbCommand command, CommandExecutedEventData eventData)
    {
        var duration = eventData.Duration.TotalMilliseconds;
        if (duration < SlowQueryMs)
        {
            return;
        }

        // Only the text of the query. The parameters can hold e-mails and other personal data.
        var data = new
        {
            Database = eventData.Context?.GetType().Name,
            DurationMs = duration,
            Sql = command.CommandText.Length > MaxSqlLength ? command.CommandText[..MaxSqlLength] + "..." : command.CommandText
        };

        if (duration >= CriticalQueryMs)
        {
            logger.Error("Critical database query", data);
        }
        else
        {
            logger.Warning("Slow database query", data);
        }
    }
}
