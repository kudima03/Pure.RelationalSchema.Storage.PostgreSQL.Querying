using System.Globalization;
using System.Text;
using Linq.Expressions.Translation.PostgreSql;
using Npgsql;
using Pure.RelationalSchema.Abstractions.Column;
using Pure.RelationalSchema.Storage.Abstractions;
using Xunit.Abstractions;

namespace Pure.RelationalSchema.Storage.PostgreSQL.Querying.Tests;

#pragma warning disable xUnit1004 // The skipped tests pin known defects.

// The overloads called are the trees tested.
#pragma warning disable CA1845, CA1847, CA1861, CA1865, CA1866, CA1870, CA2251

/// <summary>
/// The <c>string</c> members no other test reads — trimming at one end and of given
/// characters, <c>Remove</c>, <c>IndexOf</c> from a start index, <c>LastIndexOf</c>,
/// <c>IndexOfAny</c>, matching of texts that are no constants, <c>string.Format</c>,
/// the comparisons of <c>string.CompareOrdinal</c> and of
/// <c>PostgreSqlCollation.C</c>, and the bytes of a text — over in-memory texts
/// joined to a stored row and over the text of the cells of every column type: each
/// returns in one statement what it returns over the enumerated rows, or is refused
/// before any statement runs. The tests skipped with an issue pin defects of the
/// translator.
/// </summary>
public sealed record TextFunctionTests : IClassFixture<ExecutionFixture>
{
    private const string Emoji = "\U0001F600z";

    private static readonly string[] Samples =
    [
        "",
        "plain",
        "  x  ",
        "\t tab\n",
        "a.b.c",
        "abcabc",
        "xxaxx",
        "ß",
        "İi",
        "a­b",
        "é",
        "%_\\",
        "a'b",
        Emoji,
        "　wide　",
        "​zero",
    ];

    // The samples whose characters are all below U+10000: PostgreSQL counts the
    // characters above it once, .NET twice.
    private static readonly string[] BasicSamples = [.. Samples.Where(x => x != Emoji)];

    private readonly ExecutionFixture _fixture;

    private readonly ITestOutputHelper _output;

    public TextFunctionTests(ExecutionFixture fixture, ITestOutputHelper output)
    {
        _fixture = fixture;
        _output = output;
    }

    private TypedRows Rows => new TypedRows(_fixture);

    private BuiltValueComparison Comparison =>
        new BuiltValueComparison(_fixture, _output);

    private ExecutionComparison Enumeration => new ExecutionComparison(_fixture);

    public static TheoryData<string, string> Columns =>
        new TheoryData<string, string>
        {
            { "Values", "Text" },
            { "Values", "Flag" },
            { "Values", "Small" },
            { "Values", "Number" },
            { "Values", "Big" },
            { "Values", "Unsigned" },
            { "Values", "Huge" },
            { "Values", "Code" },
            { "Values", "Moment" },
            { "Extras", "Day" },
            { "Extras", "Clock" },
            { "Extras", "Measure" },
            { "Extras", "Ratio" },
            { "Extras", "Digest" },
        };

    [Fact]
    public void TrimsWhiteSpaceAtEitherEnd()
    {
        Comparison.AssertSameElements(db =>
            Rows.Texts(db, Samples)
                .Select(x => new ValueTuple<string, string, string, string>(
                    x,
                    x.TrimStart(),
                    x.TrimEnd(),
                    x.Trim()
                ))
        );
    }

    [Fact]
    public void TrimsGivenCharactersAtEitherEnd()
    {
        char[] marks = ['.', 'x'];

        Comparison.AssertSameElements(db =>
            Rows.Texts(db, Samples)
                .Select(x => new ValueTuple<string, string, string, string>(
                    x,
                    x.TrimStart('x'),
                    x.TrimEnd('x'),
                    x.Trim('a', 'c')
                ))
        );
        Comparison.AssertSameElements(db =>
            Rows.Texts(db, Samples)
                .Select(x => new ValueTuple<string, string, string, string>(
                    x,
                    x.TrimStart(marks),
                    x.TrimEnd(marks),
                    x.Trim('%', '\\')
                ))
        );
    }

