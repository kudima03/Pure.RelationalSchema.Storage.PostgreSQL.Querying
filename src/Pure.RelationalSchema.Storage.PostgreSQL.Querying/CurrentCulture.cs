using System.Globalization;

namespace Pure.RelationalSchema.Storage.PostgreSQL.Querying;

/// <summary>
/// The culture a parse given no provider reads with, that of the thread that runs
/// the query: whether it reads the text a cell writes, which is invariant, as the
/// invariant culture does, so that the parse is the value of the column. It is
/// asked for a text of the type with a sign, a point, an exponent, a day past the
/// twelfth and a fraction of a second, which the cultures that differ read as
/// another value or reject.
/// </summary>
internal sealed record CurrentCulture
{
    private const string Moment = "12/31/2024 13:04:05.5";

    private const string Day = "12/31/2024";

    private const string Time = "13:04:05.5";

    private static readonly string[] Numbers = ["-1.5", "1E+20"];

    private readonly CultureInfo _culture;

    public CurrentCulture()
        : this(CultureInfo.CurrentCulture) { }

    public CurrentCulture(CultureInfo culture)
    {
        _culture = culture;
    }

    public bool ReadsAsInvariant(Type parsed)
    {
        CultureInfo current = _culture;
        CultureInfo invariant = CultureInfo.InvariantCulture;
        try
        {
            return parsed == typeof(bool)
                || parsed == typeof(Guid)
                || (
                    parsed == typeof(DateTime)
                        ? DateTime.Parse(Moment, current)
                            == DateTime.Parse(Moment, invariant)
                    : parsed == typeof(DateOnly)
                        ? DateOnly.Parse(Day, current) == DateOnly.Parse(Day, invariant)
                    : parsed == typeof(TimeOnly)
                        ? TimeOnly.Parse(Time, current)
                            == TimeOnly.Parse(Time, invariant)
                    : parsed == typeof(double) || parsed == typeof(decimal)
                        ? Numbers.All(x =>
                            double.Parse(x, current) == double.Parse(x, invariant)
                        )
                    : long.Parse("-1", current) == -1
                );
        }
        catch (FormatException)
        {
            return false;
        }
    }
}
