using System.Data.Common;
using System.Globalization;
using System.Text;
using Linq.Expressions.Translation.PostgreSql;
using Npgsql;
using Pure.RelationalSchema.Abstractions.Column;
using Pure.RelationalSchema.Storage.Abstractions;

namespace Pure.RelationalSchema.Storage.PostgreSQL.Querying.Tests;

#pragma warning disable xUnit1004 // the skipped tests pin defects to fix

/// <summary>
/// A pair of texts a query builds, nested in <see cref="AsyncOuter"/>.
/// </summary>
internal sealed record AsyncInner(string Key, long? Number);

/// <summary>
/// An object a query builds around another one it builds.
/// </summary>
internal sealed record AsyncOuter(string Id, AsyncInner Inner);

/// <summary>
/// An object a query builds with an initializer.
/// </summary>
internal sealed record AsyncLabelled
{
    public string Id { get; set; } = string.Empty;

    public long? Number { get; set; }
}

/// <summary>
/// Every shape of result a translated query is read as, enumerated asynchronously
/// over the stored tables of <see cref="ExecutionFixture"/>: the same elements as
/// the query enumerated synchronously and as over the enumerated rows in memory
/// (or the same exception as synchronously), read in one statement with
/// <c>ExecuteReaderAsync</c> and never with <c>ExecuteReader</c>.
/// </summary>
public sealed record AsyncQueryShapeTests : IClassFixture<ExecutionFixture>
{
    private const string Thrown = "throws ";

    private readonly ExecutionFixture _fixture;

    public AsyncQueryShapeTests(ExecutionFixture fixture)
    {
        _fixture = fixture;
    }

    private TypedRows Rows => new TypedRows(_fixture);

    private IColumn ParentId => _fixture.ParentId;

    private IColumn ParentKey => _fixture.ParentKey;

    private IColumn ParentNumber => _fixture.ParentNumber;

    private IColumn ChildKey => _fixture.ChildKey;

    private IColumn ChildLabel => _fixture.ChildLabel;

    private IColumn EntryKey => _fixture.EntryKey;

    private IColumn EntryAmount => _fixture.EntryAmount;

    [Fact]
    public async Task ReadsFilteredRowsAsynchronously()
    {
        await AssertSameAsync(
            db => db.Parents.Where(x => x.Cells[ParentKey].Value.TextValue != "b"),
            false
        );
    }

    [Fact]
    public async Task ReadsTheMissingRowsOfALeftJoinAsNullAsynchronously()
    {
        await AssertSameAsync(
            db =>
                db.Parents.GroupJoin(
                        db.Children,
                        x => x.Cells[ParentKey].Value.TextValue,
                        x => x.Cells[ChildKey].Value.TextValue,
                        (parent, children) => new { Parent = parent, Children = children }
                    )
                    .SelectMany(
                        x => x.Children.DefaultIfEmpty(),
                        (x, child) => new ValueTuple<IRow, IRow?>(x.Parent, child)
                    ),
            false
        );
    }

    [Fact]
    public async Task ReadsWholeRecordsOfNullableCellsAsynchronously()
    {
        await AssertSameAsync(Rows.Values, false);
    }

    [Fact]
    public async Task ReadsNullableNumbersAsTheirOwnElementTypeAsynchronously()
    {
        await AssertSameAsync(db => Rows.Values(db).Select(x => x.Flag), false);
        await AssertSameAsync(db => Rows.Values(db).Select(x => x.Small), false);
        await AssertSameAsync(db => Rows.Values(db).Select(x => x.Unsigned), false);
        await AssertSameAsync(db => Rows.Values(db).Select(x => x.Huge), false);
        await AssertSameAsync(db => Rows.Values(db).Select(x => x.Big), false);
    }

    [Fact]
    public async Task ReadsNullableGuidsAndMomentsAsTheirOwnElementTypeAsynchronously()
    {
        await AssertSameAsync(db => Rows.Values(db).Select(x => x.Code), false);
        await AssertSameAsync(db => Rows.Values(db).Select(x => x.Moment), false);
    }