    [Fact]
    public void TrimsTheTextsOfCells()
    {
        Comparison.AssertSameElements(db =>
            Rows.Values(db)
                .Select(x => new ValueTuple<string, string, string, string, string>(
                    x.Id,
                    x.Text.TrimStart(),
                    x.Text.TrimEnd(),
                    x.Text.Trim('p', ' '),
                    x.Text.TrimEnd('n', 'd', ' ')
                ))
        );
    }

    [Fact]
    public void RemovesTheEndOfTexts()
    {
        Comparison.AssertSameElements(db =>
            Rows.Texts(db, BasicSamples)
                .Select(x => new ValueTuple<string, string, string, string>(
                    x,
                    x.Remove(0),
                    x.Remove(x.Length),
                    x.Remove(0, 0)
                ))
        );
        Comparison.AssertSameElements(db =>
            Rows.Texts(db, BasicSamples)
                .Where(x => x != "")
                .Select(x => new ValueTuple<string, string>(x, x.Remove(1)))
        );
    }

    [Fact]
    public void RemovesCharactersInsideTexts()
    {
        Comparison.AssertSameElements(db =>
            Rows.Texts(db, BasicSamples)
                .Where(x => x.Length >= 2)
                .Select(x => new ValueTuple<string, string, string>(
                    x,
                    x.Remove(1, 1),
                    x.Remove(0, x.Length - 1)
                ))
        );
    }

    [Fact]
    public void FindsTextsAndCharacters()
    {
        Comparison.AssertSameElements(db =>
            Rows.Texts(db, BasicSamples)
                .Select(x => new ValueTuple<string, int, int, int>(
                    x,
                    x.IndexOf("b"),
                    x.IndexOf('b'),
                    x.IndexOf("")
                ))
        );
    }

    [Fact]
    public void FindsTextsAndCharactersFromAStartIndex()
    {
        Comparison.AssertSameElements(db =>
            Rows.Texts(db, BasicSamples)
                .Where(x => x.Length >= 2)
                .Select(x => new ValueTuple<string, int, int, int>(
                    x,
                    x.IndexOf('c', 1),
                    x.IndexOf("c", 1),
                    x.IndexOf("", 1)
                ))
        );
        Comparison.AssertSameElements(db =>
            Rows.Texts(db, BasicSamples)
                .Select(x => new ValueTuple<string, int>(x, x.IndexOf('a', x.Length)))
        );
    }

    [Fact]
    public void FindsCharactersInAPartOfATextFromAStartIndex()
    {
        Comparison.AssertSameElements(db =>
            Rows.Texts(db, BasicSamples)
                .Where(x => x.Length >= 3)
                .Select(x => new ValueTuple<string, int, int>(
                    x,
                    x.IndexOf('a', 1, 2),
                    x.IndexOf('x', 0, 3)
                ))
        );
    }

    [Fact]
    public void FindsTheLastTextsAndCharacters()
    {
        Comparison.AssertSameElements(db =>
            Rows.Texts(db, BasicSamples)
                .Select(x => new ValueTuple<string, int, int, int, int>(
                    x,
                    x.LastIndexOf("b"),
                    x.LastIndexOf('b'),
                    x.LastIndexOf("bc"),
                    x.LastIndexOf("xx")
                ))
        );
        Comparison.AssertSameElements(db =>
            Rows.Texts(db, BasicSamples)
                .Select(x => new ValueTuple<string, int>(x, x.LastIndexOf("")))
        );
    }

    [Fact]
    public void FindsTheLastTextOfACell()
    {
        Comparison.AssertSameElements(db =>
            Rows.Values(db)
                .Select(x => new ValueTuple<string, int>(
                    x.Id,
                    "a plain padded plain".LastIndexOf(x.Text.Trim())
                ))
        );
    }

    [Fact]
    public void FindsAnyOfCharacters()
    {
        char[] marks = ['.', 'x'];

        Comparison.AssertSameElements(db =>
            Rows.Texts(db, BasicSamples)
                .Select(x => new ValueTuple<string, int, int, int>(
                    x,
                    x.IndexOfAny(new[] { 'c', 'b' }),
                    x.IndexOfAny(marks),
                    x.IndexOfAny(new[] { '_', '\\' })
                ))
        );
    }

