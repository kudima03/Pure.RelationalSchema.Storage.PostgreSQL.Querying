using Npgsql;
using Xunit.Abstractions;

namespace Pure.RelationalSchema.Storage.PostgreSQL.Querying.Tests;

#pragma warning disable xUnit1004 // The skipped tests pin known defects.

// The overloads called are the trees tested.
#pragma warning disable CA1309

/// <summary>
/// The members of numbers no other test reads — <c>Math.Floor</c>,
/// <c>Ceiling</c>, <c>Truncate</c>, <c>Sign</c>, <c>Pow</c>, <c>Exp</c>,
/// <c>Log10</c>, <c>Clamp</c>, <c>BigMul</c>, the tests for NaN and infinity, the
/// bitwise operators and shifts, the arithmetic of unsigned integers, the
/// conversions between number types, <c>GetValueOrDefault</c>, <c>Equals</c>,
/// <c>Enum.HasFlag</c> and <c>Guid.NewGuid</c> — over the typed cells of stored
/// rows: each returns in one statement what it returns over the enumerated rows,
/// fails where .NET fails, or is refused before any statement runs. The tests
/// skipped with an issue pin defects of the translator.
/// </summary>
public sealed record NumberFunctionTests : IClassFixture<ExecutionFixture>
{
    private readonly ExecutionFixture _fixture;

    private readonly ITestOutputHelper _output;

    public NumberFunctionTests(ExecutionFixture fixture, ITestOutputHelper output)
    {
        _fixture = fixture;
        _output = output;
    }

    private TypedRows Rows => new TypedRows(_fixture);

    private BuiltValueComparison Comparison =>
        new BuiltValueComparison(_fixture, _output);

    private ExecutionComparison Enumeration => new ExecutionComparison(_fixture);

    [Fact]
    public void RoundsDoublesDownUpAndTowardsZero()
    {
        Comparison.AssertSameElements(db =>
            Rows.PresentExtras(db)
                .Select(x => new ValueTuple<string, double, double, double>(
                    x.Id,
                    Math.Floor(x.Measure - 5.5),
                    Math.Ceiling(x.Measure - 5.5),
                    Math.Truncate(x.Measure - 5.5)
                ))
        );
        Comparison.AssertSameElements(db =>
            Rows.PresentExtras(db)
                .Select(x => new ValueTuple<string, double, double, double>(
                    x.Id,
                    double.Floor(x.Measure - 5.5),
                    double.Ceiling(x.Measure - 5.5),
                    double.Truncate(x.Measure - 5.5)
                ))
        );
    }

    [Fact]
    public void RoundsSmallNegativeDoublesToNegativeZero()
    {
        Comparison.AssertSameElements(db =>
            Rows.PresentExtras(db)
                .Select(x => new ValueTuple<string, double, double>(
                    x.Id,
                    Math.Ceiling(-x.Measure / 100),
                    Math.Truncate(-x.Measure / 100)
                ))
        );
    }

    [Fact]
    public void RoundsDecimalsDownUpAndTowardsZero()
    {
        Comparison.AssertSameElements(db =>
            Rows.PresentValues(db)
                .Select(x => new ValueTuple<string, decimal, decimal, decimal>(
                    x.Id,
                    Math.Floor((decimal)x.Number / 2),
                    Math.Ceiling((decimal)x.Number / 2),
                    Math.Truncate((decimal)x.Number / 2)
                ))
        );
        Comparison.AssertSameElements(db =>
            Rows.PresentValues(db)
                .Select(x => new ValueTuple<string, decimal, decimal, decimal>(
                    x.Id,
                    decimal.Floor((decimal)x.Number / 2),
                    decimal.Ceiling((decimal)x.Number / 2),
                    decimal.Truncate((decimal)x.Number / 2)
                ))
        );
    }

    [Fact]
    public void RoundsDecimalsToWholeNumbers()
    {
        Comparison.AssertSameElements(db =>
            Rows.PresentValues(db)
                .Select(x => new ValueTuple<string, decimal, decimal>(
                    x.Id,
                    Math.Round((decimal)x.Number / 8),
                    Math.Round((decimal)x.Number / 2, MidpointRounding.AwayFromZero)
                ))
        );
    }

