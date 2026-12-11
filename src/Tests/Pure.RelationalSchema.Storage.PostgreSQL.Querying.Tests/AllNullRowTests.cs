using System.Linq.Expressions;
using Pure.RelationalSchema.Abstractions.Column;
using Pure.RelationalSchema.Storage.Abstractions;
using Xunit.Abstractions;

namespace Pure.RelationalSchema.Storage.PostgreSQL.Querying.Tests;

// The tests of the defects found here are skipped with the reason.
#pragma warning disable xUnit1004

/// <summary>
/// A row that exists but holds NULL in every column must be read as a row of empty
/// cells, also where a row may be missing (issue #129): matched by a left join,
/// on the first side of a set operation whose second side has missing rows, or
/// under <c>DefaultIfEmpty</c>; and a row that is missing must be read as null,
/// also where an object initializer holds it on the second side of a set operation
/// or in the step of a recursion (issue #128). Each query returns, in one
/// statement, what it returns over the enumerated rows.
/// </summary>
public sealed record AllNullRowTests : IClassFixture<NullRowFixture>
{
    private const string NullRowReadAsMissing =
        "#129 (translator #174): a row whose cells are all NULL is read as null where the row may be "
        + "missing, where it is a row of empty cells in memory.";

    private const string NullRowTestedAsMissing =
        "#135 (translator #174): a left-joined row whose columns are all NULL tests as null "
        + "in SQL, which tests every column of an entity that has none that is never "
        + "NULL, where the row exists in memory.";

    private const string MissingRowOfInitializer =
        "#128: a missing row an object initializer holds on the second side of a set "
        + "operation or in the step of a recursion is read as a row of empty cells, "
        + "where it is null in memory.";

    private const string CastRow =
        "#135: a row cast to IRow?, a conversion to its own type the compiler "
        + "keeps, is not taken for a row: the result is refused as one that cannot be "
        + "read, and a set operation as one of rows of different tables.";

    private readonly NullRowFixture _fixture;

    private readonly ITestOutputHelper _output;

    public AllNullRowTests(NullRowFixture fixture, ITestOutputHelper output)
    {
        _fixture = fixture;
        _output = output;
    }

    public static TheoryData<string> Additions => ["Concat", "Union", "UnionBy"];

    private IColumn LeftKey => _fixture.LeftKey;

    private IColumn LeftTag => _fixture.LeftTag;

    private IColumn RightKey => _fixture.RightKey;

    private IColumn RightNote => _fixture.RightNote;

    private IColumn BlankNumber => _fixture.BlankNumber;

    private IColumn BlankLabel => _fixture.BlankLabel;

    private RowShapeComparison<NullRowTables> Comparison =>
        new RowShapeComparison<NullRowTables>(
            _fixture.Connection,
            connection => NullRowTables.Stored(_fixture, connection),
            () => NullRowTables.Enumerated(_fixture),
            _output
        );

    [Fact]
    public void EnumeratesFiltersAndOrdersRowsOfNullCells()
    {
        Comparison.AssertSameElements(db => db.Blanks);
        Comparison.AssertSameElements(db =>
            db.Blanks.Where(x => x.Cells[BlankLabel].Value.TextValue == "")
        );
        Comparison.AssertSameOrder(db =>
            db.Blanks.OrderBy(x => x.Cells[BlankLabel].Value.TextValue)
                .ThenBy(x => x.Cells[BlankNumber].Value.TextValue)
                .Take(3)
        );
        Comparison.AssertSameValue(db => db.Singles.Single());
        Comparison.AssertSameValue(db => db.Singles.FirstOrDefault());
        Comparison.AssertSameValue(db =>
            db.Blanks.MinBy(x => x.Cells[BlankLabel].Value.TextValue)
        );
    }

    [Fact]
    public void HoldsRowsOfNullCellsInObjects()
    {
        Comparison.AssertSameElements(db =>
            db.Blanks.Select(x => new { Label = x.Cells[BlankLabel].Value.TextValue, Row = x })
        );
        Comparison.AssertSameElements(db =>
            db.Singles.Select(x => new RowHolder { Row = x, Tag = "held" })
        );
        Comparison.AssertSameElements(db =>
            db.Rights.Select(x => new TaggedRow(x.Cells[RightNote].Value.TextValue, x))
        );
    }

