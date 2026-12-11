using System.Linq.Expressions;
using Pure.RelationalSchema.Abstractions.Column;
using Pure.RelationalSchema.Storage.Abstractions;
using Xunit.Abstractions;

namespace Pure.RelationalSchema.Storage.PostgreSQL.Querying.Tests;

// The tests of the defects found here are skipped with the reason.
#pragma warning disable xUnit1004

// The null tests written out are the trees tested.
#pragma warning disable IDE0041, IDE0004

/// <summary>
/// The row of a left join, which is missing where no row matches, must be read as
/// null — not as a row of empty cells — in every shape that holds it (an anonymous
/// type, a tuple, a record, an initialized object, nested objects), through the
/// operators that keep it, in the tests for null that read it, and as the default
/// of a query of no rows; each query returns, in one statement, what it returns
/// over the enumerated rows.
/// </summary>
public sealed record OptionalRowShapeTests : IClassFixture<ExecutionFixture>
{
    private const string InitializedStruct =
        "#TBD here: a value tuple built by its initializer alone, which has no "
        + "constructor, is refused as a result that cannot be read, where an object "
        + "built with an initializer is read.";

    private const string MissingObject =
        "#TBD here: the object of a DefaultIfEmpty that has no row is built from the "
        + "NULL columns, with a row of empty cells, where it is null in memory.";

    private const string DefaultedTupleRow =
        "#TBD here: the row a value tuple holds is a row of empty cells in the "
        + "default tuple of a DefaultIfEmpty that has no row, where it is null in "
        + "memory.";

    private const string CellOfMissingRow =
        "The text of a cell of a missing row is empty text, where reading the null "
        + "row throws NullReferenceException in memory.";

    private readonly ExecutionFixture _fixture;

    private readonly ITestOutputHelper _output;

    public OptionalRowShapeTests(ExecutionFixture fixture, ITestOutputHelper output)
    {
        _fixture = fixture;
        _output = output;
    }

    private IColumn ParentId => _fixture.ParentId;

    private IColumn ParentKey => _fixture.ParentKey;

    private IColumn ParentNumber => _fixture.ParentNumber;

    private IColumn ChildId => _fixture.ChildId;

    private IColumn ChildKey => _fixture.ChildKey;

    private IColumn ChildLabel => _fixture.ChildLabel;

    private IColumn EntryId => _fixture.EntryId;

    private IColumn EntryKey => _fixture.EntryKey;

    private RowShapeComparison<ExecutionTables> Comparison =>
        new RowShapeComparison<ExecutionTables>(
            _fixture.Connection,
            connection => ExecutionTables.Stored(_fixture, connection),
            () => ExecutionTables.Enumerated(_fixture),
            _output
        );

    [Fact]
    public void ReadsTheMissingRowOfALeftJoinAsNull()
    {
        Comparison.AssertSameElements(db => Families(db, (parent, child) => child));
    }

    [Fact]
    public void HoldsTheMissingRowInAnAnonymousType()
    {
        Comparison.AssertSameElements(db =>
            Families(
                db,
                (parent, child) =>
                    new { Id = parent.Cells[ParentId].Value.TextValue, Child = child }
            )
        );
    }

    [Fact]
    public void HoldsTheMissingRowInARecord()
    {
        Comparison.AssertSameElements(db =>
            Families(
                db,
                (parent, child) =>
                    new TaggedRow(parent.Cells[ParentId].Value.TextValue, child)
            )
        );
    }

    [Fact]
    public void HoldsTheMissingRowInAnInitializedObject()
    {
        Comparison.AssertSameElements(db =>
            Families(
                db,
                (parent, child) =>
                    new RowHolder
                    {
                        Row = child,
                        Tag = parent.Cells[ParentId].Value.TextValue,
                    }
            )
        );
    }

    [Fact(Skip = InitializedStruct)]
    public void HoldsTheMissingRowInAValueTupleBuiltByItsInitializerOnly()
    {
        Comparison.AssertSameElements(db =>
            Families(
                db,
                (parent, child) =>
                    new ValueTuple<string, IRow?>
                    {
                        Item1 = parent.Cells[ParentId].Value.TextValue,
                        Item2 = child,
                    }
            )
        );
    }

    [Fact]
    public void HoldsTheMissingRowGivenToAConstructorBeforeAnInitializer()
    {
        Comparison.AssertSameElements(db =>
            Families(
                db,
                (parent, child) =>
                    new MixedHolder(child)
                    {
                        Other = parent,
                        Tag = parent.Cells[ParentId].Value.TextValue,
                    }
            )
        );
    }

    [Fact]
    public void HoldsTheMissingRowAssignedAfterAConstructorGivenARow()
    {
        Comparison.AssertSameElements(db =>
            Families(
                db,
                (parent, child) =>
                    new MixedHolder(parent)
                    {
                        Other = child,
                        Tag = parent.Cells[ParentId].Value.TextValue,
                    }
            )
        );
    }