    [Fact]
    public void TakesTheSignOfNumbers()
    {
        Comparison.AssertSameElements(db =>
            Rows.PresentValues(db)
                .Select(x => new ValueTuple<string, int, int, int, int>(
                    x.Id,
                    Math.Sign(x.Number),
                    Math.Sign(x.Big),
                    int.Sign(x.Number),
                    long.Sign(x.Big)
                ))
        );
        Comparison.AssertSameElements(db =>
            Rows.PresentExtras(db)
                .Select(x => new ValueTuple<string, int, int>(
                    x.Id,
                    Math.Sign(x.Measure - 5),
                    Math.Sign((decimal)x.Measure - 5)
                ))
        );
    }

    [Fact]
    public void RaisesNumbersToPowers()
    {
        Comparison.AssertSameElements(db =>
            Rows.PresentExtras(db)
                .Where(x => x.Measure < 100)
                .Select(x => new ValueTuple<string, double, double, double>(
                    x.Id,
                    Math.Round(Math.Pow(x.Measure, 2), 9),
                    Math.Round(Math.Pow(x.Measure, 0.5), 9),
                    Math.Round(Math.Pow(x.Measure, -2), 9)
                ))
        );
        Comparison.AssertSameElements(db =>
            Rows.PresentValues(db)
                .Select(x => new ValueTuple<string, double, double>(
                    x.Id,
                    Math.Pow(x.Number, 2),
                    Math.Pow(x.Small, 3)
                ))
        );
    }

    [Fact]
    public void TakesExponentsLogarithmsAndSquareRoots()
    {
        Comparison.AssertSameElements(db =>
            Rows.PresentExtras(db)
                .Where(x => x.Measure < 100)
                .Select(x => new ValueTuple<string, double, double>(
                    x.Id,
                    Math.Round(Math.Exp(x.Measure / 10), 9),
                    Math.Round(Math.Exp(-x.Measure), 9)
                ))
        );
        Comparison.AssertSameElements(db =>
            Rows.PresentExtras(db)
                .Select(x => new ValueTuple<string, double, double, double>(
                    x.Id,
                    Math.Round(Math.Log10(x.Measure), 9),
                    Math.Round(Math.Log(x.Measure), 9),
                    Math.Sqrt(x.Measure)
                ))
        );
    }

    [Fact]
    public void ClampsNumbers()
    {
        Comparison.AssertSameElements(db =>
            Rows.PresentValues(db)
                .Select(x => new ValueTuple<string, int, long, int, long>(
                    x.Id,
                    Math.Clamp(x.Number, -5, 5),
                    Math.Clamp(x.Big, -5L, 5L),
                    int.Clamp(x.Number, -5, 5),
                    Math.Clamp(x.Number, x.Big < 0 ? x.Big : 0, x.Small)
                ))
        );
        Comparison.AssertSameElements(db =>
            Rows.PresentExtras(db)
                .Select(x => new ValueTuple<string, double>(
                    x.Id,
                    Math.Clamp(x.Measure, 3.5, 7.5)
                ))
        );
    }

    [Fact]
    public void TakesTheLargerAndTheSmallerOfTwoNumbers()
    {
        Comparison.AssertSameElements(db =>
            Rows.PresentValues(db)
                .Select(x => new ValueTuple<string, long, long, int, int>(
                    x.Id,
                    Math.Max(x.Big, x.Number),
                    Math.Min(x.Big, x.Number),
                    Math.Max(x.Number, x.Small),
                    int.Min(x.Number, 3)
                ))
        );
        Comparison.AssertSameElements(db =>
            Rows.PresentValues(db)
                .Select(x => new ValueTuple<string, decimal, decimal, ulong, uint>(
                    x.Id,
                    Math.Max(x.Number, 1.5m),
                    Math.Min(x.Number, 1.5m),
                    Math.Max(x.Huge, 5UL),
                    Math.Min(x.Unsigned, 5U)
                ))
        );
        Comparison.AssertSameElements(db =>
            Rows.PresentExtras(db)
                .Select(x => new ValueTuple<string, double, double>(
                    x.Id,
                    Math.Max(x.Measure, 5.5),
                    Math.Min(x.Measure, x.Ratio)
                ))
        );
    }

