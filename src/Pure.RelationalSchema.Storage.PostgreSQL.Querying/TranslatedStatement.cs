using System.Collections;
using System.Data;
using System.Data.Common;

namespace Pure.RelationalSchema.Storage.PostgreSQL.Querying;

/// <summary>
/// The SQL a query operator is translated to, run on the connection of its tables as
/// one statement whose rows are read as the values of the result. Enumerated
/// asynchronously, it runs with <see cref="DbCommand.ExecuteReaderAsync(
/// CancellationToken)"/> when the connection is a <see cref="DbConnection"/>,
/// otherwise synchronously. Each value is returned as its row is read, so the
/// connection is busy until the enumeration ends; <see cref="BufferedEnumerable{T}"/>
/// and <see cref="BufferedAsyncEnumerable{T}"/> read them all first.
/// </summary>
internal sealed record TranslatedStatement
    : IEnumerable<object?>,
        IAsyncEnumerable<object?>
{
    private readonly IDbConnection _connection;

    private readonly string _sql;

    private readonly ResultReader _reader;

    private readonly string _name;

    public TranslatedStatement(
        IDbConnection connection,
        string sql,
        ResultReader reader,
        string name
    )
    {
        _connection = connection;
        _sql = sql;
        _reader = reader;
        _name = name;
    }

    /// <exception cref="NotSupportedException">
    /// The SQL returns another number of columns than the result is read from.
    /// </exception>
    public IEnumerator<object?> GetEnumerator()
    {
        using IDbCommand command = _connection.CreateCommand();
        command.CommandText = _sql;
        using IDataReader result = command.ExecuteReader();
        Validate(result);
        while (result.Read())
        {
            yield return _reader.Read(result, 0);
        }
    }

    IEnumerator IEnumerable.GetEnumerator()
    {
        return GetEnumerator();
    }

    public async IAsyncEnumerator<object?> GetAsyncEnumerator(
        CancellationToken cancellationToken = default
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (_connection is not DbConnection connection)
        {
            foreach (object? value in this)
            {
                cancellationToken.ThrowIfCancellationRequested();
                yield return value;
            }
            yield break;
        }
        await using DbCommand command = connection.CreateCommand();
        command.CommandText = _sql;
        await using DbDataReader result = await command.ExecuteReaderAsync(
            cancellationToken
        );
        Validate(result);
        while (await result.ReadAsync(cancellationToken))
        {
            yield return _reader.Read(result, 0);
        }
    }

    private void Validate(IDataRecord result)
    {
        if (result.FieldCount != _reader.Width)
        {
            throw new NotSupportedException(
                $"The SQL of the query operator {_name} returns {result.FieldCount} "
                    + $"columns where {_reader.Width} are expected."
            );
        }
    }
}
