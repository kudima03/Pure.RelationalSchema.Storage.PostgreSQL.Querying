using System.Data;
using System.Globalization;
using Pure.Primitives.String.Operations;
using Pure.RelationalSchema.Abstractions.Column;
using Pure.RelationalSchema.HashCodes;
using Pure.RelationalSchema.Storage.Abstractions;

namespace Pure.RelationalSchema.Storage.PostgreSQL.Querying.Tests;

/// <summary>
/// A stored <c>datetime</c> parsed from its cell text assuming UTC,
/// <c>DateTime.Parse(text, invariant, AssumeUniversal | AdjustToUniversal)</c>, is
/// the column itself with the kind <c>Utc</c>: the text holds no zone, so the
/// instant it reads in UTC is the stored timestamp. The statement must read the
/// column as a parse of no styles reads it, not write the timestamp to text and
/// read the text back, so that it stays the size of the query, nested reads do not
/// multiply it, and a filter on the column can use an index on it, through the
/// guarded parse of a nullable cell too. The values read and their kind must stay
/// those of the same parse over the enumerated rows: compared, computed with,
/// grouped, joined, in sets and extremes and after reading, at the edges of the
/// range of a <see cref="DateTime"/> and for an infinite timestamp.
/// </summary>
public sealed record ParsedUniversalDateTimeColumnTests : IClassFixture<ExecutionFixture>
{
    private const int MaxIdentifierLength = 63;

    private static readonly DateTimeStyles Universal =
        DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal;

    private readonly ExecutionFixture _fixture;

    public ParsedUniversalDateTimeColumnTests(ExecutionFixture fixture)
    {
        _fixture = fixture;
    }

    private IColumn ValueId => _fixture.ValueId;

    private IColumn Moment => _fixture.Moment;

    private IColumn ExtraId => _fixture.ExtraId;

    private IColumn Day => _fixture.Day;

    private IColumn Clock => _fixture.Clock;

    private ExecutionComparison Enumeration => new ExecutionComparison(_fixture);

    [Fact]
    public void ProjectsADateTimeParsedAsUniversalAsTheColumn()
    {
        string statement = Statement(db =>
            Named(db.Values)
                .Select(x =>
                    DateTime.Parse(
                        x.Cells[Moment].Value.TextValue,
                        CultureInfo.InvariantCulture,
                        Universal
                    )
                )
        );

        Assert.DoesNotContain("TO_TIMESTAMP", statement, StringComparison.Ordinal);
        Assert.DoesNotContain("EXTRACT", statement, StringComparison.Ordinal);
        Assert.StartsWith(
            $"SELECT t0.{Identifier(Moment)}",
            statement,
            StringComparison.Ordinal
        );
    }

