# Changelog

All notable changes to `Pure.RelationalSchema.Storage.PostgreSQL.Querying` are documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [0.1.0-preview.1.1.0] - 2026-12-29

### Added

- Opt-in streaming of query results (#156): `PostgreSqlStoredSchemaDataSet` and `PostgreSqlStoredTableDataSet` have constructors that take `IBool streamed`. Given `new True()`, the rows of a table and the elements of a query are returned as they are read, synchronously and asynchronously, so the memory they take does not grow with the result, but the connection runs nothing else until the enumeration ends. A query is streamed only when every table it reads is streamed; element and aggregate results are always read in full. The existing constructors are unchanged: every row is read before the first is returned.

## [0.1.0-preview.1.0.0] - 2026-12-21

### Changed

- **Breaking:** updated `Pure.RelationalSchema.HashCodes` from 3.4.0 to 4.0.0 (with `Pure.HashCodes` 3.0.0), whose hashes differ, so the schema, table and column names this package reads change: tables created under the old names are no longer found. Existing storage must be renamed once to the new names (tracked by `Pure.RelationalSchema.Storage.PostgreSQL.Migration` #31) and persisted hashes recomputed.
- **Breaking:** `PostgreSqlStoredSchemaDataSet.Equals` and `PostgreSqlStoredTableDataSet.Equals` newly throw `NotSupportedException` for every argument. They returned `true` for an instance compared with itself and `false` for any other instance, another type or `null`. This also affects `==` and `!=` between two different instances, and `x == null` on a non-null variable: use `x is null` instead. `PostgreSqlStoredSchemaDataSet.GetHashCode`, `PostgreSqlStoredSchemaDataSet.ToString` and `PostgreSqlStoredTableDataSet.GetHashCode` now declare the `NotSupportedException` they already threw indirectly: the generated members threw it from `Pure.Collections.Generic.Dictionary.GetHashCode`, `Pure.RelationalSchema.Schema.Schema.ToString` and `Pure.RelationalSchema.Table.Table.GetHashCode`. `PostgreSqlStoredTableDataSet.ToString` already declared it and is unchanged.
- **Breaking:** the indexer of `PostgreSqlStoredSchemaDataSet` throws `KeyNotFoundException` for a table that is not in its schema, and so does a query that reads such a table inside a lambda (`parents.Where(p => store[missing].Any(...))`); they threw `NotSupportedException` (the query as one that cannot be translated).
- Updated the `Linq.Expressions.Translation.PostgreSql` dependency from 0.1.0-preview.0.11.3 to 0.1.0-preview.0.11.4: a parse given a copy of `CultureInfo.InvariantCulture` (`double.Parse(text, comma)` with a changed decimal separator, negative sign or date pattern) throws `NotSupportedException`, where it was read as the invariant parse and returned values that differ from the same parse over the enumerated rows; only `CultureInfo.InvariantCulture` itself reads the column (refs #135).
- Updated the dependencies: `Pure.Primitives` 4.1.0, `Pure.Collections.Generic` 0.1.0-preview.4.0.0, `Pure.Primitives.Choices` 2.0.0, `Pure.Primitives.String.Operations` 2.0.0, `Pure.RelationalSchema.Storage` 0.1.0-preview.9.0.0 and `Pure.RelationalSchema.Storage.PostgreSQL.Abstractions` 0.1.0-preview.0.2.1.

## [0.1.0-preview.0.13.4] - 2026-12-17

### Fixed

- A `datetime` cell parsed with `DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal` is read as the column itself, with the kind `Utc`, also through the guarded parse of a nullable cell (`string.IsNullOrEmpty(text) ? null : DateTime.Parse(text, ...)`), where its timestamp was written to text part by part and read back with `TO_TIMESTAMP` (#143). A filter on it can use an index on the column, the statement is as long as for the column parsed with no styles (`startOfHour(startOfMinute(...))` and deeper nestings no longer multiply it), and a group key of it no longer fails in PostgreSQL. An infinite timestamp is read as `DateTime.MaxValue` or `DateTime.MinValue` of the kind `Utc`, the value the parse of its cell text gives, where it threw.

### Changed

- Updated the `Linq.Expressions.Translation.PostgreSql` dependency from 0.1.0-preview.0.11.2 to 0.1.0-preview.0.11.3, which fixes statements PostgreSQL rejected (a conditional group key read in a conditional, groups of rows ordered by a boolean or a Guid, `DISTINCT ON` without columns, untyped `NULL` and text constants, an ordinal comparison with an ordinal extreme on its right), `long` constants computed in 32 bits and `double` ones as exact numbers, and a `Sum` that could add up every row. A nullable value equal to a constant is `=` in a filter, where an index on the column can serve it. An operation on constants that fails in a projection now fails in PostgreSQL, and only when a row reaches it.

## [0.1.0-preview.0.13.3] - 2026-12-11

### Fixed

- A missing row of a left join that an object initializer holds (`new Holder { Row = row }`) on the second side of `Concat`, `Union` or `UnionBy`, or in the step of `WithRecursive`, is read as `null`; it was read as a row of empty cells.
- An object under `DefaultIfEmpty` (the object the inner query of a left join projects, or `source.Select(x => new { ... }).DefaultIfEmpty()`) is `null` where no row matches, and the rows it holds are `null` with it, also inside the default value tuple; it was built from the NULL columns. The provider tells a missing object by every column of it being NULL.
- A row cast to `IRow?` (`(IRow?)row`) is read as a row: the result was refused as one that cannot be read, and a set operation with it as one of rows of different tables.
- A value tuple built by its initializer alone (`new ValueTuple<string, IRow?> { Item1 = ..., Item2 = ... }`) is read; it threw `NotSupportedException`.
- A `double` cell parsed with number styles that reject its text (`NumberStyles.Integer`, `NumberStyles.Number`, any style without the decimal point or the exponent) is no longer read as the column: the parse fails as it does over the enumerated rows, where it returned the stored value.
- The guarded parse `string.IsNullOrEmpty(text) ? null : (long?)short.Parse(text, ...)` is read as the type the text is parsed to, so it fails on a value that type cannot hold; it was read as the column converted to the wider type.
- A parse with styles .NET rejects (undefined `NumberStyles` flags, `DateTimeStyles.RoundtripKind` with an adjustment of the kind, any style but white space for a `DateOnly` or a `TimeOnly`) throws `NotSupportedException` before any statement runs; it returned the column's values.
- A token cancelled before asynchronous enumeration starts throws `OperationCanceledException` over a connection that is not a `DbConnection` too, where the statement ran and every row was returned.
- `Cast<object>()` of a translated query (`rows.Select(...).Cast<object>()`, `provider.CreateQuery(expression).Cast<object>()`) returns its elements; it threw `NotSupportedException`.

### Changed

- A cell parsed without a format provider (`double.Parse(text)`, `DateTime.Parse(text)`) is read as the column only where the current culture reads the invariant text of the type as the invariant culture does. Under a culture that does not (a `double` under `de-DE`, a date under a culture that writes the day first or counts years otherwise) the query throws `NotSupportedException`, where it returned values that differed from the same parse over the enumerated rows. Integer parses (`long.Parse(text)`) are read as before under ordinary cultures; pass `CultureInfo.InvariantCulture` to read the column under every culture.

## [0.1.0-preview.0.13.2] - 2026-12-10

### Added

- Queries the provider creates can be enumerated asynchronously (`IAsyncEnumerable<T>`, e.g. `await foreach`): a translated statement runs with `DbCommand.ExecuteReaderAsync` and reads its rows with `ReadAsync` when the tables' connection is a `DbConnection` (otherwise as the synchronous enumeration runs it), and the enumeration's cancellation token cancels it. A query that cannot be translated still throws `NotSupportedException` before any statement runs, and every value is read before the first is returned, so the connection is free for the queries run while the values are enumerated.

## [0.1.0-preview.0.13.1] - 2026-12-09

### Fixed

- Enum results are read from the number of their underlying type, which the translator projects them as (`moment.DayOfWeek`, a number converted to an enum, a constant or conditional enum), nullable ones as `null` where the value is NULL: alone, in tuples and records, as grouping keys, as `Max`/`Min` and as the value of an element operator. They threw `NotSupportedException` as a result that cannot be read.
- `byte[]` results (`Encoding.UTF8.GetBytes(text)`) are read; they threw `NotSupportedException` as well.
- `DateTimeOffset` results are read: a `timestamptz` as its instant at the UTC offset (PostgreSQL keeps no offset), a `timestamp` as a local time, as .NET converts a `DateTime` of no kind. Such a query ran its statement and then threw `NotSupportedException` for the width of the result.

### Changed

- Updated the `Linq.Expressions.Translation.PostgreSql` dependency from 0.1.0-preview.0.11.0 to 0.1.0-preview.0.11.2. Translated members now give the value .NET gives, or fail where it throws:
  - the arithmetic, complement and shifts of a `uint` or `ulong` cell wrap at its bits, `ulong / n` drops the fraction, and the bitwise operators of a `ulong` run (they failed in PostgreSQL);
  - `Math.Min`/`Math.Max` return NaN for NaN and tell the two zeros apart, and `Math.Clamp` between inverted bounds fails the statement;
  - `Equals` of values of different types is false, and a `Guid.NewGuid()` projected once is one value for all its readers;
  - `(decimal)double` is the exact value under .NET 11 (its trailing zeros are trimmed);
  - `Trim(null)` trims white space, `Replace(text, null)` removes the text, `Encoding.UTF8.GetBytes(text).Length` is the count of bytes, and a malformed format of `string.Format` throws `FormatException`;
  - `IndexOf` and `LastIndexOf` with `StringComparison.Ordinal` are translated;
  - a parse fails the statement on the spellings PostgreSQL reads and .NET does not (`0x1A`, `1_000`, `1e3` as a `decimal`, `yes` as a `bool`), and `DateOnly.Parse`/`DateTime.Parse` read dates written year first;
  - `TimeSpan / TimeSpan` runs, `TotalMinutes` and `TimeSpan.FromTicks` are exact, and the parts of a `DateTimeOffset` computed from a cell are read at its offset;
  - an aggregate of the rows a projection reads is a scalar subquery inside the lambda of a subquery or of another aggregate, a failing right operand of `&&` or `||` is not computed for a row that does not reach it, and an array constant of arrays of different lengths is refused.
- The text of a `double` or `float` cell between the magnitudes where PostgreSQL and .NET switch to the exponent form is read through a `decimal` parsed with `NumberStyles.Float`: the plain parse it used reads no exponent in .NET, and the translator now fails such a parse as .NET does.

## [0.1.0-preview.0.13.0] - 2026-11-29

### Changed

- Updated the `Linq.Expressions.Translation.PostgreSql` dependency from 0.1.0-preview.0.10.2 to 0.1.0-preview.0.11.0, which writes a `decimal` quotient once, so nested quotients no longer double the statement at every level, rounds sums, differences and products of a `decimal` quotient to the places of a `System.Decimal`, so they can be read again, and adds `PostgreSqlCollation.C`, a comparer written as `COLLATE "C"` for the order of code points.

## [0.1.0-preview.0.12.1] - 2026-11-28

### Fixed

- A stored `datetime` keeps the fraction of its second when a query is translated, and its parts are read in UTC whatever the session's `TimeZone` is (#110, #113).
- A cell parsed as a number of another type no longer gives a different result than over the enumerated rows: an unsigned column is read as its own type (`ushort?`, `uint?`, `ulong?`), a parse that would wrap in C# stays a parse of the text, and a `double` cell parsed as a `double` is read as the column, so NaN compares as in .NET.
- `UnionBy` over rows of different tables throws `NotSupportedException`, as the other set operations do.
- A row of the second side of a set operation or of the step of a `WithRecursive`, read through `DefaultIfEmpty`, is `null` where it is missing.
- `row.Cells.Count` is read in the lambdas of `Enumerable` operators and window functions, and the count of the missing row of a left join is NULL.
- A captured query is inlined when it is held as `IEnumerable<T>`, by a constant or returned by an invoked delegate, and a lambda held in a variable is used as the selector it stands for.
- `Max`/`Min` of an array listing a cell parsed bare are NULL where the cell is.
- `FirstOrDefault`, `SingleOrDefault` and `LastOrDefault` return the default they are given, of any shape, with or without a predicate.
- `char` results are read.

### Changed

- Updated the `Linq.Expressions.Translation.PostgreSql` dependency from 0.1.0-preview.0.10.0 to 0.1.0-preview.0.10.2.

## [0.1.0-preview.0.12.0] - 2026-11-25

### Added

- In-memory sequences of scalars and tuples beside stored tables are left to the translator, which writes them as `VALUES`: the inner sequence of `Join`, `GroupJoin` and `SelectMany`, a side of `Concat`, `Union`, `Intersect` and `Except`, a subquery, a root of several elements created through the provider of a table, and `SelectMany` from the one-element root to such a sequence. A query still needs a stored table, and what the translator refuses (an empty sequence, rows, objects or unsigned numbers, a sequence computed from the outer element) throws `NotSupportedException` with its exception as `InnerException`; a tuple of a sequence read whole throws as a result shape that cannot be read.
- The translator's PostgreSQL markers run over stored tables: `PostgreSqlWindows.Over` (every window function, aggregates over the rows of `ROWS` and `RANGE` frames) and `PostgreSqlRecursion.WithRecursive` (with or without a maximum depth) as the query operator itself or anywhere inside a query. The provider keeps the marker calls when it inlines captured queries, rewrites the cells read in their lambdas into column properties and reads their results: what the selector of `Over` builds from the row of its source, a stored row included, and the element of the seed of `WithRecursive`, rows of a table included. A row deeper than the maximum depth fails the statement with PostgreSQL's error.

### Changed

- Updated the `Linq.Expressions.Translation.PostgreSql` dependency from 0.1.0-preview.0.9.0 to 0.1.0-preview.0.10.0, which also translates dates and times built from their parts, `string.Join` of values, groups and subqueries, a value of an ordered group's `First` and `Last`, `Max` and `Min` of an array of values (`GREATEST`/`LEAST`) and `string.Normalize`.
- A query of stored tables of several connections beside an in-memory root throws `NotSupportedException` saying it reads tables of more than one connection, where it said it reads sources other than stored tables.

## [0.1.0-preview.0.11.1] - 2026-11-25

### Fixed

- A query over a call of a query operator of a library's own (a method returning `source.Provider.CreateQuery(Call(method, ...))`) no longer evaluates the call again without end: inlining stops where it makes no progress, so the call stays in the tree, its arguments inlined, and is translated or refused with `NotSupportedException`. The same holds for two operators that call each other, an operator whose query holds its call again, and a query whose tree is a conversion of itself; an operator that refuses this provider with `NotSupportedException` when called is kept as well, and a capture kept that holds no query (a property whose query reads the property) is refused with `NotSupportedException` (#98).
- A `time` cell is read as `HH:mm:ss`, where its seconds were dropped, and a `time` or `datetime` cell keeps the fraction of its second (`.FFFFFFF`: `23:59:59.5`, `00:00:00.000001`, no trailing zeros), both when a table is enumerated and in translated SQL, so the text parses back to the value stored (#101).

## [0.1.0-preview.0.11.0] - 2026-11-11

### Added

- Support for .NET 11 (`net11.0` is added to the target frameworks; `net8.0`, `net9.0` and `net10.0` are kept).

### Changed

- Updated the `Linq.Expressions.Translation.PostgreSql` dependency to 0.1.0-preview.0.9.0, `Pure.Collections.Generic` to 0.1.0-preview.3.1.0, `Pure.Primitives` to 3.8.0, `Pure.Primitives.Abstractions` to 4.4.0, `Pure.Primitives.Choices` to 1.4.0, `Pure.Primitives.String.Operations` to 1.8.0, `Pure.RelationalSchema.HashCodes` to 3.4.0, `Pure.RelationalSchema.Storage` to 0.1.0-preview.8.1.0 and `Pure.RelationalSchema.Storage.PostgreSQL.Abstractions` to 0.1.0-preview.0.2.0.

## [0.1.0-preview.0.10.0] - 2026-11-09

### Added

- More result shapes are read: the members of value tuples and records, objects built with initializers, the key of a grouping, result selectors over the group of a `GroupBy` or `GroupJoin`, and the row of a left join through `DefaultIfEmpty`, which is `null` where its columns are all NULL.
- Cells of `ushort`, `uint` and `ulong` columns are parsed to their types, and unsigned numbers and bytes are read as results.
- Tables captured inside the lambdas of a query are inlined whatever type they are captured as: as `IStoredTableDataSet`, as `IEnumerable<IRow>` with `AsQueryable()`, through the indexer of a schema data set, or returned by a method.

### Changed

- Results are read as LINQ to Objects returns them. A NULL read into a non-nullable value throws `InvalidOperationException` instead of becoming the default of the type or a `NullReferenceException`. `MinBy` and `MaxBy` over no rows return `null` for a reference or nullable element and throw for a value type, and `FirstOrDefault`, `SingleOrDefault` and `LastOrDefault` return the default value given after their predicate.
- A parse with `DateTimeStyles.AssumeUniversal` is left to the translator, which reads the instant with the kind `Utc` instead of `Unspecified`. Hexadecimal, binary and unsigned number styles, which no cast honours, throw `NotSupportedException` before any statement runs.
- Updated the `Linq.Expressions.Translation.PostgreSql` dependency from 0.1.0-preview.0.7.1 to 0.1.0-preview.0.8.0. Results keep the order LINQ to Objects keeps (`ThenBy` after a second `OrderBy`, `Distinct`, `GroupBy` and `Concat` over ordered sources), `DateTime.Parse` honours its `DateTimeStyles`, and a `determined_hash` column is read as UTF-8 text with `CONVERT_FROM`.

### Fixed

- Asynchronous enumeration reads every row before returning the first, as synchronous enumeration does, so a query can run on the connection inside an `await foreach`; over a connection that is not a `DbConnection` it reads synchronously instead of throwing `InvalidCastException`.
- A set operation over constructed objects holding rows of different tables is rejected as one over the rows is.
- The quotes of a schema name are doubled in the `SELECT` of a table.

## [0.1.0-preview.0.9.1] - 2026-11-02

### Changed

- Updated the `Linq.Expressions.Translation.PostgreSql` dependency from 0.1.0-preview.0.7.0 to 0.1.0-preview.0.7.1. A one-row root of aggregates joined on either side of `SelectMany`, `Join` or `GroupJoin` is now a derived table holding the totals, joined to every row, instead of a statement that joins a `SELECT` without `FROM`. A paged inner source of `SelectMany` that does not read the outer element is joined as a plain derived table, and `JOIN LATERAL` is kept only for one that does.

## [0.1.0-preview.0.9.0] - 2026-10-28

### Added

- A cell parsed to its type is read as the column itself. `T.Parse(row.Cells[column].Value.TextValue, ...)` with `T` the column's type or a wider number (`bool`, `int`, `long`, `decimal`, `double`, `Guid`, `DateOnly`, `TimeOnly`, `DateTime`; with the invariant culture, any number styles and date styles that assume no local time) is the column, never NULL to the translator, so a join or filter on it compares the column with `=` (a hash or merge join, and the planner's statistics and indexes) instead of parsing the text PostgreSQL composed from it for every row; `string.IsNullOrEmpty(text) ? null : (T?)T.Parse(text)` is the nullable column, and `string.IsNullOrEmpty(text)` of such a column is its test for NULL. A `double`, `float`, `string` or `determined_hash` column is still read as text. A `datetime` or `time` column read so has its whole precision, where its cell text keeps seconds or minutes only, and an empty cell parsed bare is NULL, where the parse of the empty text fails in memory.

### Changed

- Updated the `Linq.Expressions.Translation.PostgreSql` dependency from 0.1.0-preview.0.6.3 to 0.1.0-preview.0.7.0: an aggregate over the rows a projection reads is a window aggregate (`COUNT(*) OVER ()`, ...) computed in the pass that reads the rows instead of a scalar subquery that reads the sources again, and a nullable value read as its value (`Nullable<T>.Value`, a cast) compares with `=`.

## [0.1.0-preview.0.8.3] - 2026-10-28

### Changed

- Updated the `Linq.Expressions.Translation.PostgreSql` dependency from 0.1.0-preview.0.6.2 to 0.1.0-preview.0.6.3. `DateOnly.Parse` and `DateTime.Parse` with the invariant culture read the text with `TO_DATE`/`TO_TIMESTAMP` and an explicit month-first format instead of a `REGEXP_REPLACE` per value, which made a date range join over a few thousand rows a side take minutes instead of seconds. ISO 8601 text and month names, previously left to the server's `DateStyle`, now fail on the server, and a two-digit year is read as the year itself.

## [0.1.0-preview.0.8.2] - 2026-10-28

### Changed

- Updated the `Linq.Expressions.Translation.PostgreSql` dependency from 0.1.0-preview.0.6.1 to 0.1.0-preview.0.6.2. An operand that throws when it is evaluated (a division by a captured zero, ...) in a branch of a conditional or on the right of `??`, `&&` or `||` no longer fails the translation, as LINQ to Objects evaluates it only for a row that reaches it. `DateOnly.Parse` and `DateTime.Parse` with the invariant culture read a numeric date month first, whatever the server's `DateStyle`.

## [0.1.0-preview.0.8.1] - 2026-10-28

### Changed

- Updated the `Linq.Expressions.Translation.PostgreSql` dependency from 0.1.0-preview.0.6.0 to 0.1.0-preview.0.6.1, which fixes the translation of left joins (`GroupJoin`, or `SelectMany` with `DefaultIfEmpty()`): an outer row without a match reads the default element, as LINQ to Objects yields it. It also makes a constant column of `Concat`/`Union`/`Intersect`/`Except` nullable when the other side's column is.

## [0.1.0-preview.0.8.0] - 2026-10-28

### Added

- `ExceptBy`, `IntersectBy`, `UnionBy`, `MinBy` and `MaxBy` are translated to one SQL statement instead of throwing `NotSupportedException`.

### Changed

- Updated the `Linq.Expressions.Translation.PostgreSql` dependency from 0.1.0-preview.0.5.1 to 0.1.0-preview.0.6.0.

## [0.1.0-preview.0.7.0] - 2026-10-27

### Added

- Cells of `date`, `time`, `double`, `float` and `determined_hash` columns are translated to the text enumeration gives them (`MM/dd/yyyy`, `HH:mm`, the shortest round-trip text of a number, the bytes as UTF-8 text); the exception for a column of an unknown type names the column and its type.
- Results holding `DateTime`, `DateOnly`, `TimeOnly` and `TimeSpan` values (and their nullable forms) are read from `timestamp`, `date`, `time` and `interval` results.
- `DistinctBy` is translated and its elements are read; the elements of `ExceptBy`, `IntersectBy`, `UnionBy`, `MinBy` and `MaxBy` are read too, though the translator still rejects those operators.
- One row of several aggregates over stored tables is read in one statement without `FROM` from a one-element in-memory root (`new[] { 0 }.AsQueryable().Select(_ => new { Orders = orders.LongCount(), ... })`).
- The results of `GroupJoin` and of set operations (`Union`, `Concat`, ...) that build objects are read.

### Fixed

- A NULL cell is read as empty text in a translated query, as it is when enumerated, so NULL cells compare, join, group and order like empty text (`COALESCE(..., '')`) instead of as SQL `NULL` (a NULL `bool` cell was `False`).

### Changed

- Updated the `Linq.Expressions.Translation.PostgreSql` dependency from 0.1.0-preview.0.4.0 to 0.1.0-preview.0.5.1.

## [0.1.0-preview.0.6.0] - 2026-10-26

### Added

- Queries over tables of several schemas of one connection (joins, correlated subqueries, set operations of scalars) are translated to one SQL statement instead of being split into one statement per schema and combined in memory.
- Cells of `datetime` columns are translated to their invariant text (`MM/dd/yyyy HH:mm:ss`).
- `row.Cells.Count` and `row.Cells.Keys` are translated as the columns of the row's table.
- Rows are read from projections: `Select`, `Join` and `SelectMany` results that are rows, and constructed objects (anonymous types, value tuples, ...) holding rows.
- `Cast<IRow>` and `OfType<IRow>` are translated.

### Changed

- The package is Native AOT compatible (`IsAotCompatible`): the entity types the translator maps are built from reflection objects instead of Reflection.Emit, and results are no longer executed through `EnumerableQuery`.
- A set operation over rows of different tables throws `NotSupportedException` instead of reaching PostgreSQL.
- A query that cannot run as one SQL statement — over several connections or other sources, or using an operator, member or result shape that cannot be translated — throws `NotSupportedException` (with the translator's exception as `InnerException` when the translator refused) instead of running partly in memory with LINQ to Objects.
- `IQueryProvider.Execute<TResult>` with a sequence result type returns rows and untyped sequences; other sequences are read by enumerating the query.
- Updated the `Linq.Expressions.Translation.PostgreSql` dependency from 0.1.0-preview.0.2.1 to 0.1.0-preview.0.4.0.

## [0.1.0-preview.0.5.0] - 2026-10-23

### Changed

- Updated the `Linq.Expressions.Translation.PostgreSql` dependency from 0.1.0-preview.0.2.0 to 0.1.0-preview.0.2.1.
- Updated the `Pure.Primitives.String.Operations` dependency from 1.6.0 to 1.7.0.

## [0.1.0-preview.0.4.0] - 2026-10-22

### Changed

- Updated the `Pure.Primitives.Choices` dependency from 1.2.2 to 1.3.0.
- Updated the `Pure.Primitives.String.Operations` dependency from 1.5.1 to 1.6.0.

## [0.1.0-preview.0.3.0] - 2026-10-22

### Changed

- Updated the `Pure.Primitives` dependency from 3.6.5 to 3.7.0.

## [0.1.0-preview.0.2.0] - 2026-10-16

### Added

- LINQ queries over stored table datasets of a single schema are now translated to SQL and executed in PostgreSQL instead of being filtered in memory.

### Changed

- `PostgreSqlStoredTableDataSet` now exposes a translating query `Expression` and `Provider`. Query shapes that cannot be translated, and queries spanning several schemas, still run in memory with LINQ to Objects.
- Added a dependency on `Linq.Expressions.Translation.PostgreSql` 0.1.0-preview.0.2.0.

## [0.1.0-preview.0.1.0] - 2026-10-15

### Added

- Initial release: querying (`PostgreSqlStoredSchemaDataSet`, `PostgreSqlStoredTableDataSet`) extracted from `Pure.RelationalSchema.Storage.PostgreSQL` 0.1.0-preview.8.1.2. `IPostgreSqlStoredSchemaDataSet` is provided by the new `Pure.RelationalSchema.Storage.PostgreSQL.Abstractions` package.

### Fixed

- Asynchronous row enumeration no longer disposes the caller-supplied connection.