    [Fact]
    public async Task ReadsEnumsAndNullableEnumsAsynchronously()
    {
        await AssertSameAsync(
            db => Rows.PresentValues(db).Select(x => x.Moment.DayOfWeek),
            false
        );
        await AssertSameAsync(
            db =>
                Rows.Values(db)
                    .Select(x => x.Moment == null ? (DayOfWeek?)null : x.Moment.Value.DayOfWeek),
            false
        );
    }

    [Fact]
    public async Task ReadsTheBytesOfTextsAsynchronously()
    {
        await AssertSameAsync(
            db => Rows.Values(db).Select(x => Encoding.UTF8.GetBytes(x.Text)),
            false
        );
    }

    [Fact]
    public async Task ReadsDatesTimesAndFloatingNumbersAsynchronously()
    {
        await AssertSameAsync(
            db =>
                Rows.PresentExtras(db)
                    .Select(x => new ValueTuple<string, DateOnly, TimeOnly, double, double>(
                        x.Id,
                        x.Day,
                        x.Clock,
                        x.Measure,
                        x.Ratio
                    )),
            false
        );
    }

    [Fact]
    public async Task ReadsDecimalsAsynchronously()
    {
        await AssertSameAsync(
            db => Rows.PresentValues(db).Select(x => (decimal)x.Number),
            false
        );
        await AssertSameAsync(
            db => Rows.Values(db).Select(x => (decimal?)x.Big),
            false
        );
    }

    [Fact]
    public async Task ReadsDateTimeOffsetsAsTheInstantsSynchronousReadsGive()
    {
        DateTimeOffset shifted = new DateTimeOffset(2000, 1, 1, 3, 0, 0, TimeSpan.FromHours(3));

        IQueryable<DateTimeOffset> query(ExecutionTables db)
        {
            return Rows.PresentValues(db).Select(x => shifted.AddHours(x.Small % 100));
        }

        DateTimeOffset[] enumerated =
        [
            .. query(ExecutionTables.Enumerated(_fixture)).AsEnumerable(),
        ];
        DateTimeOffset[] synchronous =
        [
            .. query(ExecutionTables.Stored(_fixture, _fixture.Connection)).AsEnumerable(),
        ];

        using ObservedDbConnection connection = Observed();

        DateTimeOffset[] asynchronous = await Async(
                query(ExecutionTables.Stored(_fixture, connection))
            )
            .ToArrayAsync();

        Assert.Equal(Instants(enumerated), Instants(asynchronous));
        Assert.Equal(synchronous, asynchronous);
        Assert.Equal(
            synchronous.Select(x => x.Offset),
            asynchronous.Select(x => x.Offset)
        );
        Assert.Equal(1, connection.AsynchronousReads);
    }

    [Fact]
    public async Task ReadsAnonymousObjectsAsynchronously()
    {
        await AssertSameAsync(
            db =>
                db.Parents.Select(x => new
                {
                    Id = x.Cells[ParentId].Value.TextValue,
                    Key = x.Cells[ParentKey].Value.TextValue,
                    Missing = string.IsNullOrEmpty(x.Cells[ParentNumber].Value.TextValue),
                }),
            false
        );
    }

    [Fact]
    public async Task ReadsObjectsBuiltWithInitializersAsynchronously()
    {
        await AssertSameAsync(
            db =>
                db.Parents.Select(x => new AsyncLabelled
                {
                    Id = x.Cells[ParentId].Value.TextValue,
                    Number = string.IsNullOrEmpty(x.Cells[ParentNumber].Value.TextValue)
                        ? null
                        : long.Parse(
                            x.Cells[ParentNumber].Value.TextValue,
                            CultureInfo.InvariantCulture
                        ),
                }),
            false
        );
    }

