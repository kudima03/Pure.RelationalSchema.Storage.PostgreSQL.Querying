using System.Globalization;

namespace Pure.RelationalSchema.Storage.PostgreSQL.Querying.Tests;

/// <summary>
/// A row of the <c>Values</c> table of <see cref="ExecutionFixture"/> with its cells
/// parsed to their types, null where the cell is NULL.
/// </summary>
internal sealed record TypedValue(
    string Id,
    string Text,
    bool? Flag,
    ushort? Small,
    int? Number,
    long? Big,
    uint? Unsigned,
    ulong? Huge,
    Guid? Code,
    DateTime? Moment
);

/// <summary>
/// A row of the <c>Values</c> table that holds no NULL, its cells parsed bare.
/// </summary>
internal sealed record PresentValue(
    string Id,
    string Text,
    bool Flag,
    ushort Small,
    int Number,
    long Big,
    uint Unsigned,
    ulong Huge,
    Guid Code,
    DateTime Moment
);

/// <summary>
/// A row of the <c>Extras</c> table that holds no NULL, its cells parsed bare.
/// </summary>
internal sealed record PresentExtra(
    string Id,
    DateOnly Day,
    TimeOnly Clock,
    double Measure,
    float Ratio,
    string Digest
);

/// <summary>
/// The rows of the tables of <see cref="ExecutionFixture"/> as typed values, so that
/// a query reads members where it would parse cells: the stored tables read them as
/// their columns and the enumerated rows as the values parsed from their text.
/// </summary>
internal sealed record TypedRows
{
    private readonly ExecutionFixture _fixture;

    public TypedRows(ExecutionFixture fixture)
    {
        _fixture = fixture;
    }

    /// <summary>
    /// Every row of <c>Values</c>, a NULL cell as null.
    /// </summary>
    public IQueryable<TypedValue> Values(ExecutionTables db)
    {
        ExecutionFixture f = _fixture;
        return db.Values.Select(x => new TypedValue(
            x.Cells[f.ValueId].Value.TextValue,
            x.Cells[f.Text].Value.TextValue,
            string.IsNullOrEmpty(x.Cells[f.Flag].Value.TextValue)
                ? null
                : bool.Parse(x.Cells[f.Flag].Value.TextValue),
            string.IsNullOrEmpty(x.Cells[f.Small].Value.TextValue)
                ? null
                :
                    ushort.Parse(
                        x.Cells[f.Small].Value.TextValue,
                        CultureInfo.InvariantCulture
                    ),
            string.IsNullOrEmpty(x.Cells[f.Number].Value.TextValue)
                ? null
                :
                    int.Parse(
                        x.Cells[f.Number].Value.TextValue,
                        CultureInfo.InvariantCulture
                    ),
            string.IsNullOrEmpty(x.Cells[f.Big].Value.TextValue)
                ? null
                :
                    long.Parse(
                        x.Cells[f.Big].Value.TextValue,
                        CultureInfo.InvariantCulture
                    ),
            string.IsNullOrEmpty(x.Cells[f.Unsigned].Value.TextValue)
                ? null
                :
                    uint.Parse(
                        x.Cells[f.Unsigned].Value.TextValue,
                        CultureInfo.InvariantCulture
                    ),
            string.IsNullOrEmpty(x.Cells[f.Huge].Value.TextValue)
                ? null
                :
                    ulong.Parse(
                        x.Cells[f.Huge].Value.TextValue,
                        CultureInfo.InvariantCulture
                    ),
            string.IsNullOrEmpty(x.Cells[f.Code].Value.TextValue)
                ? null
                : Guid.Parse(x.Cells[f.Code].Value.TextValue),
            string.IsNullOrEmpty(x.Cells[f.Moment].Value.TextValue)
                ? null
                :
                    DateTime.Parse(
                        x.Cells[f.Moment].Value.TextValue,
                        CultureInfo.InvariantCulture
                    )
        ));
    }

    /// <summary>
    /// The rows of <c>Values</c> that hold no NULL.
    /// </summary>
    public IQueryable<PresentValue> PresentValues(ExecutionTables db)
    {
        ExecutionFixture f = _fixture;
        return db
            .Values.Where(x => !x.Cells[f.ValueId].Value.TextValue.StartsWith('9'))
            .Select(x => new PresentValue(
                x.Cells[f.ValueId].Value.TextValue,
                x.Cells[f.Text].Value.TextValue,
                bool.Parse(x.Cells[f.Flag].Value.TextValue),
                ushort.Parse(
                    x.Cells[f.Small].Value.TextValue,
                    CultureInfo.InvariantCulture
                ),
                int.Parse(
                    x.Cells[f.Number].Value.TextValue,
                    CultureInfo.InvariantCulture
                ),
                long.Parse(x.Cells[f.Big].Value.TextValue, CultureInfo.InvariantCulture),
                uint.Parse(
                    x.Cells[f.Unsigned].Value.TextValue,
                    CultureInfo.InvariantCulture
                ),
                ulong.Parse(
                    x.Cells[f.Huge].Value.TextValue,
                    CultureInfo.InvariantCulture
                ),
                Guid.Parse(x.Cells[f.Code].Value.TextValue),
                DateTime.Parse(
                    x.Cells[f.Moment].Value.TextValue,
                    CultureInfo.InvariantCulture
                )
            ));
    }

    /// <summary>
    /// The rows of <c>Values</c> that hold no NULL and a moment no addition takes
    /// out of the range of a <see cref="DateTime"/>.
    /// </summary>
    public IQueryable<PresentValue> RecentValues(ExecutionTables db)
    {
        return PresentValues(db).Where(x => x.Moment.Year > 1000 && x.Moment.Year < 9000);
    }

    /// <summary>
    /// The rows of <c>Extras</c> that hold no NULL.
    /// </summary>
    public IQueryable<PresentExtra> PresentExtras(ExecutionTables db)
    {
        ExecutionFixture f = _fixture;
        return db
            .Extras.Where(x => !x.Cells[f.ExtraId].Value.TextValue.StartsWith('9'))
            .Select(x => new PresentExtra(
                x.Cells[f.ExtraId].Value.TextValue,
                DateOnly.Parse(
                    x.Cells[f.Day].Value.TextValue,
                    CultureInfo.InvariantCulture
                ),
                TimeOnly.Parse(
                    x.Cells[f.Clock].Value.TextValue,
                    CultureInfo.InvariantCulture
                ),
                double.Parse(
                    x.Cells[f.Measure].Value.TextValue,
                    CultureInfo.InvariantCulture
                ),
                float.Parse(
                    x.Cells[f.Ratio].Value.TextValue,
                    CultureInfo.InvariantCulture
                ),
                x.Cells[f.Digest].Value.TextValue
            ));
    }

    /// <summary>
    /// The in-memory texts, each beside the first row of <c>Values</c>, so that the
    /// stored tables read them as a <c>VALUES</c> list.
    /// </summary>
    public IQueryable<string> Texts(ExecutionTables db, string[] texts)
    {
        ExecutionFixture f = _fixture;
        return db
            .Values.Where(x => x.Cells[f.ValueId].Value.TextValue == "1")
            .SelectMany(x => texts, (row, text) => text);
    }
}