    [Fact]
    public void MatchesTextsThatAreNoConstants()
    {
        Comparison.AssertSameElements(db =>
            Rows.Values(db)
                .SelectMany(
                    x => Samples,
                    (row, sample) =>
                        new ValueTuple<string, string, bool, bool, bool>(
                            row.Id,
                            sample,
                            (row.Text + "a.b.c%_\\").Contains(sample),
                            (sample + row.Text).StartsWith(
                                sample,
                                StringComparison.Ordinal
                            ),
                            (row.Text + sample).EndsWith(sample, StringComparison.Ordinal)
                        )
                )
        );
        Comparison.AssertSameElements(db =>
            Rows.Values(db)
                .SelectMany(
                    x => Samples,
                    (row, sample) =>
                        new ValueTuple<string, string, bool, bool>(
                            row.Id,
                            sample,
                            row.Text.EndsWith(sample, StringComparison.Ordinal),
                            row.Text.StartsWith(sample, StringComparison.Ordinal)
                        )
                )
        );
    }

    [Fact]
    public void MatchesTheWildcardsOfLikeAsCharacters()
    {
        Comparison.AssertSameElements(db =>
            Rows.Texts(db, Samples)
                .Select(x => new ValueTuple<string, bool, bool, bool>(
                    x,
                    x.StartsWith("%_", StringComparison.Ordinal),
                    x.EndsWith("_\\", StringComparison.Ordinal),
                    x.Contains("_")
                ))
        );
        Comparison.AssertSameElements(db =>
            Rows.Texts(db, Samples)
                .Select(x => new ValueTuple<string, bool, bool, bool>(
                    x,
                    x.StartsWith('%'),
                    x.EndsWith('\\'),
                    x.Contains('_')
                ))
        );
    }

    [Fact]
    public void ReplacesCharactersAndRemovesTexts()
    {
        Comparison.AssertSameElements(db =>
            Rows.Texts(db, Samples)
                .Select(x => new ValueTuple<string, string, string>(
                    x,
                    x.Replace('a', 'z'),
                    x.Replace("a", "")
                ))
        );
    }

    [Fact]
    public void FormatsTexts()
    {
        Comparison.AssertSameElements(db =>
            Rows.Values(db)
                .Select(x => new ValueTuple<string, string, string>(
                    x.Id,
                    string.Format("{0}:{1}", x.Id, x.Text),
                    string.Format("{{{0}}}{0}{{}}", x.Text)
                ))
        );
        Comparison.AssertSameElements(db =>
            Rows.Values(db)
                .Select(x => new ValueTuple<string, string>(
                    x.Id,
                    string.Format(
                        "{3}{2}{1}{0}",
                        new object[] { x.Id, x.Text, x.Id, x.Text }
                    )
                ))
        );
    }

    [Fact]
    public void FormatsNumbersGuidsAndMissingValues()
    {
        Comparison.AssertSameElements(db =>
            Rows.Values(db)
                .Select(x => new ValueTuple<string, string, string>(
                    x.Id,
                    string.Format("{0}|{1}|{2}", x.Number, x.Big, x.Code),
                    string.Format("[{0}]", x.Number)
                ))
        );
    }

    [Fact]
    public void JoinsNumbersAndGuidsToTexts()
    {
        Comparison.AssertSameElements(db =>
            Rows.Values(db)
                .Select(x => new ValueTuple<string, string, string, string>(
                    x.Id,
                    x.Text + x.Number,
                    x.Text + x.Big + x.Code,
                    x.Text + 'c' + 1 + 2L + 1.50m
                ))
        );
        Comparison.AssertSameElements(db =>
            Rows.Values(db)
                .Select(x => new ValueTuple<string, string, string>(
                    x.Id,
                    $"{x.Text}/{x.Number}/{x.Big}",
                    $"{x.Text}/{x.Number}/{x.Big}/{x.Code}/{x.Id}"
                ))
        );
        Comparison.AssertSameElements(db =>
            Rows.Values(db)
                .Select(x => new ValueTuple<string, string>(
                    x.Id,
                    string.Concat(x.Text, null, x.Id)
                ))
        );
    }