    [Fact]
    public async Task ReadsObjectsBuiltAroundObjectsAsynchronously()
    {
        await AssertSameAsync(
            db =>
                db.Parents.Select(x => new AsyncOuter(
                    x.Cells[ParentId].Value.TextValue,
                    new AsyncInner(
                        x.Cells[ParentKey].Value.TextValue,
                        string.IsNullOrEmpty(x.Cells[ParentNumber].Value.TextValue)
                            ? null
                            : long.Parse(
                                x.Cells[ParentNumber].Value.TextValue,
                                CultureInfo.InvariantCulture
                            )
                    )
                )),
            false
        );
    }

    [Fact]
    public async Task ReadsTheResultsOfGroupsAsynchronously()
    {
        await AssertSameAsync(
            db =>
                db.Children.GroupBy(x => x.Cells[ChildKey].Value.TextValue)
                    .Select(x => new ValueTuple<string, int, string?>(
                        x.Key,
                        x.Count(),
                        x.Max(y => y.Cells[ChildLabel].Value.TextValue)
                    )),
            false
        );
    }

    [Fact]
    public async Task ReadsSetOperationsOverTwoSchemasAsynchronously()
    {
        await AssertSameAsync(
            db =>
                db.Parents.Select(x => x.Cells[ParentKey].Value.TextValue)
                    .Union(db.Entries.Select(x => x.Cells[EntryKey].Value.TextValue)),
            false
        );
        await AssertSameAsync(
            db =>
                db.Parents.Select(x => x.Cells[ParentKey].Value.TextValue)
                    .Concat(db.Entries.Select(x => x.Cells[EntryKey].Value.TextValue)),
            false
        );
        await AssertSameAsync(
            db =>
                db.Parents.Select(x => x.Cells[ParentKey].Value.TextValue)
                    .Except(db.Entries.Select(x => x.Cells[EntryKey].Value.TextValue)),
            false
        );
    }

    [Fact]
    public async Task ReadsAJoinOfTwoSchemasAsynchronously()
    {
        await AssertSameAsync(
            db =>
                db.Parents.Join(
                    db.Entries,
                    x => x.Cells[ParentKey].Value.TextValue,
                    x => x.Cells[EntryKey].Value.TextValue,
                    (parent, entry) =>
                        new ValueTuple<string, int?>(
                            parent.Cells[ParentId].Value.TextValue,
                            string.IsNullOrEmpty(entry.Cells[EntryAmount].Value.TextValue)
                                ? null
                                : int.Parse(
                                    entry.Cells[EntryAmount].Value.TextValue,
                                    CultureInfo.InvariantCulture
                                )
                        )
                ),
            false
        );
    }

    [Fact]
    public async Task ReadsOrderedPagesOfDistinctValuesInTheirOrderAsynchronously()
    {
        IQueryable<string> ordered = ExecutionTables
            .Stored(_fixture, _fixture.Connection)
            .Parents.Select(x => x.Cells[ParentKey].Value.TextValue)
            .OrderBy(x => x);

        _ = Assert.IsType<IAsyncEnumerable<string>>(ordered, exactMatch: false);

        await AssertSameAsync(
            db =>
                db.Children.Select(x => x.Cells[ChildLabel].Value.TextValue)
                    .Distinct()
                    .OrderByDescending(x => x)
                    .Skip(1)
                    .Take(3),
            true
        );
        await AssertSameAsync(
            db =>
                db.Children.OrderBy(x => x.Cells[ChildKey].Value.TextValue)
                    .ThenByDescending(x => x.Cells[ChildLabel].Value.TextValue)
                    .Select(x => x.Cells[ChildLabel].Value.TextValue),
            true
        );
    }

    [Fact]
    public async Task ReadsRowsCastToTheirOwnTypeAsynchronously()
    {
        await AssertSameAsync(db => db.Parents.Cast<IRow>(), false);
        await AssertSameAsync(db => db.Parents.OfType<IRow>(), false);
        await AssertSameAsync(
            db => Rows.Values(db).Select(x => x.Number).OfType<int>(),
            false
        );
    }

