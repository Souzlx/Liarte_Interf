using System.Globalization;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Xml.Linq;
using LIARTE.Modules.Imports.Application;
using LIARTE.Modules.Imports.Domain;
using LIARTE.Modules.Imports.Infrastructure;
using LIARTE.Modules.Imports.Reports;

namespace LIARTE.Modules.Imports.Tests;

/// <summary>Lê o arquivo por fora do código de produção, só com ZIP e XML.</summary>
internal static class Workbook
{
    private static readonly XNamespace Main = XlsxWriter.Main;

    public static IReadOnlyList<(string Name, string?[][] Rows)> Read(string path)
    {
        using var archive = ZipFile.OpenRead(path);
        XElement Part(string name)
        {
            using var stream = archive.GetEntry(name)!.Open();
            return XElement.Load(stream);
        }

        var strings = Part("xl/sharedStrings.xml").Elements(Main + "si").Select(item => item.Element(Main + "t")!.Value).ToArray();
        return [.. Part("xl/workbook.xml").Element(Main + "sheets")!.Elements().Select((sheet, index) => (
            sheet.Attribute("name")!.Value,
            Part($"xl/worksheets/sheet{index + 1}.xml").Element(Main + "sheetData")!.Elements().Select(row => row.Elements().Select(cell =>
                cell.Element(Main + "v")?.Value is not { } value ? null : cell.Attribute("t")?.Value == "s" ? strings[int.Parse(value, CultureInfo.InvariantCulture)] : value).ToArray()).ToArray()))];
    }
}

public sealed class ExportParityFixture : IAsyncLifetime
{
    public string Folder { get; } = Path.Combine(Path.GetTempPath(), "liarte-vnext-testes", Guid.NewGuid().ToString("N"));
    public JsonDocument Expected { get; } = ParityFixture.Load("paridade/exportacao-python.json");
    public ImportCatalog Catalog { get; } = ImportCatalog.Default("fixture");
    public SqliteImportReader Reader { get; private set; } = null!;
    public long Revision { get; private set; }
    public MonthRange Period => new(Month.Parse(Expected.RootElement.GetProperty("start").GetString()!), Month.Parse(Expected.RootElement.GetProperty("end").GetString()!));

    public async ValueTask InitializeAsync()
    {
        using var rows = ParityFixture.Load("paridade/linhas.json");
        var store = new SqliteImportStore(Path.Combine(Folder, "base.sqlite3"), Catalog);
        var options = SyncOptions.Default with { FirstMonth = Month.Parse(rows.RootElement.GetProperty("start").GetString()!) };
        await new ImportSynchronizer(store, new DocumentSource(rows.RootElement), options).SynchronizeAsync(true, false, null, CancellationToken.None);
        Reader = new SqliteImportReader(store.DatabasePath, Catalog);
        Revision = (await Reader.GetActiveRevisionAsync(CancellationToken.None))!.Id;
    }

    public ValueTask DisposeAsync()
    {
        Expected.Dispose();
        Directory.Delete(Folder, recursive: true);
        return ValueTask.CompletedTask;
    }
}

/// <summary>Compara com o Excel e o PDF produzidos pelo Python. Veja tools/parity/exportacao_python.py.</summary>
public sealed class ExportParityTests(ExportParityFixture fixture) : IClassFixture<ExportParityFixture>
{
    [Fact]
    public async Task Excel_completo_tem_as_mesmas_abas_linhas_e_valores()
    {
        // A comparação de aparência usa este mesmo arquivo: exportacao_python.py comparar.
        var folder = Environment.GetEnvironmentVariable("LIARTE_SAIDA_PARIDADE") ?? fixture.Folder;
        var request = new ExportRequest(ExportFormat.Excel, ExportScope.FullPeriod, new Selection { Period = fixture.Period }, fixture.Revision, Path.Combine(folder, "vnext.xlsx"));
        var exporter = new ImportExporter(fixture.Reader, fixture.Catalog, () => TestAssets.Report, fixture.Folder);
        var result = await exporter.ExportAsync(request, null, TestContext.Current.CancellationToken);
        var report = await exporter.ExportAsync(
            request with { Format = ExportFormat.Pdf, Scope = ExportScope.Selection, Destination = Path.Combine(folder, "vnext.pdf") }, null, TestContext.Current.CancellationToken);
        Assert.Equal(58, report.Rows);

        var expected = fixture.Expected.RootElement.GetProperty("sheets").EnumerateArray().ToArray();
        var actual = Workbook.Read(result.Path);
        Assert.Equal(expected.Select(sheet => sheet.GetProperty("name").GetString()), actual.Select(sheet => sheet.Name));
        for (var index = 0; index < expected.Length; index++)
        {
            var rows = expected[index].GetProperty("rows").EnumerateArray().Select(row => row.EnumerateArray().Select(cell => cell.GetString()).ToArray()).ToArray();
            Assert.Equal(rows.Length, actual[index].Rows.Length);
            for (var row = 0; row < rows.Length; row++)
            {
                Assert.All(rows[row], (cell, column) => Assert.True(Same(cell, actual[index].Rows[row][column]),
                    $"{actual[index].Name}, linha {row + 1}, coluna {column + 1}: Python {cell}, VNext {actual[index].Rows[row][column]}"));
            }
        }
    }

