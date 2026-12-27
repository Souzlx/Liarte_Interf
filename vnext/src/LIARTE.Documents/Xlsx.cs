using System.Globalization;
using System.IO.Compression;
using System.Numerics;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;

namespace LIARTE.Documents;

/// <summary>O que uma célula guarda. Vazio é diferente de zero: representa um dado que a fonte não tem.</summary>
internal enum CellKind
{
    Empty,
    Text,
    Number,
}

/// <summary>Valor de uma célula. Números são o texto decimal exato, sem passar por ponto flutuante.</summary>
internal readonly record struct Cell(CellKind Kind, string Value, bool HasCents = false)
{
    /// <summary>O Excel guarda 15 dígitos significativos; além disso ele mudaria o valor ao abrir.</summary>
    private const int ExcelDigits = 15;

    /// <summary>O Excel conta um 29/02/1900 que não existiu; a partir de março de 1900 esta origem compensa.</summary>
    private static readonly DateOnly ExcelEpoch = new(1899, 12, 30);

    public static readonly Cell Empty = new(CellKind.Empty, "");

    public static Cell Text(string value) => value.Length == 0 ? Empty : new(CellKind.Text, value);

    public static Cell Whole(BigInteger value) => Exact(value, 0);

    /// <summary>Milionésimos da unidade, sem arredondar.</summary>
    public static Cell Quantity(BigInteger millionths)
    {
        var decimals = 6;
        while (decimals > 0 && (millionths % 10).IsZero)
        {
            (millionths, decimals) = (millionths / 10, decimals - 1);
        }

        return Exact(millionths, decimals);
    }

    /// <summary>Data como o Excel a conta, para ordenar e filtrar.</summary>
    public static Cell Date(DateOnly day) => Whole(day.DayNumber - ExcelEpoch.DayNumber);

    public static Cell Money(BigInteger cents) => cents % 100 == 0 ? Exact(cents / 100, 0) : Exact(cents, 2);

    /// <summary>Razões são derivadas dos valores exatos ao lado; 17 dígitos preservam todo o número que o Excel comporta.</summary>
    public static Cell Ratio(ExactRatio? value)
    {
        if (value is not { } ratio)
        {
            return Empty;
        }

        var decimals = Math.Max(0, 18 - (Digits(ratio.Numerator) - Digits(ratio.Denominator)));
        return new(CellKind.Number, Decimal(ratio.RoundScaled(decimals), decimals));
    }

    private static int Digits(BigInteger value) => BigInteger.Abs(value).ToString(CultureInfo.InvariantCulture).Length;

    private static Cell Exact(BigInteger units, int decimals) => Digits(units) <= ExcelDigits
        ? new(CellKind.Number, Decimal(units, decimals), decimals > 0)
        : throw new ExportException("Um valor tem mais de 15 dígitos e o Excel o arredondaria. O arquivo não foi gerado.");

    private static string Decimal(BigInteger units, int decimals)
    {
        var digits = BigInteger.Abs(units).ToString(CultureInfo.InvariantCulture).PadLeft(decimals + 1, '0');
        var text = decimals == 0 ? digits : (digits[..^decimals] + "." + digits[^decimals..]).TrimEnd('0').TrimEnd('.');
        return units.Sign < 0 ? "-" + text : text;
    }
}

/// <summary>Formato numérico da coluna no Excel. O valor gravado é exato; o formato só muda a exibição.</summary>
internal enum ColumnFormat
{
    Text,
    Count,
    Money,
    Weight,
    UnitPrice,
    Percent,
    Real,
    Quantity,
    Decimal,
    Date,
}

/// <param name="Title">Cabeçalho.</param>
/// <param name="Format">Máscara e tratamento do conteúdo.</param>
/// <param name="Width">Largura em caracteres.</param>
/// <param name="Wraps">Quebra o texto e aumenta a altura da linha.</param>
internal sealed record Column(string Title, ColumnFormat Format, int Width, bool Wraps = false);