    [Fact]
    public void HoldsTheMissingRowAssignedOverAConstructorArgument()
    {
        Comparison.AssertSameElements(db =>
            Families(
                db,
                (parent, child) =>
                    new TaggedRow(parent.Cells[ParentId].Value.TextValue, null)
                    {
                        Row = child,
                    }
            )
        );
    }

    [Fact]
    public void HoldsTheMissingRowTwoLevelsDeep()
    {
        Comparison.AssertSameElements(db =>
            Families(
                db,
                (parent, child) =>
                    new
                    {
                        Id = parent.Cells[ParentId].Value.TextValue,
                        Pair = new { Parent = parent, Child = child },
                    }
            )
        );
    }

    [Fact]
    public void HoldsTheMissingRowThreeLevelsDeep()
    {
        Comparison.AssertSameElements(Nested);
    }

    [Fact]
    public void HoldsTheMissingRowTwiceInOneElement()
    {
        Comparison.AssertSameElements(db =>
            Families(
                db,
                (parent, child) =>
                    new
                    {
                        Top = new TaggedRow(parent.Cells[ParentId].Value.TextValue, child),
                        Pair = new ValueTuple<IRow?, IRow, IRow?>(child, parent, child),
                    }
            )
        );
    }

    [Fact]
    public void SelectsTheMissingRowOutOfAnAnonymousType()
    {
        Comparison.AssertSameElements(db =>
            Families(db, (parent, child) => new { Parent = parent, Child = child })
                .Select(x => x.Child)
        );
    }

    [Fact]
    public void SelectsTheMissingRowOutOfAnInitializedObject()
    {
        Comparison.AssertSameElements(db => Held(db).Select(x => x.Row));
    }

    [Fact]
    public void SelectsTheMissingRowOutOfNestedObjects()
    {
        Comparison.AssertSameElements(db => Nested(db).Select(x => x.Item2.Inner!.Row));
    }

    [Fact]
    public void RewrapsTheMissingRowInOtherShapes()
    {
        Comparison.AssertSameElements(db =>
            Families(
                    db,
                    (parent, child) =>
                        new TaggedRow(parent.Cells[ParentId].Value.TextValue, child)
                )
                .Select(x => new RowHolder { Row = x.Row, Tag = x.Tag })
                .Select(x => new { x.Tag, Held = x })
        );
    }

    [Fact]
    public void TellsWhichElementsHoldNoRow()
    {
        Comparison.AssertSameElements(db =>
            Held(db).Select(x => new ValueTuple<string?, bool>(x.Tag, x.Row == null))
        );
    }

    [Fact]
    public void KeepsTheMissingRowThroughAFilterAndAnOrdering()
    {
        Comparison.AssertSameOrder(db =>
            Held(db)
                .Where(x => x.Tag != "1")
                .OrderBy(x => x.Row == null ? "" : x.Row.Cells[ChildId].Value.TextValue)
                .ThenBy(x => x.Tag)
        );
    }

    [Fact]
    public void PagesElementsThatHoldAMissingRow()
    {
        Comparison.AssertSameOrder(db =>
            Held(db)
                .OrderBy(x => x.Tag)
                .ThenBy(x => x.Row == null ? "" : x.Row.Cells[ChildId].Value.TextValue)
                .Skip(2)
                .Take(3)
        );
    }

    [Fact]
    public void KeepsOneOfTheEqualElementsThatHoldAMissingRow()
    {
        Comparison.AssertSameElements(
            db => Keyed(db).Distinct(),
            db => Keyed(db).AsEnumerable().Distinct(Equality<(string, IRow?)>())
        );
    }

    [Fact]
    public void KeepsOneMissingRowOfTheDistinctRows()
    {
        Comparison.AssertSameElements(
            db => Families(db, (parent, child) => child).Distinct(),
            db =>
                Families(db, (parent, child) => child)
                    .AsEnumerable()
                    .Distinct(Equality<IRow?>())
        );
    }

    [Fact]
    public void ReturnsAMissingRowAsTheFirstElement()
    {
        Comparison.AssertSameValue(db => OrderedChildren(db).First());
        Comparison.AssertSameValue(db => OrderedChildren(db).FirstOrDefault());
        Comparison.AssertSameValue(db => OrderedChildren(db).ElementAt(0));
        Comparison.AssertSameValue(db => OrderedChildren(db).ElementAt(1));
        Comparison.AssertSameValue(db =>
            Families(db, (parent, child) => child).First(x => x == null)
        );
        Comparison.AssertSameValue(db =>
            Families(db, (parent, child) => child).Single(x => x == null)
        );
        Comparison.AssertSameValue(db =>
            Families(db, (parent, child) => child).SingleOrDefault(x => x == null)
        );
    }