    [Fact]
    public void KeepsOneOfTheEqualRowsOfNullCells()
    {
        Comparison.AssertSameElements(
            db => db.Blanks.Distinct(),
            db => db.Blanks.AsEnumerable().Distinct(Equality<IRow>())
        );
        Comparison.AssertSameElements(
            db => db.Rights.Union(db.SpareRights),
            db => db.Rights.AsEnumerable().Union(db.SpareRights, Equality<IRow>())
        );
        Comparison.AssertSameElements(db => db.Blanks.Concat(db.Blanks));
    }

    [Fact(Skip = CastRow)]
    public void HoldsARowCastToARowThatMayBeMissing()
    {
        Comparison.AssertSameElements(db =>
            db.Rights.Select(x => new ValueTuple<string, IRow?>("held", (IRow?)x))
        );
    }

    [Fact(Skip = CastRow)]
    public void ConcatenatesARowCastToARowThatMayBeMissingWithMissingRows()
    {
        Comparison.AssertSameElements(db =>
            Present(db)
                .Select(x => new { Row = (IRow?)x, Tag = "first" })
                .Concat(
                    Unmatched(
                        db,
                        (left, right) =>
                            new { Row = right, Tag = left.Cells[LeftTag].Value.TextValue }
                    )
                )
        );
    }

    [Fact]
    public void JoinsToARowOfNullCells()
    {
        Comparison.AssertSameElements(db =>
            db.Lefts.Join(
                db.Rights,
                x => x.Cells[LeftKey].Value.TextValue,
                x => x.Cells[RightKey].Value.TextValue,
                (left, right) => new ValueTuple<IRow, IRow>(left, right)
            )
        );
    }

    [Fact]
    public void ReadsTheMissingAndTheMatchedRowsOfALeftJoinToRowsThatHoldValues()
    {
        Comparison.AssertSameElements(db =>
            Matches(
                db.Lefts.Where(x => x.Cells[LeftTag].Value.TextValue != "y"),
                db.Rights,
                (left, right) =>
                    new ValueTuple<string, IRow?>(
                        left.Cells[LeftTag].Value.TextValue,
                        right
                    )
            )
        );
    }

    [Fact]
    public async Task EnumeratesRowsOfNullCellsAsynchronously()
    {
        await Comparison.AssertSameElementsAsync(db => db.Blanks);
        await Comparison.AssertSameElementsAsync(db =>
            db.Singles.Select(x => new RowHolder { Row = x, Tag = "held" })
        );
    }

    [Fact(Skip = NullRowReadAsMissing)]
    public void ReadsAMatchedRowOfNullCellsOfALeftJoin()
    {
        Comparison.AssertSameElements(db =>
            Matches(
                db.Lefts,
                db.Rights,
                (left, right) =>
                    new ValueTuple<string, IRow?>(
                        left.Cells[LeftTag].Value.TextValue,
                        right
                    )
            )
        );
    }

    [Fact(Skip = NullRowReadAsMissing)]
    public void ReadsAMatchedRowOfNullCellsOfALeftJoinAsTheElement()
    {
        Comparison.AssertSameElements(db =>
            Matches(db.Lefts, db.Rights, (left, right) => right)
        );
        Comparison.AssertSameValue(db =>
            Matches(
                    db.Lefts.Where(x => x.Cells[LeftTag].Value.TextValue == "y"),
                    db.Rights,
                    (left, right) => right
                )
                .First()
        );
    }

    [Fact(Skip = NullRowReadAsMissing)]
    public void HoldsAMatchedRowOfNullCellsOfALeftJoinInObjects()
    {
        Comparison.AssertSameElements(Held);
        Comparison.AssertSameElements(db =>
            Matches(
                db.Lefts,
                db.SpareRights,
                (left, right) =>
                    new { Tag = left.Cells[LeftTag].Value.TextValue, Row = right }
            )
        );
        Comparison.AssertSameElements(db =>
            Matches(
                db.Lefts,
                db.Rights,
                (left, right) => new TaggedRow(left.Cells[LeftTag].Value.TextValue, right)
            )
        );
    }

    [Fact(Skip = NullRowReadAsMissing)]
    public async Task EnumeratesAMatchedRowOfNullCellsOfALeftJoinAsynchronously()
    {
        await Comparison.AssertSameElementsAsync(Held);
    }

