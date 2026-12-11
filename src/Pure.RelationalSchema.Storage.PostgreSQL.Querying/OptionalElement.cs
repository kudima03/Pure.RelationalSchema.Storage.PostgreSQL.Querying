using System.Linq.Expressions;

namespace Pure.RelationalSchema.Storage.PostgreSQL.Querying;

/// <summary>
/// A constructed object that may be missing, standing in the element expression
/// (see <see cref="QueryElement"/>) for the element of a <c>DefaultIfEmpty</c> over
/// objects: the object its source builds, whose rows may be missing with it. An
/// object of a reference type is null where it is missing, which SQL reads as
/// NULL in every column of it.
/// </summary>
internal sealed class OptionalElement(Expression element) : Expression
{
    public override ExpressionType NodeType => ExpressionType.Extension;

    public override Type Type => Element.Type;

    public Expression Element { get; } = element;

    protected override Expression VisitChildren(ExpressionVisitor visitor)
    {
        return this;
    }
}