    [Fact]
    public async Task ConvertsNumbersCastToAnotherNumberTypeAsSynchronously()
    {
        // The translator converts a number cast to another number type on purpose
        // (Translator.Cast), where Enumerable.Cast unboxes and throws.
        string[] outcome = await AssertAsyncAsSynchronous(
            db => Rows.Values(db).Select(x => x.Number).Cast<long?>(),
            false
        );

        Assert.Equal(
            ElementText.Of(
                Rows.Values(ExecutionTables.Enumerated(_fixture))
                    .Select(x => (long?)x.Number)
                    .AsEnumerable(),
                false
            ),
            outcome
        );
        _ = Assert.Throws<InvalidCastException>(() =>
            Rows.Values(ExecutionTables.Enumerated(_fixture))
                .Select(x => x.Number)
                .Cast<long?>()
                .ToList()
        );
    }

    [Fact(
        Skip = "#135: Cast<object>() of a sequence of text or rows is refused with "
            + "NotSupportedException (ResultReader reads by the cast type, object), where "
            + "LINQ returns the elements unchanged."
    )]
    public async Task ReadsValuesCastToObjectAsynchronously()
    {
        await AssertSameAsync(
            db => db.Parents.Select(x => x.Cells[ParentKey].Value.TextValue).Cast<object>(),
            false
        );
        await AssertSameAsync(db => db.Parents.Cast<object>(), false);
    }

    [Fact]
    public async Task ReadsAnInMemoryRootTheProviderIsGivenAsynchronously()
    {
        long[] ids = [1, 2, 3];

        await AssertSameAsync(
            db =>
                db.Parents.Provider.CreateQuery<ValueTuple<long, int>>(
                    ids.AsQueryable()
                        .Select(id => new ValueTuple<long, int>(
                            id,
                            db.Children.Count(x =>
                                long.Parse(x.Cells[_fixture.ChildId].Value.TextValue) <= id
                            )
                        ))
                        .Expression
                ),
            false
        );
    }

    [Fact]
    public async Task ReadsAnEmptyResultAsynchronously()
    {
        await AssertSameAsync(
            db => db.Parents.Where(x => x.Cells[ParentKey].Value.TextValue == "none"),
            false
        );
        await AssertSameAsync(
            db =>
                Rows.Values(db)
                    .Where(x => x.Number > int.MaxValue - 1 && x.Number < 0)
                    .Select(x => x.Number),
            false
        );
    }

    [Fact]
    public async Task ReadsAWindowAsSynchronously()
    {
        _ = await AssertAsyncAsSynchronous(
            db =>
                MarkerCalls.Over(
                    db.Parents,
                    x => x.Cells[ParentKey].Value.TextValue,
                    rows => rows.OrderBy(x => x.Cells[ParentId].Value.TextValue),
                    null,
                    (x, w) =>
                        new ValueTuple<IRow, long>(x, w.RowNumber())
                ),
            false
        );
    }

    [Fact]
    public async Task ReadsTheRowsOfARecursionAsSynchronously()
    {
        _ = await AssertAsyncAsSynchronous(
            db =>
                MarkerCalls.WithRecursive(
                    db.Parents.Where(x => x.Cells[ParentId].Value.TextValue == "2"),
                    level =>
                        db.Parents.Join(
                            level,
                            x => x.Cells[ParentNumber].Value.TextValue,
                            x =>
                                (long.Parse(x.Cells[ParentNumber].Value.TextValue) - 1)
                                    .ToString(),
                            (parent, before) => parent
                        )
                ),
            false
        );
    }

    [Fact]
    public async Task ThrowsOnANullCellParsedBareAsSynchronously()
    {
        string[] outcome = await AssertAsyncAsSynchronous(
            db =>
                db.Values.Select(x =>
                    int.Parse(x.Cells[_fixture.Number].Value.TextValue, CultureInfo.InvariantCulture)
                ),
            false
        );

        Assert.Equal([Thrown + typeof(InvalidOperationException).FullName], outcome);
        Assert.Equal(System.Data.ConnectionState.Open, _fixture.Connection.State);
    }