    [Fact(Skip = NullRowReadAsMissing)]
    public void ReadsARowOfNullCellsOnTheFirstSideOfAConcatenation()
    {
        Comparison.AssertSameElements(db =>
            db.Rights.Select(x => new { Row = x, Tag = "first" })
                .Concat(
                    Matches(
                        db.Lefts,
                        db.Rights,
                        (left, right) =>
                            new { Row = right!, Tag = left.Cells[LeftTag].Value.TextValue }
                    )
                )
        );
        Comparison.AssertSameElements(db =>
            db.Rights.Concat(Unmatched(db, (left, right) => right)!)
        );
    }

    [Fact(Skip = NullRowReadAsMissing)]
    public void ReadsTheRowsOfNullCellsOfATableThroughDefaultIfEmpty()
    {
        Comparison.AssertSameElements(db => db.Singles.DefaultIfEmpty());
        Comparison.AssertSameElements(db => db.Blanks.DefaultIfEmpty());
    }

    [Fact(Skip = NullRowTestedAsMissing)]
    public void TellsAMatchedRowOfNullCellsFromAMissingOne()
    {
        Comparison.AssertSameElements(db =>
            Matches(
                db.Lefts,
                db.Rights,
                (left, right) =>
                    new ValueTuple<string, bool, string>(
                        left.Cells[LeftTag].Value.TextValue,
                        right == null,
                        right == null ? "none" : right.Cells[RightNote].Value.TextValue
                    )
            )
        );
    }

    [Fact(Skip = NullRowTestedAsMissing)]
    public void CountsTheMissingRowsBesideAMatchedRowOfNullCells()
    {
        Comparison.AssertSameValue(db =>
            Matches(db.Lefts, db.Rights, (left, right) => right).Count(x => x == null)
        );
        Comparison.AssertSameValue(db => db.Singles.DefaultIfEmpty().Any(x => x == null));
    }

    [Fact(Skip = NullRowTestedAsMissing)]
    public void CountsTheCellsOfAMatchedRowOfNullCells()
    {
        Comparison.AssertSameElements(db =>
            Matches(
                db.Lefts.Where(x => x.Cells[LeftTag].Value.TextValue != "x"),
                db.Rights,
                (left, right) => right!.Cells.Count
            )
        );
    }

    [Theory]
    [MemberData(nameof(Additions))]
    public void ReadsTheMissingRowsOfTheSecondSideHeldByAnAnonymousType(string operation)
    {
        Comparison.AssertSameElements(
            db =>
                Combined(
                    operation,
                    Present(db).Select(x => new { Row = x, Tag = "first" }),
                    Unmatched(
                        db,
                        (left, right) =>
                            new { Row = right!, Tag = left.Cells[LeftTag].Value.TextValue }
                    ),
                    x => x.Tag
                ),
            db =>
                Present(db)
                    .Select(x => new { Row = x, Tag = "first" })
                    .AsEnumerable()
                    .Concat(
                        Unmatched(
                            db,
                            (left, right) =>
                                new
                                {
                                    Row = right!,
                                    Tag = left.Cells[LeftTag].Value.TextValue,
                                }
                        )
                    )
        );
    }

    [Theory(Skip = MissingRowOfInitializer)]
    [MemberData(nameof(Additions))]
    public void ReadsTheMissingRowsOfTheSecondSideHeldByAnInitializer(string operation)
    {
        Comparison.AssertSameElements(
            db =>
                Combined(
                    operation,
                    Present(db).Select(x => new RowHolder { Row = x, Tag = "first" }),
                    HeldUnmatched(db),
                    x => x.Tag!
                ),
            db =>
                Present(db)
                    .Select(x => new RowHolder { Row = x, Tag = "first" })
                    .AsEnumerable()
                    .Concat(HeldUnmatched(db))
        );
    }

    [Fact]
    public void ReadsTheMissingRowsOfTheFirstSideHeldByAnInitializer()
    {
        Comparison.AssertSameElements(db =>
            HeldUnmatched(db)
                .Concat(Present(db).Select(x => new RowHolder { Row = x, Tag = "second" }))
        );
    }

    [Fact]
    public void TellsTheMissingRowsOfTheSecondSideHeldByAnInitializer()
    {
        Comparison.AssertSameElements(db =>
            Present(db)
                .Select(x => new RowHolder { Row = x, Tag = "first" })
                .Concat(HeldUnmatched(db))
                .Select(x => new ValueTuple<string?, bool>(x.Tag, x.Row == null))
        );
    }