    [Fact]
    public void ComparesTextsOrdinally()
    {
        Comparison.AssertSameElements(db =>
            Rows.Texts(db, Samples)
                .SelectMany(
                    x => Samples,
                    (left, right) =>
                        new ValueTuple<string, string, bool, bool, bool>(
                            left,
                            right,
                            string.CompareOrdinal(left, right) < 0,
                            string.CompareOrdinal(left, right) == 0,
                            string.CompareOrdinal(left, right) >= 0
                        )
                )
        );
    }

    [Fact]
    public void ComparesTextsInTheCCollation()
    {
        Comparison.AssertSameElements(db =>
            Rows.Texts(db, Samples)
                .SelectMany(
                    x => Samples,
                    (left, right) =>
                        new ValueTuple<string, string, bool, bool>(
                            left,
                            right,
                            PostgreSqlCollation.C.Compare(left, right) < 0,
                            PostgreSqlCollation.C.Compare(left, right) == 0
                        )
                )
        );
    }

    [Fact]
    public void OrdersTextsInTheCCollation()
    {
        Enumeration.AssertSameOrder(db =>
            Rows.Texts(db, Samples).OrderBy(x => x, PostgreSqlCollation.C)
        );
        Enumeration.AssertSameOrder(db =>
            Rows.Texts(db, Samples).OrderByDescending(x => x, PostgreSqlCollation.C)
        );
    }

    [Fact]
    public void TakesTheExtremesOfTextsInTheCCollation()
    {
        Comparison.AssertSameElements(db =>
            Rows.Texts(db, Samples)
                .GroupBy(x => x.Length > 3)
                .Select(x => new ValueTuple<bool, string?, string?>(
                    x.Key,
                    x.Max(PostgreSqlCollation.C),
                    x.Min(PostgreSqlCollation.C)
                ))
        );
        Comparison.AssertSameElements(db =>
            Rows.Values(db)
                .Select(x => new ValueTuple<string, string?, string?>(
                    x.Id,
                    new[] { x.Text, x.Id, "￿", "\U0001F600" }.Max(PostgreSqlCollation.C),
                    new[] { x.Text, x.Id, "~" }.Min(PostgreSqlCollation.C)
                ))
        );
    }

    [Fact]
    public void ReadsATextBackFromItsBytes()
    {
        Comparison.AssertSameElements(db =>
            Rows.Values(db)
                .Select(x => new ValueTuple<string, string>(
                    x.Id,
                    Encoding.UTF8.GetString(Encoding.UTF8.GetBytes(x.Text))
                ))
        );
    }

    [Theory]
    [MemberData(nameof(Columns))]
    public void TrimsAndCutsTheTextOfCells(string table, string name)
    {
        IColumn id = Id(table);
        IColumn column = Column(table, name);

        Comparison.AssertSameElements(db =>
            Table(db, table)
                .Select(x => new ValueTuple<string, string, string, string>(
                    x.Cells[id].Value.TextValue,
                    x.Cells[column].Value.TextValue.TrimStart('0', '-', 'T', ' '),
                    x.Cells[column].Value.TextValue.TrimEnd('0', 'e', ' '),
                    x.Cells[column].Value.TextValue.Trim()
                ))
        );
        Comparison.AssertSameElements(db =>
            Table(db, table)
                .Where(x =>
                    x.Cells[column].Value.TextValue != ""
                    && x.Cells[id].Value.TextValue != "3"
                )
                .Select(x => new ValueTuple<string, string, string>(
                    x.Cells[id].Value.TextValue,
                    x.Cells[column].Value.TextValue.Remove(1),
                    x.Cells[column].Value.TextValue.Remove(0, 1)
                ))
        );
    }

    [Theory]
    [MemberData(nameof(Columns))]
    public void FindsCharactersInTheTextOfCells(string table, string name)
    {
        IColumn id = Id(table);
        IColumn column = Column(table, name);

        Comparison.AssertSameElements(db =>
            Table(db, table)
                .Where(x => x.Cells[id].Value.TextValue != "3")
                .Select(x => new ValueTuple<string, int, int, int>(
                    x.Cells[id].Value.TextValue,
                    x.Cells[column].Value.TextValue.LastIndexOf("0"),
                    x.Cells[column].Value.TextValue.LastIndexOf('-'),
                    x.Cells[column].Value.TextValue.IndexOfAny(new[] { '0', 'a', '/' })
                ))
        );
    }

