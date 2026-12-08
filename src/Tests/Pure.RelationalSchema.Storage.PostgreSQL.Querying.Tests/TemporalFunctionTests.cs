using Xunit.Abstractions;

namespace Pure.RelationalSchema.Storage.PostgreSQL.Querying.Tests;

#pragma warning disable xUnit1004 // The skipped tests pin known defects.

/// <summary>
/// The members of dates, times and durations no other test reads — additions of
/// fractions of minutes, seconds and milliseconds, the totals and the parts of a
/// <see cref="TimeSpan"/> and its arithmetic, the parts of a <see cref="DateTime"/>
/// down to the microsecond, the arithmetic of a <see cref="TimeOnly"/> around
/// midnight, and the current instant — over the typed cells of stored rows: each
/// returns in one statement what it returns over the enumerated rows, or is refused
/// before any statement runs. The tests skipped with an issue pin defects of the
/// translator.
/// </summary>
public sealed record TemporalFunctionTests : IClassFixture<ExecutionFixture>
{
    private static readonly DateTime Origin = new DateTime(2000, 1, 1);

    private static readonly TimeOnly Noon = new TimeOnly(12, 0, 0);

    private readonly ExecutionFixture _fixture;

    private readonly ITestOutputHelper _output;

    public TemporalFunctionTests(ExecutionFixture fixture, ITestOutputHelper output)
    {
        _fixture = fixture;
        _output = output;
    }

    private TypedRows Rows => new TypedRows(_fixture);

    private BuiltValueComparison Comparison =>
        new BuiltValueComparison(_fixture, _output);

    private ExecutionComparison Enumeration => new ExecutionComparison(_fixture);

    [Fact]
    public void AddsFractionsOfMinutesSecondsAndMilliseconds()
    {
        Comparison.AssertSameElements(db =>
            Rows.RecentValues(db)
                .Select(x => new ValueTuple<string, DateTime, DateTime, DateTime>(
                    x.Id,
                    x.Moment.AddMinutes(90.5),
                    x.Moment.AddSeconds(-86399.25),
                    x.Moment.AddMilliseconds(1.5)
                ))
        );
    }

    [Fact]
    public void AddsFractionsOfHoursAndDays()
    {
        Comparison.AssertSameElements(db =>
            Rows.RecentValues(db)
                .Select(x => new ValueTuple<string, DateTime, DateTime, DateTime>(
                    x.Id,
                    x.Moment.AddHours(-25.25),
                    x.Moment.AddDays(0.5),
                    x.Moment.AddDays(1.0 / 3)
                ))
        );
    }

    [Fact]
    public void AddsAmountsReadFromCells()
    {
        Comparison.AssertSameElements(db =>
            Rows.RecentValues(db)
                .Select(x => new ValueTuple<string, DateTime, DateTime, DateTime>(
                    x.Id,
                    x.Moment.AddMinutes(x.Small),
                    x.Moment.AddMonths(x.Small % 30),
                    x.Moment.AddYears(-(x.Small % 30))
                ))
        );
    }

    [Fact]
    public void KeepsTheLastDayOfAShorterMonth()
    {
        Comparison.AssertSameElements(db =>
            Rows.RecentValues(db)
                .Select(x => new ValueTuple<string, DateTime, DateTime, DateTime>(
                    x.Id,
                    x.Moment.AddMonths(-1),
                    x.Moment.AddMonths(2),
                    x.Moment.AddYears(1)
                ))
        );
    }

    [Fact]
    public void AddsAndSubtractsDurations()
    {
        Comparison.AssertSameElements(db =>
            Rows.RecentValues(db)
                .Select(x => new ValueTuple<string, DateTime, DateTime>(
                    x.Id,
                    x.Moment + TimeSpan.FromMinutes(61.5),
                    x.Moment - new TimeSpan(1, 2, 3, 4, 5)
                ))
        );
    }

    [Fact]
    public void TakesTheDurationBetweenMoments()
    {
        DateTime origin = Origin;

        Comparison.AssertSameElements(db =>
            Rows.PresentValues(db)
                .Select(x => new ValueTuple<string, TimeSpan, long>(
                    x.Id,
                    x.Moment - origin,
                    (x.Moment - origin).Ticks
                ))
        );
    }

