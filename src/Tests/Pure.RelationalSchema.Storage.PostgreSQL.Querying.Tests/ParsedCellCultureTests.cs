using System.Data;
using System.Globalization;
using Npgsql;
using Pure.RelationalSchema.Abstractions.Column;
using Pure.RelationalSchema.Storage.Abstractions;

namespace Pure.RelationalSchema.Storage.PostgreSQL.Querying.Tests;

#pragma warning disable xUnit1004 // The skipped tests pin defects of the parsed cells.

/// <summary>
/// A cell parsed with constant styles, with the current culture or with a provider
/// other than the invariant culture gives over the stored tables what the same
/// parse gives over the enumerated rows, or is refused: the column is read in its
/// place only where the parse reads every text of the column as its value, and no
/// value is returned where the parse throws in memory. Each test that changes the
/// current culture restores it.
/// </summary>
public sealed record ParsedCellCultureTests
    : IClassFixture<ExecutionFixture>,
        IClassFixture<ColumnTypeFixture>
{
    private const string Thrown = "throws ";

    private readonly ExecutionFixture _fixture;

    private readonly ColumnTypeFixture _readings;

    public ParsedCellCultureTests(ExecutionFixture fixture, ColumnTypeFixture readings)
    {
        _fixture = fixture;
        _readings = readings;
    }

    private IColumn ValueId => _fixture.ValueId;

    private IColumn Number => _fixture.Number;

    private IColumn Big => _fixture.Big;

    private IColumn Moment => _fixture.Moment;

    private IColumn ExtraId => _fixture.ExtraId;

    private IColumn Day => _fixture.Day;

    private IColumn Clock => _fixture.Clock;

    private IColumn Measure => _fixture.Measure;

    private IColumn Reading => _readings.Measure;

    private IColumn ReadingId => _readings.Id;

    private ExecutionComparison Enumeration => new ExecutionComparison(_fixture);

    [Fact(Skip = "#130: a double cell parsed with NumberStyles.Integer returns its value, where the parse of 0.1 throws FormatException in memory.")]
    public void GivesNoValueForDoubleCellsParsedWithIntegerStyles()
    {
        AssertNoReadings<FormatException>(rows =>
            rows.Select(x =>
                double.Parse(
                    x.Cells[Reading].Value.TextValue,
                    NumberStyles.Integer,
                    CultureInfo.InvariantCulture
                )
            )
        );
    }

    [Fact(Skip = "#130: a double cell parsed with NumberStyles.Number returns its value, where the parse of 1E+20 throws FormatException in memory.")]
    public void GivesNoValueForDoubleCellsParsedWithNumberStyles()
    {
        AssertNoReadings<FormatException>(rows =>
            rows.Select(x =>
                double.Parse(
                    x.Cells[Reading].Value.TextValue,
                    NumberStyles.Number,
                    CultureInfo.InvariantCulture
                )
            )
        );
    }

    [Fact(Skip = "#130: a filter on a double cell parsed without AllowExponent returns rows, where the parse of 1E+20 throws FormatException in memory.")]
    public void GivesNoRowsFilteredByDoubleCellsParsedWithoutAnExponent()
    {
        AssertNoReadings<FormatException>(rows =>
            rows.Where(x =>
                    double.Parse(
                        x.Cells[Reading].Value.TextValue,
                        NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint,
                        CultureInfo.InvariantCulture
                    ) > 2
                )
                .Select(x => x.Cells[ReadingId].Value.TextValue)
        );
    }

    [Fact(Skip = "#130: a double cell parsed without AllowDecimalPoint, guarded by string.IsNullOrEmpty, returns its value, where the parse of 0.1 throws FormatException in memory.")]
    public void GivesNoValueForGuardedDoubleCellsParsedWithoutADecimalPoint()
    {
        AssertNoReadings<FormatException>(rows =>
            rows.Select(x =>
                string.IsNullOrEmpty(x.Cells[Reading].Value.TextValue)
                    ? null
                    : (double?)
                        double.Parse(
                            x.Cells[Reading].Value.TextValue,
                            NumberStyles.AllowLeadingSign | NumberStyles.AllowExponent,
                            CultureInfo.InvariantCulture
                        )
            )
        );
    }

    [Fact]
    public void ReadsDoubleCellsWithExponentsParsedWithStylesThatReadThem()
    {
        string[] expected = Texts(Readings(Enumerated()));

        using RecordingConnection connection = new RecordingConnection(
            _readings.Connection
        );

        Assert.Equal(expected, Texts(Readings(Stored(connection))));
        _ = Assert.Single(connection.Statements);
    }

    // The styles held by a variable reach the translator, whose cast of the text
    // fails where the styles reject it.
    [Fact]
    public void FailsOnDoubleCellsParsedWithCapturedIntegerStyles()
    {
        NumberStyles styles = NumberStyles.Integer;
        Enumeration.AssertFails<FormatException, PostgresException>(db =>
            Measures(db)
                .Select(x =>
                    double.Parse(
                        x.Cells[Measure].Value.TextValue,
                        styles,
                        CultureInfo.InvariantCulture
                    )
                )
        );
    }

    [Fact(Skip = "#135: a cell parsed with NumberStyles holding an undefined flag is read as the column, where the parse throws ArgumentException in memory.")]
    public void GivesNoValueForCellsParsedWithUndefinedNumberStyles()
    {
        AssertNoElements<ArgumentException>(db =>
            Rows(db)
                .Select(x =>
                    int.Parse(
                        x.Cells[Number].Value.TextValue,
                        NumberStyles.Integer | (NumberStyles)0x1000,
                        CultureInfo.InvariantCulture
                    )
                )
        );
    }

    [Fact(Skip = "#135: a guarded (long?)short.Parse(text) of an int cell is read as the column converted to long, returning -2147483648 where the parse throws OverflowException in memory.")]
    public void GivesNoValueForGuardedIntCellsParsedAsShortsAndWidened()
    {
        AssertNoElements<OverflowException>(db =>
            db.Values.Select(x =>
                string.IsNullOrEmpty(x.Cells[Number].Value.TextValue)
                    ? null
                    : (long?)
                        short.Parse(
                            x.Cells[Number].Value.TextValue,
                            CultureInfo.InvariantCulture
                        )
            )
        );
    }

    [Fact(Skip = "#135: a guarded (double?)int.Parse(text) of a double cell is read as the double column, returning 0.1 where the parse throws FormatException in memory.")]
    public void GivesNoValueForGuardedDoubleCellsParsedAsIntsAndWidened()
    {
        AssertNoElements<FormatException>(db =>
            db.Extras.Select(x =>
                string.IsNullOrEmpty(x.Cells[Measure].Value.TextValue)
                    ? null
                    : (double?)
                        int.Parse(
                            x.Cells[Measure].Value.TextValue,
                            CultureInfo.InvariantCulture
                        )
            )
        );
    }

    [Fact(Skip = "#135: DateTime.Parse with DateTimeStyles.RoundtripKind | AdjustToUniversal is read as the column, where the parse throws ArgumentException for the invalid combination in memory.")]
    public void GivesNoValueForDateTimeCellsParsedWithInvalidStyles()
    {
        AssertNoElements<ArgumentException>(db =>
            Rows(db)
                .Select(x =>
                    DateTime.Parse(
                        x.Cells[Moment].Value.TextValue,
                        CultureInfo.InvariantCulture,
                        DateTimeStyles.RoundtripKind | DateTimeStyles.AdjustToUniversal
                    )
                )
        );
    }

    [Fact(Skip = "#135: DateOnly.Parse with DateTimeStyles.RoundtripKind is read as the column, where DateOnly.Parse throws ArgumentException for any style but white space in memory.")]
    public void GivesNoValueForDateCellsParsedWithStylesOfDateTimes()
    {
        AssertNoElements<ArgumentException>(db =>
            Measures(db)
                .Select(x =>
                    DateOnly.Parse(
                        x.Cells[Day].Value.TextValue,
                        CultureInfo.InvariantCulture,
                        DateTimeStyles.RoundtripKind
                    )
                )
        );
    }

    [Fact(Skip = "#131: under de-DE double.Parse(text) of a double cell is read as the column, 0.1, where the parse with the current culture gives 1 in memory.")]
    public void ParsesDoubleCellsWithTheCurrentCulture()
    {
        InCulture(
            new CultureInfo("de-DE"),
            () =>
                AssertSameOrRefused(db =>
                    Measures(db).Select(x => double.Parse(x.Cells[Measure].Value.TextValue))
                )
        );
    }

    [Fact(Skip = "#131: under de-DE a guarded double.Parse(text) of a double cell is read as the column, 0.1, where the parse with the current culture gives 1 in memory.")]
    public void ParsesGuardedDoubleCellsWithTheCurrentCulture()
    {
        InCulture(
            new CultureInfo("de-DE"),
            () =>
                AssertSameOrRefused(db =>
                    db.Extras.Select(x =>
                        string.IsNullOrEmpty(x.Cells[Measure].Value.TextValue)
                            ? null
                            : (double?)double.Parse(x.Cells[Measure].Value.TextValue)
                    )
                )
        );
    }

    [Fact(Skip = "#131: under de-DE DateTime.Parse(text) of a datetime cell is read as the column, February 3, where the parse with the current culture reads the day first, March 2.")]
    public void ParsesDateTimeCellsWithTheCurrentCulture()
    {
        InCulture(
            new CultureInfo("de-DE"),
            () =>
                AssertSameOrRefused(db =>
                    db.Values.Where(x =>
                            x.Cells[ValueId].Value.TextValue == "1"
                            || x.Cells[ValueId].Value.TextValue == "4"
                        )
                        .Select(x => DateTime.Parse(x.Cells[Moment].Value.TextValue))
                )
        );
    }

    [Fact(Skip = "#131: under de-DE a filter on the month of DateTime.Parse(text) of a datetime cell keeps a row the parse with the current culture drops in memory.")]
    public void FiltersByDateTimeCellsParsedWithTheCurrentCulture()
    {
        InCulture(
            new CultureInfo("de-DE"),
            () =>
                AssertSameOrRefused(db =>
                    db.Values.Where(x =>
                            x.Cells[ValueId].Value.TextValue == "1"
                            || x.Cells[ValueId].Value.TextValue == "4"
                        )
                        .Where(x => DateTime.Parse(x.Cells[Moment].Value.TextValue).Month == 2)
                        .Select(x => x.Cells[ValueId].Value.TextValue)
                )
        );
    }

    [Fact(Skip = "#131: under th-TH DateTime.Parse(text) of a datetime cell is read as the column, the year 2000, where the parse with the Buddhist calendar of the current culture gives the year 1457 in memory.")]
    public void ParsesDateTimeCellsWithTheCalendarOfTheCurrentCulture()
    {
        InCulture(
            new CultureInfo("th-TH"),
            () =>
                AssertSameOrRefused(db =>
                    db.Values.Where(x => x.Cells[ValueId].Value.TextValue == "1")
                        .Select(x => DateTime.Parse(x.Cells[Moment].Value.TextValue))
                )
        );
    }

    [Fact(Skip = "#131: under a culture whose negative sign is ~, int.Parse(text, NumberStyles.AllowLeadingSign) of an int cell is read as the column, where the parse throws FormatException for -1 in memory.")]
    public void ParsesIntCellsWithTheNegativeSignOfTheCurrentCulture()
    {
        InCulture(
            Tilde(),
            () =>
                AssertSameOrRefused(db =>
                    Rows(db)
                        .Select(x =>
                            int.Parse(
                                x.Cells[Number].Value.TextValue,
                                NumberStyles.AllowLeadingSign
                            )
                        )
                )
        );
    }

    [Fact]
    public void ParsesCellsWithTheInvariantCultureUnderAnyCulture()
    {
        InCulture(
            new CultureInfo("th-TH"),
            () =>
                Enumeration.AssertSameElements(db =>
                    Measures(db)
                        .Select(x => new ValueTuple<double, DateOnly, TimeOnly>(
                            double.Parse(
                                x.Cells[Measure].Value.TextValue,
                                CultureInfo.InvariantCulture
                            ),
                            DateOnly.Parse(
                                x.Cells[Day].Value.TextValue,
                                CultureInfo.InvariantCulture
                            ),
                            TimeOnly.Parse(
                                x.Cells[Clock].Value.TextValue,
                                CultureInfo.InvariantCulture
                            )
                        ))
                )
        );
    }

    [Fact]
    public void ParsesCellsWithACapturedInvariantCulture()
    {
        CultureInfo invariant = CultureInfo.InvariantCulture;
        InCulture(
            new CultureInfo("de-DE"),
            () =>
                Enumeration.AssertSameElements(db =>
                    Measures(db)
                        .Select(x => new ValueTuple<double, DateOnly, TimeOnly>(
                            double.Parse(x.Cells[Measure].Value.TextValue, invariant),
                            DateOnly.Parse(x.Cells[Day].Value.TextValue, invariant),
                            TimeOnly.Parse(x.Cells[Clock].Value.TextValue, invariant)
                        ))
                )
        );
    }

    [Fact]
    public void RefusesCellsParsedWithTheCurrentCultureAsProvider()
    {
        InCulture(
            new CultureInfo("de-DE"),
            () =>
                Enumeration.AssertNotSupported(db =>
                    Measures(db)
                        .Select(x =>
                            double.Parse(
                                x.Cells[Measure].Value.TextValue,
                                CultureInfo.CurrentCulture
                            )
                        )
                )
        );
    }

    [Fact]
    public void RefusesCellsParsedWithANullProvider()
    {
        InCulture(
            new CultureInfo("de-DE"),
            () =>
                Enumeration.AssertNotSupported(db =>
                    Measures(db)
                        .Select(x =>
                            double.Parse(
                                x.Cells[Measure].Value.TextValue,
                                null
                            )
                        )
                )
        );
    }

    [Fact]
    public void RefusesCellsParsedWithAConstructedCulture()
    {
        Enumeration.AssertNotSupported(db =>
            Measures(db)
                .Select(x =>
                    double.Parse(
                        x.Cells[Measure].Value.TextValue,
                        new CultureInfo("de-DE")
                    )
                )
        );
    }

    [Fact(Skip = "#135 (translator #175): a captured copy of the invariant culture whose decimal separator is a comma is taken for the invariant culture, so double.Parse reads 0.1 where the parse gives 1 in memory.")]
    public void ParsesDoubleCellsWithACapturedCultureThatOnlyLooksInvariant()
    {
        CultureInfo comma = (CultureInfo)CultureInfo.InvariantCulture.Clone();
        comma.NumberFormat.NumberDecimalSeparator = ",";
        comma.NumberFormat.NumberGroupSeparator = ".";
        AssertSameOrRefused(db =>
            Measures(db)
                .Select(x => double.Parse(x.Cells[Measure].Value.TextValue, comma))
        );
    }

    [Fact(Skip = "#135 (translator #175): a captured copy of the invariant culture whose negative sign is ~ is taken for the invariant culture, so int.Parse reads -1 where the parse throws FormatException in memory.")]
    public void ParsesIntCellsWithACapturedCultureThatOnlyLooksInvariant()
    {
        CultureInfo tilde = Tilde();
        AssertSameOrRefused(db =>
            Rows(db).Select(x => int.Parse(x.Cells[Number].Value.TextValue, tilde))
        );
    }

    [Fact(Skip = "#135 (translator #175): a captured copy of the invariant culture whose short date pattern reads the day first is taken for the invariant culture, so DateOnly.Parse reads 02/29/2024 where the parse throws FormatException in memory.")]
    public void ParsesDateCellsWithACapturedCultureThatOnlyLooksInvariant()
    {
        CultureInfo dayFirst = (CultureInfo)CultureInfo.InvariantCulture.Clone();
        dayFirst.DateTimeFormat.ShortDatePattern = "dd/MM/yyyy";
        AssertSameOrRefused(db =>
            Measures(db).Select(x => DateOnly.Parse(x.Cells[Day].Value.TextValue, dayFirst))
        );
    }

    [Fact]
    public void GivesNoValueForLongCellsParsedAsInts()
    {
        AssertNoElements<OverflowException>(db =>
            Rows(db)
                .Select(x =>
                    int.Parse(x.Cells[Big].Value.TextValue, CultureInfo.InvariantCulture)
                )
        );
    }

    private static CultureInfo Tilde()
    {
        CultureInfo tilde = (CultureInfo)CultureInfo.InvariantCulture.Clone();
        tilde.NumberFormat.NegativeSign = "~";
        return tilde;
    }

    private static void InCulture(CultureInfo culture, Action action)
    {
        CultureInfo current = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = culture;
            action();
        }
        finally
        {
            CultureInfo.CurrentCulture = current;
        }
    }

    private IQueryable<IRow> Rows(ExecutionTables db)
    {
        return db.Values.Where(x => !x.Cells[ValueId].Value.TextValue.StartsWith('9'));
    }

    private IQueryable<IRow> Measures(ExecutionTables db)
    {
        return db.Extras.Where(x => !x.Cells[ExtraId].Value.TextValue.StartsWith('9'));
    }

    private IQueryable<(double, double, double)> Readings(IQueryable<IRow> rows)
    {
        return rows.Select(x => new ValueTuple<double, double, double>(
            double.Parse(
                x.Cells[Reading].Value.TextValue,
                NumberStyles.Float,
                CultureInfo.InvariantCulture
            ),
            double.Parse(
                x.Cells[Reading].Value.TextValue,
                NumberStyles.Any,
                CultureInfo.InvariantCulture
            ),
            double.Parse(
                x.Cells[Reading].Value.TextValue,
                NumberStyles.AllowLeadingSign
                    | NumberStyles.AllowDecimalPoint
                    | NumberStyles.AllowExponent,
                CultureInfo.InvariantCulture
            )
        ));
    }

    private IQueryable<IRow> Stored(IDbConnection connection)
    {
        return new PostgreSqlStoredSchemaDataSet(_readings.Lab, connection)[
            _readings.Readings
        ];
    }

    private IQueryable<IRow> Enumerated()
    {
        return new EnumerableQuery<IRow>([.. Stored(_readings.Connection)]);
    }

    /// <summary>
    /// The query over the readings throws an exception of the type over their
    /// enumerated rows and an exception of any type over the stored table.
    /// </summary>
    private void AssertNoReadings<TEnumerated>(Func<IQueryable<IRow>, IQueryable> query)
        where TEnumerated : Exception
    {
        _ = Assert.Throws<TEnumerated>(() => Elements(query(Enumerated())));

        using RecordingConnection connection = new RecordingConnection(
            _readings.Connection
        );

        _ = Assert.ThrowsAny<Exception>(() => Elements(query(Stored(connection))));
        Assert.InRange(connection.Statements.Count, 0, 1);
    }

    /// <summary>
    /// The query throws an exception of the type over the enumerated rows and an
    /// exception of any type, refused or failing in its statement, over the stored
    /// tables: it returns no value.
    /// </summary>
    private void AssertNoElements<TEnumerated>(Func<ExecutionTables, IQueryable> query)
        where TEnumerated : Exception
    {
        _ = Assert.Throws<TEnumerated>(() =>
            Elements(query(ExecutionTables.Enumerated(_fixture)))
        );

        using RecordingConnection connection = new RecordingConnection(
            _fixture.Connection
        );

        _ = Assert.ThrowsAny<Exception>(() =>
            Elements(query(ExecutionTables.Stored(_fixture, connection)))
        );
        Assert.InRange(connection.Statements.Count, 0, 1);
    }

    /// <summary>
    /// The query returns over the stored tables, in one statement, the elements or
    /// the type of exception it gives over the enumerated rows; or it is refused
    /// with <see cref="NotSupportedException"/> before any statement runs.
    /// </summary>
    private void AssertSameOrRefused<T>(Func<ExecutionTables, IQueryable<T>> query)
    {
        string[] expected = Outcome(() => query(ExecutionTables.Enumerated(_fixture)));

        using RecordingConnection connection = new RecordingConnection(
            _fixture.Connection
        );

        string[] actual = Outcome(() =>
            query(ExecutionTables.Stored(_fixture, connection))
        );

        if (actual is [string refusal] && refusal == Thrown + nameof(NotSupportedException))
        {
            Assert.Empty(connection.Statements);
            return;
        }
        Assert.Equal(expected, actual);
        _ = Assert.Single(connection.Statements);
    }

    private static string[] Outcome<T>(Func<IQueryable<T>> query)
    {
        try
        {
            return Texts(query());
        }
        catch (Exception exception)
        {
            return [Thrown + exception.GetType().Name];
        }
    }

    /// <summary>
    /// The elements in order of their text, dates written round-trip.
    /// </summary>
    private static string[] Texts<T>(IQueryable<T> query)
    {
        return
        [
            .. query
                .AsEnumerable()
                .Select(x =>
                    x is DateTime moment
                        ? moment.ToString("O", CultureInfo.InvariantCulture)
                        : Convert.ToString(x, CultureInfo.InvariantCulture) ?? "null"
                )
                .Order(StringComparer.Ordinal),
        ];
    }

    private static List<object?> Elements(System.Collections.IEnumerable query)
    {
        return [.. query.Cast<object?>()];
    }
}
