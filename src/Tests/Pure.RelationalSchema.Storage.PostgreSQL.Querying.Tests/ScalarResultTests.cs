using System.Text;
using Xunit.Abstractions;

namespace Pure.RelationalSchema.Storage.PostgreSQL.Querying.Tests;

/// <summary>
/// An enum whose underlying type is <c>long</c>, with its extremes.
/// </summary>
internal enum WideLevel : long
{
    None = 0,
    Lowest = long.MinValue,
    Highest = long.MaxValue,
}

/// <summary>
/// An enum whose underlying type is <c>short</c>.
/// </summary>
internal enum NarrowLevel : short
{
    Zero = 0,
    One = 1,
    Two = 2,
}

/// <summary>
/// An enum whose underlying type is <c>byte</c>.
/// </summary>
internal enum TinyLevel : byte
{
    Zero = 0,
    One = 1,
    Two = 2,
}

/// <summary>
/// A constructed result holding enums, one of them nullable.
/// </summary>
internal sealed record Weekday(string Id, DayOfWeek Day, DayOfWeek? Other);

/// <summary>
/// The scalar results a statement returns that are no number, text, date or time of
/// their own column type: enums, which the translator projects as the numbers of
/// their underlying type, the bytes of a <c>bytea</c> and the instant of a
/// <c>timestamptz</c> as a <see cref="DateTimeOffset"/>; each is read in one
/// statement as the same query returns it over the enumerated rows, alone, in
/// tuples and records, as a grouping key and as an aggregate, null where it is NULL.
/// </summary>
public sealed record ScalarResultTests : IClassFixture<ExecutionFixture>
{
    private static readonly DateTimeOffset Shifted = new DateTimeOffset(
        2000,
        1,
        1,
        3,
        0,
        0,
        TimeSpan.FromHours(3)
    );

    private readonly ExecutionFixture _fixture;

    private readonly ITestOutputHelper _output;

    public ScalarResultTests(ExecutionFixture fixture, ITestOutputHelper output)
    {
        _fixture = fixture;
        _output = output;
    }

    private TypedRows Rows => new TypedRows(_fixture);

    private BuiltValueComparison Comparison =>
        new BuiltValueComparison(_fixture, _output);

    private ExecutionComparison Enumeration => new ExecutionComparison(_fixture);

    [Fact]
    public void ReadsEnums()
    {
        Comparison.AssertSameElements(db =>
            Rows.PresentValues(db).Select(x => x.Moment.DayOfWeek)
        );
    }

    [Fact]
    public void ReadsEnumsInTuples()
    {
        Comparison.AssertSameElements(db =>
            Rows.PresentValues(db)
                .Select(x => new ValueTuple<string, DayOfWeek, int>(
                    x.Id,
                    x.Moment.DayOfWeek,
                    (int)x.Moment.DayOfWeek
                ))
        );
        Comparison.AssertSameElements(db =>
            Rows.PresentExtras(db)
                .Select(x => new ValueTuple<string, DayOfWeek>(x.Id, x.Day.DayOfWeek))
        );
    }

    [Fact]
    public void ReadsNullableEnumsAsNullWhereTheCellIs()
    {
        Comparison.AssertSameElements(db =>
            Rows.Values(db)
                .Select(x => new ValueTuple<string, DayOfWeek?>(
                    x.Id,
                    x.Moment == null ? null : x.Moment.Value.DayOfWeek
                ))
        );
    }

    [Fact]
    public void ReadsEnumsInRecords()
    {
        Comparison.AssertSameElements(db =>
            Rows.Values(db)
                .Select(x => new Weekday(
                    x.Id,
                    x.Flag == true ? DayOfWeek.Friday : DayOfWeek.Monday,
                    x.Moment == null ? null : x.Moment.Value.DayOfWeek
                ))
        );
    }

    [Fact]
    public void ReadsEnumsConvertedFromNumbers()
    {
        Comparison.AssertSameElements(db =>
            Rows.PresentValues(db)
                .Select(x => new ValueTuple<string, FileAccess, FileAccess>(
                    x.Id,
                    (FileAccess)x.Number,
                    (FileAccess)(x.Small % 2) | FileAccess.Write
                ))
        );
    }

    [Fact]
    public void ReadsEnumsOfALongAndOfAShort()
    {
        Comparison.AssertSameElements(db =>
            Rows.PresentValues(db)
                .Select(x => new ValueTuple<string, WideLevel, NarrowLevel>(
                    x.Id,
                    (WideLevel)x.Big,
                    (NarrowLevel)(x.Small % 3)
                ))
        );
    }

