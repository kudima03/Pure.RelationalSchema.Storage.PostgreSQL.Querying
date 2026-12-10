using System.Data;
using Npgsql;
using Pure.RelationalSchema.Storage.Abstractions;

namespace Pure.RelationalSchema.Storage.PostgreSQL.Querying.Tests;

/// <summary>
/// Translated queries enumerated asynchronously, as an
/// <see cref="IAsyncEnumerable{T}"/> of their own element type: the same values as
/// enumerated synchronously, read with the asynchronous commands of a
/// <c>DbConnection</c> that the token cancels, otherwise synchronously.
/// </summary>
public sealed record AsyncQueryTests : IClassFixture<QueryingFixture>
{
    private readonly QueryingFixture _fixture;

    public AsyncQueryTests(QueryingFixture fixture)
    {
        _fixture = fixture;
    }

    private IQueryable<IRow> Customers => CustomersOf(_fixture.Connection);

    private IQueryable<IRow> Orders => Store(_fixture.Connection)[_fixture.Orders];

    [Fact]
    public async Task EnumeratesTranslatedRowsAsSynchronously()
    {
        IQueryable<IRow> active = Customers.Where(x =>
            x.Cells[_fixture.CustomerActive].Value.TextValue == "True"
        );

        IRow[] rows = await Async(active).ToArrayAsync();

        Assert.Equal(["1", "3"], Ids(rows));
        Assert.Equal(Ids(active.AsEnumerable()), Ids(rows));
    }

    [Fact]
    public async Task EnumeratesTranslatedTextAsSynchronously()
    {
        IQueryable<string> names = Customers
            .Select(x => x.Cells[_fixture.CustomerName].Value.TextValue)
            .OrderByDescending(x => x);

        _ = Assert.IsType<IAsyncEnumerable<string>>(names, exactMatch: false);
        Assert.Equal(["Cid", "Bob", "Ann"], await Async(names).ToArrayAsync());
        Assert.Equal(names.AsEnumerable(), await Async(names).ToArrayAsync());
    }

    [Fact]
    public async Task EnumeratesTranslatedNumbersAsSynchronously()
    {
        IQueryable<int> totals = Orders
            .Select(x => int.Parse(x.Cells[_fixture.OrderTotal].Value.TextValue))
            .OrderBy(x => x);

        int[] expected = [40, 100, 250];

        Assert.Equal(expected, await Async(totals).ToArrayAsync());
        Assert.Equal(totals.AsEnumerable(), await Async(totals).ToArrayAsync());
    }

    [Fact]
    public async Task EnumeratesTranslatedValueTuplesAsSynchronously()
    {
        IQueryable<ValueTuple<string, int>> joined = Customers
            .Join(
                Orders,
                x => x.Cells[_fixture.CustomerId].Value.TextValue,
                x => x.Cells[_fixture.OrderCustomer].Value.TextValue,
                (customer, order) =>
                    new ValueTuple<string, int>(
                        customer.Cells[_fixture.CustomerName].Value.TextValue,
                        int.Parse(order.Cells[_fixture.OrderTotal].Value.TextValue)
                    )
            )
            .OrderBy(x => x.Item2);

        _ = Assert.IsType<IAsyncEnumerable<ValueTuple<string, int>>>(
            joined,
            exactMatch: false
        );

        ValueTuple<string, int>[] expected = [("Cid", 40), ("Ann", 100), ("Ann", 250)];

        Assert.Equal(expected, await Async(joined).ToArrayAsync());
        Assert.Equal(joined.AsEnumerable(), await Async(joined).ToArrayAsync());
    }

    [Fact]
    public async Task EnumeratesATableTheProviderIsGivenAsSynchronously()
    {
        IQueryable<IRow> rows = Customers.Provider.CreateQuery<IRow>(
            Customers.Expression
        );

        Assert.Equal(Ids(rows.AsEnumerable()), Ids(await Async(rows).ToArrayAsync()));
    }

