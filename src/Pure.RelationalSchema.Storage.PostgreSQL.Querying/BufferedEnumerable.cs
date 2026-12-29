using System.Collections;

namespace Pure.RelationalSchema.Storage.PostgreSQL.Querying;

/// <summary>
/// The values of a source read from a connection, every one of them read before the
/// first is returned, so that the connection is free for the queries run while the
/// values are enumerated.
/// </summary>
internal sealed record BufferedEnumerable<T> : IEnumerable<T>
{
    private readonly IEnumerable<T> _source;

    public BufferedEnumerable(IEnumerable<T> source)
    {
        _source = source;
    }

    public IEnumerator<T> GetEnumerator()
    {
        return _source.ToList().GetEnumerator();
    }

    IEnumerator IEnumerable.GetEnumerator()
    {
        return GetEnumerator();
    }
}
