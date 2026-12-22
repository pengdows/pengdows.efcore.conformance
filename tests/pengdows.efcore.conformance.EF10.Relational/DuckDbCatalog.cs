using System.Data;
using Microsoft.EntityFrameworkCore;

namespace pengdows.efcore.conformance.EF10.Relational;

/// <summary>Reads the store types DuckDB itself reports for a table, over ADO.NET.</summary>
internal static class DuckDbCatalog
{
    public static async Task<IReadOnlyCollection<string>> ColumnTypesAsync(DbContext context, string table, CancellationToken cancellationToken) =>
        (await ColumnsAsync(context, table, cancellationToken)).Values.ToArray();

    public static async Task<Dictionary<string, string>> ColumnsAsync(DbContext context, string table, CancellationToken cancellationToken)
    {
        var connection = context.Database.GetDbConnection();
        var opened = connection.State != ConnectionState.Open;
        if (opened) await connection.OpenAsync(cancellationToken);
        try
        {
            await using var command = connection.CreateCommand();
            command.CommandText = $"SELECT column_name, data_type FROM information_schema.columns WHERE table_name = '{table}'";
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            var columns = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            while (await reader.ReadAsync(cancellationToken)) columns.Add(reader.GetString(0), reader.GetString(1));
            return columns;
        }
        finally
        {
            if (opened) await connection.CloseAsync();
        }
    }
}