/// <summary>Aparência de uma aba: nome, cor, colunas e orientação de impressão.</summary>
internal sealed record SheetLayout(string Name, string TabColor, IReadOnlyList<Column> Columns, bool Landscape = true, int MaximumHeight = 60, int LineHeightTenths = 150);

/// <param name="Rows">Linhas de dados, sem o cabeçalho.</param>
/// <param name="Digest">Resumo de todas as células na ordem da planilha.</param>
/// <param name="Totals">Soma em centavos ou quilos das colunas de valor e peso; zero nas demais.</param>
internal sealed record SheetContent(string Name, long Rows, string Digest, IReadOnlyList<BigInteger> Totals);

/// <summary>Acumula o conteúdo de uma aba. A mesma classe serve à gravação e à releitura, para compará-las.</summary>
internal sealed class SheetTally(SheetLayout layout) : IDisposable
{
    private readonly IncrementalHash _hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
    private readonly BigInteger[] _totals = new BigInteger[layout.Columns.Count];
    private readonly StringBuilder _line = new();
    private long _lines;

    public void Add(IReadOnlyList<Cell> cells)
    {
        _line.Clear();
        for (var index = 0; index < layout.Columns.Count; index++)
        {
            var cell = index < cells.Count ? cells[index] : Cell.Empty;
            _line.Append((int)cell.Kind).Append(cell.Value.Length).Append(':').Append(cell.Value);
            if (_lines > 0 && cell.Kind == CellKind.Number && Places(layout.Columns[index].Format) is { } places)
            {
                // A conversão exata só conhece valores publicados, que nunca são negativos; o estoque pode ser.
                var negative = cell.Value[0] == '-';
                var value = ExactNumbers.ParsePublished(negative ? cell.Value[1..] : cell.Value, places);
                _totals[index] += negative ? -value : value;
            }
        }

        _hash.AppendData(Encoding.UTF8.GetBytes(_line.Append('\n').ToString()));
        _lines++;
    }

    /// <summary>Casas do inteiro somado; nulo nas colunas que não se somam.</summary>
    private static int? Places(ColumnFormat format) => format switch
    {
        ColumnFormat.Money or ColumnFormat.Real => 2,
        ColumnFormat.Weight or ColumnFormat.Count => 0,
        ColumnFormat.Quantity => 6,
        _ => null,
    };

    public SheetContent Finish() => new(layout.Name, _lines - 1, Convert.ToHexStringLower(_hash.GetHashAndReset()), _totals);

    public void Dispose() => _hash.Dispose();
}

/// <summary>
/// Gravador sequencial de planilhas OOXML com o formato dos relatórios da LIARTE. Escreve linha a linha,
/// então o tamanho da base não determina o uso de memória.
/// </summary>
internal sealed partial class XlsxWriter : IDisposable
{
    public const string Main = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    private const string Relations = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
    private const string PackageRelations = "http://schemas.openxmlformats.org/package/2006/relationships";
    private const int FirstCustomFormat = 164;

    private static readonly string[] Formats = ["\"US$\" #,##0", "\"US$\" #,##0.00", "#,##0 \"kg\"", "\"R$\" #,##0.00", "#,##0.000", "#,##0.0"];
    private readonly ZipArchive _archive;
    private readonly Dictionary<string, int> _strings = new(StringComparer.Ordinal);
    private readonly List<string> _orderedStrings = [];
    private readonly List<(SheetLayout Layout, long Rows)> _sheets = [];
    private readonly List<SheetContent> _contents = [];
    private XmlWriter? _sheet;
    private SheetLayout? _layout;
    private SheetTally? _tally;
    private int _row;

    public XlsxWriter(Stream destination) => _archive = new ZipArchive(destination, ZipArchiveMode.Create, leaveOpen: true);

    public IReadOnlyList<SheetContent> Contents => _contents;

