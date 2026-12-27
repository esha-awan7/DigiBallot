using System.Data;
using System.Data.Common;
using DigiBallot.Web.Services.Abstractions;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace DigiBallot.Web.Data;

/// <summary>
/// Runs <c>sp_set_session_context 'UserId'</c> every time EF Core opens a connection, so the audit
/// triggers on Elections and Candidates can record who made the change (decision D12).
/// Anonymous requests set NULL, which also clears any value left on a pooled connection.
/// </summary>
public sealed class SessionContextInterceptor(ICurrentUser currentUser) : DbConnectionInterceptor
{
    private const string Sql = "EXEC sys.sp_set_session_context @key = N'UserId', @value = @UserId;";

    public override void ConnectionOpened(DbConnection connection, ConnectionEndEventData eventData)
    {
        using var command = CreateCommand(connection);
        command.ExecuteNonQuery();
    }

    public override async Task ConnectionOpenedAsync(
        DbConnection connection,
        ConnectionEndEventData eventData,
        CancellationToken cancellationToken = default)
    {
        await using var command = CreateCommand(connection);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private DbCommand CreateCommand(DbConnection connection)
    {
        var command = connection.CreateCommand();
        command.CommandText = Sql;

        var parameter = command.CreateParameter();
        parameter.ParameterName = "@UserId";
        parameter.DbType = DbType.Int32;
        parameter.Value = currentUser.UserId.HasValue ? (object)currentUser.UserId.Value : DBNull.Value;
        command.Parameters.Add(parameter);

        return command;
    }
}
