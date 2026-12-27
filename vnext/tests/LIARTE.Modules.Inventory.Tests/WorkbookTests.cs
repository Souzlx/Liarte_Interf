using System.IO.Compression;
using LIARTE.Modules.Inventory.Application;
using LIARTE.Modules.Inventory.Domain;
using LIARTE.Modules.Inventory.Infrastructure;

namespace LIARTE.Modules.Inventory.Tests;

public sealed class WorkbookTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "liarte-estoque-testes", Guid.NewGuid().ToString("N"));

    public WorkbookTests() => Directory.CreateDirectory(_folder);

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public async Task Planilha_traz_as_posicoes_exatas_e_identifica_a_demonstracao()
    {
        var data = Bases.With("""[["P1","01","10","KG",-1234567,-987],["P2","01","10","KG",2500000,123456]]""", sales: """[["P1","01","KG","2026-09-21",5000000,500]]""");
        var path = Path.Combine(_folder, "estoque.xlsx");
        var result = await Export(data, path);
        Assert.Equal(2, result.Rows);
        using var archive = ZipFile.OpenRead(path);
        var sheet = Read(archive, "xl/worksheets/sheet2.xml");
        Assert.Contains("<v>-1.234567</v>", sheet, StringComparison.Ordinal);
        Assert.Contains("<v>-9.87</v>", sheet, StringComparison.Ordinal);
        Assert.Contains("<v>1234.56</v>", sheet, StringComparison.Ordinal);
        Assert.Contains("<v>46286</v>", sheet, StringComparison.Ordinal); // 21/09/2026
        Assert.Contains("Dados sintéticos", Read(archive, "xl/sharedStrings.xml"), StringComparison.Ordinal);
        Assert.Equal(["Resumo", "Posições", "Fechamentos", "Vendas", "Produtos", "Comparação a custo", "Comparação em quantidade", "Alertas"], System.Xml.Linq.XDocument.Parse(Read(archive, "xl/workbook.xml")).Descendants()
            .Where(element => element.Name.LocalName == "sheet").Select(element => element.Attribute("name")!.Value));
    }

    [Fact]
    public async Task Planilha_traz_produtos_e_comparacao_sem_trocar_ausencia_por_zero()
    {
        var data = Bases.With(
            """[["P1","01","10","KG",1000000,100]]""",
            """[["P1","01","10","KG","2026-08",2000000,250,null,null],["P1","01","10","KG","2026-09",3000000,375,null,null],["P2","01","10","KG","2026-09",1000000,7777,null,null]]""",
            """[["P1","01","KG","2026-08-01",4000000,1],["P1","01","KG","2026-09-10",5000000,1]]""");
        var path = Path.Combine(_folder, "completa.xlsx");
        await Export(data, path);
        using var archive = ZipFile.OpenRead(path);
        var products = Read(archive, "xl/worksheets/sheet5.xml");
        Assert.Contains("<v>5</v>", products, StringComparison.Ordinal);
        Assert.Contains("<v>0.25</v>", products, StringComparison.Ordinal);
        var cost = Read(archive, "xl/worksheets/sheet6.xml");
        Assert.Contains("<v>1.25</v>", cost, StringComparison.Ordinal);
        Assert.Equal(2, cost.Split("<v>77.77</v>").Length - 1); // Produto sem fechamento em agosto: a célula fica vazia.
    }

    [Fact]
    public async Task Falha_preserva_o_arquivo_anterior_e_nao_deixa_restos()
    {
        var path = Path.Combine(_folder, "estoque.xlsx");
        File.WriteAllText(path, "anterior");
        var data = Bases.With($"""[["P1","01","10","KG",1,{long.MaxValue}]]""");
        await Assert.ThrowsAsync<ExportException>(() => Export(data, path));
        await Assert.ThrowsAsync<ExportException>(() => Export(Bases.With("""[["P1","01","10","KG",1,1]]"""), Path.ChangeExtension(path, ".txt")));
        using (File.Open(path, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            await Assert.ThrowsAsync<ExportException>(() => Export(Bases.With("""[["P1","01","10","KG",1,1]]"""), path));
        }

        Assert.Equal("anterior", File.ReadAllText(path));
        Assert.Single(Directory.GetFiles(_folder));
    }

    private static Task<ExportResult> Export(InventoryData data, string path)
    {
        var analysis = Bases.Analyze(data);
        var history = Bases.History(data);
        Comparison[] comparisons = [.. new[] { new Measure(MeasureKind.Cost), new Measure(MeasureKind.Quantity, "KG"), new Measure(MeasureKind.Sales, "KG") }
            .Select(measure => history.Compare(data.Coverage.Start, data.Coverage.End, measure))];
        return new InventoryExporter().ExportAsync(new StockReport(data, analysis, StockAlerts.Evaluate(analysis, AlertPolicy.Default), history.Performance(data.Coverage.End, 1, CancellationToken.None), comparisons), path, null, CancellationToken.None);
    }

    private static string Read(ZipArchive archive, string name)
    {
        using var reader = new StreamReader(archive.GetEntry(name)!.Open());
        return reader.ReadToEnd();
    }
}
