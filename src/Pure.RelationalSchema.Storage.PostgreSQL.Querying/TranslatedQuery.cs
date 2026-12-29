using System.Diagnostics.CodeAnalysis;
using System.Linq.Expressions;
using Linq.Expressions.Translation.PostgreSql;

namespace Pure.RelationalSchema.Storage.PostgreSQL.Querying;

/// <summary>
/// A query operator — of <see cref="Queryable"/> or a PostgreSQL marker of the
/// translator that returns a query (<see cref="PostgreSqlWindows.Over"/>,
/// <see cref="PostgreSqlRecursion.WithRecursive{TSource}(IQueryable{TSource},
/// Expression{Func{IQueryable{TSource}, IQueryable{TSource}}})"/>) — whose tree must
/// read stored tables of one connection, and besides them in-memory sequences only
/// (<see cref="EnumerableQuery"/>), which the translator writes as <c>VALUES</c> or
/// refuses. The translator turns it into SQL, which runs as one statement and whose
/// rows are read as the values of the result.
/// </summary>
internal sealed record TranslatedQuery
{
    private static readonly HashSet<string> Elements =
    [
        nameof(Queryable.First),
        nameof(Queryable.FirstOrDefault),
        nameof(Queryable.Single),
        nameof(Queryable.SingleOrDefault),
        nameof(Queryable.Last),
        nameof(Queryable.LastOrDefault),
        nameof(Queryable.ElementAt),
        nameof(Queryable.ElementAtOrDefault),
        nameof(Queryable.MinBy),
        nameof(Queryable.MaxBy),
    ];

    private static readonly HashSet<string> Defaulted =
    [
        nameof(Queryable.FirstOrDefault),
        nameof(Queryable.SingleOrDefault),
        nameof(Queryable.LastOrDefault),
    ];

    private readonly MethodCallExpression _call;

    private readonly Expression? _fallback;

    public TranslatedQuery(MethodCallExpression call)
        : this(call, Given(call))
    { }

    /// <summary>
    /// The operator, and the default it returns when no row is read, when it is
    /// given one.
    /// </summary>
    public TranslatedQuery(MethodCallExpression call, Expression? fallback)
    {
        _call = call;
        _fallback = fallback;
    }

    public string Name => _call.Method.Name;

    /// <summary>
    /// Whether the operator returns a sequence, otherwise an element or an aggregate.
    /// </summary>
    public bool IsSequence => _call.Type.IsAssignableTo(typeof(IQueryable));

    /// <summary>
    /// Whether the operator returns one element of its source, which the SQL limits
    /// to the one row the element is read from.
    /// </summary>
    public bool IsElement => Elements.Contains(Name);

    public Type ResultType => _call.Type;

    public Type ElementType =>
        IsSequence ? _call.Type.GetGenericArguments()[0] : _call.Type;

    /// <summary>
    /// Whether the element may be null: one of a reference or nullable type.
    /// </summary>
    public bool HasNullableElement =>
        !ElementType.IsValueType || Nullable.GetUnderlyingType(ElementType) is not null;

    /// <summary>
    /// Whether every table the query reads returns its rows as they are read.
    /// </summary>
    private bool IsStreamed =>
        new QueryRoots()
            .In(_call)
            .OfType<PostgreSqlStoredTableDataSet>()
            .All(x => x.IsStreamed);

    /// <summary>
    /// The value an <c>...OrDefault</c> operator returns when no row is read: the
    /// default value it is given, otherwise that of the element type.
    /// </summary>
    public object? Default =>
        new ClosureValue(_fallback ?? Expression.Default(ElementType)).Value;

    /// <summary>
    /// The default value given to a <c>FirstOrDefault</c>, <c>SingleOrDefault</c> or
    /// <c>LastOrDefault</c>: its last argument, when that is no predicate.
    /// </summary>
    public static Expression? Given(MethodCallExpression call)
    {
        return
            call.Method.DeclaringType == typeof(Queryable)
            && Defaulted.Contains(call.Method.Name)
            && call.Arguments.Count > 1
            && call.Arguments[^1]
                is not (LambdaExpression or UnaryExpression { NodeType: ExpressionType.Quote })
            ? call.Arguments[^1]
            : null;
    }

