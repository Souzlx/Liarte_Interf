using System.Text;
using System.Text.RegularExpressions;
using LIARTE.Modules.Imports.Application;
using LIARTE.Modules.Imports.Domain;
using SkiaSharp;

namespace LIARTE.Modules.Imports.Reports;

/// <summary>Marca e fontes incorporadas ao PDF. Sem as fontes, usa as do sistema.</summary>
public sealed record ReportAssets(byte[] Logo, byte[]? RegularFont = null, byte[]? BoldFont = null);

/// <summary>Relação comercial em A4, com o cabeçalho da tabela repetido em cada página. Medidas em pontos.</summary>
internal sealed partial class PdfReport : IDisposable
{
    private const float Millimeter = 72f / 25.4f;
    private const float PageWidth = 210 * Millimeter;
    private const float PageHeight = 297 * Millimeter;
    private const float Margin = 12 * Millimeter;
    private const float Bottom = PageHeight - (15 * Millimeter);
    private const float RuleY = 19 * Millimeter;
    private const float Padding = 3.5f;
    private const float Leading = 8.4f;
    private const int MaximumFilterLines = 12;
    private const int LogoPixels = 567;

    private static readonly (string Title, float Width, SKTextAlign Align)[] Columns =
    [
        ("Descrição NCM", 45 * Millimeter, SKTextAlign.Left), ("UF", 16 * Millimeter, SKTextAlign.Center), ("País", 30 * Millimeter, SKTextAlign.Left),
        ("URF", 50 * Millimeter, SKTextAlign.Left), ("Peso líq. (kg)", 25 * Millimeter, SKTextAlign.Right), ("US$/kg", 20 * Millimeter, SKTextAlign.Right),
    ];

    private static readonly SKColor Ink = new(0x14, 0x26, 0x38);
    private static readonly SKColor Muted = new(0x4B, 0x64, 0x78);
    private static readonly SKColor Navy = new(0x1F, 0x4E, 0x78);
    private static readonly SKColor Grid = new(0xB8, 0xC7, 0xD3);
    private static readonly SKColor Band = new(0xEE, 0xF4, 0xF8);
    private static readonly SKColor Accent = new(0x18, 0xB7, 0xB1);

    private readonly SKTypeface _regular;
    private readonly SKTypeface _bold;
    private readonly SKImage _logo;
    private readonly SKPaint _paint = new() { IsAntialias = true };

    public PdfReport(ReportAssets assets)
    {
        _logo = LoadLogo(assets.Logo);
        _regular = Load(assets.RegularFont, SKFontStyle.Normal);
        _bold = Load(assets.BoldFont, SKFontStyle.Bold);
    }

    /// <returns>Quantidade de páginas.</returns>
    public int Write(Stream destination, IReadOnlyList<ReportRow> rows, RevisionInfo revision, Selection selection, DateTimeOffset now, CancellationToken cancellationToken)
    {
        using var body = Font(_regular, 7);
        using var small = Font(_regular, 7.2f);
        var filters = Wrap(ReportText.Filters(selection), small, PageWidth - (2 * Margin));
        if (filters.Count > MaximumFilterLines)
        {
            filters = [.. filters.Take(MaximumFilterLines - 1), $"… e mais filtros. A lista completa tem {selection.Codes.Count + selection.Countries.Count + selection.States.Count + selection.Places.Count} valores."];
        }

        var top = RuleY + (4 * Millimeter);
        var pages = Paginate([.. rows.Select(row => Layout(row, body))], top + (filters.Count == 0 ? 0 : (filters.Count * Leading) + 6), top);
        var metadata = new SKDocumentPdfMetadata
        {
            Title = $"{(revision.IsSimulated ? "Dados sintéticos - " : "")}Importações filtradas - {selection.Period.Start} a {selection.Period.End}",
            Author = "LIARTE",
            Creator = "LIARTE",
            Subject = "Relação filtrada de importações para impressão",
            Creation = now.UtcDateTime,
            Modified = now.UtcDateTime,
            EncodingQuality = 101,
            RasterDpi = 300,
        };
        using var document = SKDocument.CreatePdf(destination, metadata) ?? throw new ExportException("Não foi possível iniciar o PDF.");
        var number = 0;
        for (var page = 0; page < pages.Count; page++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var canvas = document.BeginPage(PageWidth, PageHeight);
            DrawFrame(canvas, revision, selection.Period, page + 1, pages.Count);
            var y = top;
            if (page == 0 && filters.Count > 0)
            {
                foreach (var line in filters)
                {
                    Text(canvas, line, Margin, y + 5.5f, small, Muted);
                    y += Leading;
                }

                y += 6;
            }

            y = DrawHeader(canvas, y);
            foreach (var row in pages[page])
            {
                DrawRow(canvas, row, y, ++number % 2 == 0);
                y += row.Height;
            }

            document.EndPage();
        }

        document.Close();
        return pages.Count;
    }

