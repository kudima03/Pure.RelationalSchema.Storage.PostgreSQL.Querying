using System.Collections;
using System.Data;
using Pure.Primitives.Abstractions.String;
using Pure.RelationalSchema.Abstractions.Table;
using Pure.RelationalSchema.Storage.Abstractions;

namespace Pure.RelationalSchema.Storage.PostgreSQL.Querying;

/// <summary>
/// The rows of a stored table, read with its <see cref="SelectAllStatement"/>. Each
/// row is returned as it is read, so the connection is busy until the enumeration
/// ends; <see cref="BufferedEnumerable{T}"/> reads them all first.
/// </summary>
internal sealed record RowsEnumerable : IEnumerable<IRow>
{
    private readonly IDbConnection _connection;

    private readonly ITable _table;

    private readonly IString _schemaName;

    public RowsEnumerable(IDbConnection connection, IString schemaName, ITable table)
    {
        _connection = connection;
        _table = table;
        _schemaName = schemaName;
    }

    public IEnumerator<IRow> GetEnumerator()
    {
        using IDbCommand command = _connection.CreateCommand();
        command.CommandText = new SelectAllStatement(_table, _schemaName).TextValue;
        using IDataReader reader = command.ExecuteReader();
        RowReader rows = new(_table);
        while (reader.Read())
        {
            yield return rows.Row(reader, 0)!;
        }
    }

    IEnumerator IEnumerable.GetEnumerator()
    {
        return GetEnumerator();
    }
}