    [Fact]
    public void TakesTheTotalsOfDurations()
    {
        DateTime origin = Origin;

        Comparison.AssertSameElements(db =>
            Rows.PresentValues(db)
                .Select(x => new ValueTuple<string, double, double>(
                    x.Id,
                    (x.Moment - origin).TotalDays,
                    (x.Moment - origin).TotalHours
                ))
        );
        Comparison.AssertSameElements(db =>
            Rows.PresentValues(db)
                .Select(x => new ValueTuple<string, double, double>(
                    x.Id,
                    (x.Moment - origin).TotalSeconds,
                    (x.Moment - origin).TotalMilliseconds
                ))
        );
    }

    [Fact]
    public void TakesThePartsOfDurationsOfEitherSign()
    {
        DateTime origin = Origin;

        Comparison.AssertSameElements(db =>
            Rows.PresentValues(db)
                .Select(x => new ValueTuple<string, int, int, int, int>(
                    x.Id,
                    (x.Moment - origin).Days,
                    (x.Moment - origin).Hours,
                    (x.Moment - origin).Minutes,
                    (x.Moment - origin).Seconds
                ))
        );
    }

    [Fact]
    public void ComputesWithDurations()
    {
        DateTime origin = Origin;

        Comparison.AssertSameElements(db =>
            Rows.PresentValues(db)
                .Select(x => new ValueTuple<string, TimeSpan, TimeSpan>(
                    x.Id,
                    x.Moment - origin + TimeSpan.FromHours(1),
                    -(x.Moment - origin)
                ))
        );
        Comparison.AssertSameElements(db =>
            Rows.RecentValues(db)
                .Select(x => new ValueTuple<string, TimeSpan, TimeSpan>(
                    x.Id,
                    (x.Moment - origin) * 2,
                    (x.Moment - origin) * 1.5
                ))
        );
    }

    [Fact]
    public void ComparesAndOrdersDurations()
    {
        DateTime origin = Origin;

        Comparison.AssertSameElements(db =>
            Rows.PresentValues(db)
                .Select(x => new ValueTuple<string, bool, bool>(
                    x.Id,
                    x.Moment - origin > TimeSpan.Zero,
                    x.Moment - origin == TimeSpan.FromDays(8825.5)
                ))
        );
        Enumeration.AssertSameOrder(db =>
            Rows.PresentValues(db)
                .OrderBy(x => x.Moment - origin)
                .ThenBy(x => x.Id, StringComparer.Ordinal)
                .Select(x => x.Id)
        );
    }

    [Fact]
    public void AggregatesDurations()
    {
        DateTime origin = Origin;

        Comparison.AssertSameElements(db =>
            Rows.PresentValues(db)
                .GroupBy(x => x.Flag)
                .Select(x => new ValueTuple<bool, TimeSpan, TimeSpan, long>(
                    x.Key,
                    x.Max(y => y.Moment - origin),
                    x.Min(y => y.Moment - origin),
                    x.Sum(y => (y.Moment - origin).Ticks / 10000000)
                ))
        );
    }

    [Fact]
    public void BuildsDurationsFromTheTicksOfCells()
    {
        Comparison.AssertSameElements(db =>
            Rows.PresentValues(db)
                .Where(x => x.Big > -100 && x.Big < 100)
                .Select(x => new ValueTuple<string, TimeSpan, double>(
                    x.Id,
                    TimeSpan.FromTicks(x.Big * 10000000L),
                    TimeSpan.FromTicks(x.Small * 10L).TotalSeconds
                ))
        );
    }

    [Fact]
    public void TakesThePartsOfMoments()
    {
        Comparison.AssertSameElements(db =>
            Rows.PresentValues(db)
                .Select(x => new ValueTuple<string, DateTime, TimeSpan, DayOfWeek, int>(
                    x.Id,
                    x.Moment.Date,
                    x.Moment.TimeOfDay,
                    x.Moment.DayOfWeek,
                    x.Moment.DayOfYear
                ))
        );
        Comparison.AssertSameElements(db =>
            Rows.PresentValues(db)
                .Select(x => new ValueTuple<string, int, int, long>(
                    x.Id,
                    x.Moment.Millisecond,
                    x.Moment.Microsecond,
                    x.Moment.Ticks
                ))
        );
    }

    [Fact]
    public void TakesTheTotalsOfTheTimeOfDay()
    {
        Comparison.AssertSameElements(db =>
            Rows.PresentValues(db)
                .Select(x => new ValueTuple<string, double, double>(
                    x.Id,
                    x.Moment.TimeOfDay.TotalSeconds,
                    x.Moment.TimeOfDay.TotalHours
                ))
        );
    }