    /// <summary>Confere se o arquivo gravado terminou e contém as páginas previstas.</summary>
    public static void Verify(string path, int pages)
    {
        var text = Encoding.Latin1.GetString(File.ReadAllBytes(path));
        if (!text.StartsWith("%PDF-", StringComparison.Ordinal) || !text.TrimEnd().EndsWith("%%EOF", StringComparison.Ordinal) || PageObject().Count(text) != pages)
        {
            throw new ExportException("O PDF gravado não passou na conferência. O arquivo não foi publicado.");
        }
    }

    public void Dispose()
    {
        _paint.Dispose();
        _logo.Dispose();
        _regular.Dispose();
        _bold.Dispose();
    }

    private sealed record RowLayout(IReadOnlyList<IReadOnlyList<string>> Cells, float Height);

    private static float HeaderHeight => Leading + (2 * Padding);

    private static RowLayout Layout(ReportRow row, SKFont font)
    {
        string[] values = [row.Description, row.State, row.Country, row.Port, ReportText.Compact(row.Kg, 0), ReportText.Compact(row.Price, 3)];
        IReadOnlyList<string>[] cells = [.. values.Select((value, index) => Wrap(value, font, Columns[index].Width - (2 * Padding)))];
        return new RowLayout(cells, (cells.Max(lines => lines.Count) * Leading) + (2 * Padding));
    }

    private static List<List<RowLayout>> Paginate(IReadOnlyList<RowLayout> rows, float firstTop, float top)
    {
        var pages = new List<List<RowLayout>> { new() };
        var y = firstTop + HeaderHeight;
        foreach (var row in rows)
        {
            if (y + row.Height > Bottom && pages[^1].Count > 0)
            {
                pages.Add([]);
                y = top + HeaderHeight;
            }

            pages[^1].Add(row);
            y += row.Height;
        }

        return pages;
    }

    private void DrawFrame(SKCanvas canvas, RevisionInfo revision, MonthRange period, int page, int pages)
    {
        var width = 24 * Millimeter;
        var height = width * _logo.Height / _logo.Width;
        var bottom = 14.5f * Millimeter;
        canvas.DrawImage(_logo, new SKRect(Margin, bottom - height, Margin + width, bottom), new SKSamplingOptions(SKCubicResampler.Mitchell), _paint);
        using var title = Font(_bold, 11);
        using var detail = Font(_regular, 7.5f);
        using var footer = Font(_regular, 6.5f);
        Text(canvas, revision.IsSimulated ? "Importações filtradas (dados sintéticos)" : "Importações filtradas", 42 * Millimeter, 11 * Millimeter, title, Ink);
        Text(canvas, $"Período: {period.Start} a {period.End}", PageWidth - Margin, 11 * Millimeter, detail, Muted, SKTextAlign.Right);
        Line(canvas, Margin, RuleY, PageWidth - Margin, RuleY, Accent, 0.8f);
        Text(canvas, "Só registros acima de 1.000 kg, sem aeroportos. US$/kg: CIF ponderado pelo peso.", Margin, PageHeight - (9.5f * Millimeter), footer, Muted);
        Text(canvas, ReportText.Provenance(revision), Margin, PageHeight - (6.5f * Millimeter), footer, Muted);
        Text(canvas, $"Página {page} de {pages}", PageWidth - Margin, PageHeight - (6.5f * Millimeter), footer, Muted, SKTextAlign.Right);
    }

    private float DrawHeader(SKCanvas canvas, float y)
    {
        using var font = Font(_bold, 7);
        var x = Left;
        foreach (var (title, width, _) in Columns)
        {
            Fill(canvas, x, y, width, HeaderHeight, Navy);
            Box(canvas, x, y, width, HeaderHeight);
            Text(canvas, title, x + (width / 2), y + Padding + 6.2f, font, SKColors.White, SKTextAlign.Center);
            x += width;
        }

        return y + HeaderHeight;
    }