    [Fact]
    public void ReturnsAMissingRowAsTheLastElement()
    {
        Comparison.AssertSameValue(db =>
            Families(db, (parent, child) => child)
                .OrderByDescending(x =>
                    x == null ? "" : x.Cells[ChildId].Value.TextValue
                )
                .Last()
        );
        Comparison.AssertSameValue(db =>
            Families(db, (parent, child) => child)
                .OrderByDescending(x =>
                    x == null ? "" : x.Cells[ChildId].Value.TextValue
                )
                .LastOrDefault()
        );
    }

    [Fact]
    public void ReturnsAnElementThatHoldsAMissingRowAsTheFirst()
    {
        Comparison.AssertSameValue(db =>
            Held(db)
                .OrderBy(x => x.Row == null ? "" : x.Row.Cells[ChildId].Value.TextValue)
                .First()
        );
        Comparison.AssertSameValue(db => Held(db).Single(x => x.Row == null));
        Comparison.AssertSameValue(db =>
            Held(db).FirstOrDefault(x => x.Row == null && x.Tag == "none")
        );
    }

    [Fact]
    public void ReturnsAMissingRowAsTheElementOfTheLeastKey()
    {
        Comparison.AssertSameValue(db =>
            Families(db, (parent, child) => child)
                .MinBy(x => x == null ? "" : x.Cells[ChildId].Value.TextValue)
        );
        Comparison.AssertSameValue(db =>
            Families(db, (parent, child) => child)
                .MaxBy(x => x == null ? "~" : x.Cells[ChildId].Value.TextValue)
        );
    }

    [Fact]
    public void ReturnsTheElementOfTheLeastKeyThatHoldsAMissingRow()
    {
        Comparison.AssertSameValue(db =>
            Held(db)
                .MinBy(x => x.Row == null ? "" : x.Row.Cells[ChildId].Value.TextValue)
        );
        Comparison.AssertSameValue(db =>
            Keyed(db)
                .MaxBy(x =>
                    x.Item2 == null ? "~" : x.Item2.Cells[ChildId].Value.TextValue
                )
        );
    }

    [Fact]
    public void CountsTheMissingRowsOfGroups()
    {
        Comparison.AssertSameElements(db =>
            Families(
                    db,
                    (parent, child) =>
                        new { Key = parent.Cells[ParentId].Value.TextValue, Child = child }
                )
                .GroupBy(x => x.Key, x => x.Child)
                .Select(x => new ValueTuple<string, int, int, int>(
                    x.Key,
                    x.Count(),
                    x.Count(child => child == null),
                    x.Count(child => child != null)
                ))
        );
    }

    [Fact]
    public void GroupsByWhetherTheRowIsMissing()
    {
        Comparison.AssertSameElements(db =>
            Held(db)
                .GroupBy(x => x.Row == null)
                .Select(x => new ValueTuple<bool, int>(x.Key, x.Count()))
        );
    }

    [Fact]
    public void GroupsRowsThatMayBeMissingWithAResultSelector()
    {
        Comparison.AssertSameElements(db =>
            Held(db)
                .GroupBy(
                    x => x.Tag,
                    x => x.Row,
                    (key, children) =>
                        new ValueTuple<string?, int, string?>(
                            key,
                            children.Count(child => child != null),
                            children.Max(child =>
                                child == null
                                    ? "-"
                                    : child.Cells[ChildId].Value.TextValue
                            )
                        )
                )
        );
    }

    [Fact]
    public void FiltersByAMissingRow()
    {
        Comparison.AssertSameElements(db =>
            Families(db, (parent, child) => new { Parent = parent, Child = child })
                .Where(x => x.Child == null)
                .Select(x => x.Parent)
        );
        Comparison.AssertSameElements(db =>
            Families(db, (parent, child) => new { Parent = parent, Child = child })
                .Where(x => x.Child != null)
                .Select(x => x.Child)
        );
        Comparison.AssertSameElements(db =>
            Families(db, (parent, child) => child).Where(x => x == null)
        );
    }

    [Fact]
    public void CountsMissingRows()
    {
        Comparison.AssertSameValue(db =>
            Families(db, (parent, child) => child).Count(x => x == null)
        );
        Comparison.AssertSameValue(db =>
            Families(db, (parent, child) => child).LongCount(x => x != null)
        );
        Comparison.AssertSameValue(db =>
            Families(db, (parent, child) => child).Any(x => x == null)
        );
        Comparison.AssertSameValue(db =>
            Families(db, (parent, child) => child).All(x => x != null)
        );
        Comparison.AssertSameValue(db => Held(db).Count(x => x.Row == null));
    }

    [Fact]
    public void OrdersByWhetherTheRowIsMissing()
    {
        Comparison.AssertSameOrder(db =>
            Held(db)
                .OrderBy(x => x.Row != null)
                .ThenBy(x => x.Tag)
                .ThenBy(x => x.Row == null ? "" : x.Row.Cells[ChildId].Value.TextValue)
        );
    }

