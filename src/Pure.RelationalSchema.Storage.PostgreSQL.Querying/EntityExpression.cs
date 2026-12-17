using System.Globalization;
using System.Linq.Expressions;
using System.Reflection;
using Pure.Primitives.Abstractions.String;
using Pure.RelationalSchema.Abstractions.Column;
using Pure.RelationalSchema.Storage.Abstractions;

namespace Pure.RelationalSchema.Storage.PostgreSQL.Querying;

/// <summary>
/// Rewrites a tree over stored tables into the tree the translator maps: each table
/// becomes a root of its <see cref="EntityType"/>, each
/// <c>row.Cells[column].Value.TextValue</c> becomes the text of the column property,
/// a parse of that text (<c>Guid.Parse(text)</c>, <c>DateOnly.Parse(text,
/// InvariantCulture)</c>, ...), bare or guarded by <c>string.IsNullOrEmpty(text) ?
/// null : ...</c>, becomes the column property itself, read as its type (see
/// <see cref="ColumnProperty.Typed"/>) where its styles keep the value of the text
/// (any other parse stays a parse of the text, which the translator renders or
/// rejects), <c>string.IsNullOrEmpty(text)</c> of such a
/// column becomes its test for NULL, and the count and keys of <c>row.Cells</c>
/// become the columns of the row's table.
/// </summary>
internal sealed class EntityExpression : ExpressionVisitor
{
    private readonly Dictionary<object, Expression> _roots = [with(
        ReferenceEqualityComparer.Instance
    )];

    private readonly Dictionary<
        string,
        (PropertyInfo Property, ColumnProperty Column)
    > _columns = [];

    private readonly Dictionary<ParameterExpression, Expression> _bindings = [];

    private static readonly MethodInfo SpecifyKind = typeof(DateTime).GetMethod(
        nameof(DateTime.SpecifyKind)
    )!;

    public EntityExpression(IEnumerable<PostgreSqlStoredTableDataSet> tables)
    {
        foreach (PostgreSqlStoredTableDataSet table in tables)
        {
            EntityType entity = EntityType.Of(
                table.TableSchema,
                table.SchemaName.TextValue
            );
            _roots[table] = new TableRoot(entity).Expression;
            foreach (IColumn column in table.TableSchema.Columns)
            {
                ColumnProperty property = new(column);
                _ = _columns.TryAdd(
                    property.Name,
                    (entity.Property(property.Name), property)
                );
            }
        }
    }

    protected override Expression VisitConstant(ConstantExpression node)
    {
        return
            node.Value is not null && _roots.TryGetValue(node.Value, out Expression? root)
            ? root
            : node;
    }

    protected override Expression VisitMethodCall(MethodCallExpression node)
    {
        if (QueryElement.IsOperator(node))
        {
            IReadOnlyDictionary<ParameterExpression, Expression> bindings =
                QueryElement.Bindings(
                    (MethodCallExpression)new Substitution(_bindings).Visit(node)
                );
            foreach (KeyValuePair<ParameterExpression, Expression> binding in bindings)
            {
                _bindings[binding.Key] = binding.Value;
            }
        }
        if (Extreme(node) is Expression extreme)
        {
            return extreme;
        }
        if (Parsed(node) is MethodCallExpression parsed)
        {
            Expression? typed = Typed(parsed, node.Type, false);
            if (typed is not null)
            {
                return Kinded(typed, node);
            }
        }
        if (Empty(node) is MethodCallExpression tested)
        {
            Type column = Column(tested).Column.Type;
            Expression? property = Typed(
                tested,
                Nullable.GetUnderlyingType(column) ?? column,
                true
            );
            if (property is not null)
            {
                return Expression.Equal(
                    property,
                    Expression.Constant(null, property.Type)
                );
            }
        }
        return base.VisitMethodCall(node);
    }

    /// <summary>
    /// The least or the greatest of the values an array lists (<c>new[] { ...
    /// }.Max()</c>), which SQL takes skipping NULL: where a cell parsed bare among
    /// them is NULL the result is NULL, as that of any other expression over the
    /// value of the cell, not the extreme of the other values.
    /// </summary>
    private Expression? Extreme(MethodCallExpression node)
    {
        if (
            node.Method.Name is not (nameof(Enumerable.Max) or nameof(Enumerable.Min))
            || node.Arguments.Count != 1
            || Listed(node.Arguments[0]) is not NewArrayExpression list
        )
        {
            return null;
        }
        Expression[] cells =
        [
            .. list
                .Expressions.OfType<MethodCallExpression>()
                .Select(x =>
                    Parsed(x) is MethodCallExpression cell
                    && Typed(cell, x.Type, false) is not null
                        ? Typed(cell, x.Type, true)
                        : null
                )
                .OfType<Expression>(),
        ];
        return cells.Length == 0
            ? null
            : Expression.Convert(
                Expression.Condition(
                    cells
                        .Select(Expression (x) =>
                            Expression.Equal(x, Expression.Constant(null, x.Type))
                        )
                        .Aggregate(Expression.OrElse),
                    Expression.Constant(null, cells[0].Type),
                    Expression.Convert(base.VisitMethodCall(node), cells[0].Type)
                ),
                node.Type
            );
    }

