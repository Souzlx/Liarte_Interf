using System.IO.Compression;
using System.Text;
using Avalonia.Headless.XUnit;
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

        File.Delete(path);
        (host, _) = await profile.OpenAsync();
        Assert.Equal("R$ 12,34", host.Shell.Inventory.View!.Hero.Exact);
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
        store, new AlertPolicyStore(_folder), new InventoryExportViewModel(new InventoryExporter(), NullLogger<InventoryExportViewModel>.Instance), time, NullLogger<InventoryViewModel>.Instance);

    private static void Write(string path, string source)
    {
        using var stream = new GZipStream(File.Create(path), CompressionLevel.Fastest);
        stream.Write(Encoding.UTF8.GetBytes($$"""
            {"format":"liarte.inventory/1","as_of":"2026-09-30","source_name":"{{source}}","source_hash":"{{new string('b', 64)}}",
             "products":[["P1","Produto","G","T","KG"]],"balances":[["P1","01","10","KG",1000000,1234]],"closings":[],"sales":[],"branches":[],"warehouses":[],"notes":[]}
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

        public async Task<InventoryData> ImportAsync(string path, CancellationToken cancellationToken)
        {
            await Release.Task;
            return SyntheticInventory.Create(new DateOnly(2025, 1, 31));
        }
    }
}
