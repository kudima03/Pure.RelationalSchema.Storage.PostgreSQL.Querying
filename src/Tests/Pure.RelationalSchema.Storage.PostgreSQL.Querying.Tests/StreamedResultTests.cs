using System.Collections;
using System.Data;
using System.Globalization;
using Npgsql;
using Pure.Primitives.Bool;
using Pure.RelationalSchema.Abstractions.Schema;
using Pure.RelationalSchema.Abstractions.Table;
using Pure.RelationalSchema.ColumnType;
using Pure.RelationalSchema.Storage.Abstractions;
using String = Pure.Primitives.String.String;

namespace Pure.RelationalSchema.Storage.PostgreSQL.Querying.Tests;

using Column = Column.Column;
using Schema = Schema.Schema;
using Table = Table.Table;

/// <summary>
/// Rows returned as they are read, when the data set is streamed, next to rows all
/// read before the first is returned. PostgreSQL runs one statement at a time on a
/// connection, so a query inside the loop tells one from the other: it fails while a
/// result is still being read.
/// </summary>
public sealed record StreamedResultTests : IClassFixture<QueryingFixture>
{
    private readonly QueryingFixture _fixture;

    public StreamedResultTests(QueryingFixture fixture)
    {
        _fixture = fixture;
    }

    private IQueryable<IRow> Streamed => Customers(_fixture.Connection, true);

    private IQueryable<IRow> Buffered => Customers(_fixture.Connection, false);

    [Fact]
    public void ReturnsTheSameRowsStreamedAsBuffered()
    {
        Assert.Equal(Ids(Buffered.AsEnumerable()), Ids(Streamed.AsEnumerable()));
        Assert.Equal(
            Names(Buffered).AsEnumerable(),
            Names(Streamed).AsEnumerable()
        );
    }

    [Fact]
    public async Task ReturnsTheSameRowsStreamedAsBufferedAsynchronously()
    {
        Assert.Equal(
            Ids(Buffered.AsEnumerable()),
            Ids(await Async(Streamed).ToArrayAsync())
        );
        Assert.Equal(
            Names(Buffered).AsEnumerable(),
            await Async(Names(Streamed)).ToArrayAsync()
        );
    }

    [Fact]
    public void ReturnsTheFirstRowOfATableBeforeTheLastIsRead()
    {
        AssertReading(Streamed);
        AssertRead(Buffered);
    }

    [Fact]
    public void ReturnsTheFirstValueOfAQueryBeforeTheLastIsRead()
    {
        AssertReading(Names(Streamed));
        AssertRead(Names(Buffered));
    }

    [Fact]
    public async Task ReturnsTheFirstRowOfATableBeforeTheLastIsReadAsynchronously()
    {
        await AssertReadingAsync(Async(Streamed));
        await AssertReadAsync(Async(Buffered));
    }

    [Fact]
    public async Task ReturnsTheFirstValueOfAQueryBeforeTheLastIsReadAsynchronously()
    {
        await AssertReadingAsync(Async(Names(Streamed)));
        await AssertReadAsync(Async(Names(Buffered)));
    }

    [Fact]
    public void StreamsTheRowsOfATableGivenItsSchema()
    {
        ITable table = new Table(new String("Whole"), [_fixture.WordId], []);
        ISchema schema = new Schema(new String("Whole"), [table], []);
        TestSchema.Create(_fixture.Connection, schema);
        TestSchema.Insert(_fixture.Connection, schema, table, ["1"], ["2"]);

        AssertReading(
            new PostgreSqlStoredTableDataSet(
                table,
                schema,
                _fixture.Connection,
                new True()
            )
        );
        AssertRead(new PostgreSqlStoredTableDataSet(table, schema, _fixture.Connection));
    }

    [Fact]
    public void BuffersAQueryThatAlsoReadsATableThatIsNotStreamed()
    {
        AssertRead(
            Streamed
                .Join(
                    Buffered,
                    x => x.Cells[_fixture.CustomerId].Value.TextValue,
                    x => x.Cells[_fixture.CustomerId].Value.TextValue,
                    (one, other) => other.Cells[_fixture.CustomerName].Value.TextValue
                )
        );
    }

