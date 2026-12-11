using System.Data;
using System.Data.Common;
using System.Diagnostics.CodeAnalysis;

namespace Pure.RelationalSchema.Storage.PostgreSQL.Querying.Tests;

/// <summary>
/// A <see cref="DbConnection"/> over another one, so that asynchronous enumeration
/// takes its asynchronous path through it: it records the statements its commands
/// run and whether each was read synchronously or asynchronously, and counts the
/// calls that would open, close or dispose it, none of which reaches the connection
/// it wraps.
/// </summary>
internal sealed class ObservedDbConnection(DbConnection connection) : DbConnection
{
    private readonly DbConnection _connection = connection;

    private readonly List<string> _statements = [];

    /// <summary>
    /// The text of every statement run through the connection, in order.
    /// </summary>
    public IReadOnlyList<string> Statements => _statements;

    /// <summary>
    /// The number of statements read with <c>ExecuteReaderAsync</c>.
    /// </summary>
    public int AsynchronousReads { get; private set; }

    /// <summary>
    /// The number of statements read with <c>ExecuteReader</c>.
    /// </summary>
    public int SynchronousReads { get; private set; }

    public int Openings { get; private set; }

    public int Closings { get; private set; }

    public int Disposals { get; private set; }

    [AllowNull]
    public override string ConnectionString
    {
        get => _connection.ConnectionString;
        set => _connection.ConnectionString = value;
    }

    public override string Database => _connection.Database;

    public override string DataSource => _connection.DataSource;

    public override string ServerVersion => _connection.ServerVersion;

    public override ConnectionState State => _connection.State;

    public override void ChangeDatabase(string databaseName)
    {
        _connection.ChangeDatabase(databaseName);
    }

    public override void Open()
    {
        Openings++;
    }

    public override void Close()
    {
        Closings++;
    }

    protected override DbTransaction BeginDbTransaction(IsolationLevel isolationLevel)
    {
        return _connection.BeginTransaction(isolationLevel);
    }

    protected override DbCommand CreateDbCommand()
    {
        return new ObservedCommand(_connection.CreateCommand(), this);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            Disposals++;
        }
        base.Dispose(disposing);
    }

    private sealed class ObservedCommand(DbCommand command, ObservedDbConnection owner)
        : DbCommand
    {
        private readonly DbCommand _command = command;

        private readonly ObservedDbConnection _owner = owner;

        [AllowNull]
        public override string CommandText
        {
            get => _command.CommandText;
            set => _command.CommandText = value;
        }

        public override int CommandTimeout
        {
            get => _command.CommandTimeout;
            set => _command.CommandTimeout = value;
        }

        public override CommandType CommandType
        {
            get => _command.CommandType;
            set => _command.CommandType = value;
        }

        public override bool DesignTimeVisible
        {
            get => _command.DesignTimeVisible;
            set => _command.DesignTimeVisible = value;
        }

        public override UpdateRowSource UpdatedRowSource
        {
            get => _command.UpdatedRowSource;
            set => _command.UpdatedRowSource = value;
        }

        protected override DbConnection? DbConnection
        {
            get => _owner;
            set => throw new NotSupportedException();
        }

        protected override DbParameterCollection DbParameterCollection =>
            _command.Parameters;

        protected override DbTransaction? DbTransaction
        {
            get => _command.Transaction;
            set => _command.Transaction = value;
        }

        public override void Cancel()
        {
            _command.Cancel();
        }

        public override int ExecuteNonQuery()
        {
            _owner._statements.Add(CommandText);
            return _command.ExecuteNonQuery();
        }

        public override object? ExecuteScalar()
        {
            _owner._statements.Add(CommandText);
            return _command.ExecuteScalar();
        }

        public override void Prepare()
        {
            _command.Prepare();
        }

        protected override DbParameter CreateDbParameter()
        {
            return _command.CreateParameter();
        }

        protected override DbDataReader ExecuteDbDataReader(CommandBehavior behavior)
        {
            _owner._statements.Add(CommandText);
            _owner.SynchronousReads++;
            return _command.ExecuteReader(behavior);
        }

        protected override Task<DbDataReader> ExecuteDbDataReaderAsync(
            CommandBehavior behavior,
            CancellationToken cancellationToken
        )
        {
            _owner._statements.Add(CommandText);
            _owner.AsynchronousReads++;
            return _command.ExecuteReaderAsync(behavior, cancellationToken);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _command.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