    [Fact]
    public void TestsAMissingRowWithNullOnTheLeft()
    {
        Comparison.AssertSameElements(db =>
            Families(
                db,
                (parent, child) =>
                    new ValueTuple<string, bool, bool>(
                        parent.Cells[ParentId].Value.TextValue,
                        null == child,
                        null != child
                    )
            )
        );
    }

    [Fact]
    public void TestsAMissingRowConvertedToAnObject()
    {
        Comparison.AssertSameElements(db =>
            Families(
                db,
                (parent, child) =>
                    new ValueTuple<string, bool>(
                        parent.Cells[ParentId].Value.TextValue,
                        (object?)child == null
                    )
            )
        );
    }

    [Fact]
    public void RefusesReferenceEqualsOfARowThatMayBeMissing()
    {
        _ = Comparison.AssertNotSupported(db =>
            Families(
                db,
                (parent, child) =>
                    new ValueTuple<string, bool>(
                        parent.Cells[ParentId].Value.TextValue,
                        ReferenceEquals(child, null)
                    )
            )
        );
    }

    [Fact]
    public void TestsAMissingRowWithEquals()
    {
        Comparison.AssertSameElements(db =>
            Families(
                db,
                (parent, child) =>
                    new ValueTuple<string, bool>(
                        parent.Cells[ParentId].Value.TextValue,
                        Equals(child, null)
                    )
            )
        );
    }

    [Fact]
    public void RefusesATypeTestOfARowThatMayBeMissing()
    {
        _ = Comparison.AssertNotSupported(db =>
            Families(
                db,
                (parent, child) =>
                    new ValueTuple<string, bool>(
                        parent.Cells[ParentId].Value.TextValue,
                        child is IRow
                    )
            )
        );
    }

    [Fact]
    public void RefusesTheCellsOfTheRowThatReplacesAMissingOne()
    {
        _ = Comparison.AssertNotSupported(db =>
            Numbered(
                db,
                (parent, numbered) =>
                    new ValueTuple<string, string>(
                        parent.Cells[ParentId].Value.TextValue,
                        (numbered ?? parent).Cells[ParentKey].Value.TextValue
                    )
            )
        );
    }

    [Fact]
    public void RefusesTheRowThatReplacesAMissingOne()
    {
        _ = Comparison.AssertNotSupported(db =>
            Numbered(db, (parent, numbered) => numbered ?? parent)
        );
    }

    [Fact]
    public void RefusesTheRowAConditionChoosesWhereOneIsMissing()
    {
        _ = Comparison.AssertNotSupported(db =>
            Numbered(db, (parent, numbered) => numbered ?? parent)
        );
    }

    [Fact]
    public void ReadsTheCellsOfARowThatMayBeMissingBehindNullTests()
    {
        Comparison.AssertSameElements(db =>
            Families(
                db,
                (parent, child) =>
                    new ValueTuple<string, string, string?, long?, string>(
                        parent.Cells[ParentId].Value.TextValue,
                        child != null ? child.Cells[ChildLabel].Value.TextValue : "-",
                        child == null ? null : child.Cells[ChildLabel].Value.TextValue,
                        child == null
                            ? null
                            : long.Parse(child.Cells[ChildId].Value.TextValue),
                        child == null || child.Cells[ChildLabel].Value.TextValue == ""
                            ? "none"
                            : child.Cells[ChildLabel].Value.TextValue
                    )
            )
        );
    }

    [Fact(Skip = CellOfMissingRow)]
    public void ReadsACellOfAMissingRow()
    {
        Comparison.AssertSameElements(db =>
            Families(db, (parent, child) => child!.Cells[ChildLabel].Value.TextValue)
        );
    }

    [Fact]
    public void FailsOnAParsedCellOfAMissingRow()
    {
        Comparison.AssertFails<NullReferenceException, InvalidOperationException>(db =>
            Families(
                db,
                (parent, child) => long.Parse(child!.Cells[ChildId].Value.TextValue)
            )
        );
    }

    [Fact]
    public void FailsOnTheCountOfTheCellsOfAMissingRow()
    {
        Comparison.AssertFails<NullReferenceException, InvalidOperationException>(db =>
            Families(db, (parent, child) => child!.Cells.Count)
        );
        Comparison.AssertFails<NullReferenceException, InvalidOperationException>(db =>
            Held(db).Select(x => x.Row!.Cells.Count)
        );
    }

    [Fact]
    public void CountsTheCellsOfARowThatMayBeMissingBehindANullTest()
    {
        Comparison.AssertSameElements(db =>
            Families(
                db,
                (parent, child) =>
                    new ValueTuple<string, int, int>(
                        parent.Cells[ParentId].Value.TextValue,
                        child == null ? -1 : child.Cells.Count,
                        child == null ? -1 : child.Cells.Keys.Count()
                    )
            )
        );
    }