    /// <summary>
    /// The elements of a sequence, read all before the first is returned unless every
    /// table the query reads is streamed: the connection a table that is not streamed
    /// is read on stays free while its rows are enumerated.
    /// </summary>
    /// <exception cref="NotSupportedException">
    /// The operator reads no stored table, reads sources other than stored tables and
    /// in-memory sequences, reads tables of more than one connection, combines rows
    /// of different tables, its result cannot be read, or the translator cannot turn
    /// it into SQL.
    /// </exception>
    public IEnumerable<object?> Values()
    {
        TranslatedStatement statement = Statement();
        return IsStreamed ? statement : statement.ToList();
    }

    /// <summary>
    /// The elements of a sequence as <see cref="Values"/> returns them, read
    /// asynchronously.
    /// </summary>
    /// <exception cref="NotSupportedException">
    /// The operator reads no stored table, reads sources other than stored tables and
    /// in-memory sequences, reads tables of more than one connection, combines rows
    /// of different tables, its result cannot be read, or the translator cannot turn
    /// it into SQL.
    /// </exception>
    public IAsyncEnumerable<object?> ValuesAsync()
    {
        TranslatedStatement statement = Statement();
        return IsStreamed ? statement : new BufferedAsyncEnumerable<object?>(statement);
    }

    /// <summary>
    /// The statement the operator is translated to, whose rows are read as the values
    /// of the result. Nothing runs until it is read.
    /// </summary>
    /// <exception cref="NotSupportedException">
    /// The operator reads no stored table, reads sources other than stored tables and
    /// in-memory sequences, reads tables of more than one connection, combines rows
    /// of different tables, its result cannot be read, or the translator cannot turn
    /// it into SQL.
    /// </exception>
    public TranslatedStatement Statement()
    {
        IReadOnlyList<IQueryable> roots = new QueryRoots().In(_call);
        PostgreSqlStoredTableDataSet[] tables =
        [
            .. roots.OfType<PostgreSqlStoredTableDataSet>(),
        ];
        bool oneConnection = tables.All(x =>
            ReferenceEquals(tables[0].Connection, x.Connection)
        );
        if (
            tables.Length == 0
            || roots.Any(x => x is not (PostgreSqlStoredTableDataSet or EnumerableQuery))
        )
        {
            throw new NotSupportedException(
                $"The query operator {Name} reads sources other than stored tables, "
                    + "so it cannot be translated to SQL."
            );
        }
        if (!oneConnection)
        {
            throw new NotSupportedException(
                $"The query operator {Name} reads tables of more than one connection, "
                    + "so it cannot be translated to SQL."
            );
        }
        new RowSetOperations().Validate(_call);
        ResultReader reader = new(ElementType, new QueryElement(_call).Value);
        return !reader.IsSupported
            ? throw new NotSupportedException(
                $"The query operator {Name} returns {ElementType}, which cannot be read "
                    + "from a SQL result."
            )
            : new TranslatedStatement(tables[0].Connection, Sql(tables), reader, Name);
    }

    [UnconditionalSuppressMessage(
        "Trimming",
        "IL2026",
        Justification = "The element types of the roots are entity types built from "
            + "reflection objects, whose properties trimming cannot remove."
    )]
    private string Sql(IEnumerable<PostgreSqlStoredTableDataSet> tables)
    {
        try
        {
            return new PostgreSqlQuery(
                new EntityExpression(tables).Visit(_call)
            ).TextValue;
        }
        catch (Exception exception)
            when (exception
                    is NotSupportedException
                        or InvalidCastException
                        or InvalidOperationException
                        or KeyNotFoundException
                        or ArgumentException
            )
        {
            throw new NotSupportedException(
                $"The query operator {Name} cannot be translated to SQL.",
                exception
            );
        }
    }
}
