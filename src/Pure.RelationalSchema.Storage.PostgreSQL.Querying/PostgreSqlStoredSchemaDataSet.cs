using System.Collections;
using System.Data;
using System.Diagnostics.CodeAnalysis;
using Pure.Collections.Generic;
using Pure.Primitives.Abstractions.Bool;
using Pure.Primitives.Bool;
using Pure.Primitives.String.Operations;
using Pure.RelationalSchema.Abstractions.Schema;
using Pure.RelationalSchema.Abstractions.Table;
using Pure.RelationalSchema.HashCodes;
using Pure.RelationalSchema.Storage.Abstractions;
using Pure.RelationalSchema.Storage.PostgreSQL.Abstractions;

namespace Pure.RelationalSchema.Storage.PostgreSQL.Querying;

public sealed record PostgreSqlStoredSchemaDataSet : IPostgreSqlStoredSchemaDataSet
{
    private readonly IReadOnlyDictionary<ITable, IStoredTableDataSet> _storedDatasets;

    public PostgreSqlStoredSchemaDataSet(ISchema schema, IDbConnection connection)
        : this(schema, connection, new False()) { }

    /// <summary>
    /// The tables of the schema, whose rows, and those of the queries over them, are
    /// returned as they are read when <paramref name="streamed"/> is true: the memory
    /// they take does not grow with the result, but the connection runs nothing else
    /// until the enumeration ends. Otherwise every row is read before the first is
    /// returned, as in a query that also reads a table that is not streamed.
    /// </summary>
    public PostgreSqlStoredSchemaDataSet(
        ISchema schema,
        IDbConnection connection,
        IBool streamed
    )
        : this(
            schema,
            new Dictionary<ITable, ITable, IStoredTableDataSet>(
                schema.Tables,
                table => table,
                table => new PostgreSqlStoredTableDataSet(
                    table,
                    new TrimmedHash(new HexString(new SchemaHash(schema))),
                    connection,
                    streamed
                ),
                table => new TableHash(table)
            ),
            connection
        )
    { }

    private PostgreSqlStoredSchemaDataSet(
        ISchema schema,
        IReadOnlyDictionary<ITable, IStoredTableDataSet> storedDatasets,
        IDbConnection connection
    )
    {
        _storedDatasets = storedDatasets;
        Connection = connection;
        Schema = schema;
    }

    public IDbConnection Connection { get; }

    public IStoredTableDataSet this[ITable key] => _storedDatasets[key];

    public IEnumerable<ITable> Keys => _storedDatasets.Keys;

    public IEnumerable<IStoredTableDataSet> Values => _storedDatasets.Values;

    public ISchema Schema { get; }

    public int Count => _storedDatasets.Count;

    public IEnumerator<KeyValuePair<ITable, IStoredTableDataSet>> GetEnumerator()
    {
        return _storedDatasets.GetEnumerator();
    }

    IEnumerator IEnumerable.GetEnumerator()
    {
        return GetEnumerator();
    }

    public bool ContainsKey(ITable key)
    {
        return _storedDatasets.ContainsKey(key);
    }

    public bool TryGetValue(
        ITable key,
        [MaybeNullWhen(false)] out IStoredTableDataSet value
    )
    {
        return _storedDatasets.TryGetValue(key, out value);
    }

    public bool Equals(PostgreSqlStoredSchemaDataSet? other)
    {
        throw new NotSupportedException();
    }

    public override int GetHashCode()
    {
        throw new NotSupportedException();
    }

    public override string ToString()
    {
        throw new NotSupportedException();
    }
}
