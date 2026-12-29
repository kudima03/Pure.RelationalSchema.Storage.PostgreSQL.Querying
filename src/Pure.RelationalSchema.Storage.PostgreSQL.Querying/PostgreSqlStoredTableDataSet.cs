using System.Collections;
using System.Data;
using System.Linq.Expressions;
using Pure.Primitives.Abstractions.Bool;
using Pure.Primitives.Abstractions.String;
using Pure.Primitives.Bool;
using Pure.Primitives.String.Operations;
using Pure.RelationalSchema.Abstractions.Schema;
using Pure.RelationalSchema.Abstractions.Table;
using Pure.RelationalSchema.HashCodes;
using Pure.RelationalSchema.Storage.Abstractions;

namespace Pure.RelationalSchema.Storage.PostgreSQL.Querying;

public sealed record PostgreSqlStoredTableDataSet : IStoredTableDataSet
{
    private readonly IAsyncEnumerable<IRow> _rowsAsync;

    public PostgreSqlStoredTableDataSet(
        ITable tableSchema,
        ISchema schema,
        IDbConnection connection
    )
        : this(tableSchema, schema, connection, new False()) { }

    /// <summary>
    /// The table whose rows, and those of the queries over it, are returned as they
    /// are read when <paramref name="streamed"/> is true: the memory they take does not
    /// grow with the result, but the connection runs nothing else until the
    /// enumeration ends. Otherwise every row is read before the first is returned.
    /// </summary>
    public PostgreSqlStoredTableDataSet(
        ITable tableSchema,
        ISchema schema,
        IDbConnection connection,
        IBool streamed
    )
        : this(
            tableSchema,
            new HexString(new SchemaHash(schema)),
            connection,
            streamed
        )
    { }

    public PostgreSqlStoredTableDataSet(
        ITable tableSchema,
        IString schemaName,
        IDbConnection connection
    )
        : this(tableSchema, schemaName, connection, new False()) { }

    /// <inheritdoc cref="PostgreSqlStoredTableDataSet(
    /// ITable, ISchema, IDbConnection, IBool)"/>
    public PostgreSqlStoredTableDataSet(
        ITable tableSchema,
        IString schemaName,
        IDbConnection connection,
        IBool streamed
    )
        : this(
            tableSchema,
            new RowsEnumerable(connection, schemaName, tableSchema),
            new RowsAsyncEnumerable(connection, schemaName, tableSchema),
            connection,
            schemaName,
            streamed.BoolValue
        )
    { }

    private PostgreSqlStoredTableDataSet(
        ITable tableSchema,
        IEnumerable<IRow> rows,
        IAsyncEnumerable<IRow> rowsAsync,
        IDbConnection connection,
        IString schemaName,
        bool isStreamed
    )
    {
        Rows = isStreamed ? rows : new BufferedEnumerable<IRow>(rows);
        _rowsAsync = isStreamed ? rowsAsync : new BufferedAsyncEnumerable<IRow>(rowsAsync);
        IsStreamed = isStreamed;
        TableSchema = tableSchema;
        Connection = connection;
        SchemaName = schemaName;
    }

    public IString SchemaName { get; }

    internal IEnumerable<IRow> Rows { get; }

    internal bool IsStreamed { get; }

    public IDbConnection Connection { get; }

    public ITable TableSchema { get; }

    public Type ElementType => typeof(IRow);

    public Expression Expression => Expression.Constant(this, typeof(IQueryable<IRow>));

    public IQueryProvider Provider => new PostgreSqlQueryProvider();

    public IEnumerator<IRow> GetEnumerator()
    {
        return Rows.GetEnumerator();
    }

    IEnumerator IEnumerable.GetEnumerator()
    {
        return GetEnumerator();
    }

    public IAsyncEnumerator<IRow> GetAsyncEnumerator(
        CancellationToken cancellationToken = default
    )
    {
        return _rowsAsync.GetAsyncEnumerator(cancellationToken);
    }

    public bool Equals(PostgreSqlStoredTableDataSet? other)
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
