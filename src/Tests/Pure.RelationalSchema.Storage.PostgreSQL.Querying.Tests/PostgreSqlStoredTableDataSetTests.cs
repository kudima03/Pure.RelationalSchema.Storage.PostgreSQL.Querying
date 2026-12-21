using System.Collections;
using Pure.RelationalSchema.HashCodes;
using Pure.RelationalSchema.Storage.Abstractions;

namespace Pure.RelationalSchema.Storage.PostgreSQL.Querying.Tests;

public sealed record PostgreSqlStoredTableDataSetTests : IClassFixture<DatabaseFixture>
{
    private readonly DatabaseFixture _fixture;

    public PostgreSqlStoredTableDataSetTests(DatabaseFixture fixture)
    {
        _fixture = fixture;
    }

    private PostgreSqlStoredTableDataSet DataSet =>
        new PostgreSqlStoredTableDataSet(
            _fixture.Schema.Tables.First(),
            _fixture.Schema,
            _fixture.Connection
        );

    [Fact]
    public void EnumeratesAsTyped()
    {
        Assert.Empty(
            new PostgreSqlStoredTableDataSet(
                _fixture.Schema.Tables.First(),
                _fixture.Schema,
                _fixture.Connection
            ).AsEnumerable()
        );
    }

    [Fact]
    public void EnumeratesAsUntyped()
    {
        ICollection<IRow> list = [];

        IEnumerable rows = new PostgreSqlStoredTableDataSet(
            _fixture.Schema.Tables.First(),
            _fixture.Schema,
            _fixture.Connection
        );

        foreach (object obj in rows)
        {
            list.Add((IRow)obj);
        }

        Assert.Empty(list);
    }

    [Fact]
    public async Task EnumeratesAsync()
    {
        Assert.Empty(
            await new PostgreSqlStoredTableDataSet(
                _fixture.Schema.Tables.First(),
                _fixture.Schema,
                _fixture.Connection
            ).ToArrayAsync()
        );
    }

    [Fact]
    public void TableSchemaInitializeCorrectly()
    {
        Assert.True(
            new TableHash(_fixture.Schema.Tables.First()).SequenceEqual(
                new TableHash(
                    new PostgreSqlStoredTableDataSet(
                        _fixture.Schema.Tables.First(),
                        _fixture.Schema,
                        _fixture.Connection
                    ).TableSchema
                )
            )
        );
    }

    [Fact]
    public void ThrowExceptionOnEquals()
    {
        _ = Assert.Throws<NotSupportedException>(() => DataSet.Equals(DataSet));
    }

    [Fact]
    public void ThrowExceptionOnEqualsWithItself()
    {
        PostgreSqlStoredTableDataSet dataSet = DataSet;

        _ = Assert.Throws<NotSupportedException>(() => dataSet.Equals(dataSet));
    }

    [Fact]
    public void ThrowExceptionOnEqualsWithAnotherType()
    {
        _ = Assert.Throws<NotSupportedException>(() => DataSet.Equals(new object()));
    }

    [Fact]
    public void ThrowExceptionOnGetHashCode()
    {
        _ = Assert.Throws<NotSupportedException>(() => DataSet.GetHashCode());
    }

    [Fact]
    public void ThrowExceptionOnToString()
    {
        _ = Assert.Throws<NotSupportedException>(DataSet.ToString);
    }
}
