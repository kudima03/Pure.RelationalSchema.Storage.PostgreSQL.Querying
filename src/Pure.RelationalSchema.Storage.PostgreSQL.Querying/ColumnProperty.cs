using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Linq.Expressions;
using System.Reflection;
using System.Text;
using Pure.Primitives.String.Operations;
using Pure.RelationalSchema.Abstractions.Column;
using Pure.RelationalSchema.HashCodes;

namespace Pure.RelationalSchema.Storage.PostgreSQL.Querying;

/// <summary>
/// The property of a generated entity type that stands for a column in the
/// expression tree handed to the translator. Its type is nullable, as any column may
/// hold NULL, which the cell text gives as empty text.
/// </summary>
internal sealed record ColumnProperty
{
    private static readonly MethodInfo Concat = typeof(string).GetMethod(
        nameof(string.Concat),
        [typeof(string), typeof(string)]
    )!;

    private static readonly MethodInfo Replace = typeof(string).GetMethod(
        nameof(string.Replace),
        [typeof(string), typeof(string)]
    )!;

    private static readonly MethodInfo TrimEnd = typeof(string).GetMethod(
        nameof(string.TrimEnd),
        [typeof(char)]
    )!;

    private static readonly MethodInfo Magnitude = typeof(Math).GetMethod(
        nameof(Math.Abs),
        [typeof(double)]
    )!;

    private static readonly MethodInfo Numeric = typeof(decimal).GetMethod(
        nameof(decimal.Parse),
        [typeof(string), typeof(NumberStyles), typeof(IFormatProvider)]
    )!;

    private static readonly MethodInfo Decoded = typeof(Encoding).GetMethod(
        nameof(Encoding.GetString),
        [typeof(byte[])]
    )!;

    private static readonly ConstantExpression Utf8 = Expression.Constant(Encoding.UTF8);

    private static readonly Dictionary<Type, MethodInfo> ToStrings = new()
    {
        [typeof(int)] = typeof(int).GetMethod(nameof(ToString), Type.EmptyTypes)!,
        [typeof(long)] = typeof(long).GetMethod(nameof(ToString), Type.EmptyTypes)!,
        [typeof(decimal)] = typeof(decimal).GetMethod(nameof(ToString), Type.EmptyTypes)!,
        [typeof(double)] = typeof(double).GetMethod(nameof(ToString), Type.EmptyTypes)!,
        [typeof(Guid)] = typeof(Guid).GetMethod(nameof(ToString), Type.EmptyTypes)!,
    };

    private static readonly ConstantExpression Empty = Expression.Constant(string.Empty);

    private static readonly Dictionary<Type, Type> Numbers = new()
    {
        [typeof(int)] = typeof(int?),
        [typeof(long)] = typeof(long?),
        [typeof(decimal)] = typeof(decimal?),
        [typeof(double)] = typeof(double?),
        [typeof(ushort)] = typeof(ushort?),
        [typeof(uint)] = typeof(uint?),
        [typeof(ulong)] = typeof(ulong?),
    };

    private static readonly HashSet<Type> Unsigned = [typeof(ushort), typeof(uint)];

    private readonly IColumn _column;

    public ColumnProperty(IColumn column)
    {
        _column = column;
    }

    public string Name => new HexString(new ColumnHash(_column)).TextValue;

    public string ColumnName =>
        new TrimmedHash(new HexString(new ColumnHash(_column))).TextValue;

    /// <summary>
    /// The property type of the column, nullable as any column may hold NULL. A
    /// <c>float</c> column is a double to the translator, which writes no float as
    /// text; the SQL casts the real column itself. A <c>determined_hash</c> column
    /// is a <c>byte[]</c>, a <c>bytea</c> whose bytes its text decodes as UTF-8. A
    /// column of a type the translator does not map is text, whose cells cannot be
    /// translated.
    /// </summary>
    public Type Type =>
        TypeName switch
        {
            "bool" => typeof(bool?),
            "int" => typeof(int?),
            "long" => typeof(long?),
            "ushort" => typeof(ushort?),
            "uint" => typeof(uint?),
            "ulong" => typeof(ulong?),
            "uuid" => typeof(Guid?),
            "datetime" => typeof(DateTime?),
            "date" => typeof(DateOnly?),
            "time" => typeof(TimeOnly?),
            "double" or "float" => typeof(double?),
            "determined_hash" => typeof(byte[]),
            _ => typeof(string),
        };

    private string TypeName => _column.Type.Name.TextValue;

    /// <summary>
    /// The value of the column read as the type its cell text is parsed to: the
    /// property itself for a nullable read, or its value (see <see cref="Value"/>,
    /// never NULL to the translator) converted to the parsed type for a bare one;
    /// null when the type is not the column's or a wider number. A <c>double</c> or
    /// <c>float</c> column is not read so: the text PostgreSQL writes for it is the
    /// shortest that reads back, which a numeric cast does not give, and a text
    /// column has no parse.
    /// </summary>
    public Expression? Typed(Expression property, Type parsed, bool nullable)
    {
        Type? column = Nullable.GetUnderlyingType(Type);
        if (
            column is null
            || TypeName == "float"
            || (TypeName == "double" && parsed != typeof(double))
            || !(column == parsed || IsWider(column, parsed))
        )
        {
            return null;
        }
        if (nullable)
        {
            return column == parsed
                ? property
                : Expression.Convert(property, Numbers[parsed]);
        }
        UnaryExpression value = Value(property);
        return column == parsed ? value : Expression.Convert(value, parsed);
    }

