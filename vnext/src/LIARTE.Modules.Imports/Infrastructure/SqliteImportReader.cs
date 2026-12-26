using System.Globalization;
using System.Numerics;
using System.Text;
using LIARTE.Core;
using LIARTE.Modules.Imports.Application;
using LIARTE.Modules.Imports.Domain;
using Microsoft.Data.Sqlite;

namespace LIARTE.Modules.Imports.Infrastructure;

/// <summary>
/// Consultas à revisão aceita. Cada chamada fixa uma revisão e um instante do SQLite, portanto
/// indicadores, gráficos e registros nunca misturam versões, mesmo durante uma publicação.
/// </summary>
public sealed class SqliteImportReader(string databasePath, ImportCatalog catalog) : IImportReader
{
    private const int CachedAnalyses = 8;

    /// <summary>
    /// SUM do SQLite falha acima de 64 bits. Cada parcela é dividida em metades de 32 bits, somadas
    /// separadamente e recompostas em inteiro sem limite; exato até 2^31 linhas por grupo.
    /// </summary>
    private static string SplitSum(string expression) => $"sum(({expression}) >> 32), sum(({expression}) & 4294967295)";

    private readonly Lock _cacheLock = new();
    private readonly LinkedList<(string Key, MarketAnalysis Value)> _cache = new();

    public Task<RevisionInfo?> GetActiveRevisionAsync(CancellationToken cancellationToken) =>
        RunAsync(connection => StoreMapping.ReadRevision(connection, catalog, null), cancellationToken);