    public void BeginSheet(SheetLayout layout)
    {
        if (layout.Name.Length is 0 or > 31 || _sheets.Any(sheet => string.Equals(sheet.Layout.Name, layout.Name, StringComparison.OrdinalIgnoreCase)))
        {
            throw new InvalidOperationException("Nome de aba inválido ou repetido.");
        }

        _layout = layout;
        _tally = new SheetTally(layout);
        _row = 0;
        _sheet = OpenPart($"xl/worksheets/sheet{_sheets.Count + 1}.xml");
        _sheet.WriteStartElement("worksheet", Main);
        _sheet.WriteStartElement("sheetPr");
        _sheet.WriteStartElement("tabColor");
        _sheet.WriteAttributeString("rgb", "FF" + layout.TabColor);
        _sheet.WriteEndElement();
        _sheet.WriteStartElement("pageSetUpPr");
        _sheet.WriteAttributeString("fitToPage", "1");
        _sheet.WriteEndElement();
        _sheet.WriteEndElement();

        // Cabeçalho congelado, sem linhas de grade, com zoom de 90%.
        _sheet.WriteRaw("<sheetViews><sheetView showGridLines=\"0\" zoomScale=\"90\" workbookViewId=\"0\"><pane ySplit=\"1\" topLeftCell=\"A2\" activePane=\"bottomLeft\" state=\"frozen\"/><selection pane=\"bottomLeft\" activeCell=\"A2\" sqref=\"A2\"/></sheetView></sheetViews><sheetFormatPr defaultRowHeight=\"15\"/>");
        _sheet.WriteStartElement("cols");
        for (var index = 0; index < layout.Columns.Count; index++)
        {
            _sheet.WriteStartElement("col");
            _sheet.WriteAttributeString("min", Number(index + 1));
            _sheet.WriteAttributeString("max", Number(index + 1));
            _sheet.WriteAttributeString("width", Number(layout.Columns[index].Width));
            _sheet.WriteAttributeString("customWidth", "1");
            _sheet.WriteEndElement();
        }

        _sheet.WriteEndElement();
        _sheet.WriteStartElement("sheetData");
        WriteRow([.. layout.Columns.Select(column => Cell.Text(column.Title))]);
    }

    public void WriteRow(IReadOnlyList<Cell> cells)
    {
        var (sheet, layout) = (_sheet!, _layout!);
        _row++;
        _tally!.Add(cells);
        sheet.WriteStartElement("row");
        sheet.WriteAttributeString("r", Number(_row));
        if (Height(layout, cells) is { } height)
        {
            sheet.WriteAttributeString("ht", $"{Number(height / 10)}.{Number(height % 10)}");
            sheet.WriteAttributeString("customHeight", "1");
        }

        for (var index = 0; index < layout.Columns.Count; index++)
        {
            var cell = index < cells.Count ? cells[index] : Cell.Empty;
            sheet.WriteStartElement("c");
            sheet.WriteAttributeString("r", ColumnName(index) + Number(_row));
            sheet.WriteAttributeString("s", Number(Style(layout.Columns[index], cell)));
            if (cell.Kind == CellKind.Text)
            {
                sheet.WriteAttributeString("t", "s");
                sheet.WriteElementString("v", Number(StringIndex(cell.Value)));
            }
            else if (cell.Kind == CellKind.Number)
            {
                sheet.WriteElementString("v", cell.Value);
            }

            sheet.WriteEndElement();
        }

        sheet.WriteEndElement();
    }

    public void EndSheet()
    {
        var (sheet, layout) = (_sheet!, _layout!);
        sheet.WriteEndElement();
        sheet.WriteStartElement("autoFilter");
        sheet.WriteAttributeString("ref", $"A1:{ColumnName(layout.Columns.Count - 1)}{Number(_row)}");
        sheet.WriteEndElement();
        sheet.WriteRaw($"<pageMargins left=\"0.75\" right=\"0.75\" top=\"1\" bottom=\"1\" header=\"0.5\" footer=\"0.5\"/><pageSetup paperSize=\"9\" orientation=\"{(layout.Landscape ? "landscape" : "portrait")}\" fitToWidth=\"1\" fitToHeight=\"0\"/>");
        sheet.WriteEndElement();
        sheet.Dispose();
        _contents.Add(_tally!.Finish());
        _tally.Dispose();
        _sheets.Add((layout, _row));
        (_sheet, _layout, _tally) = (null, null, null);
    }