    [Fact]
    public void ComparesMomentsAndTheirDays()
    {
        DateTime origin = Origin;

        Comparison.AssertSameElements(db =>
            Rows.PresentValues(db)
                .Select(x => new ValueTuple<string, bool, bool, bool>(
                    x.Id,
                    x.Moment > origin,
                    x.Moment.Date == origin,
                    x.Moment.DayOfWeek == DayOfWeek.Saturday
                ))
        );
    }

    [Fact]
    public void ComparesMomentsWithTheCurrentInstant()
    {
        Comparison.AssertSameElements(db =>
            Rows.PresentValues(db)
                .Select(x => new ValueTuple<string, bool, bool>(
                    x.Id,
                    DateTime.UtcNow > x.Moment,
                    DateTime.UtcNow.Year >= 2026
                ))
        );
    }

    [Fact]
    public void ReadsTheCurrentInstantInUtc()
    {
        using RecordingConnection connection = new RecordingConnection(
            _fixture.Connection
        );

        DateTime actual = Rows.PresentValues(ExecutionTables.Stored(_fixture, connection))
            .Select(x => DateTime.UtcNow)
            .First();

        Assert.Equal(DateTimeKind.Utc, actual.Kind);
        Assert.InRange(
            actual,
            DateTime.UtcNow.AddMinutes(-5),
            DateTime.UtcNow.AddMinutes(5)
        );
        _ = Assert.Single(connection.Statements);
    }

    [Fact]
    public void TakesThePartsOfTimes()
    {
        Comparison.AssertSameElements(db =>
            Rows.PresentExtras(db)
                .Select(x => new ValueTuple<string, int, int, int, int, int, long>(
                    x.Id,
                    x.Clock.Hour,
                    x.Clock.Minute,
                    x.Clock.Second,
                    x.Clock.Millisecond,
                    x.Clock.Microsecond,
                    x.Clock.Ticks
                ))
        );
    }

    [Fact]
    public void AddsToTimesAroundMidnight()
    {
        Comparison.AssertSameElements(db =>
            Rows.PresentExtras(db)
                .Select(x => new ValueTuple<
                    string,
                    TimeOnly,
                    TimeOnly,
                    TimeOnly,
                    TimeOnly
                >(
                    x.Id,
                    x.Clock.AddHours(13.5),
                    x.Clock.AddMinutes(-61),
                    x.Clock.AddHours(49),
                    x.Clock.AddHours(-49.5)
                ))
        );
        Comparison.AssertSameElements(db =>
            Rows.PresentExtras(db)
                .Select(x => new ValueTuple<string, TimeOnly, TimeOnly, TimeOnly>(
                    x.Id,
                    x.Clock.Add(TimeSpan.FromHours(25)),
                    x.Clock.Add(TimeSpan.FromSeconds(-1)),
                    x.Clock.Add(TimeSpan.FromTicks(10))
                ))
        );
    }

    [Fact]
    public void SubtractsTimesAroundMidnight()
    {
        TimeOnly noon = Noon;

        Comparison.AssertSameElements(db =>
            Rows.PresentExtras(db)
                .Select(x => new ValueTuple<string, TimeSpan, TimeSpan, double>(
                    x.Id,
                    x.Clock - noon,
                    noon - x.Clock,
                    (x.Clock - noon).TotalHours
                ))
        );
    }

    [Fact]
    public void ComparesAndOrdersTimes()
    {
        TimeOnly noon = Noon;

        Comparison.AssertSameElements(db =>
            Rows.PresentExtras(db)
                .Select(x => new ValueTuple<string, bool, bool>(
                    x.Id,
                    x.Clock > noon,
                    x.Clock == TimeOnly.MinValue
                ))
        );
        Enumeration.AssertSameOrder(db =>
            Rows.PresentExtras(db).OrderByDescending(x => x.Clock).Select(x => x.Id)
        );
        Comparison.AssertSameElements(db =>
            Rows.PresentExtras(db)
                .GroupBy(x => x.Clock.Hour > 11)
                .Select(x => new ValueTuple<bool, TimeOnly, TimeOnly>(
                    x.Key,
                    x.Min(y => y.Clock),
                    x.Max(y => y.Clock)
                ))
        );
    }

    [Fact]
    public void TakesTheTimeAndTheDayOfAMoment()
    {
        Comparison.AssertSameElements(db =>
            Rows.PresentValues(db)
                .Select(x => new ValueTuple<string, TimeOnly, DateOnly>(
                    x.Id,
                    TimeOnly.FromDateTime(x.Moment),
                    DateOnly.FromDateTime(x.Moment)
                ))
        );
    }