    [Fact]
    public void MultipliesIntegersIntoALong()
    {
        Comparison.AssertSameElements(db =>
            Rows.PresentValues(db)
                .Select(x => new ValueTuple<string, long>(
                    x.Id,
                    Math.BigMul(x.Number, x.Number)
                ))
        );
    }

    [Fact]
    public void TakesAbsoluteValues()
    {
        Comparison.AssertSameElements(db =>
            Rows.PresentValues(db)
                .Where(x => x.Number > -100)
                .Select(x => new ValueTuple<string, int, long, double, decimal>(
                    x.Id,
                    Math.Abs(x.Number),
                    long.Abs(x.Big),
                    Math.Abs(x.Number - 0.5),
                    Math.Abs(x.Number - 0.5m)
                ))
        );
    }

    [Fact]
    public void FailsOnTheAbsoluteValueOfTheSmallestInteger()
    {
        Enumeration.AssertFails<OverflowException, PostgresException>(db =>
            Rows.PresentValues(db).Select(x => Math.Abs(x.Number))
        );
    }

    [Fact]
    public void TestsDoublesForNaNAndInfinity()
    {
        Comparison.AssertSameElements(db =>
            Rows.PresentExtras(db)
                .Select(x => new ValueTuple<string, bool, bool, bool>(
                    x.Id,
                    double.IsNaN(x.Measure),
                    double.IsInfinity(x.Measure),
                    double.IsFinite(x.Measure)
                ))
        );
        Comparison.AssertSameElements(db =>
            Rows.PresentExtras(db)
                .Select(x => new ValueTuple<string, bool, bool, bool>(
                    x.Id,
                    double.IsNaN(x.Measure * double.NaN),
                    double.IsInfinity(x.Measure * double.PositiveInfinity),
                    double.IsFinite(x.Measure * double.NegativeInfinity)
                ))
        );
    }

    [Fact]
    public void ComparesNaNAsUnequalToItselfAndEqualByEquals()
    {
        Comparison.AssertSameElements(db =>
            Rows.PresentExtras(db)
                .Select(x => new ValueTuple<string, bool, bool, bool>(
                    x.Id,
                    x.Measure * double.NaN == x.Measure * double.NaN,
                    (x.Measure * double.NaN).Equals(x.Measure * double.NaN),
                    x.Measure * double.NaN != x.Measure
                ))
        );
        Comparison.AssertSameElements(db =>
            Rows.PresentExtras(db)
                .Select(x => new ValueTuple<string, bool, bool, bool>(
                    x.Id,
                    x.Measure * double.NaN > x.Measure,
                    x.Measure * double.NaN < x.Measure,
                    !(x.Measure * double.NaN <= x.Measure)
                ))
        );
    }

    [Fact]
    public void CombinesTheBitsOfIntegers()
    {
        Comparison.AssertSameElements(db =>
            Rows.PresentValues(db)
                .Select(x => new ValueTuple<string, int, int, int, int>(
                    x.Id,
                    x.Number & 6,
                    x.Number | 6,
                    x.Number ^ 6,
                    ~x.Number
                ))
        );
        Comparison.AssertSameElements(db =>
            Rows.PresentValues(db)
                .Select(x => new ValueTuple<string, long, long, long, long>(
                    x.Id,
                    x.Big & 6,
                    x.Big | 6,
                    x.Big ^ x.Number,
                    ~x.Big
                ))
        );
    }

    [Fact]
    public void ShiftsTheBitsOfIntegers()
    {
        Comparison.AssertSameElements(db =>
            Rows.PresentValues(db)
                .Select(x => new ValueTuple<string, int, int, int, int>(
                    x.Id,
                    x.Number << 3,
                    x.Number >> 1,
                    x.Number << 33,
                    x.Number >> 33
                ))
        );
        Comparison.AssertSameElements(db =>
            Rows.PresentValues(db)
                .Select(x => new ValueTuple<string, long, long, long, long>(
                    x.Id,
                    x.Big << 3,
                    x.Big >> 63,
                    x.Big << 64,
                    x.Big << 65
                ))
        );
    }

