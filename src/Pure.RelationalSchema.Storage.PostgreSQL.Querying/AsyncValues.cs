namespace Pure.RelationalSchema.Storage.PostgreSQL.Querying;

/// <summary>
/// The values of a query, read asynchronously, as the element type of the queryable
/// that enumerates them.
/// </summary>
internal sealed record AsyncValues<T> : IAsyncEnumerable<T>
{
    private readonly IAsyncEnumerable<object?> _values;

    public AsyncValues(IAsyncEnumerable<object?> values)
    {
        _values = values;
    }

    public async IAsyncEnumerator<T> GetAsyncEnumerator(
        CancellationToken cancellationToken = default
    )
    {
        await foreach (object? value in _values.WithCancellation(cancellationToken))
        {
            yield return (T)value!;
        }
    }
}
