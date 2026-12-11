using System.Collections.ObjectModel;
using System.Data;
using System.Data.Common;

namespace Pure.RelationalSchema.Storage.PostgreSQL.Querying;

/// <summary>
/// The SQL a query operator is translated to, run on the connection of its tables as
/// one statement whose rows are read as the values of the result. Enumerated
/// asynchronously, it runs with <see cref="DbCommand.ExecuteReaderAsync(
/// CancellationToken)"/> when the connection is a <see cref="DbConnection"/>,
/// otherwise as <see cref="Values"/> runs it. Every value is read before the first
/// is returned, so that the connection is free for the queries run while the values
/// are enumerated.
/// </summary>
internal sealed record TranslatedStatement : IAsyncEnumerable<object?>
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
    public IReadOnlyList<object?> Values()
    {
        using IDbCommand command = _connection.CreateCommand();
        command.CommandText = _sql;
        using IDataReader result = command.ExecuteReader();
        Validate(result);
        Collection<object?> values = [];
        while (result.Read())
        {
            values.Add(_reader.Read(result, 0));
        }
        return values;
    }

    public async IAsyncEnumerator<object?> GetAsyncEnumerator(
        CancellationToken cancellationToken = default
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        IReadOnlyList<object?> values = _connection is DbConnection connection
            ? await ValuesAsync(connection, cancellationToken)
            : Values();
        foreach (object? value in values)
        {
            yield return value;
        }
    }

    private async Task<IReadOnlyList<object?>> ValuesAsync(
        DbConnection connection,
        CancellationToken cancellationToken
    )
    {
        await using DbCommand command = connection.CreateCommand();
        command.CommandText = _sql;
        await using DbDataReader result = await command.ExecuteReaderAsync(
            cancellationToken
        );
        Validate(result);
        Collection<object?> values = [];
        while (await result.ReadAsync(cancellationToken))
        {
            values.Add(_reader.Read(result, 0));
        }
        return values;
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
