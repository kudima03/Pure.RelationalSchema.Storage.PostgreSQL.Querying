using System.Collections;
using System.Data;
using System.Globalization;
using System.Reflection;
using System.Runtime.CompilerServices;
using Pure.RelationalSchema.Storage.Abstractions;
using Xunit.Abstractions;

namespace Pure.RelationalSchema.Storage.PostgreSQL.Querying.Tests;

/// <summary>
/// Compares what a query returns over stored tables, translated to one statement,
/// with what it returns over their enumerated rows in memory, for elements of any
/// shape: rows that may be null, and the anonymous types, tuples, records and
/// initialized objects that hold them, written member by member, so that a missing
/// row is told from a row of empty cells. Writes the statements it runs to the
/// output of the test.
/// </summary>
internal sealed record RowShapeComparison<TTables>
{
    private const string Thrown = "throws ";

    private readonly IDbConnection _connection;

    private readonly Func<IDbConnection, TTables> _stored;

    private readonly Func<TTables> _enumerated;

    private readonly ITestOutputHelper _output;

    public RowShapeComparison(
        IDbConnection connection,
        Func<IDbConnection, TTables> stored,
        Func<TTables> enumerated,
        ITestOutputHelper output
    )
    {
        _connection = connection;
        _stored = stored;
        _enumerated = enumerated;
        _output = output;
    }

    /// <summary>
    /// The query returns the same elements, in any order.
    /// </summary>
    public void AssertSameElements<T>(Func<TTables, IQueryable<T>> query)
    {
        AssertSameElements(query, query);
    }

    /// <summary>
    /// The query over the stored tables returns, in any order, the elements the
    /// computation over the enumerated rows returns: for an operator that hashes
    /// its elements, which a row refuses in memory, or a PostgreSQL marker.
    /// </summary>
    public void AssertSameElements<T>(
        Func<TTables, IQueryable<T>> stored,
        Func<TTables, IEnumerable<T>> enumerated
    )
    {
        AssertSameOutcome(
            tables => Sorted(stored(tables).AsEnumerable()),
            tables => Sorted(enumerated(tables))
        );
    }

    /// <summary>
    /// The query returns the same elements in the same order.
    /// </summary>
    public void AssertSameOrder<T>(Func<TTables, IQueryable<T>> query)
    {
        AssertSameOutcome(
            tables => query(tables).AsEnumerable().Select(x => Canonical(x)),
            tables => query(tables).AsEnumerable().Select(x => Canonical(x))
        );
    }

    /// <summary>
    /// The query returns the same value.
    /// </summary>
    public void AssertSameValue<T>(Func<TTables, T> query)
    {
        AssertSameValue(query, query);
    }

    /// <summary>
    /// The query over the stored tables returns the value the computation over the
    /// enumerated rows returns.
    /// </summary>
    public void AssertSameValue<T>(Func<TTables, T> stored, Func<TTables, T> enumerated)
    {
        AssertSameOutcome(
            tables => [Canonical(stored(tables))],
            tables => [Canonical(enumerated(tables))]
        );
    }

    /// <summary>
    /// The query enumerated asynchronously over the stored tables, on their own
    /// connection, returns the elements it returns over the enumerated rows, in
    /// any order.
    /// </summary>
    public async Task AssertSameElementsAsync<T>(Func<TTables, IQueryable<T>> query)
    {
        string[] expected = Outcome(() => Sorted(query(_enumerated()).AsEnumerable()));

        IAsyncEnumerable<T> values = Assert.IsType<IAsyncEnumerable<T>>(
            query(_stored(_connection)),
            exactMatch: false
        );

        List<string> actual = [];
        await foreach (T value in values)
        {
            actual.Add(Canonical(value));
        }

        Assert.Equal(expected, actual.Order(StringComparer.Ordinal));
    }

    /// <summary>
    /// The query over the stored tables throws <see cref="NotSupportedException"/>
    /// before any statement runs, where the one over the enumerated rows returns
    /// elements. Returns the exception.
    /// </summary>
    public NotSupportedException AssertNotSupported<T>(
        Func<TTables, IQueryable<T>> query
    )
    {
        string[] expected = Outcome(() => Sorted(query(_enumerated()).AsEnumerable()));

        using RecordingConnection connection = new RecordingConnection(_connection);

        Assert.DoesNotContain(expected, IsThrown);
        NotSupportedException exception = Assert.Throws<NotSupportedException>(() =>
            query(_stored(connection)).ToList()
        );
        Assert.Empty(connection.Statements);
        _output.WriteLine(exception.ToString());
        return exception;
    }