    public static TheoryData<int> Reports() => [0, 1, 2, 3];

    [Theory]
    [MemberData(nameof(Reports))]
    public async Task Pdf_consolida_as_mesmas_linhas(int index)
    {
        var expected = fixture.Expected.RootElement.GetProperty("reports")[index];
        string[] Values(string name) => [.. expected.GetProperty(name).EnumerateArray().Select(value => value.GetString()!)];
        var selection = new Selection
        {
            Period = fixture.Period,
            Codes = Values("codes"),
            Countries = Values("countries"),
            States = Values("states"),
            Places = Values("places"),
            Search = expected.GetProperty("search").GetString()!,
        };
        var (rows, _) = await fixture.Reader.ReadSnapshotAsync(
            fixture.Period, fixture.Revision, snapshot => ReportRow.Consolidate(snapshot, selection, _ => { }), TestContext.Current.CancellationToken);

        Assert.Equal(
            expected.GetProperty("rows").EnumerateArray().Select(row => string.Join('|', row.EnumerateArray().Select(cell => cell.GetString()))),
            rows.Select(row => string.Join('|', row.Description, row.State, row.Country, row.Port, ReportText.Compact(row.Kg, 3), ReportText.Compact(row.Price, 3))));
        Assert.Equal(expected.GetProperty("filters").GetString(), ReportText.Filters(selection with { Search = "" }));
    }

    [Fact]
    public void Nomes_de_portos_e_aeroportos_seguem_a_referencia() =>
        Assert.All(fixture.Expected.RootElement.GetProperty("names").EnumerateArray(), item =>
        {
            var place = item.GetProperty("urf").GetString()!;
            Assert.Equal((item.GetProperty("port").GetString(), item.GetProperty("airport").GetBoolean()), (ReportText.Port(place), ReportText.IsAirport(place)));
        });

    [Fact]
    public void Cadastro_de_produtos_cobre_os_35_NCMs()
    {
        Assert.Equal(54, fixture.Catalog.Products.Count);
        Assert.Equal(fixture.Catalog.Codes, fixture.Catalog.Products.Select(item => item.Ncm).Distinct().Order(StringComparer.Ordinal));
    }

    /// <summary>Valores exatos são idênticos; razões coincidem até onde o Excel e o Python conseguem guardar.</summary>
    private static bool Same(string? expected, string? actual)
    {
        if (expected == actual)
        {
            return true;
        }

        return decimal.TryParse(expected, NumberStyles.Float, CultureInfo.InvariantCulture, out var left)
            && decimal.TryParse(actual, NumberStyles.Float, CultureInfo.InvariantCulture, out var right)
            && Math.Abs(left - right) <= 0.00000000000001m * Math.Abs(left);
    }
}

internal static class TestAssets
{
    public static ReportAssets Report { get; } = new(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "fixtures", "marca.png")));
}

public sealed class ExportTests : StoreTest
{
    private string Audit => Path.Combine(Folder, "exportacoes");

    private ImportExporter Exporter(ImportCatalog? catalog = null) => new(Reader(), catalog ?? Catalog, () => TestAssets.Report, Audit, Clock);

    private ExportRequest Request(string name, ExportScope scope = ExportScope.Selection, Selection? selection = null, long revision = 1) => new(
        name.EndsWith("pdf", StringComparison.Ordinal) ? ExportFormat.Pdf : ExportFormat.Excel, scope, selection ?? new Selection { Period = Period }, revision, Path.Combine(Folder, name));