    [Fact]
    public void ShiftsTheBitsOfIntegersByNegativeAndStoredCounts()
    {
        Comparison.AssertSameElements(db =>
            Rows.PresentValues(db)
                .Select(x => new ValueTuple<string, int, int, int, int>(
                    x.Id,
                    x.Number << -1,
                    x.Number >> -1,
                    1 << x.Small,
                    x.Number >> x.Small
                ))
        );
        Comparison.AssertSameElements(db =>
            Rows.PresentValues(db)
                .Select(x => new ValueTuple<string, long>(x.Id, x.Big << x.Number))
        );
    }

    [Fact]
    public void CombinesTheBitsOfShortAndOfUnsignedIntegers()
    {
        Comparison.AssertSameElements(db =>
            Rows.PresentValues(db)
                .Select(x => new ValueTuple<string, int, int, int, int>(
                    x.Id,
                    x.Small & 6,
                    x.Small << 1,
                    ~x.Small,
                    x.Small >> 1
                ))
        );
        Comparison.AssertSameElements(db =>
            Rows.PresentValues(db)
                .Select(x => new ValueTuple<string, uint, uint, uint, uint>(
                    x.Id,
                    x.Unsigned & 6,
                    x.Unsigned | 6,
                    x.Unsigned ^ 6,
                    x.Unsigned >> 31
                ))
        );
    }

    [Fact]
    public void CombinesBooleansWithoutShortCircuit()
    {
        Comparison.AssertSameElements(db =>
            Rows.Values(db)
                .Select(x => new ValueTuple<string, bool?, bool?, bool?, bool?>(
                    x.Id,
                    x.Flag & (x.Number > 0),
                    x.Flag | (x.Number > 0),
                    x.Flag ^ (x.Number > 0),
                    !x.Flag
                ))
        );
        Comparison.AssertSameElements(db =>
            Rows.PresentValues(db)
                .Select(x => new ValueTuple<string, bool, bool, bool>(
                    x.Id,
                    x.Flag & (x.Number > 0),
                    x.Flag | (x.Number > 0),
                    x.Flag ^ (x.Number > 0)
                ))
        );
    }

    [Fact]
    public void DividesAndWidensUnsignedIntegers()
    {
        Comparison.AssertSameElements(db =>
            Rows.PresentValues(db)
                .Select(x => new ValueTuple<string, uint, uint, long, long>(
                    x.Id,
                    x.Unsigned / 2,
                    x.Unsigned % 3,
                    x.Unsigned + x.Number,
                    -x.Unsigned
                ))
        );
        Comparison.AssertSameElements(db =>
            Rows.PresentValues(db)
                .Select(x => new ValueTuple<string, double, long, decimal>(
                    x.Id,
                    x.Unsigned,
                    x.Unsigned,
                    x.Unsigned
                ))
        );
    }

    [Fact]
    public void ComparesAndWidensUnsignedLongs()
    {
        Comparison.AssertSameElements(db =>
            Rows.PresentValues(db)
                .Select(x => new ValueTuple<string, bool, bool, double, decimal>(
                    x.Id,
                    x.Huge > 9223372036854775807UL,
                    x.Huge == ulong.MaxValue,
                    x.Huge,
                    x.Huge
                ))
        );
        Comparison.AssertSameElements(db =>
            Rows.PresentValues(db)
                .Select(x => new ValueTuple<string, ulong>(x.Id, x.Huge % 3))
        );
    }

    [Fact]
    public void ConvertsNumbersWithFractionsTowardsZero()
    {
        Comparison.AssertSameElements(db =>
            Rows.PresentExtras(db)
                .Select(x => new ValueTuple<string, long, long, long>(
                    x.Id,
                    (long)(x.Measure - 5.5),
                    (long)(x.Measure * 1.5),
                    (long)(x.Ratio * 1.5f)
                ))
        );
        Comparison.AssertSameElements(db =>
            Rows.PresentExtras(db)
                .Where(x => x.Measure < 100)
                .Select(x => new ValueTuple<string, int, int>(
                    x.Id,
                    (int)(x.Measure - 5.5),
                    (int)(x.Measure * 1.5)
                ))
        );
        Comparison.AssertSameElements(db =>
            Rows.PresentValues(db)
                .Select(x => new ValueTuple<string, int, long>(
                    x.Id,
                    (int)((decimal)x.Number / 2),
                    (long)((decimal)x.Number / 2)
                ))
        );
    }