    public void Complete(string title, string subject, string description, DateTimeOffset created, string keywords)
    {
        WriteStrings();
        WriteStyles();
        WriteWorkbook();
        WriteProperties(title, subject, description, created, keywords);
        WritePackage();
    }

    public void Dispose()
    {
        _sheet?.Dispose();
        _tally?.Dispose();
        _archive.Dispose();
    }

    /// <summary>"_x0041_" tem significado próprio em OOXML e precisa ser protegido para continuar texto.</summary>
    public static string Escape(string value) => EscapeLike().Replace(value, "_x005F_");

    public static string Unescape(string value) => Escaped().Replace(value, "_");

    public static string ColumnName(int index) => ((char)('A' + index)).ToString();

    /// <summary>Altura em décimos de ponto; nula quando a linha cabe na altura padrão.</summary>
    private static int? Height(SheetLayout layout, IReadOnlyList<Cell> cells)
    {
        var lines = 1;
        for (var index = 0; index < cells.Count; index++)
        {
            if (layout.Columns[index].Wraps)
            {
                lines = Math.Max(lines, (cells[index].Value.Length + layout.Columns[index].Width - 1) / layout.Columns[index].Width);
            }
        }

        return lines > 1 ? Math.Min(10 * layout.MaximumHeight, layout.LineHeightTenths * lines) : null;
    }

    // Estilos: 0 é o padrão, 1 é o cabeçalho; depois, dois por formato (linha lisa e linha com faixa).
    private int Style(Column column, Cell cell)
    {
        if (_row == 1)
        {
            return 1;
        }

        var format = column.Format switch
        {
            ColumnFormat.Text => column.Wraps ? 1 : 0,
            ColumnFormat.Count => 2,
            ColumnFormat.Money => cell.HasCents ? 4 : 3,
            ColumnFormat.UnitPrice => 4,
            ColumnFormat.Weight => 5,
            ColumnFormat.Percent => 6,
            ColumnFormat.Real => 7,
            ColumnFormat.Quantity => 8,
            ColumnFormat.Decimal => 9,
            _ => 10,
        };
        return 2 + (format * 2) + (_row % 2 == 0 ? 1 : 0);
    }