    [Fact]
    public void FiltersByTheCountOfTheCellsOfARowThatMayBeMissing()
    {
        Comparison.AssertSameElements(db =>
            Held(db)
                .Where(x => x.Row != null && x.Row.Cells.Count == 4)
                .Select(x => x.Tag)
        );
        Comparison.AssertSameElements(db =>
            Held(db).Where(x => x.Row == null || x.Row.Cells.Count != 4)
        );
    }

    [Fact]
    public void SumsTheCountsOfTheCellsOfRowsThatMayBeMissing()
    {
        Comparison.AssertSameValue(db =>
            Families(db, (parent, child) => child)
                .Sum(x => x == null ? 0 : x.Cells.Count)
        );
        Comparison.AssertSameValue(db =>
            Held(db).Sum(x => x.Row == null ? 100 : x.Row.Cells.Count)
        );
    }

    [Fact]
    public void JoinsASecondOptionalRowOnACellOfTheFirst()
    {
        Comparison.AssertSameElements(db =>
            Families(db, (parent, child) => new { Parent = parent, Child = child })
                .GroupJoin(
                    db.Entries,
                    x =>
                        x.Child == null ? "none" : x.Child.Cells[ChildKey].Value.TextValue,
                    x => x.Cells[EntryKey].Value.TextValue,
                    (pair, entries) => new { Pair = pair, Entries = entries }
                )
                .SelectMany(
                    x => x.Entries.DefaultIfEmpty(),
                    (x, entry) =>
                        new ValueTuple<IRow, IRow?, IRow?>(
                            x.Pair.Parent,
                            x.Pair.Child,
                            entry
                        )
                )
        );
    }

    [Fact]
    public void HoldsTwoOptionalRowsInInitializedObjects()
    {
        Comparison.AssertSameElements(db =>
            Held(db)
                .GroupJoin(
                    db.Entries,
                    x => x.Row == null ? "b" : x.Row.Cells[ChildKey].Value.TextValue,
                    x => x.Cells[EntryKey].Value.TextValue,
                    (held, entries) => new { Held = held, Entries = entries }
                )
                .SelectMany(
                    x => x.Entries.DefaultIfEmpty(),
                    (x, entry) =>
                        new NestedHolder
                        {
                            Id = x.Held.Tag,
                            Inner = new RowHolder
                            {
                                Row = entry,
                                Tag =
                                    x.Held.Row == null
                                        ? "-"
                                        : x.Held.Row.Cells[ChildId].Value.TextValue,
                            },
                        }
                )
        );
    }

    [Fact]
    public void TellsWhichOfTwoOptionalRowsIsMissing()
    {
        Comparison.AssertSameElements(db =>
            Families(db, (parent, child) => new { Parent = parent, Child = child })
                .GroupJoin(
                    db.Entries,
                    x =>
                        x.Child == null ? "none" : x.Child.Cells[ChildKey].Value.TextValue,
                    x => x.Cells[EntryKey].Value.TextValue,
                    (pair, entries) => new { Pair = pair, Entries = entries }
                )
                .SelectMany(
                    x => x.Entries.DefaultIfEmpty(),
                    (x, entry) =>
                        new ValueTuple<string, bool, bool, string>(
                            x.Pair.Parent.Cells[ParentId].Value.TextValue,
                            x.Pair.Child == null,
                            entry == null,
                            entry == null ? "-" : entry.Cells[EntryId].Value.TextValue
                        )
                )
        );
    }

    [Fact]
    public void LeftJoinsToAFilteredTable()
    {
        Comparison.AssertSameElements(db =>
            LeftJoins.Of(
                db.Parents,
                db.Children.Where(x =>
                    x.Cells[ChildLabel].Value.TextValue != "x"
                    && x.Cells[ChildLabel].Value.TextValue != "w"
                ),
                x => x.Cells[ParentKey].Value.TextValue,
                x => x.Cells[ChildKey].Value.TextValue,
                (parent, child) => new ValueTuple<IRow, IRow?>(parent, child)
            )
        );
    }

    [Fact]
    public void LeftJoinsToAPageOfATable()
    {
        Comparison.AssertSameElements(db =>
            LeftJoins.Of(
                db.Parents,
                db.Children.OrderBy(x => long.Parse(x.Cells[ChildId].Value.TextValue))
                    .Take(2),
                x => x.Cells[ParentKey].Value.TextValue,
                x => x.Cells[ChildKey].Value.TextValue,
                (parent, child) =>
                    new RowHolder
                    {
                        Row = child,
                        Tag = parent.Cells[ParentId].Value.TextValue,
                    }
            )
        );
    }

    [Fact]
    public void LeftJoinsToTheRowsOfAnInnerJoin()
    {
        Comparison.AssertSameElements(db =>
            LeftJoins.Of(
                db.Parents,
                db.Children.Join(
                    db.Entries,
                    x => x.Cells[ChildKey].Value.TextValue,
                    x => x.Cells[EntryKey].Value.TextValue,
                    (child, entry) => child
                ),
                x => x.Cells[ParentKey].Value.TextValue,
                x => x.Cells[ChildKey].Value.TextValue,
                (parent, child) =>
                    new TaggedRow(parent.Cells[ParentId].Value.TextValue, child)
            )
        );
    }

