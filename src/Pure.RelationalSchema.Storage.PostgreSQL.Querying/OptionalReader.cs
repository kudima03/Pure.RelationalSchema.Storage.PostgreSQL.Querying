using System.Data;

namespace Pure.RelationalSchema.Storage.PostgreSQL.Querying;

/// <summary>
/// Reads an object of a reference type that may be missing, the element of a
/// <c>DefaultIfEmpty</c> over objects: null where every column of it is NULL, as
/// the translator tests such an object for null, otherwise the object.
/// </summary>
internal sealed record OptionalReader : IResultReader
{
    private readonly IResultReader _reader;

    public OptionalReader(IResultReader reader)
    {
        _reader = reader;
    }

    public int Width => _reader.Width;

    public object? Read(IDataRecord record, int offset)
    {
        return Enumerable.Range(offset, Width).All(record.IsDBNull)
            ? null
            : _reader.Read(record, offset);
    }
}