    private void WriteStyles()
    {
        (int NumberFormat, bool Wraps)[] styles = [(49, false), (49, true), (3, false), (FirstCustomFormat, false), (FirstCustomFormat + 1, false), (FirstCustomFormat + 2, false), (10, false),
            (FirstCustomFormat + 3, false), (FirstCustomFormat + 4, false), (FirstCustomFormat + 5, false), (14, false)];
        using var part = OpenPart("xl/styles.xml");
        part.WriteStartElement("styleSheet", Main);
        part.WriteStartElement("numFmts");
        part.WriteAttributeString("count", Number(Formats.Length));
        for (var index = 0; index < Formats.Length; index++)
        {
            part.WriteStartElement("numFmt");
            part.WriteAttributeString("numFmtId", Number(FirstCustomFormat + index));
            part.WriteAttributeString("formatCode", Formats[index]);
            part.WriteEndElement();
        }

        part.WriteEndElement();
        const string Side = "style=\"thin\"><color rgb=\"FFB8C7D3\"/>";
        part.WriteRaw($"""
            <fonts count="2"><font><sz val="11"/><name val="Calibri"/><family val="2"/></font><font><b/><sz val="11"/><color rgb="FFFFFFFF"/><name val="Calibri"/><family val="2"/></font></fonts><fills count="4"><fill><patternFill patternType="none"/></fill><fill><patternFill patternType="gray125"/></fill><fill><patternFill patternType="solid"><fgColor rgb="FF1F4E78"/></patternFill></fill><fill><patternFill patternType="solid"><fgColor rgb="FFDCE6F1"/></patternFill></fill></fills><borders count="2"><border><left/><right/><top/><bottom/><diagonal/></border><border><left {Side}</left><right {Side}</right><top {Side}</top><bottom {Side}</bottom><diagonal/></border></borders><cellStyleXfs count="1"><xf numFmtId="0" fontId="0" fillId="0" borderId="0"/></cellStyleXfs>
            """);
        part.WriteStartElement("cellXfs");
        part.WriteAttributeString("count", Number(2 + (styles.Length * 2)));
        part.WriteRaw("<xf numFmtId=\"0\" fontId=\"0\" fillId=\"0\" borderId=\"0\" xfId=\"0\"/><xf numFmtId=\"0\" fontId=\"1\" fillId=\"2\" borderId=\"1\" xfId=\"0\" applyFont=\"1\" applyFill=\"1\" applyBorder=\"1\" applyAlignment=\"1\"><alignment horizontal=\"center\" vertical=\"center\" wrapText=\"1\"/></xf>");
        foreach (var (numberFormat, wraps) in styles)
        {
            foreach (var fill in new[] { 0, 3 })
            {
                part.WriteRaw($"<xf numFmtId=\"{Number(numberFormat)}\" fontId=\"0\" fillId=\"{Number(fill)}\" borderId=\"1\" xfId=\"0\" applyNumberFormat=\"1\" applyFill=\"1\" applyBorder=\"1\" applyAlignment=\"1\"><alignment {(wraps ? "horizontal=\"left\" wrapText=\"1\" " : "")}vertical=\"center\"/></xf>");
            }
        }

        part.WriteEndElement();
        part.WriteRaw("<cellStyles count=\"1\"><cellStyle name=\"Normal\" xfId=\"0\" builtinId=\"0\"/></cellStyles>");
        part.WriteEndElement();
    }

    private void WriteStrings()
    {
        using var part = OpenPart("xl/sharedStrings.xml");
        part.WriteStartElement("sst", Main);
        part.WriteAttributeString("uniqueCount", Number(_orderedStrings.Count));
        foreach (var value in _orderedStrings)
        {
            part.WriteStartElement("si");
            part.WriteElementString("t", Escape(value));
            part.WriteEndElement();
        }

        part.WriteEndElement();
    }

    private void WriteWorkbook()
    {
        using var part = OpenPart("xl/workbook.xml");
        part.WriteStartElement("workbook", Main);
        part.WriteAttributeString("xmlns", "r", null, Relations);
        part.WriteRaw("<bookViews><workbookView activeTab=\"0\"/></bookViews>");
        part.WriteStartElement("sheets");
        for (var index = 0; index < _sheets.Count; index++)
        {
            part.WriteStartElement("sheet");
            part.WriteAttributeString("name", _sheets[index].Layout.Name);
            part.WriteAttributeString("sheetId", Number(index + 1));
            part.WriteAttributeString("r", "id", Relations, $"rId{Number(index + 1)}");
            part.WriteEndElement();
        }

        part.WriteEndElement();
        part.WriteStartElement("definedNames");
        DefinedNames(part, "_xlnm._FilterDatabase", hidden: true, (layout, rows) => $"$A$1:${ColumnName(layout.Columns.Count - 1)}${Number(rows)}");
        DefinedNames(part, "_xlnm.Print_Titles", hidden: false, (_, _) => "$1:$1");
        part.WriteEndElement();
        part.WriteEndElement();
    }

    private void DefinedNames(XmlWriter part, string name, bool hidden, Func<SheetLayout, long, string> range)
    {
        for (var index = 0; index < _sheets.Count; index++)
        {
            part.WriteStartElement("definedName");
            part.WriteAttributeString("name", name);
            part.WriteAttributeString("localSheetId", Number(index));
            if (hidden)
            {
                part.WriteAttributeString("hidden", "1");
            }

            part.WriteString($"'{_sheets[index].Layout.Name.Replace("'", "''", StringComparison.Ordinal)}'!{range(_sheets[index].Layout, _sheets[index].Rows)}");
            part.WriteEndElement();
        }
    }

    private void WriteProperties(string title, string subject, string description, DateTimeOffset created, string keywords)
    {
        using var part = OpenPart("docProps/core.xml");
        const string Core = "http://schemas.openxmlformats.org/package/2006/metadata/core-properties";
        const string Dublin = "http://purl.org/dc/elements/1.1/";
        const string Terms = "http://purl.org/dc/terms/";
        const string Schema = "http://www.w3.org/2001/XMLSchema-instance";
        part.WriteStartElement("cp", "coreProperties", Core);
        part.WriteElementString("dc", "title", Dublin, title);
        part.WriteElementString("dc", "subject", Dublin, subject);
        part.WriteElementString("dc", "creator", Dublin, "LIARTE");
        part.WriteElementString("cp", "keywords", Core, keywords);
        part.WriteElementString("dc", "description", Dublin, description);
        part.WriteElementString("cp", "lastModifiedBy", Core, "LIARTE");
        part.WriteStartElement("dcterms", "created", Terms);
        part.WriteAttributeString("xsi", "type", Schema, "dcterms:W3CDTF");
        part.WriteString(created.UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture));
        part.WriteEndElement();
        part.WriteEndElement();
    }

    private void WritePackage()
    {
        var sheets = Enumerable.Range(1, _sheets.Count).ToArray();
        WriteRelations("xl/_rels/workbook.xml.rels",
            [.. sheets.Select(number => ("worksheet", $"worksheets/sheet{Number(number)}.xml")), ("styles", "styles.xml"), ("sharedStrings", "sharedStrings.xml")]);
        using (var part = OpenPart("_rels/.rels"))
        {
            part.WriteStartElement("Relationships", PackageRelations);
            Relationship(part, 1, Relations + "/officeDocument", "xl/workbook.xml");
            Relationship(part, 2, PackageRelations + "/metadata/core-properties", "docProps/core.xml");
            part.WriteEndElement();
        }

        using var types = OpenPart("[Content_Types].xml");
        const string Spreadsheet = "application/vnd.openxmlformats-officedocument.spreadsheetml.";
        types.WriteStartElement("Types", "http://schemas.openxmlformats.org/package/2006/content-types");
        types.WriteRaw("<Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/><Default Extension=\"xml\" ContentType=\"application/xml\"/>");
        (string Part, string Type)[] parts =
        [
            ("/xl/workbook.xml", Spreadsheet + "sheet.main+xml"), .. sheets.Select(number => ($"/xl/worksheets/sheet{Number(number)}.xml", Spreadsheet + "worksheet+xml")),
            ("/xl/styles.xml", Spreadsheet + "styles+xml"), ("/xl/sharedStrings.xml", Spreadsheet + "sharedStrings+xml"),
            ("/docProps/core.xml", "application/vnd.openxmlformats-package.core-properties+xml"),
        ];
        foreach (var (name, type) in parts)
        {
            types.WriteStartElement("Override");
            types.WriteAttributeString("PartName", name);
            types.WriteAttributeString("ContentType", type);
            types.WriteEndElement();
        }

        types.WriteEndElement();
    }

    private void WriteRelations(string path, IReadOnlyList<(string Type, string Target)> relations)
    {
        using var part = OpenPart(path);
        part.WriteStartElement("Relationships", PackageRelations);
        for (var index = 0; index < relations.Count; index++)
        {
            Relationship(part, index + 1, $"{Relations}/{relations[index].Type}", relations[index].Target);
        }

        part.WriteEndElement();
    }

    private static void Relationship(XmlWriter part, int id, string type, string target)
    {
        part.WriteStartElement("Relationship");
        part.WriteAttributeString("Id", $"rId{Number(id)}");
        part.WriteAttributeString("Type", type);
        part.WriteAttributeString("Target", target);
        part.WriteEndElement();
    }

    private int StringIndex(string value)
    {
        if (!_strings.TryGetValue(value, out var index))
        {
            _strings[value] = index = _orderedStrings.Count;
            _orderedStrings.Add(value);
        }

        return index;
    }

    private XmlWriter OpenPart(string name) => XmlWriter.Create(
        _archive.CreateEntry(name, CompressionLevel.Fastest).Open(), new XmlWriterSettings { CloseOutput = true, Encoding = new UTF8Encoding(false) });

    private static string Number(long value) => value.ToString(CultureInfo.InvariantCulture);

    [GeneratedRegex("_(?=x[0-9A-Fa-f]{4}_)")]
    private static partial Regex EscapeLike();

    [GeneratedRegex("_x005F_(?=x[0-9A-Fa-f]{4}_)")]
    private static partial Regex Escaped();
}

