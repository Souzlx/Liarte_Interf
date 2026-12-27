using LIARTE.Modules.Imports.Domain;

namespace LIARTE.Modules.Imports.Application;

/// <summary>Quanto da consulta vai para o arquivo.</summary>
public enum ExportScope
{
    /// <summary>As duas bases, com todo o período consultado e sem os demais filtros.</summary>
    FullPeriod,

    /// <summary>Somente a base, os filtros e a busca em uso na tela.</summary>
    Selection,
}

/// <param name="Format">Tipo do arquivo.</param>
/// <param name="Scope">O PDF é sempre do recorte.</param>
/// <param name="Selection">Consulta que originou o pedido.</param>
/// <param name="RevisionId">Revisão que estava na tela; uma atualização posterior não muda o arquivo.</param>
/// <param name="Destination">Arquivo final. Só é substituído depois de o novo ser conferido.</param>
public sealed record ExportRequest(ExportFormat Format, ExportScope Scope, Selection Selection, long RevisionId, string Destination)
{
    /// <summary>Nome sugerido. Um arquivo de demonstração nunca se confunde com um relatório real.</summary>
    public static string FileName(ExportFormat format, ExportScope scope, MonthRange period, bool simulated)
    {
        var name = format == ExportFormat.Pdf ? "IMPORTACOES_FILTRADAS" : scope == ExportScope.FullPeriod ? "IMPORTACAO" : "IMPORTACAO_RECORTE";
        return $"{(simulated ? "DEMONSTRACAO_" : "")}{name}_{period.Start}_{period.End}.{(format == ExportFormat.Pdf ? "pdf" : "xlsx")}";
    }
}

/// <summary>Gera o arquivo pedido e só substitui o destino depois de conferi-lo.</summary>
public interface IImportExporter
{
    Task<ExportResult> ExportAsync(ExportRequest request, IProgress<ExportProgress>? progress, CancellationToken cancellationToken);
}

/// <summary>Leituras sucessivas da mesma revisão, dentro de uma única transação.</summary>
public interface IImportSnapshot
{
    RevisionInfo Revision { get; }

    /// <summary>Indicadores do recorte. A busca não participa, como na tela.</summary>
    MarketAnalysis Analyze(Selection selection);

    /// <summary>Todos os registros de um mês do recorte, incluindo a busca, na ordem da base.</summary>
    IReadOnlyList<ImportRecord> Read(Selection selection, Month month);
}

/// <summary>Dá acesso a leituras longas de uma revisão fixa, mesmo que uma atualização termine no meio.</summary>
public interface IImportSnapshotReader
{
    /// <summary>Executa a leitura fora da interface. Recusa períodos sem cobertura e revisões já descartadas.</summary>
    Task<T> ReadSnapshotAsync<T>(MonthRange period, long revisionId, Func<IImportSnapshot, T> read, CancellationToken cancellationToken);
}