    [Fact(Skip = MissingRowOfInitializer)]
    public void SelectsTheMissingRowsOfTheSecondSideOutOfAnInitializer()
    {
        Comparison.AssertSameElements(db =>
            Present(db)
                .Select(x => new RowHolder { Row = x, Tag = "first" })
                .Concat(HeldUnmatched(db))
                .Select(x => x.Row)
        );
    }

    [Fact(Skip = MissingRowOfInitializer)]
    public void ReadsTheMissingRowsOfTheStepOfARecursionHeldByAnInitializer()
    {
        Comparison.AssertSameElements(
            db => MarkerCalls.WithRecursive(Seed(db), Step(db)),
            db => RecursionReference.Levels(Seed(db), Step(db).Compile())
        );
    }

    private static IEqualityComparer<T> Equality<T>()
    {
        return RowShapeComparison<NullRowTables>.ByValue<T>();
    }

    /// <summary>
    /// The set operation of the name over the sides, whose elements all differ:
    /// <c>UnionBy</c> with the key otherwise.
    /// </summary>
    private static IQueryable<T> Combined<T>(
        string operation,
        IQueryable<T> first,
        IQueryable<T> second,
        Expression<Func<T, string>> key
    )
    {
        return operation switch
        {
            "Concat" => first.Concat(second),
            "Union" => first.Union(second),
            _ => first.UnionBy(second, key),
        };
    }

    /// <summary>
    /// Every left row with the right row of its key, or with none: the NULL key
    /// matches the right row of NULL cells, as empty text does in memory.
    /// </summary>
    private IQueryable<T> Matches<T>(
        IQueryable<IRow> lefts,
        IQueryable<IRow> rights,
        Expression<Func<IRow, IRow?, T>> result
    )
    {
        return LeftJoins.Of(
            lefts,
            rights,
            x => x.Cells[LeftKey].Value.TextValue,
            x => x.Cells[RightKey].Value.TextValue,
            result
        );
    }

    /// <summary>
    /// Every left row with no right row, as no key matches.
    /// </summary>
    private IQueryable<T> Unmatched<T>(
        NullRowTables db,
        Expression<Func<IRow, IRow?, T>> result
    )
    {
        return LeftJoins.Of(
            db.Lefts,
            db.Rights,
            x => x.Cells[LeftKey].Value.TextValue + "zz",
            x => x.Cells[RightKey].Value.TextValue,
            result
        );
    }

    private IQueryable<RowHolder> Held(NullRowTables db)
    {
        return Matches(
            db.Lefts,
            db.Rights,
            (left, right) =>
                new RowHolder { Row = right, Tag = left.Cells[LeftTag].Value.TextValue }
        );
    }

    private IQueryable<RowHolder> HeldUnmatched(NullRowTables db)
    {
        return Unmatched(
            db,
            (left, right) =>
                new RowHolder { Row = right, Tag = left.Cells[LeftTag].Value.TextValue }
        );
    }

    /// <summary>
    /// The right rows that hold a value, which no reader takes for a missing row.
    /// </summary>
    private IQueryable<IRow> Present(NullRowTables db)
    {
        return db.Rights.Where(x => x.Cells[RightNote].Value.TextValue != "");
    }

    private IQueryable<HolderHop> Seed(NullRowTables db)
    {
        return Present(db).Select(x => new HolderHop { Row = x, Depth = 0 });
    }

    /// <summary>
    /// The right row whose key is the note of the row of the level, which none is.
    /// </summary>
    private Expression<Func<IQueryable<HolderHop>, IQueryable<HolderHop>>> Step(
        NullRowTables db
    )
    {
        return level =>
            level
                .Where(x => x.Depth < 1)
                .GroupJoin(
                    db.Rights,
                    x => x.Row!.Cells[RightNote].Value.TextValue,
                    x => x.Cells[RightKey].Value.TextValue,
                    (hop, rights) => new { Hop = hop, Rights = rights }
                )
                .SelectMany(
                    x => x.Rights.DefaultIfEmpty(),
                    (x, right) => new HolderHop { Row = right, Depth = x.Hop.Depth + 1 }
                );
    }
}