    [Fact]
    public void ConvertsBetweenIntegersAndFloatingNumbers()
    {
        Comparison.AssertSameElements(db =>
            Rows.PresentValues(db)
                .Select(x => new ValueTuple<string, double, float, double, ulong>(
                    x.Id,
                    x.Big,
                    x.Big,
                    (double)((decimal)x.Number / 3),
                    (ulong)x.Big
                ))
        );
        Comparison.AssertSameElements(db =>
            Rows.PresentExtras(db)
                .Select(x => new ValueTuple<string, float, double>(
                    x.Id,
                    (float)x.Measure,
                    x.Ratio
                ))
        );
    }

    [Fact]
    public void ComputesWithFloats()
    {
        Comparison.AssertSameElements(db =>
            Rows.PresentExtras(db)
                .Select(x => new ValueTuple<string, float, float, double, bool, bool>(
                    x.Id,
                    x.Ratio * 3,
                    x.Ratio / 3,
                    x.Ratio * 3.0,
                    x.Ratio == x.Measure,
                    x.Ratio == 0.1f
                ))
        );
        Comparison.AssertSameElements(db =>
            Rows.PresentExtras(db)
                .GroupBy(x => x.Id.Length)
                .Select(x => new ValueTuple<int, float, float, float>(
                    x.Key,
                    x.Sum(y => y.Ratio),
                    x.Average(y => y.Ratio),
                    x.Max(y => y.Ratio)
                ))
        );
    }

    [Fact]
    public void WritesNumbersAndGuidsAsText()
    {
        Comparison.AssertSameElements(db =>
            Rows.PresentValues(db)
                .Select(x => new ValueTuple<string, string, string, string>(
                    x.Id,
                    x.Number.ToString(),
                    x.Big.ToString(),
                    x.Code.ToString()
                ))
        );
        Comparison.AssertSameElements(db =>
            Rows.PresentValues(db)
                .Select(x => new ValueTuple<string, string, string>(
                    x.Id,
                    ((decimal)x.Number).ToString(),
                    (x.Number * 1.50m).ToString()
                ))
        );
        Comparison.AssertSameElements(db =>
            Rows.PresentExtras(db)
                .Where(x => x.Measure < 100)
                .Select(x => new ValueTuple<string, string>(
                    x.Id,
                    (x.Measure / 4).ToString()
                ))
        );
    }

    [Fact]
    public void SubstitutesDefaultsForMissingValues()
    {
        Comparison.AssertSameElements(db =>
            Rows.Values(db)
                .Select(x => new ValueTuple<string, int, int, bool, long>(
                    x.Id,
                    x.Number.GetValueOrDefault(),
                    x.Number.GetValueOrDefault(5),
                    x.Flag.GetValueOrDefault(),
                    x.Big.GetValueOrDefault(-1)
                ))
        );
        Comparison.AssertSameElements(db =>
            Rows.Values(db)
                .Select(x => new ValueTuple<string, Guid, DateTime, uint, ulong>(
                    x.Id,
                    x.Code.GetValueOrDefault(),
                    x.Moment.GetValueOrDefault(),
                    x.Unsigned.GetValueOrDefault(),
                    x.Huge.GetValueOrDefault(7)
                ))
        );
    }

    [Fact]
    public void ReadsWhetherAValueIsPresent()
    {
        Comparison.AssertSameElements(db =>
            Rows.Values(db)
                .Select(x => new ValueTuple<string, bool, int>(
                    x.Id,
                    x.Number.HasValue,
#pragma warning disable IDE0030 // HasValue and Value are the tree tested.
                    x.Number.HasValue ? x.Number.Value : -7
#pragma warning restore IDE0030
                ))
        );
    }

    [Fact]
    public void FailsOnTheValueOfAMissingValue()
    {
        Enumeration.AssertFails<InvalidOperationException, InvalidOperationException>(
            db => Rows.Values(db).Select(x => x.Number!.Value)
        );
    }