    /// <summary>
    /// Whether number styles read every text of the column, so that a parse with
    /// them is the value of the column: the text of a <c>double</c> may hold a
    /// point and an exponent, which the styles must allow.
    /// </summary>
    public bool IsReadWith(NumberStyles styles)
    {
        NumberStyles floating =
            NumberStyles.AllowDecimalPoint | NumberStyles.AllowExponent;
        return TypeName != "double" || (styles & floating) == floating;
    }

    /// <summary>
    /// Whether a number column is read as another number type by a conversion the
    /// translator writes: not to a <c>ushort</c> or a <c>uint</c>, which wraps in
    /// C# where a cast to the wider PostgreSQL type does not, and to a
    /// <c>ulong</c> only from an unsigned column, whose values it holds. Any other
    /// parse stays a parse of the text.
    /// </summary>
    private static bool IsWider(Type column, Type parsed)
    {
        return Numbers.ContainsKey(column)
            && Numbers.ContainsKey(parsed)
            && !Unsigned.Contains(parsed)
            && (parsed != typeof(ulong) || Unsigned.Contains(column));
    }

    /// <summary>
    /// The cell text of the column, as the rows read it, built from the property
    /// so that the translator renders it in SQL: empty text for NULL, otherwise the
    /// invariant text of the value, or the bytes of a <c>determined_hash</c> decoded
    /// as UTF-8 text (<c>CONVERT_FROM(..., 'UTF8')</c>).
    /// </summary>
    /// <exception cref="NotSupportedException">
    /// The cells of the column's type cannot be translated.
    /// </exception>
    public Expression Text(Expression property)
    {
        return TypeName switch
        {
            "string" => Expression.Coalesce(property, Empty),
            "determined_hash" => Expression.Coalesce(
                Expression.Call(Utf8, Decoded, property),
                Empty
            ),
            "bool" => Guarded(
                property,
                Expression.Condition(
                    Value(property),
                    Expression.Constant(bool.TrueString),
                    Expression.Constant(bool.FalseString)
                )
            ),
            "int" or "long" or "uuid" => Expression.Coalesce(
                Stringified(Value(property)),
                Empty
            ),
            "ushort" => Expression.Coalesce(Stringified<int>(Value(property)), Empty),
            "uint" => Expression.Coalesce(Stringified<long>(Value(property)), Empty),
            "ulong" => Expression.Coalesce(
                Stringified<decimal>(Value(property)),
                Empty
            ),
            "datetime" => Guarded(property, DateTimeText(Value(property))),
            "date" => Guarded(property, DateText(Value(property))),
            "time" => Guarded(property, TimeText(Value(property))),
            "double" => Expression.Coalesce(Floating(Value(property), 1e15, 1e17), Empty),
            "float" => Expression.Coalesce(Floating(Value(property), 1e6, 1e9), Empty),
            _ => throw new NotSupportedException(
                $"The cells of the column '{_column.Name.TextValue}' of type "
                    + $"'{TypeName}' cannot be translated to SQL."
            ),
        };
    }

    /// <summary>
    /// The text of the value of a nullable property when it has one, otherwise
    /// empty text.
    /// </summary>
    private static ConditionalExpression Guarded(Expression property, Expression text)
    {
        return Expression.Condition(
            Expression.NotEqual(property, Expression.Constant(null, property.Type)),
            text,
            Empty
        );
    }

    /// <summary>
    /// The value of a nullable property, which the translator reads as the column.
    /// </summary>
    private static UnaryExpression Value(Expression property)
    {
        return Expression.Convert(property, Nullable.GetUnderlyingType(property.Type)!);
    }

    private static MethodCallExpression Stringified(Expression value)
    {
        return Expression.Call(value, ToStrings[value.Type]);
    }

    /// <summary>
    /// The text of an unsigned number, written as the signed number that holds its
    /// values, as the translator writes the text of no unsigned one.
    /// </summary>
    private static MethodCallExpression Stringified<T>(Expression value)
    {
        return Stringified(Expression.Convert(value, typeof(T)));
    }

    /// <summary>
    /// The invariant general format of a date and time, <c>MM/dd/yyyy HH:mm:ss</c>,
    /// and the fraction of its second when it has one (see <see cref="Fraction"/>),
    /// from its parts, as the translator renders no formatting of dates.
    /// </summary>
    private static Expression DateTimeText(Expression moment)
    {
        return Joined(
            Padded(Part<DateTime>(moment, nameof(DateTime.Month)), 2),
            Expression.Constant("/"),
            Padded(Part<DateTime>(moment, nameof(DateTime.Day)), 2),
            Expression.Constant("/"),
            Padded(Part<DateTime>(moment, nameof(DateTime.Year)), 4),
            Expression.Constant(" "),
            Padded(Part<DateTime>(moment, nameof(DateTime.Hour)), 2),
            Expression.Constant(":"),
            Padded(Part<DateTime>(moment, nameof(DateTime.Minute)), 2),
            Expression.Constant(":"),
            Padded(Part<DateTime>(moment, nameof(DateTime.Second)), 2),
            Fraction(Part<DateTime>(moment, nameof(DateTime.Ticks)))
        );
    }

