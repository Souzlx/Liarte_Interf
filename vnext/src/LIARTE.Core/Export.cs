namespace LIARTE.Core;

/// <summary>Formatos de arquivo que um módulo pode oferecer.</summary>
public enum ExportFormat
{
    Excel,
    Pdf,
}

/// <summary>Andamento de uma exportação: fração de 0 a 1 e a etapa em curso.</summary>
public sealed record ExportProgress(double Fraction, string Message);

/// <param name="Path">Arquivo gravado.</param>
/// <param name="Sha256">Identidade do conteúdo, também usada no registro de proveniência.</param>
/// <param name="Records">Registros da base que compõem o arquivo.</param>
/// <param name="Rows">Linhas do PDF depois da consolidação; no Excel, igual aos registros.</param>
/// <param name="Pages">Páginas do PDF.</param>
public sealed record ExportResult(string Path, string Sha256, long Records, long Rows, int? Pages);

/// <summary>O arquivo não foi gerado; um arquivo anterior com o mesmo nome continua intacto.</summary>
public sealed class ExportException(string message, Exception? inner = null) : Exception(message, inner);