    public Task<ImportQueryResult> QueryAsync(Selection selection, long? revisionId, CancellationToken cancellationToken)
    {
        var valid = selection.Validated();
        return RunAsync(connection =>
        {
            var revision = RequireCoverage(connection, revisionId, valid.Period);
            var scope = new FactFilter(revision.Id, valid);
            var analysis = Analyze(connection, scope, valid, cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            return new ImportQueryResult(valid, revision, analysis, ReadPage(connection, scope, valid, analysis.Total.Records, cancellationToken));
        }, cancellationToken);
    }

    public Task<FilterOptions> GetOptionsAsync(MonthRange period, ImportBase importBase, CancellationToken cancellationToken) => RunAsync(connection =>
    {
        var revision = RequireCoverage(connection, null, period);
        using var command = connection.Command(
            """
            SELECT d.kind, d.code, d.display, d.source, max(m.month)
            FROM manifest m CROSS JOIN partition_dimensions u ON u.partition_id = m.partition_id CROSS JOIN dimensions d ON d.id = u.dimension_id
            WHERE m.revision_id=$1 AND m.base=$2 AND m.month BETWEEN $3 AND $4 GROUP BY d.id
            """, revision.Id, (int)importBase, period.Start.Index, period.End.Index);
        using var reader = command.ExecuteReader();
        var codes = new SortedDictionary<string, (int Month, CodeOption Option)>(StringComparer.Ordinal);
        var values = new Dictionary<DimensionKind, HashSet<string>>();
        while (reader.Read())
        {
            var kind = (DimensionKind)reader.GetInt32(0);
            if (kind == Dimension.Product(importBase))
            {
                // A descrição mais recente identifica o código; empates usam ordem estável.
                var option = new CodeOption(reader.GetString(1), reader.GetString(2), reader.GetString(3));
                var month = reader.GetInt32(4);
                if (!codes.TryGetValue(option.Code, out var current) || month > current.Month
                    || (month == current.Month && string.CompareOrdinal(option.Description, current.Option.Description) > 0))
                {
                    codes[option.Code] = (month, option);
                }
            }
            else
            {
                (values.TryGetValue(kind, out var set) ? set : values[kind] = new HashSet<string>(StringComparer.Ordinal)).Add(reader.GetString(2));
            }
        }

        IReadOnlyList<string> Sorted(DimensionKind kind) =>
            values.TryGetValue(kind, out var set) ? [.. set.OrderBy(SearchText.Key, StringComparer.Ordinal).ThenBy(value => value, StringComparer.Ordinal)] : [];
        return new FilterOptions(
            [.. codes.Values.Select(item => item.Option)], Sorted(DimensionKind.Country), Sorted(DimensionKind.State), Sorted(Dimension.Place(importBase)));
    }, cancellationToken);

    private RevisionInfo RequireCoverage(SqliteConnection connection, long? revisionId, MonthRange period)
    {
        var revision = StoreMapping.ReadRevision(connection, catalog, revisionId)
            ?? throw new CoverageUnavailableException(revisionId is null
                ? "A primeira carga da base local ainda não foi concluída."
                : "A revisão solicitada não está mais disponível nesta base.");
        var covered = revision.Coverage.Contains(period) && connection.Scalar<long>(
            "SELECT count(*) FROM manifest WHERE revision_id=$1 AND month BETWEEN $2 AND $3", revision.Id, period.Start.Index, period.End.Index) == period.Count * 2L;
        return covered
            ? revision
            : throw new CoverageUnavailableException($"O período não possui cobertura local completa. A base aceita cobre {revision.Coverage.Label}.");
    }

    private MarketAnalysis Analyze(SqliteConnection connection, FactFilter scope, Selection selection, CancellationToken cancellationToken)
    {
        lock (_cacheLock)
        {
            for (var node = _cache.First; node is not null; node = node.Next)
            {
                if (node.Value.Key == scope.CacheKey)
                {
                    _cache.Remove(node);
                    _cache.AddFirst(node);
                    return node.Value.Value;
                }
            }
        }

        var analysis = MarketAnalysis.Build(selection.Period, selection.Base, ReadCells(connection, scope, selection.Base));
        cancellationToken.ThrowIfCancellationRequested();
        lock (_cacheLock)
        {
            _cache.AddFirst((scope.CacheKey, analysis));
            if (_cache.Count > CachedAnalyses)
            {
                _cache.RemoveLast();
            }
        }

        return analysis;
    }

    private static List<AnalysisCell> ReadCells(SqliteConnection connection, FactFilter scope, ImportBase importBase)
    {
        const string Value = "f.fob + coalesce(f.freight, 0) + coalesce(f.insurance, 0)";
        using var command = scope.Command(connection,
            $"""
            WITH cells AS (
                SELECT m.month AS month, f.country_id AS country_id, f.product_id AS product_id, count(*) AS records,
                    {SplitSum("f.fob")}, {SplitSum("f.freight")}, {SplitSum("f.insurance")}, {SplitSum("f.kg")},
                    {SplitSum($"CASE WHEN f.kg = 0 THEN {Value} ELSE 0 END")}
                FROM {FactFilter.Source} WHERE {scope.Where}
                GROUP BY f.partition_id, f.country_id, f.product_id
            )
            SELECT cells.*, c.display, p.code, p.display FROM cells
            JOIN dimensions c ON c.id = cells.country_id JOIN dimensions p ON p.id = cells.product_id
            """);
        using var reader = command.ExecuteReader();
        var cells = new List<AnalysisCell>();
        BigInteger Sum(int column) => ((BigInteger)reader.GetInt64(column) << 32) + reader.GetInt64(column + 1);
        while (reader.Read())
        {
            var general = importBase == ImportBase.General;
            cells.Add(new AnalysisCell(
                Month.FromIndex(reader.GetInt32(0)), reader.GetString(14), reader.GetString(15), reader.GetString(16),
                new Aggregate(Sum(4), general ? Sum(6) : null, general ? Sum(8) : null, Sum(10), reader.GetInt64(3), Sum(12))));
        }

        return cells;
    }

    private static RecordPage ReadPage(
        SqliteConnection connection, FactFilter scope, Selection selection, long scopeRecords, CancellationToken cancellationToken)
    {
        var search = scope.WithSearch(selection.Search, selection.Period);
        long total = scopeRecords;
        if (search != scope)
        {
            using var count = search.Command(connection, $"SELECT count(*) FROM {FactFilter.Source} WHERE {search.Where}");
            total = (long)count.ExecuteScalar()!;
            cancellationToken.ThrowIfCancellationRequested();
        }

        var pages = (int)Math.Max(1, (total + selection.PageSize - 1) / selection.PageSize);
        var page = Math.Min(selection.Page, pages);
        var (join, order) = Order(selection);

        // A ordenação trabalha só com a chave e a posição; os rótulos são lidos apenas para a página.
        using var command = search.Command(connection,
            $"""
            WITH page AS (
                SELECT f.partition_id AS partition_id, f.position AS position, m.month AS month
                FROM {FactFilter.Source} {join} WHERE {search.Where} ORDER BY {order} LIMIT {selection.PageSize} OFFSET {(long)(page - 1) * selection.PageSize}
            )
            SELECT page.month, page.position, p.code, p.source, p.display, s.source, s.display, c.source, c.display, l.source,
                f.fob, f.freight, f.insurance, f.kg
            FROM page JOIN facts f ON f.partition_id = page.partition_id AND f.position = page.position
            JOIN dimensions p ON p.id = f.product_id JOIN dimensions s ON s.id = f.state_id
            JOIN dimensions c ON c.id = f.country_id JOIN dimensions l ON l.id = f.place_id
            """);
        using var reader = command.ExecuteReader();
        var rows = new List<ImportRecord>(selection.PageSize);
        while (reader.Read())
        {
            var month = Month.FromIndex(reader.GetInt32(0));
            rows.Add(new ImportRecord(
                ((long)month.Index << 32) | reader.GetInt64(1),
                new TradeFact
                {
                    Base = selection.Base,
                    Month = month,
                    Code = reader.GetString(2),
                    Description = reader.GetString(3),
                    State = reader.GetString(5),
                    Country = reader.GetString(7),
                    Place = reader.GetString(9),
                    FobCents = reader.GetInt64(10),
                    FreightCents = reader.IsDBNull(11) ? null : reader.GetInt64(11),
                    InsuranceCents = reader.IsDBNull(12) ? null : reader.GetInt64(12),
                    Kg = reader.GetInt64(13),
                },
                reader.GetString(4), reader.GetString(6), reader.GetString(8)));
        }

        // A junção não garante a ordem da subconsulta; reordenar uma página é imediato e exato.
        return new RecordPage(Sorted(rows, selection), total, page, pages);
    }

    private static (string Join, string Order) Order(Selection selection)
    {
        var direction = selection.Descending ? "DESC" : "ASC";
        var tie = $"m.month {direction}, f.position {direction}";
        (string Column, string Key)? dimension = selection.Sort switch
        {
            SortColumn.Product => ("product_id", "sort_key"),
            SortColumn.Code => ("product_id", "code"),
            SortColumn.State => ("state_id", "sort_key"),
            SortColumn.Country => ("country_id", "sort_key"),
            SortColumn.Place => ("place_id", "sort_key"),
            _ => null,
        };
        if (dimension is { } item)
        {
            return ($"CROSS JOIN dimensions d ON d.id = f.{item.Column}", $"d.{item.Key} {direction}, {tie}");
        }

        const string Value = "f.fob + coalesce(f.freight, 0) + coalesce(f.insurance, 0)";
        return selection.Sort switch
        {
            SortColumn.Period => ("", tie),
            SortColumn.Fob => ("", $"f.fob {direction}, {tie}"),
            SortColumn.Freight => ("", $"f.freight {direction}, {tie}"),
            SortColumn.Insurance => ("", $"f.insurance {direction}, {tie}"),
            SortColumn.Cif => ("", $"{Value} {direction}, {tie}"),
            SortColumn.Weight => ("", $"f.kg {direction}, {tie}"),

            // Sem peso não há preço: esses registros ficam ao final nas duas direções, na ordem da base.
            SortColumn.UnitPrice => ("",
                $"f.kg = 0, price_key({Value}, f.kg) {direction}, CASE WHEN f.kg = 0 THEN 1 ELSE {(selection.Descending ? -1 : 1)} END * ((m.month << 32) | f.position)"),
            _ => throw new ArgumentOutOfRangeException(nameof(selection)),
        };
    }

    private static IReadOnlyList<ImportRecord> Sorted(List<ImportRecord> rows, Selection selection)
    {
        int Compare(ImportRecord left, ImportRecord right)
        {
            if (selection.Sort == SortColumn.UnitPrice && (left.Fact.Kg == 0 || right.Fact.Kg == 0))
            {
                return left.Fact.Kg == 0 && right.Fact.Kg == 0 ? left.Ordinal.CompareTo(right.Ordinal) : left.Fact.Kg == 0 ? 1 : -1;
            }

            static int Text(string a, string b) => string.CompareOrdinal(SearchText.Key(a), SearchText.Key(b));
            var result = selection.Sort switch
            {
                SortColumn.Product => Text(left.Product, right.Product),
                SortColumn.Code => string.CompareOrdinal(left.Fact.Code, right.Fact.Code),
                SortColumn.State => Text(left.StateCode, right.StateCode),
                SortColumn.Country => Text(left.Country, right.Country),
                SortColumn.Place => Text(left.Fact.Place, right.Fact.Place),
                SortColumn.Fob => left.Fact.FobCents.CompareTo(right.Fact.FobCents),
                SortColumn.Freight => Nullable.Compare(left.Fact.FreightCents, right.Fact.FreightCents),
                SortColumn.Insurance => Nullable.Compare(left.Fact.InsuranceCents, right.Fact.InsuranceCents),
                SortColumn.Cif => left.ValueCents.CompareTo(right.ValueCents),
                SortColumn.Weight => left.Fact.Kg.CompareTo(right.Fact.Kg),
                SortColumn.UnitPrice => left.UnitPrice!.Value.CompareTo(right.UnitPrice!.Value),
                _ => 0,
            };
            result = result != 0 ? result : left.Ordinal.CompareTo(right.Ordinal);
            return selection.Descending ? -result : result;
        }

        rows.Sort(Compare);
        return rows;
    }

    private Task<T> RunAsync<T>(Func<SqliteConnection, T> action, CancellationToken cancellationToken) => Task.Run(() =>
    {
        try
        {
            using var connection = SqliteAccess.Open(databasePath, SqliteOpenMode.ReadWrite);
            using var interrupt = connection.InterruptOn(cancellationToken);
            connection.Execute("PRAGMA query_only=ON");
            cancellationToken.ThrowIfCancellationRequested();
            using var snapshot = connection.BeginTransaction(deferred: true);
            return action(connection);
        }
        catch (SqliteException exception)
        {
            throw SqliteAccess.Translate(exception, cancellationToken);
        }
    }, cancellationToken);
}

/// <summary>Condições parametrizadas de um recorte. Nenhum valor do usuário entra no texto SQL.</summary>
internal sealed class FactFilter
{
    /// <summary>O manifesto conduz a leitura: só as partições do período são percorridas.</summary>
    public const string Source = "manifest m CROSS JOIN facts f ON f.partition_id = m.partition_id";