    [Fact]
    public void TakesThePartsOfDays()
    {
        Comparison.AssertSameElements(db =>
            Rows.PresentExtras(db)
                .Select(x => new ValueTuple<string, DayOfWeek, int, int, int>(
                    x.Id,
                    x.Day.DayOfWeek,
                    x.Day.DayOfYear,
                    x.Day.DayNumber,
                    ((int)x.Day.DayOfWeek + 6) % 7
                ))
        );
    }

    [Fact]
    public void AddsToDays()
    {
        Comparison.AssertSameElements(db =>
            Rows.PresentExtras(db)
                .Select(x => new ValueTuple<
                    string,
                    DateOnly,
                    DateOnly,
                    DateOnly,
                    DateOnly
                >(
                    x.Id,
                    x.Day.AddDays(-400),
                    x.Day.AddMonths(12),
                    x.Day.AddMonths(-1),
                    x.Day.AddYears(-1)
                ))
        );
        Comparison.AssertSameElements(db =>
            Rows.PresentValues(db)
                .Select(x => new ValueTuple<string, DateOnly>(
                    x.Id,
                    DateOnly.FromDayNumber(x.Small)
                ))
        );
    }

    [Fact]
    public void ComparesAndCombinesDays()
    {
        DateOnly third = new DateOnly(2024, 1, 3);

        Comparison.AssertSameElements(db =>
            Rows.PresentExtras(db)
                .Select(x => new ValueTuple<string, bool, bool, int, DateTime, DateTime>(
                    x.Id,
                    x.Day > third,
                    x.Day == DateOnly.MinValue,
                    x.Day.DayNumber - third.DayNumber,
                    x.Day.ToDateTime(x.Clock),
                    x.Day.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc)
                ))
        );
        Comparison.AssertSameElements(db =>
            Rows.PresentExtras(db)
                .GroupBy(x => x.Day.Year)
                .Select(x => new ValueTuple<int, DateOnly, DateOnly>(
                    x.Key,
                    x.Min(y => y.Day),
                    x.Max(y => y.Day)
                ))
        );
    }

    [Fact]
    public void RefusesTheArithmeticOfMomentsPostgreSqlHasNoneFor()
    {
        DateTime origin = Origin;

        Enumeration.AssertNotSupported(db =>
            Rows.RecentValues(db).Select(x => x.Moment.AddMicroseconds(3))
        );
        Enumeration.AssertNotSupported(db =>
            Rows.RecentValues(db).Select(x => x.Moment.Subtract(TimeSpan.FromMinutes(61)))
        );
        Enumeration.AssertNotSupported(db =>
            Rows.PresentValues(db).Select(x => x.Moment.Subtract(origin))
        );
        Enumeration.AssertNotSupported(db =>
            Rows.PresentValues(db).Select(x => x.Moment.CompareTo(origin))
        );
        Enumeration.AssertNotSupported(db =>
            Rows.RecentValues(db).Select(x => x.Moment.ToUniversalTime())
        );
        Enumeration.AssertNotSupported(db =>
            Rows.PresentValues(db).Select(x => x.Moment.Nanosecond)
        );
    }

    [Fact]
    public void RefusesMomentsAndTimesFinerThanAMicrosecond()
    {
        Enumeration.AssertNotSupported(db =>
            Rows.PresentValues(db).Select(x => x.Moment < DateTime.MaxValue)
        );
        Enumeration.AssertNotSupported(db =>
            Rows.PresentExtras(db).Select(x => x.Clock <= TimeOnly.MaxValue)
        );
    }

    [Fact]
    public void RefusesTheMembersOfDurationsPostgreSqlHasNoneFor()
    {
        DateTime origin = Origin;

        Enumeration.AssertNotSupported(db =>
            Rows.PresentValues(db).Select(x => (x.Moment - origin).TotalMicroseconds)
        );
        Enumeration.AssertNotSupported(db =>
            Rows.PresentValues(db).Select(x => (x.Moment - origin).Microseconds)
        );
        Enumeration.AssertNotSupported(db =>
            Rows.PresentValues(db).Select(x => (x.Moment - origin).Duration())
        );
        Enumeration.AssertNotSupported(db =>
            Rows.PresentValues(db).Select(x => (x.Moment - origin).Negate())
        );
        Enumeration.AssertNotSupported(db =>
            Rows.PresentValues(db)
                .Select(x => (x.Moment - origin).Add(TimeSpan.FromHours(1)))
        );
    }

    [Fact]
    public void RefusesDurationsBuiltFromTheNumbersOfCells()
    {
        Enumeration.AssertNotSupported(db =>
            Rows.PresentValues(db).Select(x => TimeSpan.FromDays(x.Small))
        );
        Enumeration.AssertNotSupported(db =>
            Rows.PresentValues(db).Select(x => TimeSpan.FromMinutes(x.Small / 7.0))
        );
        Enumeration.AssertNotSupported(db =>
            Rows.PresentValues(db).Select(x => TimeSpan.FromMicroseconds(x.Small))
        );
    }

    [Fact]
    public void RefusesTheMembersOfTimesPostgreSqlHasNoneFor()
    {
        TimeOnly noon = Noon;

        Enumeration.AssertNotSupported(db =>
            Rows.PresentExtras(db).Select(x => x.Clock.ToTimeSpan())
        );
        Enumeration.AssertNotSupported(db =>
            Rows.PresentExtras(db).Select(x => x.Clock.IsBetween(noon, noon))
        );
        Enumeration.AssertNotSupported(db =>
            Rows.PresentExtras(db).Select(x => TimeOnly.FromTimeSpan(x.Clock - noon))
        );
        Enumeration.AssertNotSupported(db =>
            Rows.PresentExtras(db).Select(x => x.Clock.Nanosecond)
        );
        Enumeration.AssertNotSupported(db =>
            Rows.PresentExtras(db).Select(x => x.Day.CompareTo(DateOnly.MinValue))
        );
    }

    [Fact(
        Skip = "#121 (translator #167): a duration divided by a duration is "
            + "written as interval / interval, an operator PostgreSQL has not "
            + "(42883)."
    )]
    public void DividesADurationByADuration()
    {
        DateTime origin = Origin;

        Comparison.AssertSameElements(db =>
            Rows.RecentValues(db)
                .Select(x => new ValueTuple<string, double>(
                    x.Id,
                    (x.Moment - origin) / TimeSpan.FromHours(1)
                ))
        );
    }

    [Fact(
        Skip = "#121 (translator #167): TotalMinutes divides the exact seconds "
            + "in numeric and rounds once, where .NET divides the ticks as a "
            + "double: the last digit of a long duration differs."
    )]
    public void TakesTheTotalMinutesOfALongDuration()
    {
        DateTime origin = Origin;

        Comparison.AssertSameElements(db =>
            Rows.PresentValues(db)
                .Select(x => new ValueTuple<string, double>(
                    x.Id,
                    (x.Moment - origin).TotalMinutes
                ))
        );
    }

    [Fact(
        Skip = "#121 (translator #167): TimeSpan.FromTicks multiplies an "
            + "interval by a double, which is inexact above 2^53 microseconds: the "
            + "duration of the largest tick counts is read with the other sign."
    )]
    public void BuildsDurationsFromTheLargestTickCounts()
    {
        Comparison.AssertSameElements(db =>
            Rows.PresentValues(db)
                .Where(x => x.Big % 10 == 0 || x.Big > 100 || x.Big < -100)
                .Select(x => new ValueTuple<string, long>(
                    x.Id,
                    TimeSpan.FromTicks(x.Big / 10 * 10).Ticks / 10000000
                ))
        );
    }

    [Fact(
        Skip = "#121 (translator #167): the parts of a DateTimeOffset computed "
            + "from a cell are extracted from a timestamptz, in the TimeZone of "
            + "the session, where .NET reads them at the offset of the value."
    )]
    public void TakesThePartsOfADateTimeOffsetAtItsOffset()
    {
        DateTimeOffset shifted = new DateTimeOffset(
            2024,
            2,
            29,
            23,
            30,
            0,
            TimeSpan.FromHours(5)
        );

        Comparison.AssertSameElements(db =>
            Rows.PresentValues(db)
                .Select(x => new ValueTuple<string, int, int>(
                    x.Id,
                    shifted.AddHours(x.Small % 100).Hour,
                    shifted.AddHours(x.Small % 100).Day
                ))
        );
    }

    [Fact(
        Skip = "#121 (translator #167): DateTime.Now is LOCALTIMESTAMP, the time "
            + "in the TimeZone of the session, read without a kind, where .NET gives "
            + "the local time of the client with the kind Local."
    )]
    public void ReadsTheLocalTimeOfTheClient()
    {
        using RecordingConnection connection = new RecordingConnection(
            _fixture.Connection
        );

        DateTime actual = Rows.PresentValues(ExecutionTables.Stored(_fixture, connection))
            .Select(x => DateTime.Now)
            .First();

        Assert.Equal(DateTimeKind.Local, actual.Kind);
        Assert.InRange(actual, DateTime.Now.AddMinutes(-5), DateTime.Now.AddMinutes(5));
    }
}