    private void DrawRow(SKCanvas canvas, RowLayout row, float y, bool banded)
    {
        using var font = Font(_regular, 7);
        var x = Left;
        for (var index = 0; index < Columns.Length; index++)
        {
            var (_, width, align) = Columns[index];
            if (banded)
            {
                Fill(canvas, x, y, width, row.Height, Band);
            }

            Box(canvas, x, y, width, row.Height);
            var anchor = align switch { SKTextAlign.Right => x + width - Padding, SKTextAlign.Center => x + (width / 2), _ => x + Padding };
            var baseline = y + ((row.Height - (row.Cells[index].Count * Leading)) / 2) + 6.2f;
            foreach (var line in row.Cells[index])
            {
                Text(canvas, line, anchor, baseline, font, Ink, align);
                baseline += Leading;
            }

            x += width;
        }
    }

    private static float Left => (PageWidth - Columns.Sum(column => column.Width)) / 2;

    /// <summary>Quebra por palavras; uma palavra maior que a coluna é dividida, nunca cortada.</summary>
    internal static List<string> Wrap(string text, SKFont font, float width)
    {
        var lines = new List<string>();
        var line = "";
        foreach (var word in text.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            var candidate = line.Length == 0 ? word : $"{line} {word}";
            if (font.MeasureText(candidate) <= width)
            {
                line = candidate;
                continue;
            }

            if (line.Length > 0)
            {
                lines.Add(line);
            }

            var rest = word;
            while (font.MeasureText(rest) > width)
            {
                var fits = Math.Max(1, font.BreakText(rest, width));
                fits = fits < rest.Length && char.IsLowSurrogate(rest[fits]) ? Math.Max(2, fits - 1) : fits;
                lines.Add(rest[..fits]);
                rest = rest[fits..];
            }

            line = rest;
        }

        if (line.Length > 0)
        {
            lines.Add(line);
        }

        return lines;
    }

    private void Text(SKCanvas canvas, string text, float x, float y, SKFont font, SKColor color, SKTextAlign align = SKTextAlign.Left)
    {
        _paint.Style = SKPaintStyle.Fill;
        _paint.Color = color;
        canvas.DrawText(text, x, y, align, font, _paint);
    }

    private void Fill(SKCanvas canvas, float x, float y, float width, float height, SKColor color)
    {
        _paint.Style = SKPaintStyle.Fill;
        _paint.Color = color;
        canvas.DrawRect(x, y, width, height, _paint);
    }

    private void Box(SKCanvas canvas, float x, float y, float width, float height)
    {
        _paint.Style = SKPaintStyle.Stroke;
        _paint.Color = Grid;
        _paint.StrokeWidth = 0.35f;
        canvas.DrawRect(x, y, width, height, _paint);
    }

    private void Line(SKCanvas canvas, float x0, float y0, float x1, float y1, SKColor color, float width)
    {
        _paint.Style = SKPaintStyle.Stroke;
        _paint.Color = color;
        _paint.StrokeWidth = width;
        canvas.DrawLine(x0, y0, x1, y1, _paint);
    }

    /// <summary>Reduz a marca para a resolução de impressão; o original multiplicaria o tamanho do arquivo.</summary>
    private static SKImage LoadLogo(byte[] content)
    {
        using var original = SKImage.FromEncodedData(content)
            ?? throw new ExportException("A marca do relatório não pôde ser carregada. Repare a instalação do aplicativo.");
        var width = Math.Min(LogoPixels, original.Width);
        var info = new SKImageInfo(width, Math.Max(1, original.Height * width / original.Width), SKColorType.Rgba8888, SKAlphaType.Premul);
        using var surface = SKSurface.Create(info);
        surface.Canvas.Clear(SKColors.Transparent);
        surface.Canvas.DrawImage(original, new SKRect(0, 0, info.Width, info.Height), new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear));
        return surface.Snapshot();
    }

    private static SKFont Font(SKTypeface typeface, float size) => new(typeface, size) { Subpixel = true, Hinting = SKFontHinting.None };

    private static SKTypeface Load(byte[]? font, SKFontStyle style)
    {
        if (font is null)
        {
            return SKTypeface.FromFamilyName(null, style);
        }

        using var data = SKData.CreateCopy(font);
        return SKTypeface.FromData(data) ?? throw new ExportException("A fonte do relatório não pôde ser carregada. Repare a instalação do aplicativo.");
    }

    [GeneratedRegex(@"/Type\s*/Page\b")]
    private static partial Regex PageObject();
}