    [Fact]
    public async Task Recorte_exporta_so_a_base_e_os_filtros_escolhidos()
    {
        await SyncAsync();
        var result = await Exporter().ExportAsync(Request("a.xlsx", selection: new Selection { Period = Period, Countries = ["China"], Search = "2916" }), null, Token);
        var sheets = Workbook.Read(result.Path);
        Assert.Equal(["Resumo por NCM", "Base geral", "2025-11. Novembro", "2025-12. Dezembro", "2026-01. Janeiro", "2026-02. Fevereiro", "2026-03. Março", "Critérios"], sheets.Select(sheet => sheet.Name));
        Assert.Equal(5, result.Records);
        Assert.All(sheets[1].Rows.Skip(1), row => Assert.Equal(("29161220", "China"), (row[1], row[5])));
        Assert.Contains(sheets[^1].Rows, row => row is ["País", "China"]);
        Assert.Contains(sheets[^1].Rows, row => row is ["Busca", "2916"]);
    }

    [Fact]
    public async Task Recorte_municipal_nao_inventa_CIF()
    {
        await SyncAsync();
        var result = await Exporter().ExportAsync(Request("m.xlsx", selection: new Selection { Period = Period, Base = ImportBase.Municipal }), null, Token);
        var sheets = Workbook.Read(result.Path);
        Assert.Equal(["Resumo municipal", "Base municipal", "Critérios"], sheets.Select(sheet => sheet.Name));
        Assert.DoesNotContain(sheets.SelectMany(sheet => sheet.Rows[0]), title => title is "CIF" or "Frete" or "Seguro");
    }

    [Fact]
    public async Task Exportacao_fica_na_revisao_da_tela_mesmo_depois_de_uma_atualizacao()
    {
        await SyncAsync();
        Source.Facts.Add(StubSource.Fact(Period.End, "29161220", "Índia", 999_00, 5000));
        Source.General = Source.Municipal = Source.General with { Updated = new DateOnly(2026, 4, 9) };
        await SyncAsync();
        var before = await Exporter().ExportAsync(Request("antes.xlsx"), null, Token);
        var after = await Exporter().ExportAsync(Request("depois.xlsx", revision: 2), null, Token);
        Assert.Equal((10, 11), (before.Records, after.Records));
        await Assert.ThrowsAsync<CoverageUnavailableException>(() => Exporter().ExportAsync(Request("x.xlsx", revision: 99), null, Token));
    }

    [Fact]
    public async Task Falha_ou_cancelamento_preserva_o_arquivo_anterior()
    {
        await SyncAsync();
        var path = Path.Combine(Folder, "r.xlsx");
        await File.WriteAllTextAsync(path, "anterior", Token);
        using var cancellation = new CancellationTokenSource();
        var progress = new Inline(item =>
        {
            if (item.Fraction > 0.8)
            {
                cancellation.Cancel();
            }
        });
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Exporter().ExportAsync(Request("r.xlsx"), progress, cancellation.Token));
        Assert.Equal("anterior", await File.ReadAllTextAsync(path, Token));

        using (new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            var failure = await Assert.ThrowsAsync<ExportException>(() => Exporter().ExportAsync(Request("r.xlsx"), null, Token));
            Assert.Contains("feche-o", failure.Message);
        }