    private readonly List<object> _parameters;
    private readonly ImportBase _base;

    public FactFilter(long revisionId, Selection selection)
    {
        _base = selection.Base;
        _parameters = [revisionId, (int)selection.Base, selection.Period.Start.Index, selection.Period.End.Index];
        var where = new StringBuilder("m.revision_id=$1 AND m.base=$2 AND m.month BETWEEN $3 AND $4");
        Append(where, "product_id", Dimension.Product(_base), "code", selection.Codes);
        Append(where, "country_id", DimensionKind.Country, "display", selection.Countries);
        Append(where, "state_id", DimensionKind.State, "display", selection.States);
        Append(where, "place_id", Dimension.Place(_base), "display", selection.Places);
        Where = where.ToString();
        CacheKey = Where + "\n" + string.Join('\u001f', _parameters.Select(value => Convert.ToString(value, CultureInfo.InvariantCulture)));
    }

    private FactFilter(FactFilter scope, string where, List<object> parameters)
    {
        _base = scope._base;
        _parameters = parameters;
        Where = where;
        CacheKey = "";
    }

    public string Where { get; }

    /// <summary>Identifica revisão e recorte. Identificadores de revisão nunca são reutilizados.</summary>
    public string CacheKey { get; }

    public SqliteCommand Command(SqliteConnection connection, string sql) => connection.Command(sql, [.. _parameters]);

