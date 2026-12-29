using System.Data;
using System.Data.Common;
using Pure.Primitives.Abstractions.String;
using Pure.RelationalSchema.Abstractions.Table;
using Pure.RelationalSchema.Storage.Abstractions;

namespace Pure.RelationalSchema.Storage.PostgreSQL.Querying;

/// <summary>
/// The rows of a stored table, read asynchronously with its
/// <see cref="SelectAllStatement"/> when the connection is a
/// <see cref="DbConnection"/>, otherwise as <see cref="RowsEnumerable"/> reads them.
/// Each row is returned as it is read, so the connection is busy until the
/// enumeration ends; <see cref="BufferedAsyncEnumerable{T}"/> reads them all first.
/// </summary>
internal sealed record RowsAsyncEnumerable : IAsyncEnumerable<IRow>
{
    private readonly IDbConnection _connection;

    private readonly ITable _table;

    private readonly IString _schemaName;

    public RowsAsyncEnumerable(IDbConnection connection, IString schemaName, ITable table)
    {
        _connection = connection;
        _table = table;
        _schemaName = schemaName;
    }

    public async IAsyncEnumerator<IRow> GetAsyncEnumerator(
        CancellationToken cancellationToken = default
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (_connection is not DbConnection connection)
        {
            foreach (IRow row in new RowsEnumerable(_connection, _schemaName, _table))
            {
                cancellationToken.ThrowIfCancellationRequested();
                yield return row;
            }
            yield break;
        }
        await using DbCommand command = connection.CreateCommand();
        command.CommandText = new SelectAllStatement(_table, _schemaName).TextValue;
        await using DbDataReader reader = await command.ExecuteReaderAsync(
            cancellationToken
        );
        RowReader rows = new(_table);
        while (await reader.ReadAsync(cancellationToken))
        {
            yield return rows.Row(reader, 0)!;
        }
    }
}