    [Theory]
    [MemberData(nameof(Columns))]
    public void FormatsTheTextOfCellsAndReadsItFromItsBytes(string table, string name)
    {
        IColumn id = Id(table);
        IColumn column = Column(table, name);

        Comparison.AssertSameElements(db =>
            Table(db, table)
                .Select(x => new ValueTuple<string, string, string>(
                    x.Cells[id].Value.TextValue,
                    string.Format(
                        "<{0}|{1}>",
                        x.Cells[column].Value.TextValue,
                        x.Cells.Count
                    ),
                    Encoding.UTF8.GetString(
                        Encoding.UTF8.GetBytes(x.Cells[column].Value.TextValue)
                    )
                ))
        );
    }

    [Theory]
    [MemberData(nameof(Columns))]
    public void OrdersByTheTextOfCellsInTheCCollation(string table, string name)
    {
        IColumn id = Id(table);
        IColumn column = Column(table, name);

        Enumeration.AssertSameOrder(db =>
            Table(db, table)
                .OrderBy(x => x.Cells[column].Value.TextValue, PostgreSqlCollation.C)
                .ThenBy(x => x.Cells[id].Value.TextValue, PostgreSqlCollation.C)
                .Select(x => x.Cells[id].Value.TextValue)
        );
    }

    [Fact]
    public void RefusesSearchesWithAComparisonOrACount()
    {
        Enumeration.AssertNotSupported(db =>
            Rows.Texts(db, Samples).Select(x => x.IndexOf("b", StringComparison.Ordinal))
        );
        Enumeration.AssertNotSupported(db =>
            Rows.Texts(db, Samples)
                .Where(x => x.Length >= 3)
                .Select(x => x.LastIndexOf('b', 2))
        );
        Enumeration.AssertNotSupported(db =>
            Rows.Texts(db, Samples).Select(x => x.LastIndexOfAny(new[] { '.', 'x' }))
        );
        Enumeration.AssertNotSupported(db =>
            Rows.Texts(db, Samples)
                .Select(x => x.Contains("A", StringComparison.OrdinalIgnoreCase))
        );
    }

    [Fact]
    public void RefusesComparisonsOtherThanTheOrdinalOne()
    {
        Enumeration.AssertNotSupported(db =>
            Rows.Values(db).Select(x => x.Text.CompareTo("plain") > 0)
        );
        Enumeration.AssertNotSupported(db =>
            Rows.Values(db)
                .Select(x =>
                    string.Compare(x.Text, "plain", StringComparison.Ordinal) > 0
                )
        );
        Enumeration.AssertNotSupported(db =>
            Rows.Values(db).Select(x => x.Text.Equals("plain", StringComparison.Ordinal))
        );
        Enumeration.AssertNotSupported(db =>
            Rows.Values(db).Select(x => string.CompareOrdinal(x.Text, "plain"))
        );
        Enumeration.AssertNotSupported(db =>
            Rows.Values(db)
                .Select(x => x.Text.Replace("a", "z", StringComparison.Ordinal))
        );
    }

    [Fact]
    public void RefusesTheMembersOfTextsPostgreSqlHasNoneFor()
    {
        Enumeration.AssertNotSupported(db =>
            Rows.Values(db).Select(x => string.IsNullOrWhiteSpace(x.Text))
        );
        Enumeration.AssertNotSupported(db =>
            Rows.Values(db).Select(x => x.Text.PadLeft(10))
        );
        Enumeration.AssertNotSupported(db =>
            Rows.Values(db).Select(x => x.Text.Insert(0, "x"))
        );
        Enumeration.AssertNotSupported(db =>
            Rows.Values(db).Select(x => x.Text.Split(' ').Length)
        );
        Enumeration.AssertNotSupported(db =>
            Rows.Values(db).Where(x => x.Text != "").Select(x => x.Text[0])
        );
        Enumeration.AssertNotSupported(db =>
            Rows.Values(db).Select(x => Encoding.UTF8.GetByteCount(x.Text))
        );
    }