    [Fact]
    public void FiltersADateTimeParsedAsUniversalByTheColumn()
    {
        DateTime moment = new DateTime(2000, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        string condition = Statement(db =>
                Named(db.Values)
                    .Where(x =>
                        DateTime.Parse(
                            x.Cells[Moment].Value.TextValue,
                            CultureInfo.InvariantCulture,
                            Universal
                        ) == moment
                    )
                    .Select(x => x.Cells[ValueId].Value.TextValue)
            )
            .Split(" WHERE ")[1];

        Assert.DoesNotContain("TO_TIMESTAMP", condition, StringComparison.Ordinal);
        Assert.DoesNotContain("EXTRACT", condition, StringComparison.Ordinal);
    }

    [Fact]
    public void FilterOnADateTimeParsedAsUniversalUsesAnIndexOnTheColumn()
    {
        DateTime moment = new DateTime(2000, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        string statement = Statement(db =>
            db
                .Values.Where(x =>
                    DateTime.Parse(
                        x.Cells[Moment].Value.TextValue,
                        CultureInfo.InvariantCulture,
                        Universal
                    ) == moment
                )
                .Select(x => x.Cells[ValueId].Value.TextValue)
        );

        Assert.Contains("Index", IndexedPlan(statement), StringComparison.Ordinal);
    }

    // Each start of a period reads the one before it several times: the statement
    // grows with every one nested as it does over the column parsed bare, by
    // the operators, not by the text of the cell.
    [Fact]
    public void NestedPeriodsOfADateTimeParsedAsUniversalAreAsLongAsOfTheColumn()
    {
        string universal = Statement(db =>
            Years(
                Named(db.Values)
                    .Select(x =>
                        DateTime.Parse(
                            x.Cells[Moment].Value.TextValue,
                            CultureInfo.InvariantCulture,
                            Universal
                        )
                    )
            )
        );
        string bare = Statement(db =>
            Years(
                Named(db.Values)
                    .Select(x =>
                        DateTime.Parse(
                            x.Cells[Moment].Value.TextValue,
                            CultureInfo.InvariantCulture
                        )
                    )
            )
        );

        Assert.InRange(universal.Length, 0, bare.Length * 2);
    }

    [Fact]
    public void ProjectsAGuardedDateTimeParsedAsUniversalAsTheColumn()
    {
        string projection = Projection(Statement(db => Guardedly(db.Values)));

        Assert.DoesNotContain("CASE", projection, StringComparison.Ordinal);
        Assert.DoesNotContain("TO_TIMESTAMP", projection, StringComparison.Ordinal);
        Assert.Contains(
            $"t0.{Identifier(Moment)} AT TIME ZONE 'UTC' AS",
            projection,
            StringComparison.Ordinal
        );
    }

    [Fact]
    public void FilterOnAGuardedDateTimeParsedAsUniversalUsesAnIndexOnTheColumn()
    {
        DateTime moment = new DateTime(2000, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        string statement = Statement(db =>
            Guardedly(db.Values).Where(x => x.Item2 == moment).Select(x => x.Item1)
        );

        Assert.Contains("Index Cond", IndexedPlan(statement), StringComparison.Ordinal);
    }

    [Fact]
    public void RangeOfAGuardedDateTimeParsedAsUniversalUsesAnIndexOnTheColumn()
    {
        DateTime since = new DateTime(2000, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        DateTime until = new DateTime(2030, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        string statement = Statement(db =>
            Guardedly(db.Values)
                .Where(x => x.Item2 >= since && x.Item2 < until)
                .Select(x => x.Item1)
        );

        Assert.Contains("Index Cond", IndexedPlan(statement), StringComparison.Ordinal);
    }

    [Fact]
    public void RangeOfADateTimeParsedAsUniversalUsesAnIndexOnTheColumn()
    {
        DateTime since = new DateTime(2000, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        DateTime until = new DateTime(2030, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        string statement = Statement(db =>
            Universally(db.Values)
                .Where(x => x.Item2 >= since && x.Item2 < until)
                .Select(x => x.Item1)
        );

        Assert.Contains("Index Cond", IndexedPlan(statement), StringComparison.Ordinal);
    }

    [Fact]
    public void ComparesGuardedDateTimesParsedAsUniversalAsInMemory()
    {
        DateTime moment = new DateTime(2000, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        DateTime since = new DateTime(2000, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        Enumeration.AssertSameElements(db =>
            Guardedly(db.Values).Where(x => x.Item2 == moment).Select(x => x.Item1)
        );
        Enumeration.AssertSameElements(db =>
            Guardedly(db.Values).Where(x => x.Item2 == null).Select(x => x.Item1)
        );
        Enumeration.AssertSameElements(db =>
            Guardedly(db.Values).Where(x => !(x.Item2 == moment)).Select(x => x.Item1)
        );
        Enumeration.AssertSameElements(db =>
            Guardedly(db.Values).Where(x => x.Item2 >= since).Select(x => x.Item1)
        );
        Enumeration.AssertSameElements(db =>
            Guardedly(db.Values)
                .Select(x => new ValueTuple<string, DateTime, bool>(
                    x.Item1,
                    x.Item2 ?? moment,
                    x.Item2 == moment
                ))
        );
    }

    [Fact]
    public void ComputesWithDateTimesParsedAsUniversalAsInMemory()
    {
        DateTime moment = new DateTime(2000, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        Enumeration.AssertSameElements(db =>
            Universally(db.Values)
                .Select(x => new ValueTuple<string, DateTime, int, DateTime, DateTime>(
                    x.Item1,
                    x.Item2.Date,
                    x.Item2.Year,
                    x.Item1 == "1" ? moment : x.Item2,
                    new DateTime(x.Item2.Year, x.Item2.Month, 1, 0, 0, 0, DateTimeKind.Utc)
                ))
        );
        Enumeration.AssertSameElements(db =>
            Universally(db.Values)
                .Where(x => x.Item2.Year > 1 && x.Item2.Year < 9999)
                .Select(x => new ValueTuple<string, DateTime, TimeSpan>(
                    x.Item1,
                    x.Item2.AddDays(1),
                    x.Item2 - moment
                ))
        );
        Enumeration.AssertSameElements(db =>
            Universally(db.Values)
                .Where(x => (DateTimeOffset)x.Item2 > new DateTimeOffset(moment))
                .Select(x => new ValueTuple<string, DateTimeOffset>(
                    x.Item1,
                    (DateTimeOffset)x.Item2
                ))
        );
    }

    [Fact]
    public void GroupsAndJoinsByDateTimesParsedAsUniversalAsInMemory()
    {
        Enumeration.AssertSameElements(db =>
            Guardedly(db.Values)
                .GroupBy(x => x.Item2)
                .Select(g => new ValueTuple<DateTime?, int>(g.Key, g.Count()))
        );
        Enumeration.AssertSameElements(db =>
            Universally(db.Values)
                .GroupBy(x => x.Item2.Year > 2000)
                .Select(g => new ValueTuple<bool, DateTime, DateTime>(
                    g.Key,
                    g.Min(x => x.Item2),
                    g.Max(x => x.Item2)
                ))
        );
        Enumeration.AssertSameElements(db =>
            Guardedly(db.Values)
                .Join(
                    Universally(db.Values),
                    x => x.Item2,
                    y => (DateTime?)y.Item2,
                    (x, y) => new ValueTuple<string, string, DateTime?>(
                        x.Item1,
                        y.Item1,
                        x.Item2
                    )
                )
        );
    }

    [Fact]
    public void ReadsSetsAndExtremesOfDateTimesParsedAsUniversalAsInMemory()
    {
        DateTime moment = new DateTime(2000, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        Enumeration.AssertSameElements(db =>
            Universally(db.Values)
                .Select(x => x.Item2)
                .Union(Universally(db.Values).Select(x => moment))
        );
        Enumeration.AssertSameElements(db =>
            Universally(db.Values).Select(x => x.Item2).Distinct()
        );
        Enumeration.AssertSameOrder(db =>
            Universally(db.Values)
                .OrderBy(x => x.Item2)
                .ThenBy(x => x.Item1)
                .Select(x => x.Item1)
        );
        Enumeration.AssertSameValue(db => Universally(db.Values).Max(x => x.Item2));
        Enumeration.AssertSameValue(db => Guardedly(db.Values).Min(x => x.Item2));
    }

    // A value read with the kind Utc is the instant of its UTC time when it is
    // computed with after reading: at the UTC offset, whatever the local zone.
    [Fact]
    public void ComputesWithDateTimesParsedAsUniversalAfterReading()
    {
        Enumeration.AssertSameValue(db =>
            string.Join(
                ',',
                Universally(db.Values)
                    .AsEnumerable()
                    .Select(x =>
                        x.Item1
                        + "="
                        + new DateTimeOffset(x.Item2).ToString(
                            "O",
                            CultureInfo.InvariantCulture
                        )
                    )
                    .Order(StringComparer.Ordinal)
            )
        );
    }

    // Npgsql reads an infinite timestamp as DateTime.MaxValue or DateTime.MinValue
    // of no kind, a timestamptz too. The column given the kind Utc is that value of
    // the kind Utc, as the parse of its cell text reads it, and the same value as the
    // column read bare.
    [Fact]
    public void ReadsInfiniteDateTimesParsedAsUniversalAsTheColumn()
    {
        using IDbTransaction transaction = _fixture.Connection.BeginTransaction();
        using IDbCommand command = _fixture.Connection.CreateCommand();

        command.Transaction = transaction;
        command.CommandText =
            $"UPDATE {TestSchema.Name(_fixture.Store, _fixture.Values)} "
            + $"SET {Identifier(Moment)} = CASE WHEN {Identifier(ValueId)} = '1' "
            + "THEN TIMESTAMP 'infinity' ELSE TIMESTAMP '-infinity' END "
            + $"WHERE {Identifier(ValueId)} IN ('1', '2')";
        _ = command.ExecuteNonQuery();

        ExecutionTables stored = ExecutionTables.Stored(_fixture, _fixture.Connection);
        Dictionary<string, DateTime> bare = Named(stored.Values)
            .Select(x => new ValueTuple<string, DateTime>(
                x.Cells[ValueId].Value.TextValue,
                DateTime.Parse(x.Cells[Moment].Value.TextValue, CultureInfo.InvariantCulture)
            ))
            .ToDictionary(x => x.Item1, x => x.Item2);
        Dictionary<string, DateTime> universal = Universally(stored.Values)
            .ToDictionary(x => x.Item1, x => x.Item2);
        Dictionary<string, DateTime?> guarded = Guardedly(stored.Values)
            .ToDictionary(x => x.Item1, x => x.Item2);
        Dictionary<string, DateTimeOffset> instants = Universally(stored.Values)
            .Select(x => new ValueTuple<string, DateTimeOffset>(
                x.Item1,
                (DateTimeOffset)x.Item2
            ))
            .ToDictionary(x => x.Item1, x => x.Item2);
        Dictionary<string, DateTime> parsed = Named(stored.Values)
            .AsEnumerable()
            .ToDictionary(
                x => x.Cells[ValueId].Value.TextValue,
                x =>
                    DateTime.Parse(
                        x.Cells[Moment].Value.TextValue,
                        CultureInfo.InvariantCulture,
                        Universal
                    )
            );

        transaction.Rollback();

        Assert.Equal(DateTime.MaxValue, universal["1"]);
        Assert.Equal(DateTime.MinValue, universal["2"]);
        Assert.All(universal.Values, x => Assert.Equal(DateTimeKind.Utc, x.Kind));
        Assert.Equal(bare, universal);
        Assert.Equal(parsed, universal);
        Assert.Equal(
            universal.Select(x => x.Value.Ticks),
            parsed.Select(x => x.Value.Ticks)
        );
        Assert.Equal(guarded["1"], universal["1"]);
        Assert.Equal(DateTimeKind.Utc, guarded["1"]!.Value.Kind);
        Assert.Equal(DateTimeKind.Utc, guarded["2"]!.Value.Kind);
        Assert.Equal(new DateTimeOffset(DateTime.MaxValue, TimeSpan.Zero), instants["1"]);
        Assert.Equal(new DateTimeOffset(DateTime.MinValue, TimeSpan.Zero), instants["2"]);
    }

    [Fact]
    public void ProjectsADateTimeParsedBareAsTheColumn()
    {
        string statement = Statement(db =>
            Named(db.Values)
                .Select(x =>
                    DateTime.Parse(
                        x.Cells[Moment].Value.TextValue,
                        CultureInfo.InvariantCulture
                    )
                )
        );

        Assert.DoesNotContain("EXTRACT", statement, StringComparison.Ordinal);
        Assert.StartsWith(
            $"SELECT t0.{Identifier(Moment)}",
            statement,
            StringComparison.Ordinal
        );
    }

    [Fact]
    public void FilterOnADateTimeParsedBareUsesAnIndexOnTheColumn()
    {
        DateTime moment = new DateTime(2000, 1, 1, 0, 0, 0, DateTimeKind.Unspecified);

        string statement = Statement(db =>
            db
                .Values.Where(x =>
                    DateTime.Parse(
                        x.Cells[Moment].Value.TextValue,
                        CultureInfo.InvariantCulture
                    ) == moment
                )
                .Select(x => x.Cells[ValueId].Value.TextValue)
        );

        Assert.Contains("Index", IndexedPlan(statement), StringComparison.Ordinal);
    }

    [Fact]
    public void ProjectsDatesAndTimesParsedInvariantlyAsTheColumns()
    {
        string statement = Statement(db =>
            db.Extras.Where(x => !x.Cells[ExtraId].Value.TextValue.StartsWith('9'))
                .Select(x => new ValueTuple<DateOnly, TimeOnly>(
                    DateOnly.Parse(
                        x.Cells[Day].Value.TextValue,
                        CultureInfo.InvariantCulture
                    ),
                    TimeOnly.Parse(
                        x.Cells[Clock].Value.TextValue,
                        CultureInfo.InvariantCulture
                    )
                ))
        );

        string projection = Projection(statement);

        Assert.Contains($"t0.{Identifier(Day)} AS", projection, StringComparison.Ordinal);
        Assert.Contains(
            $"t0.{Identifier(Clock)} AS",
            projection,
            StringComparison.Ordinal
        );
        Assert.DoesNotContain("EXTRACT", projection, StringComparison.Ordinal);
        Assert.DoesNotContain("CAST(", projection, StringComparison.Ordinal);
    }

    [Fact]
    public void ReadsDateTimesParsedAsUniversalAsInMemory()
    {
        Enumeration.AssertSameElements(db =>
            db.Values.Select(x => new ValueTuple<string, DateTime?>(
                x.Cells[ValueId].Value.TextValue,
                string.IsNullOrEmpty(x.Cells[Moment].Value.TextValue)
                    ? null
                    :
                        DateTime.Parse(
                            x.Cells[Moment].Value.TextValue,
                            CultureInfo.InvariantCulture,
                            Universal
                        )
            ))
        );
    }

    [Fact]
    public void ReadsDateTimesParsedAsUniversalWithTheKindUtc()
    {
        DateTime[] moments =
        [
            .. Named(ExecutionTables.Stored(_fixture, _fixture.Connection).Values)
                .Select(x =>
                    DateTime.Parse(
                        x.Cells[Moment].Value.TextValue,
                        CultureInfo.InvariantCulture,
                        Universal
                    )
                ),
        ];

        Assert.NotEmpty(moments);
        Assert.All(moments, x => Assert.Equal(DateTimeKind.Utc, x.Kind));
    }

    /// <summary>
    /// The start of the year of the start of the month of each moment.
    /// </summary>
    private static IQueryable<DateTime> Years(IQueryable<DateTime> moments)
    {
        return moments
            .Select(x => new DateTime(x.Year, x.Month, 1, 0, 0, 0, DateTimeKind.Utc))
            .Select(x => new DateTime(x.Year, 1, 1, 0, 0, 0, DateTimeKind.Utc));
    }

    /// <summary>
    /// The id of each row with a moment, and the moment parsed assuming UTC.
    /// </summary>
    private IQueryable<ValueTuple<string, DateTime>> Universally(IQueryable<IRow> rows)
    {
        return Named(rows)
            .Select(x => new ValueTuple<string, DateTime>(
                x.Cells[ValueId].Value.TextValue,
                DateTime.Parse(
                    x.Cells[Moment].Value.TextValue,
                    CultureInfo.InvariantCulture,
                    Universal
                )
            ));
    }

    /// <summary>
    /// The id of each row, and its moment parsed assuming UTC where it has one, as
    /// a nullable cell is read: null where the cell is empty.
    /// </summary>
    private IQueryable<ValueTuple<string, DateTime?>> Guardedly(IQueryable<IRow> rows)
    {
        return rows.Select(x => new ValueTuple<string, DateTime?>(
            x.Cells[ValueId].Value.TextValue,
            string.IsNullOrEmpty(x.Cells[Moment].Value.TextValue)
                ? null
                : DateTime.Parse(
                    x.Cells[Moment].Value.TextValue,
                    CultureInfo.InvariantCulture,
                    Universal
                )
        ));
    }

    /// <summary>
    /// The rows whose cells hold values.
    /// </summary>
    private IQueryable<IRow> Named(IQueryable<IRow> rows)
    {
        return rows.Where(x => !x.Cells[ValueId].Value.TextValue.StartsWith('9'));
    }

    private static string Projection(string statement)
    {
        return statement.Split(" FROM ")[0];
    }

    /// <summary>
    /// The column's name in a statement, quoted.
    /// </summary>
    private static string Identifier(IColumn column)
    {
        string identifier = new HexString(new ColumnHash(column)).TextValue;

        return $"\"{identifier[..Math.Min(identifier.Length, MaxIdentifierLength)]}\"";
    }

    /// <summary>
    /// The one statement the query runs over the stored tables.
    /// </summary>
    private string Statement<T>(Func<ExecutionTables, IQueryable<T>> query)
    {
        using RecordingConnection connection = new RecordingConnection(
            _fixture.Connection
        );

        _ = query(ExecutionTables.Stored(_fixture, connection)).ToList();

        return Assert.Single(connection.Statements);
    }

    /// <summary>
    /// The plan of the statement where the moments are indexed and a sequential
    /// scan is the last resort, in a transaction rolled back after it.
    /// </summary>
    private string IndexedPlan(string statement)
    {
        using IDbTransaction transaction = _fixture.Connection.BeginTransaction();
        using IDbCommand command = _fixture.Connection.CreateCommand();

        command.Transaction = transaction;
        command.CommandText =
            $"CREATE INDEX ON {TestSchema.Name(_fixture.Store, _fixture.Values)} "
            + $"({Identifier(Moment)}); SET LOCAL enable_seqscan = off;";
        _ = command.ExecuteNonQuery();
        command.CommandText = "EXPLAIN " + statement;

        List<string> plan = [];

        using (IDataReader reader = command.ExecuteReader())
        {
            while (reader.Read())
            {
                plan.Add(reader.GetString(0));
            }
        }

        transaction.Rollback();

        return string.Join('\n', plan);
    }
}