    [Fact]
    public async Task FailsADivisionByZeroOnTheServerAsSynchronously()
    {
        string[] outcome = await AssertAsyncAsSynchronous(
            db => Rows.PresentValues(db).Select(x => 100 / x.Number),
            false
        );

        Assert.Equal([Thrown + typeof(PostgresException).FullName], outcome);
        _ = Assert.Throws<DivideByZeroException>(() =>
            Rows.PresentValues(ExecutionTables.Enumerated(_fixture))
                .Select(x => 100 / x.Number)
                .ToList()
        );
        Assert.Equal(
            Ids(ExecutionTables.Enumerated(_fixture)),
            await Async(Ids(ExecutionTables.Stored(_fixture, _fixture.Connection)))
                .ToArrayAsync()
        );
    }

    [Fact]
    public void RefusesAnUntranslatableQueryFromGetAsyncEnumeratorBeforeAnyStatement()
    {
        using ObservedDbConnection connection = Observed();

        IQueryable<string> query = ExecutionTables
            .Stored(_fixture, connection)
            .Parents.Select(x => Shouted(x.Cells[ParentKey].Value.TextValue));

        NotSupportedException exception = Assert.Throws<NotSupportedException>(() =>
            Async(query).GetAsyncEnumerator()
        );

        _ = Assert.Throws<NotSupportedException>(() => query.ToList());
        Assert.NotNull(exception.InnerException);
        Assert.Empty(connection.Statements);
    }