    /// <summary>
    /// The query fails over the enumerated rows and over the stored tables, each
    /// with an exception of its type, the second in its one statement: a failure
    /// SQL does not raise as .NET does.
    /// </summary>
    public void AssertFails<TEnumerated, TStored>(Func<TTables, IQueryable> query)
        where TEnumerated : Exception
        where TStored : Exception
    {
        _ = Assert.Throws<TEnumerated>(() => Elements(query(_enumerated())));

        using RecordingConnection connection = new RecordingConnection(_connection);

        Exception? exception = Record.Exception(() =>
            Elements(query(_stored(connection)))
        );
        Written(connection);
        _output.WriteLine(exception?.ToString() ?? "no exception");
        _ = Assert.IsType<TStored>(exception);
        _ = Assert.Single(connection.Statements);
    }

    /// <summary>
    /// An equality of elements by what they hold, cell by cell: the equality a set
    /// operation or <c>Distinct</c> has in SQL, where the rows of the tables have
    /// no hash code in memory.
    /// </summary>
    public static IEqualityComparer<T> ByValue<T>()
    {
        return new CanonicalEquality<T>();
    }

    /// <summary>
    /// The text of an element that tells null from empty text and a missing row
    /// from a row of empty cells, names the type of a number and shows the cells of
    /// rows by the names of their columns, the items of tuples, the elements of
    /// sequences and the properties of any other object.
    /// </summary>
    public static string Canonical(object? value)
    {
        return value switch
        {
            null => "null",
            string text => "\"" + text + "\"",
            IRow row => "row("
                + string.Join(
                    ", ",
                    row.Cells.OrderBy(x => x.Key.Name.TextValue, StringComparer.Ordinal)
                        .Select(x =>
                            x.Key.Name.TextValue + "=" + Canonical(x.Value.Value.TextValue)
                        )
                )
                + ")",
            ITuple tuple => "("
                + string.Join(
                    ", ",
                    Enumerable.Range(0, tuple.Length).Select(x => Canonical(tuple[x]))
                )
                + ")",
            DateTime moment => "DateTime:"
                + moment.ToString("O", CultureInfo.InvariantCulture),
            IFormattable or bool or char => value.GetType().Name
                + ":"
                + Convert.ToString(value, CultureInfo.InvariantCulture),
            IEnumerable sequence => "["
                + string.Join(", ", sequence.Cast<object?>().Select(Canonical))
                + "]",
            _ => "{"
                + string.Join(
                    ", ",
                    value
                        .GetType()
                        .GetProperties(BindingFlags.Public | BindingFlags.Instance)
                        .Where(x => x.GetIndexParameters().Length == 0)
                        .OrderBy(x => x.Name, StringComparer.Ordinal)
                        .Select(x => x.Name + "=" + Canonical(x.GetValue(value)))
                )
                + "}",
        };
    }

    private static List<object?> Elements(IEnumerable query)
    {
        return [.. query.Cast<object?>()];
    }

    private static IEnumerable<string> Sorted<T>(IEnumerable<T> elements)
    {
        return elements.Select(x => Canonical(x)).Order(StringComparer.Ordinal);
    }

    private static bool IsThrown(string outcome)
    {
        return outcome.StartsWith(Thrown, StringComparison.Ordinal);
    }

    private void AssertSameOutcome(
        Func<TTables, IEnumerable<string>> stored,
        Func<TTables, IEnumerable<string>> enumerated
    )
    {
        string[] expected = Outcome(() => enumerated(_enumerated()));

        using RecordingConnection connection = new RecordingConnection(_connection);

        string[] actual = Outcome(() => stored(_stored(connection)));

        Written(connection);
        Assert.Equal(expected, actual);
        if (expected is not [string only] || !IsThrown(only))
        {
            _ = Assert.Single(connection.Statements);
        }
    }

    private void Written(RecordingConnection connection)
    {
        foreach (string statement in connection.Statements)
        {
            _output.WriteLine(statement);
        }
    }

    /// <summary>
    /// The elements the query returns, or the type of the exception it throws.
    /// </summary>
    private string[] Outcome(Func<IEnumerable<string>> query)
    {
        try
        {
            return [.. query()];
        }
        catch (Exception exception)
        {
            _output.WriteLine(exception.ToString());
            return [Thrown + exception.GetType().FullName];
        }
    }

    private sealed class CanonicalEquality<T> : IEqualityComparer<T>
    {
        public bool Equals(T? x, T? y)
        {
            return Canonical(x) == Canonical(y);
        }

        public int GetHashCode(T obj)
        {
            return StringComparer.Ordinal.GetHashCode(Canonical(obj));
        }
    }
}