    /// <summary>
    /// The array an extreme is taken of, read as it is or, as the compiler prefers
    /// since C# 14, as a span the array converts to.
    /// </summary>
    private static Expression Listed(Expression values)
    {
        return values is MethodCallExpression { Arguments: [Expression array] } conversion
            && conversion.Method.Name == "op_Implicit"
            ? array
            : values;
    }

    /// <summary>
    /// A cell read as a typed value, null where the text is empty, is the column
    /// property: <c>string.IsNullOrEmpty(text) ? null : (T?)T.Parse(text)</c>.
    /// </summary>
    protected override Expression VisitConditional(ConditionalExpression node)
    {
        return Empty(node.Test) is MethodCallExpression tested
            && node.IfTrue is ConstantExpression { Value: null }
            && Unconverted(node.IfFalse, node.Type) is MethodCallExpression parse
            && Parsed(parse) is MethodCallExpression parsed
            && SameCell(tested, parsed)
            && Typed(parsed, parse.Type, true) is Expression column
            && Kinded(column, parse) is Expression typed
            ? typed.Type == node.Type ? typed : Expression.Convert(typed, node.Type)
            : base.VisitConditional(node);
    }

    /// <summary>
    /// The cell whose text a static <c>Parse</c> of a scalar type reads, with any
    /// other argument a constant (the invariant culture, number or date styles that
    /// assume no local time) under which the parse is the value of the column. A
    /// parse given no provider reads with the current culture, and is the value of
    /// the column only where that culture reads the invariant text as the invariant
    /// culture does (see <see cref="CurrentCulture"/>).
    /// </summary>
    /// <exception cref="NotSupportedException">
    /// The styles are ones .NET rejects for the type parsed to.
    /// </exception>
    private MethodCallExpression? Parsed(MethodCallExpression node)
    {
        if (
            node is not { Object: null, Method.Name: nameof(int.Parse) }
            || node.Arguments.Count == 0
            || node.Arguments[0] is not MemberExpression text
            || node.Type != node.Method.DeclaringType
            || Cell(text) is not MethodCallExpression cell
        )
        {
            return null;
        }
        Expression[] options = [.. node.Arguments.Skip(1)];
        bool invariant =
            options.All(x => IsInvariant(x, node.Type))
            && (
                options.Any(x => x.Type == typeof(IFormatProvider))
                || new CurrentCulture().ReadsAsInvariant(node.Type)
            )
            && options.All(x => Reads(Column(cell).Column, x));
        return invariant ? cell : null;
    }

    /// <summary>
    /// Whether number styles read every text of the column: those of a
    /// <c>double</c> column must allow the point and the exponent its text may hold.
    /// </summary>
    private static bool Reads(ColumnProperty column, Expression option)
    {
        return new ClosureValue(option).Value is not NumberStyles styles
            || column.IsReadWith(styles);
    }

    /// <summary>
    /// Whether an argument of a parse, a constant or a static member such as
    /// <c>CultureInfo.InvariantCulture</c>, reads the text as the cell writes it, so
    /// that the parse is the value of the column: date styles that assume no local
    /// time zone and no universal one unless they adjust to it, which reads the
    /// stored timestamp with the kind <c>Utc</c> (see <see cref="Kinded"/>; a universal
    /// time converted to the local one, or a local time, depends on the time zone of
    /// the client, which the translator rejects), and number styles that allow the sign the
    /// text may hold and read it as a decimal number, not a hexadecimal or binary
    /// one (the translator rejects any other).
    /// </summary>
    /// <exception cref="NotSupportedException">
    /// The styles are ones .NET rejects for the type parsed to.
    /// </exception>
    private static bool IsInvariant(Expression option, Type parsed)
    {
        return option is ConstantExpression or MemberExpression { Expression: null }
            && new ClosureValue(option).Value switch
            {
                IFormatProvider provider => ReferenceEquals(
                    provider,
                    CultureInfo.InvariantCulture
                ),
                DateTimeStyles styles => IsValid(styles, parsed)
                    && (styles & DateTimeStyles.AssumeLocal) == 0
                    && (
                        (styles & DateTimeStyles.AssumeUniversal) == 0
                        || (styles & DateTimeStyles.AdjustToUniversal) != 0
                    ),
                NumberStyles styles => IsValid(styles)
                    && (
                        styles
                        & (
                            NumberStyles.AllowHexSpecifier
                            | NumberStyles.AllowBinarySpecifier
                        )
                    ) == 0
                    && (styles & NumberStyles.AllowLeadingSign) != 0,
                _ => false,
            };
    }

