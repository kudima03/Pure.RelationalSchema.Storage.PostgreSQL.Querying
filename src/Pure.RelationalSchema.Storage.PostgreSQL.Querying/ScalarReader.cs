using System.Data;
using System.Globalization;

namespace Pure.RelationalSchema.Storage.PostgreSQL.Querying;

/// <summary>
/// Reads one value of a scalar type: text from the bytes of a <c>bytea</c> column,
/// an enum from the number of its underlying type, a <see cref="DateTimeOffset"/>
/// from the instant of a <c>timestamptz</c>, at the UTC offset, or from a
/// <c>timestamp</c> as .NET converts a <see cref="DateTime"/> of no kind, a local
/// time, a <see cref="DateTime"/> of a <c>timestamptz</c> with the kind <c>Utc</c>,
/// and any other value converted to the type (a value of the type, the bytes
/// of a <c>bytea</c> among them, stays as it is). NULL is null for a reference or
/// nullable type, where a value type has no value to give for it.
/// </summary>
internal sealed record ScalarReader : IResultReader
{
    private readonly Type _type;

    private readonly bool _nullable;

    public ScalarReader(Type type)
    {
        _type = Nullable.GetUnderlyingType(type) ?? type;
        _nullable = !type.IsValueType || _type != type;
    }

    public int Width => 1;

    public object? Read(IDataRecord record, int offset)
    {
        object value = Instant(record, offset, record.GetValue(offset));
        return value is DBNull ? Null()
            : _type == typeof(string) ? new CellText(value).TextValue
            : _type.IsEnum
                ? Enum.ToObject(
                    _type,
                    Convert.ChangeType(
                        value,
                        Enum.GetUnderlyingType(_type),
                        CultureInfo.InvariantCulture
                    )
                )
            : _type == typeof(DateTimeOffset) ? new DateTimeOffset((DateTime)value)
            : Convert.ChangeType(value, _type, CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// A value of a <c>timestamptz</c> column with the kind <c>Utc</c>, which Npgsql
    /// gives every instant but the infinite ones, read as <see cref="DateTime.MaxValue"/>
    /// or <see cref="DateTime.MinValue"/> of no kind.
    /// </summary>
    private static object Instant(IDataRecord record, int offset, object value)
    {
        return
            value is DateTime { Kind: not DateTimeKind.Utc } moment
            && record.GetDataTypeName(offset) == "timestamp with time zone"
            ? DateTime.SpecifyKind(moment, DateTimeKind.Utc)
            : value;
    }

    /// <exception cref="InvalidOperationException">
    /// The type is a value type, which has no value for NULL: the exception of an
    /// aggregate of no elements, which a NULL cell parsed bare raises too.
    /// </exception>
    private object? Null()
    {
        return _nullable
            ? null
            : throw new InvalidOperationException("Sequence contains no elements");
    }
}