    [Fact]
    public void ComparesValuesOfOneTypeByEquals()
    {
        Comparison.AssertSameElements(db =>
            Rows.PresentValues(db)
                .Select(x => new ValueTuple<string, bool, bool, bool, bool>(
                    x.Id,
                    x.Code.Equals(Guid.Empty),
                    x.Flag.Equals(true),
                    x.Number.Equals(0),
                    x.Big.Equals(x.Number)
                ))
        );
        Comparison.AssertSameElements(db =>
            Rows.Values(db)
                .Select(x => new ValueTuple<string, bool, bool, bool>(
                    x.Id,
                    x.Number.Equals(x.Number),
                    x.Number.Equals(null),
                    x.Text.Equals("plain")
                ))
        );
    }

    [Fact]
    public void TestsTheFlagsOfEnums()
    {
        Comparison.AssertSameElements(db =>
            Rows.PresentValues(db)
                .Select(x => new ValueTuple<string, bool, bool, bool, bool>(
                    x.Id,
                    ((FileAccess)x.Number).HasFlag(FileAccess.Read),
                    ((FileAccess)x.Number).HasFlag(FileAccess.ReadWrite),
                    ((FileAccess)x.Number).HasFlag((FileAccess)0),
                    ((FileAccess)x.Number).HasFlag((FileAccess)(int)x.Small)
                ))
        );
    }

    [Fact]
    public void ComparesGuids()
    {
        Guid last = new Guid("ffffffff-ffff-ffff-ffff-ffffffffffff");

        Comparison.AssertSameElements(db =>
            Rows.PresentValues(db)
                .Select(x => new ValueTuple<string, bool, bool, string>(
                    x.Id,
                    x.Code == Guid.Empty,
                    x.Code != last,
                    x.Code.ToString().ToUpperInvariant()
                ))
        );
    }

    [Fact]
    public void CreatesAGuidForEveryRow()
    {
        Comparison.AssertSameValue(db =>
            Rows.PresentValues(db).Select(x => Guid.NewGuid()).Distinct().Count()
        );
        Comparison.AssertSameElements(db =>
            Rows.PresentValues(db).Where(x => Guid.NewGuid() != x.Code).Select(x => x.Id)
        );
    }

    [Fact]
    public void RefusesTheFunctionsPostgreSqlComputesOtherwise()
    {
        Enumeration.AssertNotSupported(db =>
            Rows.PresentExtras(db).Select(x => Math.Sin(x.Measure))
        );
        Enumeration.AssertNotSupported(db =>
            Rows.PresentExtras(db).Select(x => Math.Log(x.Measure, 2))
        );
        Enumeration.AssertNotSupported(db =>
            Rows.PresentExtras(db).Select(x => Math.Log2(x.Measure))
        );
        Enumeration.AssertNotSupported(db =>
            Rows.PresentExtras(db).Select(x => Math.Cbrt(x.Measure))
        );
        Enumeration.AssertNotSupported(db =>
            Rows.PresentExtras(db)
                .Select(x => Math.Round(x.Measure - 5.5, MidpointRounding.ToZero))
        );
    }

    [Fact]
    public void RefusesTheFunctionsOfFloats()
    {
        Enumeration.AssertNotSupported(db =>
            Rows.PresentExtras(db).Select(x => MathF.Floor(x.Ratio))
        );
        Enumeration.AssertNotSupported(db =>
            Rows.PresentExtras(db).Select(x => float.IsNaN(x.Ratio))
        );
        Enumeration.AssertNotSupported(db =>
            Rows.PresentExtras(db).Select(x => double.IsPositiveInfinity(x.Measure))
        );
    }

    [Fact]
    public void RefusesTheConversionsThatWrap()
    {
        Enumeration.AssertNotSupported(db =>
            Rows.PresentValues(db).Select(x => (uint)x.Number)
        );
        Enumeration.AssertNotSupported(db =>
            Rows.PresentValues(db).Select(x => (ushort)x.Number)
        );
        Enumeration.AssertNotSupported(db =>
            Rows.PresentValues(db).Select(x => (byte)x.Small)
        );
        Enumeration.AssertNotSupported(db =>
            Rows.PresentValues(db).Select(x => (char)(x.Small + 65))
        );
    }