        Assert.Equal("anterior", await File.ReadAllTextAsync(path, Token));
        Assert.Empty(Directory.GetFiles(Folder, ".liarte-*"));
        Assert.False(Directory.Exists(Audit));
    }

    [Fact]
    public async Task Pdf_e_proveniencia_sao_conferidos()
    {
        foreach (var index in Enumerable.Range(0, 150))
        {
            Source.Facts.Add(StubSource.Fact(Period.End, "29161220", $"País de nome bastante extenso {index:000}", 100_00 + index, 5000 + index));
        }

        await SyncAsync();
        var result = await Exporter().ExportAsync(Request("r.pdf"), null, Token);
        Assert.Equal((150, 150), (result.Records, result.Rows));
        Assert.True(result.Pages > 2);
        Assert.Equal(result.Sha256, Convert.ToHexStringLower(SHA256.HashData(await File.ReadAllBytesAsync(result.Path, Token))));
        using var audit = JsonDocument.Parse(await File.ReadAllBytesAsync(Path.Combine(Audit, result.Sha256 + ".json"), Token));
        Assert.Equal(1, audit.RootElement.GetProperty("revision").GetProperty("Id").GetInt64());

        await File.WriteAllBytesAsync(result.Path, (await File.ReadAllBytesAsync(result.Path, Token))[..^40], Token);
        Assert.Throws<ExportException>(() => PdfReport.Verify(result.Path, result.Pages!.Value));
    }

    [Fact]
    public async Task Pdf_sem_linhas_relevantes_ou_da_base_municipal_e_recusado()
    {
        await SyncAsync();
        Assert.Contains("1.000 kg", (await Assert.ThrowsAsync<ExportException>(() => Exporter().ExportAsync(Request("r.pdf"), null, Token))).Message);
        await Assert.ThrowsAsync<ExportException>(() => Exporter().ExportAsync(Request("r.pdf", selection: new Selection { Period = Period, Base = ImportBase.Municipal }), null, Token));
        await Assert.ThrowsAsync<ExportException>(() => Exporter().ExportAsync(Request("r.pdf") with { Format = ExportFormat.Excel }, null, Token));
        Assert.Empty(Directory.GetFiles(Folder, "*.pdf"));
    }

    [Fact]
    public async Task Valor_que_o_Excel_arredondaria_impede_o_arquivo()
    {
        Source.Facts.Add(StubSource.Fact(Period.End, "29161220", "Índia", 1_234_567_890_123_456_78, 5000));
        await SyncAsync();
        Assert.Contains("15 dígitos", (await Assert.ThrowsAsync<ExportException>(() => Exporter().ExportAsync(Request("g.xlsx"), null, Token))).Message);
        Assert.Empty(Directory.GetFiles(Folder, "*.xlsx"));
    }

    [Fact]
    public async Task Base_maior_que_uma_aba_continua_na_seguinte_e_adulteracao_e_detectada()
    {
        await SyncAsync();
        var path = Path.Combine(Folder, "partes.xlsx");
        await Reader().ReadSnapshotAsync(Period, 1, snapshot =>
        {
            var workbook = new ImportWorkbook(snapshot, Catalog, Request("partes.xlsx"), null, maximumRows: 4);
            using (var stream = File.Create(path))
            {
                Assert.Equal(10, workbook.Write(stream, Clock.Now, Token));
            }

            workbook.Verify(path, Token);
            var sheets = Workbook.Read(path);
            Assert.Equal([4, 4, 2], new[] { "Base geral", "Base geral 2", "Base geral 3" }.Select(name => sheets.Single(sheet => sheet.Name == name).Rows.Length - 1));

            using (var archive = ZipFile.Open(path, ZipArchiveMode.Update))
            {
                var entry = archive.GetEntry("xl/worksheets/sheet2.xml")!;
                string text;
                using (var reader = new StreamReader(entry.Open()))
                {
                    text = reader.ReadToEnd();
                }

                entry.Delete();
                using var writer = new StreamWriter(archive.CreateEntry("xl/worksheets/sheet2.xml").Open());
                writer.Write(text.Replace("<v>261</v>", "<v>262</v>", StringComparison.Ordinal));
            }

            Assert.Contains("divergiu", Assert.Throws<ExportException>(() => workbook.Verify(path, Token)).Message);
            return 0;
        }, Token);
    }

    [Theory]
    [InlineData("_x0041_")]
    [InlineData("a_x005F_b")]
    [InlineData("=1+1")]
    [InlineData("_x")]
    public void Texto_especial_continua_texto(string value) => Assert.Equal(value, XlsxWriter.Unescape(XlsxWriter.Escape(value)));

    [Fact]
    public void Arquivo_de_demonstracao_e_identificado_no_nome()
    {
        Assert.Equal("DEMONSTRACAO_IMPORTACAO_2025-11_2026-03.xlsx", ExportRequest.FileName(ExportFormat.Excel, ExportScope.FullPeriod, Period, simulated: true));
        Assert.Equal("IMPORTACOES_FILTRADAS_2025-11_2026-03.pdf", ExportRequest.FileName(ExportFormat.Pdf, ExportScope.Selection, Period, simulated: false));
    }

    private sealed class Inline(Action<ExportProgress> report) : IProgress<ExportProgress>
    {
        public void Report(ExportProgress value) => report(value);
    }
}