    [Fact]
    public void LeftJoinsToProjectedText()
    {
        Comparison.AssertSameElements(db =>
            db.Parents.GroupJoin(
                    db.Children.Select(x => x.Cells[ChildKey].Value.TextValue),
                    x => x.Cells[ParentKey].Value.TextValue,
                    x => x,
                    (parent, keys) => new { Parent = parent, Keys = keys }
                )
                .SelectMany(
                    x => x.Keys.DefaultIfEmpty(),
                    (x, key) =>
                        new ValueTuple<string, string?>(
                            x.Parent.Cells[ParentId].Value.TextValue,
                            key
                        )
                )
        );
    }

    [Fact]
    public void LeftJoinsToProjectedObjectsTestedForNull()
    {
        Comparison.AssertSameElements(db =>
            Labelled(db)
                .SelectMany(
                    x => x.Item2.DefaultIfEmpty(),
                    (x, child) =>
                        new ValueTuple<string, bool, string>(
                            x.Item1.Cells[ParentId].Value.TextValue,
                            child == null,
                            child == null ? "-" : child.Tag
                        )
                )
        );
    }

    [Fact(Skip = MissingObject)]
    public void LeftJoinsToProjectedObjectsHoldingRows()
    {
        Comparison.AssertSameElements(db =>
            Labelled(db)
                .SelectMany(
                    x => x.Item2.DefaultIfEmpty(),
                    (x, child) =>
                        new ValueTuple<string, TaggedRow?>(
                            x.Item1.Cells[ParentId].Value.TextValue,
                            child
                        )
                )
        );
    }

    [Fact]
    public void RefusesARowReadBehindANullTestOfTheObjectThatHoldsIt()
    {
        _ = Comparison.AssertNotSupported(db =>
            Labelled(db)
                .SelectMany(
                    x => x.Item2.DefaultIfEmpty(),
                    (x, child) =>
                        new ValueTuple<string, IRow?>(
                            x.Item1.Cells[ParentId].Value.TextValue,
                            child == null ? null : child.Row
                        )
                )
        );
    }

    [Fact]
    public void FlattensALeftJoinWithoutAResultSelector()
    {
        Comparison.AssertSameElements(db =>
            db.Parents.GroupJoin(
                    db.Children,
                    x => x.Cells[ParentKey].Value.TextValue,
                    x => x.Cells[ChildKey].Value.TextValue,
                    (parent, children) => new { Parent = parent, Children = children }
                )
                .SelectMany(x => x.Children.DefaultIfEmpty())
        );
    }

    [Fact]
    public void FlattensALeftJoinOfAGroupJoinThatReturnsItsMatchesAlone()
    {
        Comparison.AssertSameElements(db =>
            db.Parents.GroupJoin(
                    db.Children,
                    x => x.Cells[ParentKey].Value.TextValue,
                    x => x.Cells[ChildKey].Value.TextValue,
                    (parent, children) => children
                )
                .SelectMany(x => x.DefaultIfEmpty())
        );
    }

    [Fact]
    public void LeftJoinsThroughACorrelatedSubquery()
    {
        Comparison.AssertSameElements(db =>
            db.Parents.SelectMany(
                parent =>
                    db.Children.Where(child =>
                            child.Cells[ChildKey].Value.TextValue
                            == parent.Cells[ParentKey].Value.TextValue
                        )
                        .DefaultIfEmpty(),
                (parent, child) => new ValueTuple<IRow, IRow?>(parent, child)
            )
        );
    }

    [Fact]
    public void LeftJoinsThroughACorrelatedSubqueryWithoutAResultSelector()
    {
        Comparison.AssertSameElements(db =>
            db.Parents.SelectMany(parent =>
                db.Children.Where(child =>
                        child.Cells[ChildKey].Value.TextValue
                        == parent.Cells[ParentKey].Value.TextValue
                    )
                    .DefaultIfEmpty()
            )
        );
    }

    [Fact]
    public void ReadsOneMissingRowWhereATableHasNoRowToRead()
    {
        Comparison.AssertSameElements(db => None(db).DefaultIfEmpty());
        Comparison.AssertSameElements(db =>
            None(db).DefaultIfEmpty().Select(x => new ValueTuple<string, IRow?>("held", x))
        );
        Comparison.AssertSameElements(db =>
            None(db).DefaultIfEmpty().Select(x => new RowHolder { Row = x, Tag = "held" })
        );
    }

    [Fact]
    public void ReadsTheRowsOfATableThatHasSomeThroughDefaultIfEmpty()
    {
        Comparison.AssertSameElements(db => db.Parents.DefaultIfEmpty());
        Comparison.AssertSameElements(db =>
            db.Parents.DefaultIfEmpty().Select(x => new RowHolder { Row = x, Tag = "held" })
        );
    }