    [Fact]
    public void RefusesTheTextOfNumbersPostgreSqlWritesDifferently()
    {
        Enumeration.AssertNotSupported(db =>
            Rows.PresentValues(db).Select(x => x.Small.ToString())
        );
        Enumeration.AssertNotSupported(db =>
            Rows.PresentValues(db).Select(x => x.Huge.ToString())
        );
        Enumeration.AssertNotSupported(db =>
            Rows.PresentValues(db).Select(x => x.Flag.ToString())
        );
        Enumeration.AssertNotSupported(db =>
            Rows.PresentExtras(db).Select(x => x.Ratio.ToString())
        );
        Enumeration.AssertNotSupported(db =>
            Rows.Values(db).Select(x => x.Number.ToString())
        );
        Enumeration.AssertNotSupported(db =>
            Rows.PresentValues(db).Select(x => x.Code.ToString("N"))
        );
    }

    [Fact(
        Skip = "#121 (translator #167): the arithmetic of a uint is computed in "
            + "a bigint, which does not wrap at 32 bits."
    )]
    public void WrapsTheArithmeticOfUnsignedIntegers()
    {
        Comparison.AssertSameElements(db =>
            Rows.PresentValues(db)
                .Select(x => new ValueTuple<string, uint, uint, uint>(
                    x.Id,
                    x.Unsigned + 1,
                    x.Unsigned - 1,
                    x.Unsigned * 2
                ))
        );
    }

    [Fact(
        Skip = "#121 (translator #167): the arithmetic of a uint is computed in "
            + "a bigint, which does not wrap at 32 bits, so a filter keeps other "
            + "rows."
    )]
    public void FiltersByTheWrappedArithmeticOfUnsignedIntegers()
    {
        Comparison.AssertSameElements(db =>
            Rows.PresentValues(db).Where(x => x.Unsigned - 1 > 5).Select(x => x.Id)
        );
        Comparison.AssertSameElements(db =>
            Rows.PresentValues(db).Where(x => x.Unsigned + 1 == 0).Select(x => x.Id)
        );
    }

    [Fact(
        Skip = "#121 (translator #167): the complement and the left shift of a "
            + "uint are computed in a bigint, which keeps the bits above the 32nd."
    )]
    public void ComplementsAndShiftsUnsignedIntegersIn32Bits()
    {
        Comparison.AssertSameElements(db =>
            Rows.PresentValues(db)
                .Select(x => new ValueTuple<string, uint, uint, uint>(
                    x.Id,
                    ~x.Unsigned,
                    x.Unsigned << 1,
                    x.Unsigned >> 1
                ))
        );
    }

    [Fact(
        Skip = "#121 (translator #167): the arithmetic of a ulong is computed in "
            + "a numeric, which does not wrap at 64 bits."
    )]
    public void WrapsTheArithmeticOfUnsignedLongs()
    {
        Comparison.AssertSameElements(db =>
            Rows.PresentValues(db)
                .Select(x => new ValueTuple<string, ulong, ulong>(
                    x.Id,
                    x.Huge + 1,
                    x.Huge - 1
                ))
        );
    }

    [Fact(
        Skip = "#121 (translator #167): the division of a ulong is the division "
            + "of a numeric, which keeps the fraction: 7 / 2 is 3.5."
    )]
    public void DividesUnsignedLongsWithoutAFraction()
    {
        Comparison.AssertSameElements(db =>
            Rows.PresentValues(db)
                .Select(x => new ValueTuple<string, ulong>(x.Id, x.Huge / 2))
        );
        Comparison.AssertSameElements(db =>
            Rows.PresentValues(db).Where(x => x.Huge / 2 == 3).Select(x => x.Id)
        );
    }

