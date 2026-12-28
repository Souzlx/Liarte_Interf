using System.IO.Compression;
using System.Text;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Avalonia.VisualTree;
using LIARTE.Modules.Inventory.Application;
using LIARTE.Modules.Inventory.Domain;
using LIARTE.Modules.Inventory.Infrastructure;
using LIARTE.Modules.Inventory.UI.ViewModels;
using Microsoft.Extensions.Logging.Abstractions;

namespace LIARTE.Desktop.Tests;

public sealed class InventoryTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "liarte-vnext-testes", Guid.NewGuid().ToString("N"));

    public InventoryTests() => Directory.CreateDirectory(_folder);

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [AvaloniaFact]
    public async Task Perfil_de_trabalho_comeca_sem_base_e_a_escolhida_sobrevive_ao_reinicio()
    {
        await using var profile = new TestProfile("padrao");
        var (host, _) = await profile.OpenAsync();
        Assert.True(host.Shell.Inventory.ShowsMissing);

        var path = Path.Combine(_folder, "base.liarte");
        Write(path, "origem-de-teste");
        await Open(host.Shell.Inventory, path);
        Assert.False(host.Shell.Inventory.HasError, host.Shell.Inventory.Error);
        Assert.Equal("R$ 12,34", host.Shell.Inventory.View!.Hero.Exact);

        // Uma base sintética nunca entra no perfil de trabalho, e a atual continua na tela.
        var synthetic = Path.Combine(_folder, "sintetica.liarte");
        Write(synthetic, "sintetica-teste");
        await Open(host.Shell.Inventory, synthetic);
        Assert.True(host.Shell.Inventory.HasError);
        Assert.Equal("R$ 12,34", host.Shell.Inventory.View!.Hero.Exact);

        // A base trocada fica disponível e volta com um clique.
        var newer = Path.Combine(_folder, "nova.liarte");
        Write(newer, "origem-nova", 5678);
        await Open(host.Shell.Inventory, newer);
        Assert.Equal("R$ 56,78", host.Shell.Inventory.View!.Hero.Exact);
        var copy = Assert.Single(host.Shell.Inventory.Copies);
        Assert.Equal("30/09/2026", copy.Label);
        await host.Shell.Inventory.RestoreCommand.ExecuteAsync(copy);
        Assert.Equal("R$ 12,34", host.Shell.Inventory.View!.Hero.Exact);
        Assert.Single(host.Shell.Inventory.Copies);

        File.Delete(path);
        (host, _) = await profile.OpenAsync();
        Assert.Equal("R$ 12,34", host.Shell.Inventory.View!.Hero.Exact);
    }

    [AvaloniaFact]
    public async Task Menu_de_bases_anteriores_responde_ao_clique()
    {
        await using var profile = new TestProfile();
        var (host, window) = await profile.OpenAsync();
        var inventory = host.Shell.Inventory;
        host.Shell.OpenCommand.Execute("inventory");
        foreach (var cost in new[] { 100, 200, 300 })
        {
            var path = Path.Combine(_folder, cost + ".liarte");
            Write(path, "sintetica-teste", cost);
            await Open(inventory, path);
        }

        window.UpdateLayout();
        var menu = window.GetVisualDescendants().OfType<Button>().Single(button => button.Name == "Bases");
        menu.Flyout!.ShowAt(menu);
        Dispatcher.UIThread.RunJobs();
        var options = ((Control)((Flyout)menu.Flyout).Content!).GetVisualDescendants().OfType<Button>().ToArray();
        Assert.Equal(3, options.Length);
        var root = TopLevel.GetTopLevel(options[1])!;
        root.UpdateLayout();
        if (Environment.GetEnvironmentVariable("LIARTE_CAPTURAS") is { Length: > 0 } folder)
        {
            window.CaptureRenderedFrame()!.Save(Path.Combine(folder, "bases-anteriores.png"), PngBitmapEncoderOptions.Default);
        }

        var center = options[1].TranslatePoint(new Point(20, 12), root)!.Value;
        root.MouseDown(center, MouseButton.Left);
        root.MouseUp(center, MouseButton.Left);
        await TestApp.WaitUntilAsync(() => !inventory.IsLoading && inventory.View!.Hero.Exact == "R$ 2,00", "base anterior");
        Assert.Equal(2, inventory.Copies.Count);
        Assert.False(menu.Flyout.IsOpen);
    }

    [AvaloniaFact]
    public async Task Filtros_busca_ordem_e_alertas_seguem_a_mesma_analise()
    {
        var view = await Create(new DateTimeOffset(2026, 10, 5, 12, 0, 0, TimeSpan.Zero));
        Assert.False(view.IsOld);
        var total = view.View!.Analysis.TotalCost;
        Assert.Equal(view.View.Analysis.Rows.Count, view.Positions.Count);

        await Apply(view, view.Groups, "Solventes");
        Assert.True(view.HasFilters);
        Assert.All(view.View.Analysis.Rows, row => Assert.Equal("Solventes", row.Product.Group));
        Assert.True(view.View.Analysis.TotalCost < total);

        view.Search = "ALCOOL isopropilico";
        Assert.NotEmpty(view.Positions);
        Assert.All(view.Positions, row => Assert.Equal("Álcool isopropílico", row.Product));
        Assert.True(view.View.Analysis.Rows.Count > view.Positions.Count, "A busca não muda os totais.");
        view.Search = "";

        await view.ClearFiltersCommand.ExecuteAsync(null);
        Assert.Equal(total, view.View.Analysis.TotalCost);

        view.SortCommand.Execute(PositionColumn.Product);
        Assert.Equal(view.Positions.Select(row => row.Product).Order(StringComparer.Create(System.Globalization.CultureInfo.GetCultureInfo("pt-BR"), true)), view.Positions.Select(row => row.Product));
        foreach (var column in new[] { PositionColumn.LastSale, PositionColumn.Coverage })
        {
            view.SortCommand.Execute(column);
            view.SortCommand.Execute(column);
            Assert.Equal("—", column == PositionColumn.LastSale ? view.Positions[^1].LastSale : view.Positions[^1].Coverage);
        }

        // O limite novo vale na hora, é guardado, e um valor vazio não muda nada.
        var stale = view.Alerts!.Stale.Count;
        view.StaleDays = 1;
        Assert.True(view.Alerts!.Stale.Count > stale);
        Assert.Equal(view.Alerts.Stale.Count, view.AlertRows.Count);
        view.StaleDays = null;
        Assert.Equal(1, view.StaleDays);
        Assert.Equal(1, new AlertPolicyStore(_folder).Load().StaleDays);

        await Apply(view, view.Warehouses, view.View.Data.Warehouses[0].Code);
        view.AlertKind = 1;
        Assert.StartsWith("Cobertura indisponível", view.NoAlerts, StringComparison.Ordinal);
    }

    [AvaloniaFact]
    public async Task Base_antiga_aparece_como_aviso()
    {
        var view = await Create(new DateTimeOffset(2026, 12, 26, 12, 0, 0, TimeSpan.Zero));
        Assert.True(view.IsOld);
        Assert.Equal("30/09/2026 · há 87 dias", view.PositionDate);
    }

    [AvaloniaFact]
    public async Task Serie_escolhida_continua_quando_ainda_existe()
    {
        var view = await Create(new DateTimeOffset(2026, 10, 5, 12, 0, 0, TimeSpan.Zero));
        view.SelectedSeries = view.SeriesOptions.Single(option => option.Unit == "UN");
        await Apply(view, view.Branches, "01");
        Assert.Equal("UN", view.SelectedSeries!.Unit);
        await Apply(view, view.Units, "KG");
        Assert.Null(view.SelectedSeries!.Unit);
        Assert.Equal(12, view.ChartPoints.Count);
    }

    [AvaloniaFact]
    public async Task Produtos_e_comparacao_seguem_os_filtros_e_guardam_as_escolhas()
    {
        var view = await Create(new DateTimeOffset(2026, 10, 5, 12, 0, 0, TimeSpan.Zero));
        var products = view.Performance;
        Assert.Equal("Vendas jul/26 – set/26 ↓", products.Headers[2].Title);
        Assert.NotEmpty(products.Rows);
        Assert.All(products.Rows, row => Assert.EndsWith(" kg", row.Sold, StringComparison.Ordinal));
        products.OpenCommand.Execute(products.Rows[0]);
        Assert.Equal(12, products.ChartPoints.Count);
        var opened = products.Detail!.Code;
        products.Windows.Selected = products.Windows.Options[2];
        Assert.Equal(opened, products.Detail!.Code);
        Assert.Equal("Vendas abr/26 – set/26 ↓", products.Headers[2].Title);

        var comparison = view.Comparison;
        Assert.Equal(("ago/26", "set/26"), (comparison.BeforeTitle, comparison.AfterTitle));
        comparison.Start.Selected = comparison.Start.Options.Single(option => option.Label == "jan/26");
        comparison.Measures.Selected = comparison.Measures.Options.Single(option => option.Label == "Vendas (kg)");
        Assert.Equal("jan/26", comparison.BeforeTitle);
        Assert.Equal(comparison.Result!.Change, comparison.Result.Products.Aggregate(System.Numerics.BigInteger.Zero, (sum, row) => sum + row.Change));
        Assert.All(comparison.Rows, row => Assert.DoesNotContain(" -", row.Change, StringComparison.Ordinal));
        comparison.Grouping = 1;
        Assert.Contains(comparison.Rows, row => row.Name == "Filial A");

        // Um filtro que tira o produto da consulta fecha o detalhe, e as escolhas de janela, medida e mês continuam.
        await Apply(view, view.Units, "UN");
        Assert.False(products.HasDetail);
        Assert.Equal(6, products.Window);
        Assert.Equal("jan/26", comparison.BeforeTitle);
        Assert.All(comparison.Measures.Options.Skip(1), option => Assert.Contains("(un)", option.Label, StringComparison.Ordinal));

        await view.ClearFiltersCommand.ExecuteAsync(null);
        await Apply(view, view.Warehouses, view.View!.Data.Warehouses[0].Code);
        Assert.Equal("As vendas não têm armazém", products.Issue);
        comparison.Measures.Selected = comparison.Measures.Options.Last();
        Assert.Equal("As vendas não têm armazém", comparison.Issue);
    }

    [AvaloniaFact]
    public async Task O_ultimo_pedido_vence_mesmo_que_o_anterior_demore()
    {
        var store = new SlowStore();
        var view = Create(store, TimeProvider.System);
        view.AskSource = () => Task.FromResult<string?>("lenta");
        var first = view.OpenBaseCommand.ExecuteAsync(null);
        var second = view.InitializeAsync();
        await second;
        store.Release.SetResult();
        await first;
        Assert.False(view.IsLoading);
        Assert.Equal(store.Loaded, view.View!.Data);
    }

    private static async Task Open(InventoryViewModel view, string path)
    {
        view.AskSource = () => Task.FromResult<string?>(path);
        await view.OpenBaseCommand.ExecuteAsync(null);
    }

    private static async Task Apply(InventoryViewModel view, MultiSelectFilter filter, string value)
    {
        filter.Visible.Single(option => option.Value == value).IsSelected = true;
        await filter.ApplyCommand.ExecuteAsync(null);
        Assert.False(view.IsLoading);
    }

    private async Task<InventoryViewModel> Create(DateTimeOffset now)
    {
        var view = Create(new InventoryFileStore(_folder, initial: () => SyntheticInventory.Create(new DateOnly(2026, 9, 30))), new FixedTime(now));
        await view.InitializeAsync();
        return view;
    }

    private InventoryViewModel Create(IInventoryStore store, TimeProvider time) => new(
        store, new AlertPolicyStore(_folder), new InventoryExportViewModel(new InventoryExporter(), NullLogger<InventoryExportViewModel>.Instance), new ImportsViewModelTests.FakeColumns(), time, NullLogger<InventoryViewModel>.Instance);

    private static void Write(string path, string source, int cost = 1234)
    {
        using var stream = new GZipStream(File.Create(path), CompressionLevel.Fastest);
        stream.Write(Encoding.UTF8.GetBytes($$"""
            {"format":"liarte.inventory/1","as_of":"2026-09-30","source_name":"{{source}}","source_hash":"{{new string('b', 64)}}",
             "products":[["P1","Produto","G","T","KG"]],"balances":[["P1","01","10","KG",1000000,{{cost}}]],"closings":[],"sales":[],"branches":[],"warehouses":[],"notes":[]}
            """));
    }

    private sealed class FixedTime(DateTimeOffset now) : TimeProvider
    {
        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;

        public override DateTimeOffset GetUtcNow() => now;
    }

    private sealed class SlowStore : IInventoryStore
    {
        public TaskCompletionSource Release { get; } = new();
        public InventoryData Loaded { get; } = SyntheticInventory.Create(new DateOnly(2026, 9, 30));

        public Task<InventoryData?> LoadAsync(CancellationToken cancellationToken) => Task.FromResult<InventoryData?>(Loaded);

        public Task<IReadOnlyList<InventoryCopy>> CopiesAsync(CancellationToken cancellationToken) => Task.FromResult<IReadOnlyList<InventoryCopy>>([]);

        public Task<InventoryData> RestoreAsync(InventoryCopy copy, CancellationToken cancellationToken) => throw new NotSupportedException();

        public async Task<InventoryData> ImportAsync(string path, CancellationToken cancellationToken)
        {
            await Release.Task;
            return SyntheticInventory.Create(new DateOnly(2025, 1, 31));
        }
    }
}
