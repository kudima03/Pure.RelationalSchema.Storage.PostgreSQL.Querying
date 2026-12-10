using System.Collections;
using System.Linq.Expressions;

namespace Pure.RelationalSchema.Storage.PostgreSQL.Querying;

/// <summary>
/// A query the provider creates over stored tables, enumerated synchronously or
/// asynchronously; either way the query is translated when it is enumerated, and
/// throws <see cref="NotSupportedException"/> there when it cannot be.
/// </summary>
internal sealed record PostgreSqlQueryable<T> : IOrderedQueryable<T>, IAsyncEnumerable<T>
{
    public PostgreSqlQueryable(IQueryProvider provider, Expression expression)
    {
        Provider = provider;
        Expression = expression;
    }

    public Type ElementType => typeof(T);

    public Expression Expression { get; }

    public IQueryProvider Provider { get; }

    public IEnumerator<T> GetEnumerator()
    {
        return PostgreSqlQueryProvider.Enumerate<T>(Expression).GetEnumerator();
    }

    public IAsyncEnumerator<T> GetAsyncEnumerator(
        CancellationToken cancellationToken = default
    )
    {
        return PostgreSqlQueryProvider
            .EnumerateAsync<T>(Expression)
            .GetAsyncEnumerator(cancellationToken);
    }

    IEnumerator IEnumerable.GetEnumerator()
    {
        return GetEnumerator();
    }
}