/// <summary>Relê um arquivo gravado e recompõe o conteúdo de cada aba para conferência.</summary>
internal static class XlsxReader
{
    public static IReadOnlyList<SheetContent> Read(string path, IReadOnlyList<SheetLayout> layouts, CancellationToken cancellationToken)
    {
        using var archive = ZipFile.OpenRead(path);
        var strings = new List<string>();
        using (var reader = Open(archive, "xl/sharedStrings.xml"))
        {
            while (reader.ReadToFollowing("t", XlsxWriter.Main))
            {
                strings.Add(XlsxWriter.Unescape(reader.ReadElementContentAsString()));
            }
        }

        var names = new List<string>();
        using (var reader = Open(archive, "xl/workbook.xml"))
        {
            while (reader.ReadToFollowing("sheet", XlsxWriter.Main))
            {
                names.Add(reader.GetAttribute("name")!);
            }
        }

        return names.SequenceEqual(layouts.Select(layout => layout.Name))
            ? [.. layouts.Select((layout, index) => ReadSheet(archive, index + 1, layout, strings, cancellationToken))]
            : throw new InvalidDataException("As abas gravadas diferem das previstas.");
    }

    private static SheetContent ReadSheet(ZipArchive archive, int number, SheetLayout layout, List<string> strings, CancellationToken cancellationToken)
    {
        using var reader = Open(archive, $"xl/worksheets/sheet{number.ToString(CultureInfo.InvariantCulture)}.xml");
        using var tally = new SheetTally(layout);
        var cells = new Cell[layout.Columns.Count];
        var rows = 0;
        while (reader.ReadToFollowing("row", XlsxWriter.Main))
        {
            if (rows++ % 1024 == 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
            }

            Array.Fill(cells, Cell.Empty);
            using (var row = reader.ReadSubtree())
            {
                while (row.ReadToFollowing("c", XlsxWriter.Main))
                {
                    var column = row.GetAttribute("r")![0] - 'A';
                    var isText = row.GetAttribute("t") == "s";
                    using var cell = row.ReadSubtree();
                    while (cell.Read())
                    {
                        if (cell.NodeType == XmlNodeType.Element && cell.LocalName == "f")
                        {
                            throw new InvalidDataException("Fórmula inesperada no arquivo gravado.");
                        }

                        if (cell.NodeType == XmlNodeType.Text)
                        {
                            cells[column] = isText
                                ? Cell.Text(strings[int.Parse(cell.Value, CultureInfo.InvariantCulture)]) : new Cell(CellKind.Number, cell.Value);
                        }
                    }
                }
            }

            tally.Add(cells);
        }

        return tally.Finish();
    }

    private static XmlReader Open(ZipArchive archive, string name) => XmlReader.Create(
        (archive.GetEntry(name) ?? throw new InvalidDataException("O arquivo gravado está incompleto.")).Open(),
        new XmlReaderSettings { CloseInput = true, DtdProcessing = DtdProcessing.Prohibit });
}
