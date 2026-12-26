using System.Security.Cryptography;
using System.Text.Json;
using LIARTE.Core;
using LIARTE.Modules.Imports.Application;
using LIARTE.Modules.Imports.Domain;

namespace LIARTE.Modules.Imports.Reports;

/// <summary>
/// Gera, confere e só então publica o arquivo. A leitura fica presa à revisão da tela, em uma única
/// transação, e o arquivo anterior permanece até a troca final.
/// </summary>
/// <param name="reader">Leitura da base local.</param>
/// <param name="catalog">NCMs e produtos acompanhados.</param>
/// <param name="assets">Marca e fontes do PDF, carregadas no primeiro uso.</param>
/// <param name="auditDirectory">Recebe a proveniência de cada arquivo, identificada pelo SHA-256.</param>
/// <param name="time">Relógio.</param>
public sealed class ImportExporter(IImportSnapshotReader reader, ImportCatalog catalog, Func<ReportAssets> assets, string auditDirectory, TimeProvider? time = null) : IImportExporter
{
    private readonly TimeProvider _time = time ?? TimeProvider.System;

    public async Task<ExportResult> ExportAsync(ExportRequest request, IProgress<ExportProgress>? progress, CancellationToken cancellationToken)
    {
        var pdf = request.Format == ExportFormat.Pdf;
        if (pdf && (request.Scope != ExportScope.Selection || request.Selection.Base != ImportBase.General))
        {
            throw new ExportException("O PDF comercial usa a base geral, por NCM e URF. Troque a base para gerar o relatório.");
        }

        var destination = Path.GetFullPath(request.Destination);
        if (!string.Equals(Path.GetExtension(destination), pdf ? ".pdf" : ".xlsx", StringComparison.OrdinalIgnoreCase))
        {
            throw new ExportException($"Escolha um arquivo {(pdf ? ".pdf" : ".xlsx")}.");
        }

        var temporary = Path.Combine(Path.GetDirectoryName(destination)!, $".liarte-{Guid.NewGuid():N}{Path.GetExtension(destination)}");
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
            var (records, rows, pages, revision) = await reader.ReadSnapshotAsync(
                request.Selection.Period, request.RevisionId,
                snapshot => pdf ? WritePdf(snapshot, request, temporary, progress, cancellationToken) : WriteExcel(snapshot, request, temporary, progress, cancellationToken),
                cancellationToken).ConfigureAwait(false);
            progress?.Report(new ExportProgress(0.98, "Salvando o arquivo conferido"));
            var digest = await DigestAsync(temporary, cancellationToken).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            File.Move(temporary, destination, overwrite: true);
            Record(request, destination, digest, records, revision);
            return new ExportResult(destination, digest, records, rows, pages);
        }
        catch (UnauthorizedAccessException exception)
        {
            throw new ExportException($"Não foi possível salvar {Path.GetFileName(destination)}. Se ele estiver aberto, feche-o e tente novamente.", exception);
        }
        catch (Exception exception) when (exception is IOException or InvalidDataException or System.Xml.XmlException)
        {
            throw new ExportException($"Não foi possível salvar {Path.GetFileName(destination)}. Confira o espaço em disco e, se o arquivo estiver aberto, feche-o.", exception);
        }
        finally
        {
            Discard(temporary);
        }
    }

    private (long, long, int?, RevisionInfo) WriteExcel(
        IImportSnapshot snapshot, ExportRequest request, string path, IProgress<ExportProgress>? progress, CancellationToken cancellationToken)
    {
        var workbook = new ImportWorkbook(snapshot, catalog, request, progress);
        long records;
        using (var stream = Create(path))
        {
            records = workbook.Write(stream, _time.GetUtcNow(), cancellationToken);
            stream.Flush(flushToDisk: true);
        }

        workbook.Verify(path, cancellationToken);
        return (records, records, null, snapshot.Revision);
    }

    private (long, long, int?, RevisionInfo) WritePdf(
        IImportSnapshot snapshot, ExportRequest request, string path, IProgress<ExportProgress>? progress, CancellationToken cancellationToken)
    {
        var (step, period) = (0, request.Selection.Period);
        var (rows, records) = ReportRow.Consolidate(snapshot, request.Selection,
            month => progress?.Report(new ExportProgress(0.6 * step++ / period.Count, $"Aplicando os filtros, {month.InlineLabel}")));
        if (rows.Count == 0)
        {
            throw new ExportException("Nenhuma importação deste recorte entra no PDF. Ele considera só registros acima de 1.000 kg e exclui aeroportos.");
        }

        progress?.Report(new ExportProgress(0.65, "Montando as páginas"));
        int pages;
        using (var report = new PdfReport(assets()))
        using (var stream = Create(path))
        {
            pages = report.Write(stream, rows, snapshot.Revision, request.Selection, _time.GetUtcNow(), cancellationToken);
            stream.Flush(flushToDisk: true);
        }

        PdfReport.Verify(path, pages);
        return (records, rows.Count, pages, snapshot.Revision);
    }

    /// <summary>A falta do registro não invalida um arquivo já salvo e conferido.</summary>
    private void Record(ExportRequest request, string destination, string digest, long records, RevisionInfo revision)
    {
        try
        {
            AtomicFile.Write(Path.Combine(auditDirectory, digest + ".json"), JsonSerializer.SerializeToUtf8Bytes(new
            {
                format = request.Format.ToString(),
                scope = request.Scope.ToString(),
                file = destination,
                sha256 = digest,
                savedAt = _time.GetUtcNow(),
                records,
                criteria = ReportText.Criteria(revision, request).ToDictionary(item => item.Name, item => item.Value),
                revision = new { revision.Id, revision.Digest, revision.Source, revision.AcceptedAt, revision.CheckedAt, revision.Publication },
            }));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
        }
    }

    private static FileStream Create(string path) => new(path, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None, 1 << 16);

    private static async Task<string> DigestAsync(string path, CancellationToken cancellationToken)
    {
        await using var stream = File.OpenRead(path);
        return Convert.ToHexStringLower(await SHA256.HashDataAsync(stream, cancellationToken).ConfigureAwait(false));
    }

    private static void Discard(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
        }
    }
}
