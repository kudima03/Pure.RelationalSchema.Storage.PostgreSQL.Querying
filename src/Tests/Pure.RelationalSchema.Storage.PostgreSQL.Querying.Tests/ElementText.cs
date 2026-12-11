using System.Globalization;
using System.Reflection;
using System.Runtime.CompilerServices;
using Pure.RelationalSchema.Storage.Abstractions;

namespace Pure.RelationalSchema.Storage.PostgreSQL.Querying.Tests;

/// <summary>
/// The text of an element of a query that tells null from empty text, names the
/// type of a value, and shows the cells of rows in the order of their column names,
/// the items of tuples, the bytes of arrays, the kind of dates and the properties
/// of the objects a query builds: records, anonymous types and initialized objects.
/// </summary>
internal static class ElementText
{
    public static string Of(object? value)
    {
        return value switch
        {
            null => "null",
            string text => "\"" + text + "\"",
            IRow row => "row("
                + string.Join(
                    ", ",
                    row.Cells.OrderBy(x => x.Key.Name.TextValue, StringComparer.Ordinal)
                        .Select(x => Of(x.Value.Value.TextValue))
                )
                + ")",
            ITuple tuple => "("
                + string.Join(
                    ", ",
                    Enumerable.Range(0, tuple.Length).Select(x => Of(tuple[x]))
                )
                + ")",
            byte[] bytes => "bytes:" + Convert.ToHexString(bytes),
            DateTime moment => moment.ToString("O", CultureInfo.InvariantCulture),
            DateTimeOffset instant => instant.ToString("O", CultureInfo.InvariantCulture),
            Type type => "type:" + type.FullName,
            Enum item => item.GetType().Name + ":" + item.ToString(),
            _ when IsBuilt(value.GetType()) => value.GetType().Name
                + "{"
                + string.Join(
                    ", ",
                    value
                        .GetType()
                        .GetProperties(BindingFlags.Public | BindingFlags.Instance)
                        .OrderBy(x => x.Name, StringComparer.Ordinal)
                        .Select(x => x.Name + "=" + Of(x.GetValue(value)))
                )
                + "}",
            _ => value.GetType().Name
                + ":"
                + Convert.ToString(value, CultureInfo.InvariantCulture),
        };
    }

    /// <summary>
    /// The texts of the elements, in their order or in the ordinal order of the
    /// texts.
    /// </summary>
    public static string[] Of<T>(IEnumerable<T> elements, bool ordered)
    {
        IEnumerable<string> texts = elements.Select(x => Of(x));
        return [.. ordered ? texts : texts.Order(StringComparer.Ordinal)];
    }

    /// <summary>
    /// Whether the type is one a query builds, declared outside the framework:
    /// an anonymous type has no namespace.
    /// </summary>
    private static bool IsBuilt(Type type)
    {
        return type.Namespace is null
            || !type.Namespace.StartsWith("System", StringComparison.Ordinal);
    }
}