    [Fact]
    public void TellsTheDefaultOfNoRowsFromARow()
    {
        Comparison.AssertSameElements(db =>
            None(db).DefaultIfEmpty().Select(x => x == null)
        );
        Comparison.AssertSameElements(db =>
            None(db)
                .DefaultIfEmpty()
                .Select(x => x == null ? "none" : x.Cells[ParentId].Value.TextValue)
        );
        Comparison.AssertSameElements(db =>
            db.Parents.DefaultIfEmpty()
                .Select(x => x == null ? "none" : x.Cells[ParentId].Value.TextValue)
        );
        Comparison.AssertSameValue(db => None(db).DefaultIfEmpty().Count());
        Comparison.AssertSameValue(db => None(db).DefaultIfEmpty().Count(x => x == null));
        Comparison.AssertSameValue(db => None(db).DefaultIfEmpty().First());
        Comparison.AssertSameValue(db => None(db).DefaultIfEmpty().Single());
    }

    [Fact]
    public void DefaultsTheTextOfNoRows()
    {
        Comparison.AssertSameElements(db =>
            None(db).Select(x => x.Cells[ParentKey].Value.TextValue).DefaultIfEmpty()
        );
        Comparison.AssertSameElements(db =>
            None(db).Select(x => x.Cells[ParentKey].Value.TextValue).DefaultIfEmpty("none")
        );
        Comparison.AssertSameElements(db =>
            db.Parents.Select(x => x.Cells[ParentKey].Value.TextValue)
                .DefaultIfEmpty("none")
        );
    }

    [Fact]
    public void DefaultsTheNumbersOfNoRows()
    {
        Comparison.AssertSameElements(db =>
            None(db)
                .Select(x => long.Parse(x.Cells[ParentId].Value.TextValue))
                .DefaultIfEmpty()
        );
        Comparison.AssertSameElements(db =>
            None(db)
                .Select(x => (long?)long.Parse(x.Cells[ParentId].Value.TextValue))
                .DefaultIfEmpty()
        );
        Comparison.AssertSameElements(db =>
            None(db)
                .Select(x => long.Parse(x.Cells[ParentId].Value.TextValue))
                .DefaultIfEmpty(-1)
        );
        Comparison.AssertSameElements(db =>
            None(db).Select(x => x.Cells[ParentKey].Value.TextValue == "a").DefaultIfEmpty()
        );
        Comparison.AssertSameElements(db =>
            None(db).Select(x => x.Cells[ParentKey].Value.TextValue.Length).DefaultIfEmpty()
        );
    }

    [Fact]
    public void DefaultsTheValueTupleOfNoRows()
    {
        Comparison.AssertSameElements(db =>
            None(db)
                .Select(x => new ValueTuple<string, long>(
                    x.Cells[ParentKey].Value.TextValue,
                    long.Parse(x.Cells[ParentId].Value.TextValue)
                ))
                .DefaultIfEmpty()
        );
    }

    [Fact(Skip = DefaultedTupleRow)]
    public void DefaultsTheValueTupleOfTextAndARowOfNoRows()
    {
        Comparison.AssertSameElements(db =>
            None(db)
                .Select(x => new ValueTuple<string, IRow>(
                    x.Cells[ParentKey].Value.TextValue,
                    x
                ))
                .DefaultIfEmpty()
        );
    }

    [Fact(Skip = MissingObject)]
    public void DefaultsTheObjectOfNoRows()
    {
        Comparison.AssertSameElements(db =>
            None(db)
                .Select(x => new { Key = x.Cells[ParentKey].Value.TextValue, Row = x })
                .DefaultIfEmpty()
        );
    }

    [Fact(Skip = MissingObject)]
    public void DefaultsTheRecordOfNoRows()
    {
        Comparison.AssertSameElements(db =>
            None(db)
                .Select(x => new TaggedRow(x.Cells[ParentKey].Value.TextValue, x))
                .DefaultIfEmpty()
        );
    }

    [Fact]
    public void LeftJoinsATableToItselfInAnotherSchema()
    {
        Comparison.AssertSameElements(db =>
            LeftJoins.Of(
                db.Parents,
                db.ArchivedParents,
                x => x.Cells[ParentId].Value.TextValue,
                x => x.Cells[ParentId].Value.TextValue,
                (parent, archived) => new ValueTuple<IRow, IRow?>(parent, archived)
            )
        );
        Comparison.AssertSameElements(db =>
            LeftJoins.Of(
                db.ArchivedParents,
                db.Parents,
                x => x.Cells[ParentKey].Value.TextValue,
                x => x.Cells[ParentKey].Value.TextValue,
                (archived, parent) =>
                    new RowHolder
                    {
                        Row = parent,
                        Tag = archived.Cells[ParentId].Value.TextValue,
                    }
            )
        );
    }