    /// <summary>
    /// The column a parse reads, of the kind the parse gives: one that reads the text
    /// as UTC (<c>AssumeUniversal | AdjustToUniversal</c>) is the stored timestamp of
    /// the kind <c>Utc</c>, as the text holds no zone, given the kind with
    /// <c>DateTime.SpecifyKind</c>, which the translator writes as the column itself;
    /// the nullable column is NULL where it is, a conditional the translator reads as
    /// the column too.
    /// </summary>
    private static Expression Kinded(Expression column, MethodCallExpression parse)
    {
        bool universal = parse.Arguments.Any(x =>
            x.Type == typeof(DateTimeStyles)
            && new ClosureValue(x).Value is DateTimeStyles styles
            && (styles & DateTimeStyles.AssumeUniversal) != 0
        );
        return !universal ? column
            : column.Type == typeof(DateTime) ? Universal(column)
            : Expression.Condition(
                Expression.Equal(column, Expression.Constant(null, column.Type)),
                Expression.Constant(null, column.Type),
                Expression.Convert(
                    Universal(Expression.Convert(column, typeof(DateTime))),
                    column.Type
                )
            );
    }

    private static MethodCallExpression Universal(Expression moment)
    {
        return Expression.Call(
            SpecifyKind,
            moment,
            Expression.Constant(DateTimeKind.Utc)
        );
    }

    /// <summary>
    /// Whether .NET accepts the date styles for a parse to the type: defined ones,
    /// a round trip of the kind with no assumption or adjustment of it, and for a
    /// <see cref="DateOnly"/> or a <see cref="TimeOnly"/> those of white space only.
    /// </summary>
    /// <exception cref="NotSupportedException">The styles are rejected.</exception>
    private static bool IsValid(DateTimeStyles styles, Type parsed)
    {
        DateTimeStyles kinds =
            DateTimeStyles.AssumeLocal
            | DateTimeStyles.AssumeUniversal
            | DateTimeStyles.AdjustToUniversal;
        DateTimeStyles allowed =
            parsed == typeof(DateTime)
                ? DateTimeStyles.AllowWhiteSpaces
                    | DateTimeStyles.NoCurrentDateDefault
                    | DateTimeStyles.RoundtripKind
                    | kinds
                : DateTimeStyles.AllowWhiteSpaces;
        return (styles & ~allowed) == 0
            && ((styles & DateTimeStyles.RoundtripKind) == 0 || (styles & kinds) == 0)
            ? true
            : throw new NotSupportedException(
                $"The date styles '{styles}' are not valid for a parse to {parsed}."
            );
    }

    /// <summary>
    /// Whether .NET accepts the number styles: defined ones.
    /// </summary>
    /// <exception cref="NotSupportedException">The styles are rejected.</exception>
    private static bool IsValid(NumberStyles styles)
    {
        NumberStyles defined =
            NumberStyles.Any
            | NumberStyles.AllowHexSpecifier
            | NumberStyles.AllowBinarySpecifier;
        return (styles & ~defined) == 0
            ? true
            : throw new NotSupportedException(
                $"The number styles '{styles}' are not valid for a parse."
            );
    }

    /// <summary>
    /// The cell whose text <c>string.IsNullOrEmpty</c> tests.
    /// </summary>
    private static MethodCallExpression? Empty(Expression node)
    {
        return node
            is MethodCallExpression
        {
            Method: { Name: nameof(string.IsNullOrEmpty), DeclaringType: Type owner },
            Arguments: [MemberExpression text],
        }
            && owner == typeof(string)
            ? Cell(text)
            : null;
    }

    private static Expression Unconverted(Expression node, Type type)
    {
        Expression value = node;
        while (
            value is UnaryExpression { NodeType: ExpressionType.Convert } conversion
            && (value.Type == type || Nullable.GetUnderlyingType(value.Type) is null)
        )
        {
            value = conversion.Operand;
        }
        return value;
    }

    /// <summary>
    /// Whether two cell reads read the same column of the same row.
    /// </summary>
    private static bool SameCell(MethodCallExpression first, MethodCallExpression second)
    {
        return Same(first.Arguments[0], second.Arguments[0])
            && Same(
                ((MemberExpression)first.Object!).Expression!,
                ((MemberExpression)second.Object!).Expression!
            );
    }