    [Fact]
    public void RefusesAnEnumOfAByteConvertedFromANumber()
    {
        Enumeration.AssertNotSupported(db =>
            Rows.PresentValues(db).Select(x => (TinyLevel)(x.Small % 3))
        );
    }

    [Fact]
    public void ReadsConstantAndConditionalEnums()
    {
        Comparison.AssertSameElements(db =>
            Rows.PresentValues(db)
                .Select(x => new ValueTuple<string, DayOfWeek, DayOfWeek>(
                    x.Id,
                    DayOfWeek.Friday,
                    x.Flag ? DayOfWeek.Sunday : x.Moment.DayOfWeek
                ))
        );
    }

    [Fact]
    public void ReadsEnumsAsGroupingKeysAndExtremes()
    {
        Comparison.AssertSameElements(db =>
            Rows.PresentValues(db)
                .GroupBy(x => x.Moment.DayOfWeek)
                .Select(x => new ValueTuple<DayOfWeek, int>(x.Key, x.Count()))
        );
        Comparison.AssertSameElements(db =>
            Rows.PresentValues(db)
                .GroupBy(x => x.Flag)
                .Select(x => new ValueTuple<bool, DayOfWeek, DayOfWeek>(
                    x.Key,
                    x.Max(y => y.Moment.DayOfWeek),
                    x.Min(y => y.Moment.DayOfWeek)
                ))
        );
    }

    [Fact]
    public void ReadsDistinctEnumsAndTheirDefault()
    {
        Comparison.AssertSameElements(db =>
            Rows.PresentValues(db).Select(x => x.Moment.DayOfWeek).Distinct()
        );
        Comparison.AssertSameElements(db =>
            Rows.PresentValues(db)
                .Where(x => x.Id == "none")
                .Select(x => x.Moment.DayOfWeek)
                .DefaultIfEmpty(DayOfWeek.Tuesday)
        );
    }

    [Fact]
    public void ReadsAnEnumAsTheValueOfAnAggregateAndOfAnElement()
    {
        Comparison.AssertSameValue(db =>
            Rows.PresentValues(db).Max(x => x.Moment.DayOfWeek)
        );
        Comparison.AssertSameValue(db =>
            Rows.PresentValues(db)
                .OrderBy(x => x.Moment)
                .Select(x => x.Moment.DayOfWeek)
                .First()
        );
        Comparison.AssertSameValue(db =>
            Rows.Values(db)
                .Where(x => x.Moment == null)
                .Select(x =>
                    x.Moment == null ? null : (DayOfWeek?)x.Moment.Value.DayOfWeek
                )
                .First()
        );
    }

    [Fact]
    public void ReturnsTheDefaultOfAnEnumWhereNoRowIs()
    {
        Comparison.AssertSameValue(db =>
            Rows.PresentValues(db)
                .Where(x => x.Id == "none")
                .Select(x => x.Moment.DayOfWeek)
                .FirstOrDefault()
        );
        Comparison.AssertSameValue(db =>
            Rows.PresentValues(db)
                .Where(x => x.Id == "none")
                .Select(x => x.Moment.DayOfWeek)
                .FirstOrDefault(DayOfWeek.Tuesday)
        );
        Comparison.AssertSameValue(db =>
            Rows.PresentValues(db)
                .Where(x => x.Id == "none")
                .Select(x => (DayOfWeek?)x.Moment.DayOfWeek)
                .SingleOrDefault()
        );
    }

    [Fact]
    public void OrdersAndFiltersByEnums()
    {
        DayOfWeek[] weekend = [DayOfWeek.Saturday, DayOfWeek.Sunday];

        Enumeration.AssertSameOrder(db =>
            Rows.PresentValues(db)
                .OrderBy(x => x.Moment.DayOfWeek)
                .ThenBy(x => x.Id, StringComparer.Ordinal)
                .Select(x => x.Id)
        );
        Comparison.AssertSameElements(db =>
            Rows.PresentValues(db)
                .Where(x => weekend.Contains(x.Moment.DayOfWeek))
                .Select(x => new ValueTuple<string, DayOfWeek>(x.Id, x.Moment.DayOfWeek))
        );
    }

    [Fact]
    public void ReadsTheBytesOfTexts()
    {
        Comparison.AssertSameElements(db =>
            Rows.Values(db).Select(x => Encoding.UTF8.GetBytes(x.Text))
        );
        Comparison.AssertSameElements(db =>
            Rows.PresentExtras(db)
                .Select(x => new ValueTuple<string, byte[]>(
                    x.Id,
                    Encoding.UTF8.GetBytes(x.Digest)
                ))
        );
    }