    [Fact]
    public async Task RunsAQueryWhileTranslatedValuesAreEnumerated()
    {
        IQueryable<string> ids = Customers.Select(x =>
            x.Cells[_fixture.CustomerId].Value.TextValue
        );

        int orders = 0;

        await foreach (string id in Async(ids))
        {
            orders += Orders.Count(x =>
                x.Cells[_fixture.OrderCustomer].Value.TextValue == id
            );
        }

        Assert.Equal(3, orders);
    }

    [Fact]
    public void ThrowsBeforeAnyStatementRunsWhenTheQueryCannotBeTranslated()
    {
        using RecordingConnection first = new RecordingConnection(_fixture.Connection);
        using RecordingConnection second = new RecordingConnection(_fixture.Connection);

        IQueryable<string> joined = CustomersOf(first)
            .Join(
                Store(second)[_fixture.Orders],
                x => x.Cells[_fixture.CustomerId].Value.TextValue,
                x => x.Cells[_fixture.OrderCustomer].Value.TextValue,
                (customer, order) => order.Cells[_fixture.OrderTotal].Value.TextValue
            );

        _ = Assert.Throws<NotSupportedException>(() =>
            Async(joined).GetAsyncEnumerator()
        );
        Assert.Empty(first.Statements);
        Assert.Empty(second.Statements);
    }

    [Fact]
    public async Task ReadsSynchronouslyOverAConnectionThatIsNoDbConnection()
    {
        using RecordingConnection connection = new RecordingConnection(
            _fixture.Connection
        );

        IQueryable<string> names = CustomersOf(connection)
            .Where(x => x.Cells[_fixture.CustomerActive].Value.TextValue == "True")
            .Select(x => x.Cells[_fixture.CustomerName].Value.TextValue)
            .OrderBy(x => x);

        Assert.Equal(["Ann", "Cid"], await Async(names).ToArrayAsync());
        Assert.Contains(" WHERE ", Assert.Single(connection.Statements));
    }

    [Fact]
    public async Task CancelsTheStatementWhileItRuns()
    {
        await using NpgsqlConnection holder = Opened();
        await using NpgsqlConnection reader = Opened();
        await using NpgsqlTransaction transaction = await holder.BeginTransactionAsync();
        await using NpgsqlCommand locking = new NpgsqlCommand(
            $"LOCK TABLE {TestSchema.Name(_fixture.Shop, _fixture.Customers)} "
                + "IN ACCESS EXCLUSIVE MODE",
            holder,
            transaction
        );
        _ = await locking.ExecuteNonQueryAsync();

        IQueryable<string> names = CustomersOf(reader)
            .Select(x => x.Cells[_fixture.CustomerName].Value.TextValue);

        using CancellationTokenSource cancellation = new CancellationTokenSource(
            TimeSpan.FromMilliseconds(500)
        );

        OperationCanceledException exception =
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
                Async(names)
                    .ToArrayAsync(cancellation.Token)
                    .AsTask()
                    .WaitAsync(TimeSpan.FromMinutes(1))
            );

        Assert.Equal(
            PostgresErrorCodes.QueryCanceled,
            Assert.IsType<PostgresException>(exception.InnerException).SqlState
        );
    }

    private static IAsyncEnumerable<T> Async<T>(IQueryable<T> query)
    {
        return Assert.IsType<IAsyncEnumerable<T>>(query, exactMatch: false);
    }

    private string[] Ids(IEnumerable<IRow> rows)
    {
        return [.. rows.Select(x => x.Cells[_fixture.CustomerId].Value.TextValue)];
    }

    private IQueryable<IRow> CustomersOf(IDbConnection connection)
    {
        return Store(connection)[_fixture.Customers];
    }

    private PostgreSqlStoredSchemaDataSet Store(IDbConnection connection)
    {
        return new PostgreSqlStoredSchemaDataSet(_fixture.Shop, connection);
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