    [Fact]
    public async Task ThrowsForATokenCancelledBeforeTheEnumerationStarts()
    {
        using ObservedDbConnection connection = Observed();
        using CancellationTokenSource cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();

        IQueryable<string> keys = Ids(ExecutionTables.Stored(_fixture, connection));

        _ = await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
        {
            await foreach (string key in Async(keys).WithCancellation(cancellation.Token))
            {
                Assert.Fail(key);
            }
        });
        _ = await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
        {
            await using IAsyncEnumerator<string> enumerator = Async(keys)
                .GetAsyncEnumerator(cancellation.Token);
            _ = await enumerator.MoveNextAsync();
        });
        Assert.Equal(System.Data.ConnectionState.Open, connection.State);
        Assert.Equal(0, connection.Openings + connection.Closings + connection.Disposals);
        Assert.Equal(keys.AsEnumerable(), await Async(keys).ToArrayAsync());
    }

    [Fact(
        Skip = "#135: over a connection that is no DbConnection, asynchronous "
            + "enumeration ignores a token cancelled before it starts and returns every "
            + "row, where over a DbConnection it throws OperationCanceledException."
    )]
    public async Task ThrowsForACancelledTokenOverAConnectionThatIsNoDbConnection()
    {
        using RecordingConnection connection = new RecordingConnection(
            _fixture.Connection
        );
        using CancellationTokenSource cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();

        ExecutionTables db = ExecutionTables.Stored(_fixture, connection);

        _ = await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
            await Async(Ids(db)).ToArrayAsync(cancellation.Token)
        );
        _ = await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
            await Async(db.Parents).ToArrayAsync(cancellation.Token)
        );
        Assert.Empty(connection.Statements);
    }

    [Fact]
    public async Task RunsTheStatementAgainForEachEnumerationAndLeavesTheConnectionOpen()
    {
        using ObservedDbConnection connection = Observed();

        IAsyncEnumerable<string> keys = Async(
            Ids(ExecutionTables.Stored(_fixture, connection))
        );

        await foreach (string key in keys)
        {
            Assert.NotNull(key);
            break;
        }

        string[] first = await keys.ToArrayAsync();
        string[] second = await keys.ToArrayAsync();

        Assert.Equal(first, second);
        Assert.Equal(Ids(ExecutionTables.Enumerated(_fixture)), second);
        Assert.Equal(3, connection.AsynchronousReads);
        Assert.Equal(System.Data.ConnectionState.Open, connection.State);
        Assert.Equal(0, connection.Openings + connection.Closings + connection.Disposals);
    }

    [Fact]
    public async Task RunsTheAsyncOperatorsOfSystemLinqAsyncOverTheReadValues()
    {
        IQueryable<string> keys(ExecutionTables db)
        {
            return db.Children.Select(x => x.Cells[ChildKey].Value.TextValue)
                .OrderBy(x => x);
        }

        string[] expected = [.. keys(ExecutionTables.Enumerated(_fixture))];

        using ObservedDbConnection connection = Observed();

        IAsyncEnumerable<string> stored = Async(
            keys(ExecutionTables.Stored(_fixture, connection))
        );

        Assert.Equal(expected, await stored.ToListAsync());
        Assert.Equal(expected[0], await stored.FirstAsync());
        Assert.Equal(expected.Length, await stored.CountAsync());
        Assert.Equal(
            expected.Count(x => x.Length == 0),
            await stored.CountAsync(x => x.Length == 0)
        );
        Assert.Equal(4, connection.AsynchronousReads);
        Assert.Equal(0, connection.SynchronousReads);
    }

    private static string Shouted(string text)
    {
        return text + "!";
    }

    private static string[] Instants(IEnumerable<DateTimeOffset> values)
    {
        return
        [
            .. values
                .Select(x => x.UtcTicks.ToString(CultureInfo.InvariantCulture))
                .Order(StringComparer.Ordinal),
        ];
    }

    private static IAsyncEnumerable<T> Async<T>(IQueryable<T> query)
    {
        return Assert.IsType<IAsyncEnumerable<T>>(query, exactMatch: false);
    }

    private static string[] Outcome(Func<string[]> texts)
    {
        try
        {
            return texts();
        }
        catch (Exception exception)
        {
            return [Thrown + exception.GetType().FullName];
        }
    }

    private static async Task<string[]> OutcomeAsync(Func<Task<string[]>> texts)
    {
        try
        {
            return await texts();
        }
        catch (Exception exception)
        {
            return [Thrown + exception.GetType().FullName];
        }
    }

    private IQueryable<string> Ids(ExecutionTables db)
    {
        return db.Parents.Select(x => x.Cells[ParentId].Value.TextValue).OrderBy(x => x);
    }

    private ObservedDbConnection Observed()
    {
        return new ObservedDbConnection((DbConnection)_fixture.Connection);
    }

    /// <summary>
    /// The query returns the same elements over the enumerated rows, enumerated
    /// synchronously over the stored tables and asynchronously over them.
    /// </summary>
    private async Task AssertSameAsync<T>(
        Func<ExecutionTables, IQueryable<T>> query,
        bool ordered
    )
    {
        string[] expected = Outcome(() =>
            ElementText.Of(query(ExecutionTables.Enumerated(_fixture)), ordered)
        );

        Assert.Equal(expected, await AssertAsyncAsSynchronous(query, ordered));
    }

    /// <summary>
    /// The query returns the same elements, or throws the same exception, enumerated
    /// asynchronously over the stored tables as synchronously, in one statement read
    /// asynchronously. Returns the outcome.
    /// </summary>
    private async Task<string[]> AssertAsyncAsSynchronous<T>(
        Func<ExecutionTables, IQueryable<T>> query,
        bool ordered
    )
    {
        string[] synchronous = Outcome(() =>
            ElementText.Of(
                query(ExecutionTables.Stored(_fixture, _fixture.Connection)).AsEnumerable(),
                ordered
            )
        );

        using ObservedDbConnection connection = Observed();

        string[] asynchronous = await OutcomeAsync(async () =>
            ElementText.Of(
                await Async(query(ExecutionTables.Stored(_fixture, connection)))
                    .ToListAsync(),
                ordered
            )
        );

        Assert.Equal(synchronous, asynchronous);
        Assert.Equal(1, connection.AsynchronousReads);
        Assert.Equal(0, connection.SynchronousReads);
        Assert.Equal(0, connection.Closings + connection.Disposals + connection.Openings);
        return asynchronous;
    }
}