    [Fact]
    public void RefusesAlignmentsFormatStringsAndFormatsThatAreNoConstants()
    {
        Enumeration.AssertNotSupported(db =>
            Rows.Values(db).Select(x => $"{x.Text,10}")
        );
        Enumeration.AssertNotSupported(db =>
            Rows.Values(db).Select(x => $"{x.Number:D3}")
        );
        Enumeration.AssertNotSupported(db =>
            Rows.Values(db).Select(x => string.Format(x.Text, x.Id))
        );
        Enumeration.AssertNotSupported(db =>
            Rows.Values(db)
                .Select(x => string.Format(CultureInfo.InvariantCulture, "{0}", x.Number))
        );
    }

    [Fact]
    public void RefusesTextsOfValuesPostgreSqlWritesDifferently()
    {
        Enumeration.AssertNotSupported(db =>
            Rows.Values(db).Select(x => x.Text + x.Flag)
        );
        Enumeration.AssertNotSupported(db =>
            Rows.Values(db).Select(x => x.Text + x.Small)
        );
        Enumeration.AssertNotSupported(db =>
            Rows.Values(db).Select(x => x.Text + x.Huge)
        );
        Enumeration.AssertNotSupported(db =>
            Rows.Values(db).Select(x => x.Text + x.Moment)
        );
    }

    [Fact(
        Skip = "#121 (translator #167): Trim of a null array of characters is "
            + "BTRIM(text, NULL), which is NULL."
    )]
    public void TrimsWhiteSpaceForANullArrayOfCharacters()
    {
        Comparison.AssertSameElements(db =>
            Rows.Texts(db, Samples)
                .Select(x => new ValueTuple<string, string, string>(
                    x,
                    x.Trim(null),
                    x.TrimEnd(null)
                ))
        );
    }

    [Fact(
        Skip = "#121 (translator #167): Replace by a null text is REPLACE(text, "
            + "'a', NULL), which is NULL."
    )]
    public void RemovesTheTextsReplacedByNull()
    {
        Comparison.AssertSameElements(db =>
            Rows.Texts(db, Samples)
                .Select(x => new ValueTuple<string, string>(x, x.Replace("a", null)))
        );
    }

    [Fact(
        Skip = "#121 (translator #167): the Length of the bytes of a text is "
            + "CARDINALITY of a bytea, a function PostgreSQL has not (42883)."
    )]
    public void CountsTheBytesOfATextInUtf8()
    {
        Comparison.AssertSameElements(db =>
            Rows.Values(db)
                .Select(x => new ValueTuple<string, int>(
                    x.Id,
                    Encoding.UTF8.GetBytes(x.Text).Length
                ))
        );
    }

    [Theory(
        Skip = "#121 (translator #167): a format with a brace that opens or "
            + "closes no item is translated, and an item past the arguments or left "
            + "open fails with ArgumentOutOfRangeException, where string.Format "
            + "throws FormatException."
    )]
    [InlineData("{0}}")]
    [InlineData("}{0}")]
    [InlineData("{1}")]
    [InlineData("{0")]
    public void ThrowsOnAFormatThatIsMalformed(string format)
    {
        Enumeration.AssertSameElements(db =>
            Rows.Values(db).Select(x => string.Format(format, x.Id))
        );
    }

    [Fact(
        Skip = "#121 (translator #167): IndexOf, StartsWith and EndsWith of a text "
            + "without a comparison search by the current culture, which finds a "
            + "soft hyphen everywhere; STRPOS and LIKE compare the characters."
    )]
    public void SearchesByTheCultureWithoutAComparison()
    {
        Comparison.AssertSameElements(db =>
            Rows.Texts(db, Samples)
                .Select(x => new ValueTuple<string, int, bool, bool>(
                    x,
                    x.IndexOf("­"),
                    x.StartsWith("­"),
                    x.EndsWith("­")
                ))
        );
    }

