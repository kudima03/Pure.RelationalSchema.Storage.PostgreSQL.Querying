using System.Data;
using Pure.RelationalSchema.Abstractions.Schema;
using Pure.RelationalSchema.Abstractions.Table;
using Pure.RelationalSchema.Storage.Abstractions;

namespace Pure.RelationalSchema.Storage.PostgreSQL.Querying.Tests;

/// <summary>
/// The tables of <see cref="NullRowFixture"/> a query runs over: either the stored
/// tables of a connection, whose queries are translated, or their rows enumerated
/// once into memory, whose queries run with LINQ to Objects.
/// </summary>
internal sealed record NullRowTables
{
    private readonly NullRowFixture _fixture;

    private readonly Func<ISchema, ITable, IQueryable<IRow>> _table;

    private NullRowTables(
        NullRowFixture fixture,
        Func<ISchema, ITable, IQueryable<IRow>> table
    )
    {
        _fixture = fixture;
        _table = table;
    }

    public IQueryable<IRow> Lefts => _table(_fixture.Hollow, _fixture.Lefts);

    public IQueryable<IRow> Rights => _table(_fixture.Hollow, _fixture.Rights);

    public IQueryable<IRow> Blanks => _table(_fixture.Hollow, _fixture.Blanks);

    public IQueryable<IRow> Singles => _table(_fixture.Hollow, _fixture.Singles);

    /// <summary>
    /// The <c>Rights</c> table of the <c>Spare</c> schema.
    /// </summary>
    public IQueryable<IRow> SpareRights => _table(_fixture.Spare, _fixture.Rights);

    /// <summary>
    /// The stored tables of the connection.
    /// </summary>
    public static NullRowTables Stored(NullRowFixture fixture, IDbConnection connection)
    {
        return new NullRowTables(
            fixture,
            (schema, table) =>
                new PostgreSqlStoredSchemaDataSet(schema, connection)[table]
        );
    }

    /// <summary>
    /// The rows of the stored tables, each table of a schema enumerated once, so
    /// that a query reading a table twice reads the same rows.
    /// </summary>
    public static NullRowTables Enumerated(NullRowFixture fixture)
    {
        List<(ISchema Schema, ITable Table, IRow[] Rows)> read = [];
        return new NullRowTables(
            fixture,
            (schema, table) =>
            {
                if (
                    !read.Any(x =>
                        ReferenceEquals(x.Schema, schema)
                        && ReferenceEquals(x.Table, table)
                    )
                )
                {
                    read.Add(
                        (
                            schema,
                            table,
                            [
                                .. new PostgreSqlStoredSchemaDataSet(
                                    schema,
                                    fixture.Connection
                                )[table]
                                    .AsEnumerable(),
                            ]
                        )
                    );
                }
                return new EnumerableQuery<IRow>(
                    read.Single(x =>
                        ReferenceEquals(x.Schema, schema)
                        && ReferenceEquals(x.Table, table)
                    ).Rows
                );
            }
        );
    }
}
