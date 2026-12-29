using System.Linq.Expressions;
using System.Reflection;
using Pure.RelationalSchema.Storage.Abstractions;

namespace Pure.RelationalSchema.Storage.PostgreSQL.Querying;

/// <summary>
/// Executes the LINQ composed over stored tables as one SQL statement (see
/// <see cref="TranslatedQuery"/>) and shapes its values as the result of the query:
/// a sequence, one element with the semantics of the element operator, or an
/// aggregate.
/// </summary>
internal sealed record PostgreSqlQueryProvider : IQueryProvider
{
    public IQueryable CreateQuery(Expression expression)
    {
        return new PostgreSqlUntypedQueryable(this, expression);
    }

    public IQueryable<TElement> CreateQuery<TElement>(Expression expression)
    {
        return new PostgreSqlQueryable<TElement>(this, expression);
    }

    public object? Execute(Expression expression)
    {
        Expression query = Inlined(expression);
        if (query is ConstantExpression { Value: PostgreSqlStoredTableDataSet table })
        {
            return table.Rows;
        }
        TranslatedQuery translated = Translated(query);
        return translated.IsSequence ? translated.Values() : Value(translated);
    }

    public TResult Execute<TResult>(Expression expression)
    {
        Expression query = Inlined(expression);
        if (query is ConstantExpression { Value: PostgreSqlStoredTableDataSet table })
        {
            return (TResult)table.Rows;
        }
        TranslatedQuery translated = Translated<TResult>(query);
        return translated.IsSequence
            ? Sequence<TResult>(translated)
            : (TResult)Value(translated)!;
    }

    /// <summary>
    /// The elements of a sequence query, as the queryable that enumerates it types
    /// them.
    /// </summary>
    public static IEnumerable<T> Enumerate<T>(Expression expression)
    {
        Expression query = Inlined(expression);
        return query is ConstantExpression { Value: PostgreSqlStoredTableDataSet table }
            ? table.Rows.Cast<T>()
            : Translated(query).Values().Cast<T>();
    }

    /// <summary>
    /// The elements of a sequence query, read asynchronously: the rows of a table as
    /// <see cref="PostgreSqlStoredTableDataSet"/> reads them, otherwise the values of
    /// the statement the query is translated to, which is translated now, so that a
    /// query that cannot be translated throws before any statement runs.
    /// </summary>
    /// <exception cref="NotSupportedException">
    /// The query cannot be translated to SQL.
    /// </exception>
    public static IAsyncEnumerable<T> EnumerateAsync<T>(Expression expression)
    {
        Expression query = Inlined(expression);
        return new AsyncValues<T>(
            query is ConstantExpression { Value: PostgreSqlStoredTableDataSet table }
                ? table
                : Translated(query).ValuesAsync()
        );
    }

    private static Expression Inlined(Expression expression)
    {
        return new CapturedQueries().Visit(expression)!;
    }

    /// <exception cref="NotSupportedException">
    /// The query is not a query operator over stored tables: a call of
    /// <see cref="Queryable"/> or a PostgreSQL marker returning a query.
    /// </exception>
    private static TranslatedQuery Translated(Expression query)
    {
        return query is MethodCallExpression call
            && (call.Method.DeclaringType == typeof(Queryable) || QueryElement.IsMarker(call))
            ? new TranslatedQuery(call)
            : throw new NotSupportedException(
                "The query is not a query operator over stored tables, so it cannot "
                    + "be translated to SQL."
            );
    }

    /// <summary>
    /// The query whose result is of the type. An operator given a default value
    /// (<c>FirstOrDefault(defaultValue)</c>, ...) is translated without it, as the
    /// provider returns the default itself where no row is read: SQL yields a default
    /// only for a single value that is never NULL.
    /// </summary>
    private static TranslatedQuery Translated<TResult>(Expression query)
    {
        return query is MethodCallExpression call
            && call.Type == typeof(TResult)
            && TranslatedQuery.Given(call) is Expression fallback
            ? new TranslatedQuery(
                Expression.Call(Undefaulted<TResult>(call), call.Arguments.SkipLast(1)),
                fallback
            )
            : Translated(query);
    }

    /// <summary>
    /// The overload of an operator given a default value that is given none.
    /// </summary>
    private static MethodInfo Undefaulted<T>(MethodCallExpression call)
    {
        bool filtered = call.Arguments.Count == 3;
        return call.Method.Name switch
        {
            nameof(Queryable.FirstOrDefault) => filtered
                ? Method<T>((x, y) => x.FirstOrDefault(y))
                : Method<T>(x => x.FirstOrDefault()),
            nameof(Queryable.LastOrDefault) => filtered
                ? Method<T>((x, y) => x.LastOrDefault(y))
                : Method<T>(x => x.LastOrDefault()),
            _ => filtered
                ? Method<T>((x, y) => x.SingleOrDefault(y))
                : Method<T>(x => x.SingleOrDefault()),
        };
    }

    private static MethodInfo Method<T>(Expression<Func<IQueryable<T>, T?>> call)
    {
        return ((MethodCallExpression)call.Body).Method;
    }

    private static MethodInfo Method<T>(
        Expression<Func<IQueryable<T>, Expression<Func<T, bool>>, T?>> call
    )
    {
        return ((MethodCallExpression)call.Body).Method;
    }

    /// <summary>
    /// The sequence of the values as the result type, which only a caller executing
    /// the query through the provider can name: the rows of a table or the values as
    /// they are. The queryable of any element type enumerates its own elements.
    /// </summary>
    private static TResult Sequence<TResult>(TranslatedQuery translated)
    {
        IEnumerable<object?> values = translated.Values();
        object sequence =
            translated.ElementType == typeof(IRow) ? values.Cast<IRow>() : values;
        return sequence is TResult typed
            ? typed
            : throw new NotSupportedException(
                $"The sequence of {translated.ElementType} returned by the query "
                    + $"operator {translated.Name} is read by enumerating the query."
            );
    }

    /// <summary>
    /// The element or the aggregate the operator returns, whose few rows are read
    /// whether the tables are streamed or not.
    /// </summary>
    private static object? Value(TranslatedQuery translated)
    {
        IReadOnlyList<object?> values = [.. translated.Statement()];
        return translated.IsElement ? Element(values, translated) : values[0];
    }

    /// <summary>
    /// The element the operator returns from the row (or none) its SQL is limited to,
    /// with the semantics of the operator: the exception of LINQ to Objects where it
    /// has no element to return, otherwise the default value of the operator.
    /// </summary>
    private static object? Element(IReadOnlyList<object?> values, TranslatedQuery query)
    {
        return query.Name switch
        {
            nameof(Queryable.First) or nameof(Queryable.Last) => values.Count == 0
                ? throw new InvalidOperationException("Sequence contains no elements")
                : values[0],
            nameof(Queryable.Single) => values.Single(),
            nameof(Queryable.SingleOrDefault) => values.Count == 0
                ? query.Default
                : values.Single(),
            nameof(Queryable.ElementAt) => values.Count == 0
                ? throw new ArgumentOutOfRangeException(
                    nameof(values),
                    "The query has no element at the index."
                )
                : values[0],
            nameof(Queryable.MinBy) or nameof(Queryable.MaxBy) => values.Count > 0 ? values[0]
                : query.HasNullableElement ? null
                : throw new InvalidOperationException("Sequence contains no elements"),
            _ => values.Count == 0 ? query.Default : values[0],
        };
    }
}