    [Theory(
        Skip = "#121 (translator #167): a parse is a cast, which reads the "
            + "spellings of PostgreSQL's input syntax that .NET rejects."
    )]
    [InlineData("0x1A")]
    [InlineData("0b11")]
    [InlineData("0o17")]
    [InlineData("1_000")]
    public void RejectsTheSpellingsOfIntegersDotNetDoesNotParse(string text)
    {
        Enumeration.AssertFails<FormatException, PostgresException>(db =>
            Suffixed(db, text).Select(x => long.Parse(x, CultureInfo.InvariantCulture))
        );
    }

    [Theory(
        Skip = "#121 (translator #167): a parse is a cast, which reads the "
            + "spellings of PostgreSQL's input syntax that .NET rejects."
    )]
    [InlineData("t")]
    [InlineData("yes")]
    [InlineData("on")]
    [InlineData("1")]
    public void RejectsTheSpellingsOfBooleansDotNetDoesNotParse(string text)
    {
        Enumeration.AssertFails<FormatException, PostgresException>(db =>
            Suffixed(db, text).Select(x => bool.Parse(x))
        );
    }

    [Theory(
        Skip = "#121 (translator #167): a parse is a cast, which reads the "
            + "spellings of PostgreSQL's input syntax that .NET rejects."
    )]
    [InlineData("1e3")]
    [InlineData("0x1A")]
    [InlineData("1_000")]
    public void RejectsTheSpellingsOfDecimalsDotNetDoesNotParse(string text)
    {
        Enumeration.AssertFails<FormatException, PostgresException>(db =>
            Suffixed(db, text).Select(x => decimal.Parse(x, CultureInfo.InvariantCulture))
        );
    }

    [Theory(
        Skip = "#121 (translator #167): a date is read with the pattern "
            + "MM/DD/YYYY alone, which fails on the ISO 8601 dates the invariant "
            + "culture parses as well."
    )]
    [InlineData("2024-02-29")]
    [InlineData("1999-12-31")]
    public void ParsesDatesWrittenInIso8601(string text)
    {
        Comparison.AssertSameElements(db =>
            Suffixed(db, text)
                .Select(x => new ValueTuple<DateOnly, DateTime>(
                    DateOnly.Parse(x, CultureInfo.InvariantCulture),
                    DateTime.Parse(x, CultureInfo.InvariantCulture)
                ))
        );
    }

    [Theory]
    [InlineData("12abc")]
    [InlineData("١٢")]
    [InlineData("$5")]
    [InlineData("")]
    public void FailsOnTextsThatAreNoNumbers(string text)
    {
        Enumeration.AssertFails<FormatException, PostgresException>(db =>
            Suffixed(db, text).Select(x => long.Parse(x, CultureInfo.InvariantCulture))
        );
        Enumeration.AssertFails<FormatException, PostgresException>(db =>
            Suffixed(db, text).Select(x => decimal.Parse(x, CultureInfo.InvariantCulture))
        );
    }

    [Theory]
    [InlineData(" 12 ")]
    [InlineData("+5")]
    [InlineData("-0")]
    [InlineData("\t7\n")]
    public void ParsesNumbersWithSignsAndWhiteSpace(string text)
    {
        Comparison.AssertSameElements(db =>
            Suffixed(db, text)
                .Select(x => new ValueTuple<int, long, double, decimal>(
                    int.Parse(x, CultureInfo.InvariantCulture),
                    long.Parse(x, CultureInfo.InvariantCulture),
                    double.Parse(x, CultureInfo.InvariantCulture),
                    decimal.Parse(x, CultureInfo.InvariantCulture)
                ))
        );
    }

    /// <summary>
    /// The text after an empty text computed from a cell, so that the statement
    /// parses it, not the translator.
    /// </summary>
    private IQueryable<string> Suffixed(ExecutionTables db, string text)
    {
        return Rows.Values(db)
            .Where(x => x.Id == "1")
            .Select(x => x.Text.Substring(5) + text);
    }

    private static IQueryable<IRow> Table(ExecutionTables db, string table)
    {
        return table == "Values" ? db.Values : db.Extras;
    }

    private IColumn Id(string table)
    {
        return table == "Values" ? _fixture.ValueId : _fixture.ExtraId;
    }

    private IColumn Column(string table, string name)
    {
        return (table == "Values" ? _fixture.Values : _fixture.Extras).Columns.Single(x =>
            x.Name.TextValue == name
        );
    }
}
