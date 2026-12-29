namespace Pure.RelationalSchema.Storage.PostgreSQL.Querying;

/// <summary>
/// The values of a source read asynchronously from a connection, every one of them
/// read before the first is returned, as <see cref="BufferedEnumerable{T}"/> reads
/// them.
/// </summary>
internal sealed record BufferedAsyncEnumerable<T> : IAsyncEnumerable<T>
{
    private readonly IAsyncEnumerable<T> _source;

    public BufferedAsyncEnumerable(IAsyncEnumerable<T> source)
    {
        _source = source;
    }

    public async IAsyncEnumerator<T> GetAsyncEnumerator(
        CancellationToken cancellationToken = default
    )
    {
        List<T> values = [];
        await foreach (T value in _source.WithCancellation(cancellationToken))
        {
            values.Add(value);
        }
        foreach (T value in values)
        {
            yield return value;
        }
    }
}