    private static bool Same(Expression first, Expression second)
    {
        return ReferenceEquals(first, second)
            || (first, second) switch
            {
                (ConstantExpression left, ConstantExpression right) => Equals(
                    left.Value,
                    right.Value
                ),
                (MemberExpression left, MemberExpression right) =>
                    left.Member == right.Member
                    && left.Expression is not null
                    && right.Expression is not null
                    && Same(left.Expression, right.Expression),
                (UnaryExpression left, UnaryExpression right) =>
                    left.NodeType == right.NodeType
                    && left.Type == right.Type
                    && Same(left.Operand, right.Operand),
                (MethodCallExpression left, MethodCallExpression right) =>
                    left.Method == right.Method
                    && (left.Object, right.Object) switch
                    {
                        (null, null) => true,
                        (Expression target, Expression other) => Same(target, other),
                        _ => false,
                    }
                    && left.Arguments.Count == right.Arguments.Count
                    && left.Arguments.Zip(right.Arguments).All(pair => Same(pair.First, pair.Second)),
                _ => false,
            };
    }

    /// <summary>
    /// The column property of a cell read as the parsed type, when it is read so.
    /// </summary>
    private Expression? Typed(MethodCallExpression cell, Type parsed, bool nullable)
    {
        (PropertyInfo Property, ColumnProperty Column) mapped = Column(cell);
        return mapped.Column.Typed(Property(cell, mapped.Property), parsed, nullable);
    }

    private (PropertyInfo Property, ColumnProperty Column) Column(
        MethodCallExpression cell
    )
    {
        return Mapped(Visit(cell.Arguments[0]));
    }

    private MemberExpression Property(MethodCallExpression cell, PropertyInfo property)
    {
        Expression row = ((MemberExpression)cell.Object!).Expression!;
        return Expression.Property(
            Expression.Convert(Visit(row), property.DeclaringType!),
            property
        );
    }

    protected override Expression VisitMember(MemberExpression node)
    {
        return Cell(node) is MethodCallExpression cell
                ? Text(((MemberExpression)cell.Object!).Expression!, cell.Arguments[0])
            : Cells(node) is MemberExpression cells ? Columns(node, cells.Expression!)
            : base.VisitMember(node);
    }

    private static MethodCallExpression? Cell(MemberExpression node)
    {
        return node switch
        {
            {
                Member.Name: nameof(IString.TextValue),
                Expression: MemberExpression
                {
                    Member.Name: nameof(ICell.Value),
                    Expression: MethodCallExpression
                    {
                        Object: MemberExpression cells
                    } cell,
                },
            } when IsCells(cells) => cell,
            _ => null,
        };
    }

    /// <summary>
    /// The <c>row.Cells</c> whose count or keys the node reads.
    /// </summary>
    private static MemberExpression? Cells(MemberExpression node)
    {
        return node
            is
        {
            Member.Name: nameof(IReadOnlyCollection<>.Count)
                    or nameof(IReadOnlyDictionary<,>.Keys),
            Expression: MemberExpression cells,
        }
            && IsCells(cells)
            ? cells
            : null;
    }

    private static bool IsCells(MemberExpression node)
    {
        return node.Member.Name == nameof(IRow.Cells)
            && node.Member.DeclaringType == typeof(IRow);
    }

    private Expression Text(Expression row, Expression column)
    {
        (PropertyInfo Property, ColumnProperty Column) mapped = Mapped(Visit(column));
        return mapped.Column.Text(
            Expression.Property(
                Expression.Convert(Visit(row), mapped.Property.DeclaringType!),
                mapped.Property
            )
        );
    }

    private (PropertyInfo Property, ColumnProperty Column) Mapped(Expression column)
    {
        return _columns.TryGetValue(
            new ColumnProperty((IColumn)new ClosureValue(column).Value!).Name,
            out (PropertyInfo Property, ColumnProperty Column) mapped
        )
            ? mapped
            : throw new NotSupportedException();
    }

    /// <summary>
    /// The count or keys of the cells of a row, which are the columns of its table.
    /// </summary>
    private Expression Columns(MemberExpression node, Expression row)
    {
        ElementRow element =
            QueryElement.RowOf(new Substitution(_bindings).Visit(row))
            ?? throw new NotSupportedException();
        IColumn[] columns = [.. element.Table.Columns];
        return node.Member.Name == nameof(IReadOnlyDictionary<,>.Keys)
                ? Expression.Constant(columns, node.Type)
            : element.IsOptional ? Counted(Visit(row), columns.Length)
            : Expression.Constant(columns.Length, node.Type);
    }

    /// <summary>
    /// The count of the cells of a row that may be missing, the row of a
    /// <c>DefaultIfEmpty</c>: NULL where it is, which no number reads, as no cells
    /// are counted in memory there.
    /// </summary>
    private static UnaryExpression Counted(Expression row, int count)
    {
        return Expression.Convert(
            Expression.Condition(
                Expression.Equal(row, Expression.Constant(null, row.Type)),
                Expression.Constant(null, typeof(int?)),
                Expression.Constant(count, typeof(int?))
            ),
            typeof(int)
        );
    }
}
