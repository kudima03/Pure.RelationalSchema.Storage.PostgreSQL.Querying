using Pure.RelationalSchema.Storage.Abstractions;

namespace Pure.RelationalSchema.Storage.PostgreSQL.Querying.Tests;

/// <summary>
/// An object built with an initializer that holds a row which may be missing.
/// </summary>
internal sealed record RowHolder
{
    public IRow? Row { get; set; }

    public string? Tag { get; set; }
}

/// <summary>
/// A record built by its constructor that holds a row which may be missing.
/// </summary>
internal sealed record TaggedRow(string Tag, IRow? Row);

/// <summary>
/// A record built by its constructor and an initializer, each given a row which
/// may be missing.
/// </summary>
internal sealed record MixedHolder(IRow? Row)
{
    public IRow? Other { get; set; }

    public string? Tag { get; set; }
}

/// <summary>
/// An object built with an initializer that holds another one, which holds a row
/// which may be missing.
/// </summary>
internal sealed record NestedHolder
{
    public RowHolder? Inner { get; set; }

    public string? Id { get; set; }
}

/// <summary>
/// A level of a recursion built with an initializer that holds a row which may be
/// missing.
/// </summary>
internal sealed record HolderHop
{
    public IRow? Row { get; set; }

    public long Depth { get; set; }
}