    /// <summary>Todos os termos precisam aparecer no registro, em qualquer campo visível.</summary>
    public FactFilter WithSearch(string search, MonthRange period)
    {
        var terms = SearchText.Terms(search);
        if (terms.Count == 0)
        {
            return this;
        }

        var parameters = new List<object>(_parameters);
        var where = new StringBuilder(Where);
        foreach (var term in terms)
        {
            parameters.Add(term);
            var name = "$" + parameters.Count.ToString(CultureInfo.InvariantCulture);
            string Matches(string column, DimensionKind kind) =>
                $"f.{column} IN (SELECT id FROM dimensions WHERE kind={(int)kind} AND instr(search_key, {name}) > 0)";
            var months = period.Months.Where(month =>
                SearchText.Key($"{month} {month.Label}").Contains(term, StringComparison.Ordinal)).Select(month => month.Index);
            where.Append(" AND (").AppendJoin(" OR ",
                Matches("product_id", Dimension.Product(_base)), Matches("country_id", DimensionKind.Country),
                Matches("state_id", DimensionKind.State), Matches("place_id", Dimension.Place(_base)),
                $"m.month IN ({string.Join(',', months)})").Append(')');
        }

        return new FactFilter(this, where.ToString(), parameters);
    }

    private void Append(StringBuilder where, string column, DimensionKind kind, string field, IReadOnlyList<string> values)
    {
        if (values.Count == 0)
        {
            return;
        }

        where.Append(CultureInfo.InvariantCulture, $" AND f.{column} IN (SELECT id FROM dimensions WHERE kind={(int)kind} AND {field} IN (");
        for (var index = 0; index < values.Count; index++)
        {
            _parameters.Add(values[index]);
            where.Append(index == 0 ? "$" : ",$").Append(_parameters.Count);
        }

        where.Append("))");
    }
}
