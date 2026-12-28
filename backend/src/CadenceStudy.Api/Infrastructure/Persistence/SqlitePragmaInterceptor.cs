using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace CadenceStudy.Api.Infrastructure.Persistence;

/// <summary>
/// Applies SQLite pragmas required for safe foreign-key enforcement,
/// WAL concurrency, and atomic counter/reservation transactions.
/// </summary>
public sealed class SqlitePragmaInterceptor : DbConnectionInterceptor
{
    private const int DefaultBusyTimeoutMs = 5000;

    public override void ConnectionOpened(DbConnection connection, ConnectionEndEventData eventData)
    {
        ApplyPragmas(connection);
        base.ConnectionOpened(connection, eventData);
    }

    public override async Task ConnectionOpenedAsync(
        DbConnection connection,
        ConnectionEndEventData eventData,
        CancellationToken cancellationToken = default)
    {
        await ApplyPragmasAsync(connection, cancellationToken);
        await base.ConnectionOpenedAsync(connection, eventData, cancellationToken);
    }

    private static void ApplyPragmas(DbConnection connection)
    {
        using var command = connection.CreateCommand();
        command.CommandText = $"""
            PRAGMA foreign_keys = ON;
            PRAGMA busy_timeout = {DefaultBusyTimeoutMs};
            PRAGMA journal_mode = WAL;
            """;
        command.ExecuteNonQuery();
    }

    private static async Task ApplyPragmasAsync(DbConnection connection, CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = $"""
            PRAGMA foreign_keys = ON;
            PRAGMA busy_timeout = {DefaultBusyTimeoutMs};
            PRAGMA journal_mode = WAL;
            """;
        await command.ExecuteNonQueryAsync(cancellationToken);
    }
}