    [Fact]
    public void LeftJoinsToATableOfAnotherSchema()
    {
        Comparison.AssertSameElements(db =>
            LeftJoins.Of(
                db.Parents,
                db.Entries,
                x => x.Cells[ParentKey].Value.TextValue + "!",
                x => x.Cells[EntryKey].Value.TextValue + "!",
                (parent, entry) => new { Parent = parent, Entry = entry }
            )
        );
        Comparison.AssertSameElements(db =>
            LeftJoins.Of(
                db.Entries,
                db.Children,
                x => x.Cells[EntryKey].Value.TextValue,
                x => x.Cells[ChildKey].Value.TextValue,
                (entry, child) =>
                    new MixedHolder(child)
                    {
                        Other = entry,
                        Tag = child == null ? null : child.Cells[ChildLabel].Value.TextValue,
                    }
            )
        );
    }

    [Fact]
    public async Task EnumeratesMissingRowsAsynchronously()
    {
        await Comparison.AssertSameElementsAsync(db =>
            Families(db, (parent, child) => child)
        );
    }

    [Fact]
    public async Task EnumeratesElementsThatHoldMissingRowsAsynchronously()
    {
        await Comparison.AssertSameElementsAsync(Held);
        await Comparison.AssertSameElementsAsync(Keyed);
        await Comparison.AssertSameElementsAsync(Nested);
    }

    [Fact]
    public async Task EnumeratesTheDefaultOfNoRowsAsynchronously()
    {
        await Comparison.AssertSameElementsAsync(db => None(db).DefaultIfEmpty());
    }

    private static IEqualityComparer<T> Equality<T>()
    {
        return RowShapeComparison<ExecutionTables>.ByValue<T>();
    }

    /// <summary>
    /// Every parent with each child of its key, or with none: the parent 2 has no
    /// child, and the parents of the empty and of the NULL key have the children
    /// of both.
    /// </summary>
    private IQueryable<T> Families<T>(
        ExecutionTables db,
        Expression<Func<IRow, IRow?, T>> result
    )
    {
        return LeftJoins.Of(
            db.Parents,
            db.Children,
            x => x.Cells[ParentKey].Value.TextValue,
            x => x.Cells[ChildKey].Value.TextValue,
            result
        );
    }

    /// <summary>
    /// Every parent with the parent whose id is its number, or with none.
    /// </summary>
    private IQueryable<T> Numbered<T>(
        ExecutionTables db,
        Expression<Func<IRow, IRow?, T>> result
    )
    {
        return LeftJoins.Of(
            db.Parents,
            db.Parents,
            x => x.Cells[ParentNumber].Value.TextValue,
            x => x.Cells[ParentId].Value.TextValue,
            result
        );
    }

    private IQueryable<RowHolder> Held(ExecutionTables db)
    {
        return Families(
            db,
            (parent, child) =>
                new RowHolder { Row = child, Tag = parent.Cells[ParentId].Value.TextValue }
        );
    }

    private IQueryable<ValueTuple<string, IRow?>> Keyed(ExecutionTables db)
    {
        return Families(
            db,
            (parent, child) =>
                new ValueTuple<string, IRow?>(parent.Cells[ParentKey].Value.TextValue, child)
        );
    }

    private IQueryable<ValueTuple<string, NestedHolder>> Nested(ExecutionTables db)
    {
        return Families(
            db,
            (parent, child) =>
                new ValueTuple<string, NestedHolder>(
                    parent.Cells[ParentId].Value.TextValue,
                    new NestedHolder
                    {
                        Id = parent.Cells[ParentKey].Value.TextValue,
                        Inner = new RowHolder
                        {
                            Row = child,
                            Tag = parent.Cells[ParentId].Value.TextValue,
                        },
                    }
                )
        );
    }

    private IQueryable<IRow?> OrderedChildren(ExecutionTables db)
    {
        return Families(db, (parent, child) => child)
            .OrderBy(x => x == null ? "" : x.Cells[ChildId].Value.TextValue);
    }

    private IQueryable<IRow> None(ExecutionTables db)
    {
        return db.Parents.Where(x => x.Cells[ParentId].Value.TextValue == "none");
    }

    /// <summary>
    /// Every parent with the children of its key, each projected to a record of
    /// its label and its row.
    /// </summary>
    private IQueryable<ValueTuple<IRow, IEnumerable<TaggedRow>>> Labelled(
        ExecutionTables db
    )
    {
        return db.Parents.GroupJoin(
            db.Children.Select(x => new TaggedRow(
                x.Cells[ChildLabel].Value.TextValue,
                x
            )),
            x => x.Cells[ParentKey].Value.TextValue,
            x => x.Row!.Cells[ChildKey].Value.TextValue,
            (parent, children) =>
                new ValueTuple<IRow, IEnumerable<TaggedRow>>(parent, children)
        );
    }
}