    [Fact]
    public void ReadsConstantAndMissingBytes()
    {
        Comparison.AssertSameElements(db =>
            Rows.Values(db)
                .Select(x => new ValueTuple<string, byte[], byte[]?>(
                    x.Id,
                    new byte[] { 0, 1, 127, 128, 255 },
                    x.Flag == null ? null : Encoding.UTF8.GetBytes(x.Text + x.Id)
                ))
        );
    }

    [Fact]
    public void ReadsTheBytesOfATextAsAValue()
    {
        Comparison.AssertSameValue(db =>
            Rows.Values(db)
                .Where(x => x.Id == "3")
                .Select(x => Encoding.UTF8.GetBytes(x.Text))
                .Single()
        );
    }

    [Fact]
    public void ReturnsTheDefaultsOfBytesAndOfADateTimeOffsetWhereNoRowIs()
    {
        DateTimeOffset shifted = Shifted;

        Comparison.AssertSameValue(db =>
            Rows.Values(db)
                .Where(x => x.Id == "none")
                .Select(x => Encoding.UTF8.GetBytes(x.Text))
                .FirstOrDefault()
        );
        Comparison.AssertSameValue(db =>
            Rows.Values(db)
                .Where(x => x.Id == "none")
                .Select(x => shifted)
                .SingleOrDefault()
        );
        Comparison.AssertSameValue(db =>
            Rows.Values(db)
                .Where(x => x.Id == "none")
                .Select(x => shifted)
                .FirstOrDefault(shifted)
        );
    }

    [Fact]
    public void ReadsADateTimeOffsetAsItsInstant()
    {
        DateTimeOffset shifted = Shifted;

        Comparison.AssertSameElements(db =>
            Rows.PresentValues(db)
                .Select(x => new ValueTuple<string, DateTimeOffset, DateTimeOffset?>(
                    x.Id,
                    shifted,
                    x.Flag ? null : shifted
                ))
        );
    }

    [Fact]
    public void ReadsAMomentConvertedToADateTimeOffset()
    {
        Comparison.AssertSameElements(db =>
            Rows.RecentValues(db)
                .Select(x => new ValueTuple<string, DateTimeOffset>(x.Id, x.Moment))
        );
    }

    [Fact]
    public void ReadsADateTimeOffsetComputedFromACell()
    {
        DateTimeOffset shifted = Shifted;

        Comparison.AssertSameElements(db =>
            Rows.PresentValues(db)
                .Select(x => new ValueTuple<string, DateTimeOffset, DateTime>(
                    x.Id,
                    shifted.AddHours(x.Small % 100),
                    shifted.AddHours(x.Small % 100).UtcDateTime
                ))
        );
        Comparison.AssertSameElements(db =>
            Rows.PresentValues(db)
                .GroupBy(x => x.Flag)
                .Select(x => new ValueTuple<bool, DateTimeOffset, DateTimeOffset>(
                    x.Key,
                    x.Max(y => shifted.AddHours(y.Small % 100)),
                    x.Min(y => shifted.AddHours(y.Small % 100))
                ))
        );
    }

    [Fact]
    public void RefusesADateTimeOffsetBuiltFromACellAndItsOffset()
    {
        Enumeration.AssertNotSupported(db =>
            Rows.RecentValues(db).Select(x => new DateTimeOffset(x.Moment, TimeSpan.Zero))
        );
        Enumeration.AssertNotSupported(db =>
            Rows.RecentValues(db).Select(x => new DateTimeOffset(x.Moment))
        );
        Enumeration.AssertNotSupported(db =>
            Rows.RecentValues(db).Select(x => DateTimeOffset.Now.Offset)
        );
    }

    [Fact]
    public void ReadsADateTimeOffsetAtTheUtcOffset()
    {
        DateTimeOffset shifted = Shifted;
        using RecordingConnection connection = new RecordingConnection(
            _fixture.Connection
        );

        DateTimeOffset actual = Rows.PresentValues(
                ExecutionTables.Stored(_fixture, connection)
            )
            .Select(x => shifted)
            .First();

        Assert.Equal(shifted, actual);
        Assert.Equal(TimeSpan.Zero, actual.Offset);
        _ = Assert.Single(connection.Statements);
    }

    [Fact]
    public void ReadsTheCurrentInstantAsADateTimeOffset()
    {
        using RecordingConnection connection = new RecordingConnection(
            _fixture.Connection
        );

        DateTimeOffset actual = Rows.PresentValues(
                ExecutionTables.Stored(_fixture, connection)
            )
            .Select(x => DateTimeOffset.UtcNow)
            .First();

        Assert.InRange(
            actual,
            DateTimeOffset.UtcNow.AddMinutes(-5),
            DateTimeOffset.UtcNow.AddMinutes(5)
        );
        _ = Assert.Single(connection.Statements);
    }
}
