using System.Data;
using System.Globalization;
using Pure.Primitives.String.Operations;
using Pure.RelationalSchema.Abstractions.Column;
using Pure.RelationalSchema.HashCodes;
using Pure.RelationalSchema.Storage.Abstractions;

#pragma warning disable xUnit1004

namespace Pure.RelationalSchema.Storage.PostgreSQL.Querying.Tests;

/// <summary>
/// A stored <c>datetime</c> parsed from its cell text assuming UTC,
/// <c>DateTime.Parse(text, invariant, AssumeUniversal | AdjustToUniversal)</c>, is
/// the column itself with the kind <c>Utc</c>: the text holds no zone, so the
/// instant it reads in UTC is the stored timestamp. The statement must read the
/// column as a parse of no styles reads it, not write the timestamp to text and
/// read the text back, so that it stays the size of the query, nested reads do not
/// multiply it, and a filter on the column can use an index on it. The values read
/// and their kind must stay those of the same parse over the enumerated rows.
/// </summary>
public sealed record ParsedUniversalDateTimeColumnTests : IClassFixture<ExecutionFixture>
{
    private const string WrittenAsText =
        "A datetime cell parsed with AssumeUniversal | AdjustToUniversal is written "
        + "to text part by part and read back with TO_TIMESTAMP, not read as the "
        + "column. Issue #143";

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

    [Fact(Skip = WrittenAsText)]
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

    [Fact(Skip = WrittenAsText)]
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

    [Fact(Skip = WrittenAsText)]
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
    [Fact(Skip = WrittenAsText)]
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