    [Fact]
    public void StreamsSequencesExecutedThroughTheProvider()
    {
        IQueryable<string> names = Names(Streamed);

        AssertReading(names.Provider.Execute<IEnumerable<object?>>(names.Expression));
        AssertReading(
            ((IEnumerable)names.Provider.Execute(names.Expression)!).Cast<object?>()
        );
    }

    [Fact]
    public void ReadsElementsAndAggregatesOfAStreamedTable()
    {
        Assert.Equal(3, Streamed.Count());
        Assert.Equal("Ann", Names(Streamed).First());
        Assert.Equal("Cid", Names(Streamed).Last());
        _ = Assert.Throws<InvalidOperationException>(() => Names(Streamed).Single());
        Assert.Equal(3, Streamed.Count());
    }

    [Fact]
    public async Task FreesTheConnectionWhenTheEnumerationIsLeftEarly()
    {
        Assert.Equal("1", Ids(Streamed.AsEnumerable().Take(1)).Single());
        Assert.Equal("Ann", Names(Streamed).AsEnumerable().First());
        Assert.Equal("Ann", await Async(Names(Streamed)).FirstAsync());
        Assert.NotNull(await Async(Streamed).FirstAsync());

        Assert.Equal(3, Buffered.Count());
    }

    [Fact]
    public async Task KeepsTheTransactionWhenTheEnumerationIsLeftEarly()
    {
        await using NpgsqlConnection connection = Opened();
        await using NpgsqlTransaction transaction =
            await connection.BeginTransactionAsync();
        IQueryable<IRow> customers = Customers(connection, true);

        Assert.Equal("Ann", Names(customers).AsEnumerable().First());
        Assert.Equal("Ann", await Async(Names(customers)).FirstAsync());

        Assert.Equal(3, customers.Count());
    }

    [Fact]
    public void ReturnsTheValuesReadBeforeOneThatCannotBeRead()
    {
        List<int> streamed = [];
        List<int> buffered = [];

        _ = Assert.Throws<InvalidOperationException>(() =>
            AddTo(streamed, GreatestTotals(Store(_fixture.Connection, true)))
        );
        _ = Assert.Throws<InvalidOperationException>(() =>
            AddTo(buffered, GreatestTotals(Store(_fixture.Connection, false)))
        );

        Assert.Equal([250], streamed);
        Assert.Empty(buffered);
        Assert.Equal(3, Buffered.Count());
    }

    [Fact]
    public async Task StreamsOverAConnectionThatIsNoDbConnection()
    {
        using RecordingConnection connection = new RecordingConnection(
            _fixture.Connection
        );

        await AssertReadingAsync(Async(Customers(connection, true)));
        await AssertReadingAsync(Async(Names(Customers(connection, true))));
        await AssertReadAsync(Async(Customers(connection, false)));
        await AssertReadAsync(Async(Names(Customers(connection, false))));
    }

    [Fact]
    public async Task StopsBetweenRowsWhenCancelled()
    {
        using RecordingConnection connection = new RecordingConnection(
            _fixture.Connection
        );

        await AssertStopsWhenCancelled(Async(Customers(connection, true)));
        await AssertStopsWhenCancelled(Async(Names(Customers(connection, true))));

        Assert.Equal(3, Buffered.Count());
    }

    [Fact]
    public async Task CancelsALongResultInPostgreSqlWhileItIsStreamed()
    {
        await using NpgsqlConnection connection = Opened();
        ITable table = new Table(
            new String("Long"),
            [new Column(new String("Id"), new LongColumnType())],
            []
        );
        ISchema schema = new Schema(new String("Long"), [table], []);
        TestSchema.Create(connection, schema);
        await using (NpgsqlCommand command = connection.CreateCommand())
        {
            command.CommandText =
                $"INSERT INTO {TestSchema.Name(schema, table)} "
                + "SELECT * FROM generate_series(1, 1000000)";
            _ = await command.ExecuteNonQueryAsync();
        }
        IQueryable<IRow> rows = new PostgreSqlStoredSchemaDataSet(
            schema,
            connection,
            new True()
        )[table];

        using CancellationTokenSource cancellation = new CancellationTokenSource();
        int read = 0;

        _ = await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
        {
            await foreach (IRow row in Async(rows).WithCancellation(cancellation.Token))
            {
                read++;
                await cancellation.CancelAsync();
            }
        });

