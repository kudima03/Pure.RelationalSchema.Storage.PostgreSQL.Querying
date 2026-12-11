using System.Data;
using Npgsql;
using Pure.RelationalSchema.Abstractions.Column;
using Pure.RelationalSchema.Abstractions.Schema;
using Pure.RelationalSchema.Abstractions.Table;
using Pure.RelationalSchema.ColumnType;
using Testcontainers.PostgreSql;
using String = Pure.Primitives.String.String;

namespace Pure.RelationalSchema.Storage.PostgreSQL.Querying.Tests;

using Column = Column.Column;
using Schema = Schema.Schema;
using Table = Table.Table;

/// <summary>
/// Tables whose columns all hold NULL in some rows, so that a row which exists
/// reads as NULL in every column: <c>Lefts</c> (a key and a tag) joins on its key
/// to <c>Rights</c> (a key and a note), one row of which is NULL in both columns
/// and matches the NULL key of <c>Lefts</c>, as enumeration reads both as empty
/// text; <c>Blanks</c> has a column of four types and two rows of NULLs only;
/// <c>Singles</c> has one column and one row, a NULL. <c>Spare</c> is a second
/// schema holding the <c>Rights</c> table again, with a row of NULLs too.
/// </summary>
public sealed record NullRowFixture : IDisposable
{
    private readonly PostgreSqlContainer _postgres;

    public NullRowFixture()
    {
        _postgres = new PostgreSqlBuilder("postgres")
            .WithDatabase("testdb")
            .WithUsername("postgres")
            .WithPassword("postgres")
            .Build();

        _postgres.StartAsync().GetAwaiter().GetResult();

        Connection = new NpgsqlConnection(_postgres.GetConnectionString());

        Connection.Open();

        LeftKey = new Column(new String("Key"), new StringColumnType());
        LeftTag = new Column(new String("Tag"), new StringColumnType());
        RightKey = new Column(new String("RightKey"), new StringColumnType());
        RightNote = new Column(new String("Note"), new StringColumnType());
        BlankNumber = new Column(new String("Number"), new LongColumnType());
        BlankDay = new Column(new String("Day"), new DateColumnType());
        BlankFlag = new Column(new String("Flag"), new BoolColumnType());
        BlankLabel = new Column(new String("Label"), new StringColumnType());
        SingleValue = new Column(new String("Value"), new StringColumnType());

        Lefts = new Table(new String("Lefts"), [LeftKey, LeftTag], []);
        Rights = new Table(new String("Rights"), [RightKey, RightNote], []);
        Blanks = new Table(
            new String("Blanks"),
            [BlankNumber, BlankDay, BlankFlag, BlankLabel],
            []
        );
        Singles = new Table(new String("Singles"), [SingleValue], []);

        Hollow = new Schema(new String("Hollow"), [Lefts, Rights, Blanks, Singles], []);
        Spare = new Schema(new String("Spare"), [Rights], []);

        TestSchema.CreateNullable(Connection, Hollow);
        TestSchema.CreateNullable(Connection, Spare);

        TestSchema.Insert(
            Connection,
            Hollow,
            Lefts,
            ["'a'", "'x'"],
            ["NULL", "'y'"],
            ["'b'", "'z'"]
        );
        TestSchema.Insert(Connection, Hollow, Rights, ["NULL", "NULL"], ["'b'", "'n'"]);
        TestSchema.Insert(
            Connection,
            Hollow,
            Blanks,
            ["NULL", "NULL", "NULL", "NULL"],
            ["1", "'2024-01-01'", "true", "'one'"],
            ["NULL", "NULL", "NULL", "NULL"],
            ["2", "NULL", "NULL", "NULL"]
        );
        TestSchema.Insert(Connection, Hollow, Singles, ["NULL"]);
        TestSchema.Insert(Connection, Spare, Rights, ["NULL", "NULL"], ["'a'", "'m'"]);
    }

    public IDbConnection Connection { get; }

    public ISchema Hollow { get; }

    public ISchema Spare { get; }

    public ITable Lefts { get; }

    public ITable Rights { get; }

    public ITable Blanks { get; }

    public ITable Singles { get; }

    public IColumn LeftKey { get; }

    public IColumn LeftTag { get; }

    public IColumn RightKey { get; }

    public IColumn RightNote { get; }

    public IColumn BlankNumber { get; }

    public IColumn BlankDay { get; }

    public IColumn BlankFlag { get; }

    public IColumn BlankLabel { get; }

    public IColumn SingleValue { get; }

    public void Dispose()
    {
        Connection.Dispose();
        _postgres.DisposeAsync().AsTask().GetAwaiter().GetResult();
    }
}