    [Fact(
        Skip = "#121 (translator #167): the bitwise operators and the shifts of "
            + "a ulong are written for a numeric, which has none (42883)."
    )]
    public void CombinesTheBitsOfUnsignedLongs()
    {
        Comparison.AssertSameElements(db =>
            Rows.PresentValues(db)
                .Select(x => new ValueTuple<string, ulong, ulong, ulong>(
                    x.Id,
                    x.Huge & 6,
                    x.Huge | 6,
                    x.Huge ^ 6
                ))
        );
        Comparison.AssertSameElements(db =>
            Rows.PresentValues(db)
                .Select(x => new ValueTuple<string, ulong, ulong, ulong>(
                    x.Id,
                    ~x.Huge,
                    x.Huge >> 1,
                    x.Huge << 1
                ))
        );
    }

    [Fact(
        Skip = "#121 (translator #167): Math.Min of a number and NaN is LEAST, "
            + "which orders NaN above every number and returns the number."
    )]
    public void TakesNaNAsTheSmallerOfANumberAndNaN()
    {
        Comparison.AssertSameElements(db =>
            Rows.PresentExtras(db)
                .Select(x => new ValueTuple<string, double, double>(
                    x.Id,
                    Math.Min(x.Measure, double.NaN),
                    Math.Max(x.Measure, double.NaN)
                ))
        );
    }

    [Fact(
        Skip = "#121 (translator #167): GREATEST and LEAST take the zeros of "
            + "either sign for equal and return the first, where Math.Max returns "
            + "the positive and Math.Min the negative one."
    )]
    public void TakesThePositiveZeroAsTheLargerOfTheZeros()
    {
        Comparison.AssertSameElements(db =>
            Rows.PresentExtras(db)
                .Select(x => new ValueTuple<string, double, double>(
                    x.Id,
                    Math.Max(x.Measure * -0.0, x.Measure * 0.0),
                    Math.Min(x.Measure * 0.0, x.Measure * -0.0)
                ))
        );
    }

    [Fact(
        Skip = "#121 (translator #167): Equals of values of different types is "
            + "written as =, which is true for equal numbers and fails for a number "
            + "and a boolean (42883), where Equals is false."
    )]
    public void ComparesValuesOfDifferentTypesAsUnequal()
    {
        Comparison.AssertSameElements(db =>
            Rows.PresentValues(db)
                .Select(x => new ValueTuple<string, bool, bool>(
                    x.Id,
                    x.Big.Equals((object)x.Number),
                    Equals(x.Big, x.Number)
                ))
        );
        Comparison.AssertSameElements(db =>
            Rows.Values(db)
                .Select(x => new ValueTuple<string, bool>(x.Id, Equals(x.Number, x.Flag)))
        );
    }

    [Fact(
        Skip = "#121 (translator #167): a Guid.NewGuid() projected once and read "
            + "twice is written twice, GEN_RANDOM_UUID() = GEN_RANDOM_UUID()."
    )]
    public void ReadsACreatedGuidTwiceAsTheSameGuid()
    {
        Comparison.AssertSameElements(db =>
            Rows.PresentValues(db)
                .Select(x => new ValueTuple<string, Guid>(x.Id, Guid.NewGuid()))
#pragma warning disable CS1718 // The value read twice is the tree tested.
                .Select(x => new ValueTuple<string, bool>(x.Item1, x.Item2 == x.Item2))
#pragma warning restore CS1718
        );
    }

    [Fact(
        Skip = "#121 (translator #167): Math.Clamp between bounds that are "
            + "inverted is LEAST(GREATEST(...)), which returns the upper bound "
            + "where Math.Clamp throws ArgumentException."
    )]
    public void FailsOnAClampBetweenInvertedBounds()
    {
        Enumeration.AssertFails<ArgumentException, PostgresException>(db =>
            Rows.PresentValues(db).Select(x => Math.Clamp(x.Number, 5, x.Small))
        );
    }

    [Fact(
        Skip = "#121 (translator #167): a double converted to a decimal is cast "
            + "to numeric from its 15 significant digits, where .NET 11 converts "
            + "the exact value of the double."
    )]
    public void ConvertsDoublesToDecimalsAsDotNetDoes()
    {
        Comparison.AssertSameElements(db =>
            Rows.PresentExtras(db)
                .Select(x => new ValueTuple<string, decimal, decimal>(
                    x.Id,
                    (decimal)x.Measure,
                    (decimal)(x.Measure / 3)
                ))
        );
    }
}