        Assert.InRange(read, 1, 999_999);
        Assert.Equal(1_000_000, rows.Count());
    }

    private static async Task AssertStopsWhenCancelled<T>(IAsyncEnumerable<T> values)
    {
        using CancellationTokenSource cancellation = new CancellationTokenSource();
        int read = 0;

        _ = await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
        {
            await foreach (T value in values.WithCancellation(cancellation.Token))
            {
                read++;
                await cancellation.CancelAsync();
            }
        });

        Assert.Equal(1, read);
    }

    private void AssertReading<T>(IEnumerable<T> values)
    {
        using IEnumerator<T> enumerator = values.GetEnumerator();

        Assert.True(enumerator.MoveNext());
        _ = Assert.Throws<NpgsqlOperationInProgressException>(() => Buffered.Count());
    }

    private void AssertRead<T>(IEnumerable<T> values)
    {
        using IEnumerator<T> enumerator = values.GetEnumerator();

        Assert.True(enumerator.MoveNext());
        Assert.Equal(3, Buffered.Count());
    }

    private async Task AssertReadingAsync<T>(IAsyncEnumerable<T> values)
    {
        await using IAsyncEnumerator<T> enumerator = values.GetAsyncEnumerator();

        Assert.True(await enumerator.MoveNextAsync());
        _ = Assert.Throws<NpgsqlOperationInProgressException>(() => Buffered.Count());
    }

    private async Task AssertReadAsync<T>(IAsyncEnumerable<T> values)
    {
        await using IAsyncEnumerator<T> enumerator = values.GetAsyncEnumerator();

        Assert.True(await enumerator.MoveNextAsync());
        Assert.Equal(3, Buffered.Count());
    }

    private static void AddTo<T>(List<T> read, IEnumerable<T> values)
    {
        foreach (T value in values)
        {
            read.Add(value);
        }
    }

    private static IAsyncEnumerable<T> Async<T>(IQueryable<T> query)
    {
        return Assert.IsType<IAsyncEnumerable<T>>(query, exactMatch: false);
    }

    private IQueryable<string> Names(IQueryable<IRow> customers)
    {
        return customers
            .Select(x => x.Cells[_fixture.CustomerName].Value.TextValue)
            .OrderBy(x => x);
    }

    private string[] Ids(IEnumerable<IRow> rows)
    {
        return [.. rows.Select(x => x.Cells[_fixture.CustomerId].Value.TextValue)];
    }

    /// <summary>
    /// The greatest total of the orders of each customer, NULL for the second, who
    /// has none, which cannot be read as a number.
    /// </summary>
    private IQueryable<int> GreatestTotals(PostgreSqlStoredSchemaDataSet store)
    {
        IQueryable<IRow> customers = store[_fixture.Customers];
        IQueryable<IRow> orders = store[_fixture.Orders];

        return customers
            .OrderBy(x => x.Cells[_fixture.CustomerId].Value.TextValue)
            .Select(x =>
                orders
                    .Where(y =>
                        y.Cells[_fixture.OrderCustomer].Value.TextValue
                        == x.Cells[_fixture.CustomerId].Value.TextValue
                    )
                    .Max(y =>
                        int.Parse(
                            y.Cells[_fixture.OrderTotal].Value.TextValue,
                            CultureInfo.InvariantCulture
                        )
                    )
            );
    }

    private IQueryable<IRow> Customers(IDbConnection connection, bool streamed)
    {
        return Store(connection, streamed)[_fixture.Customers];
    }

    private PostgreSqlStoredSchemaDataSet Store(IDbConnection connection, bool streamed)
    {
        return streamed
            ? new PostgreSqlStoredSchemaDataSet(_fixture.Shop, connection, new True())
            : new PostgreSqlStoredSchemaDataSet(_fixture.Shop, connection);
    }

    private NpgsqlConnection Opened()
    {
        NpgsqlConnection connection = ((NpgsqlConnection)_fixture.Connection).CloneWith(
            _fixture.Connection.ConnectionString
        );
        connection.Open();
        return connection;
    }
}
