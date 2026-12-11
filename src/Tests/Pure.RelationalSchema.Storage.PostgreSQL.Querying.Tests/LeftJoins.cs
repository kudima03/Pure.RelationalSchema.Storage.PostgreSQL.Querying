using System.Linq.Expressions;
using Pure.RelationalSchema.Storage.Abstractions;

namespace Pure.RelationalSchema.Storage.PostgreSQL.Querying.Tests;

/// <summary>
/// Left joins of rows as LINQ writes them — <c>GroupJoin</c> into an anonymous type
/// of the outer row and its matches, then <c>SelectMany</c> over
/// <c>Matches.DefaultIfEmpty()</c> — with the result selector given over the outer
/// row and the inner row, which is null where none matches. The tree is the one the
/// compiler builds for <c>(x, inner) => ... x.Outer ...</c>.
/// </summary>
internal static class LeftJoins
{
    public static IQueryable<TResult> Of<TResult>(
        IQueryable<IRow> outer,
        IQueryable<IRow> inner,
        Expression<Func<IRow, string>> outerKey,
        Expression<Func<IRow, string>> innerKey,
        Expression<Func<IRow, IRow?, TResult>> result
    )
    {
        return Flattened(
            outer.GroupJoin(
                inner,
                outerKey,
                innerKey,
                (row, matches) => new { Outer = row, Matches = matches }
            ),
            x => x.Outer,
            x => x.Matches.DefaultIfEmpty(),
            result
        );
    }

    /// <summary>
    /// The pairs flattened by the result selector, whose outer row is read from
    /// the pair.
    /// </summary>
    public static IQueryable<TResult> Flattened<TPair, TInner, TResult>(
        IQueryable<TPair> pairs,
        Expression<Func<TPair, IRow>> outer,
        Expression<Func<TPair, IEnumerable<TInner>>> matches,
        Expression<Func<IRow, TInner, TResult>> result
    )
    {
        ParameterExpression pair = Expression.Parameter(typeof(TPair), "x");
        return pairs.SelectMany(
            matches,
            Expression.Lambda<Func<TPair, TInner, TResult>>(
                new Replacement(
                    result.Parameters[0],
                    new Replacement(outer.Parameters[0], pair).Visit(outer.Body)
                ).Visit(result.Body),
                pair,
                result.Parameters[1]
            )
        );
    }

    private sealed class Replacement(ParameterExpression parameter, Expression value)
        : ExpressionVisitor
    {
        private readonly ParameterExpression _parameter = parameter;

        private readonly Expression _value = value;

        protected override Expression VisitParameter(ParameterExpression node)
        {
            return node == _parameter ? _value : node;
        }
    }
}