    /// <summary>
    /// The invariant short format of a date, <c>MM/dd/yyyy</c>, from its parts.
    /// </summary>
    private static Expression DateText(Expression day)
    {
        return Joined(
            Padded(Part<DateOnly>(day, nameof(DateOnly.Month)), 2),
            Expression.Constant("/"),
            Padded(Part<DateOnly>(day, nameof(DateOnly.Day)), 2),
            Expression.Constant("/"),
            Padded(Part<DateOnly>(day, nameof(DateOnly.Year)), 4)
        );
    }

    /// <summary>
    /// The invariant long format of a time, <c>HH:mm:ss</c>, and the fraction of its
    /// second when it has one (see <see cref="Fraction"/>), from its parts.
    /// </summary>
    private static Expression TimeText(Expression time)
    {
        return Joined(
            Padded(Part<TimeOnly>(time, nameof(TimeOnly.Hour)), 2),
            Expression.Constant(":"),
            Padded(Part<TimeOnly>(time, nameof(TimeOnly.Minute)), 2),
            Expression.Constant(":"),
            Padded(Part<TimeOnly>(time, nameof(TimeOnly.Second)), 2),
            Fraction(Part<TimeOnly>(time, nameof(TimeOnly.Ticks)))
        );
    }

    /// <summary>
    /// The fraction of a second of a time or a date and time, as the custom format
    /// <c>.FFFFFFF</c> writes it (see <see cref="CellText"/>): empty text for a whole
    /// second, otherwise the point and the ticks of the second, padded to seven
    /// digits, without their trailing zeros. The ticks are read whole, as the
    /// translator renders them exactly, where a millisecond part is rounded.
    /// </summary>
    private static ConditionalExpression Fraction(Expression ticks)
    {
        BinaryExpression fraction = Expression.Modulo(
            ticks,
            Expression.Constant(TimeSpan.TicksPerSecond)
        );
        return Expression.Condition(
            Expression.Equal(fraction, Expression.Constant(0L)),
            Empty,
            Expression.Add(
                Expression.Constant("."),
                Expression.Call(
                    Padded(fraction, 7),
                    TrimEnd,
                    Expression.Constant('0')
                ),
                Concat
            )
        );
    }

    /// <summary>
    /// The shortest round-trip text of a floating-point number, as .NET writes it.
    /// PostgreSQL writes the exponent in lower case, and uses the exponent form from
    /// a lower magnitude than .NET: in between, the text goes through a numeric,
    /// which writes the same digits in the plain form. The numeric is parsed with
    /// <see cref="NumberStyles.Float"/>, the styles that read an exponent: the
    /// translator fails a parse on a text .NET does not read with its styles.
    /// </summary>
    private static ConditionalExpression Floating(
        Expression value,
        double lowest,
        double highest
    )
    {
        MethodCallExpression magnitude = Expression.Call(Magnitude, value);
        MethodCallExpression text = Stringified(value);
        return Expression.Condition(
            Expression.AndAlso(
                Expression.GreaterThanOrEqual(magnitude, Expression.Constant(lowest)),
                Expression.LessThan(magnitude, Expression.Constant(highest))
            ),
            Stringified(
                Expression.Call(
                    Numeric,
                    text,
                    Expression.Constant(NumberStyles.Float),
                    Expression.Constant(CultureInfo.InvariantCulture)
                )
            ),
            Expression.Call(
                text,
                Replace,
                Expression.Constant("e"),
                Expression.Constant("E")
            )
        );
    }

    private static MemberExpression Part<
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] T
    >(Expression moment, string name)
    {
        return Expression.Property(moment, typeof(T).GetProperty(name)!);
    }

    private static Expression Joined(params Expression[] parts)
    {
        return parts.Aggregate((text, part) => Expression.Add(text, part, Concat));
    }

    /// <summary>
    /// The text of a part of a date or time, an <c>int</c> or a <c>long</c>, padded
    /// with zeros to the width.
    /// </summary>
    private static Expression Padded(Expression value, int width)
    {
        Expression text = Stringified(value);
        long power = 1;
        for (int digits = 1; digits < width; digits++)
        {
            power *= 10;
        }
        for (int digits = width - 1; digits >= 1; digits--)
        {
            text = Expression.Condition(
                Expression.LessThan(
                    value,
                    value.Type == typeof(long)
                        ? Expression.Constant(power)
                        : Expression.Constant((int)power)
                ),
                Expression.Add(
                    Expression.Constant(new string('0', width - digits)),
                    Stringified(value),
                    Concat
                ),
                text
            );
            power /= 10;
        }
        return text;
    }
}
