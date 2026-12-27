using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LIARTE.Modules.Imports.UI.ViewModels;
using LIARTE.Modules.Inventory.UI.ViewModels;
using LIARTE.Modules.UI.ViewModels;

namespace LIARTE.Desktop.ViewModels;

/// <summary>Resume a mesma consulta aberta em Importações; não calcula números próprios.</summary>
public sealed partial class HomeViewModel : ObservableObject
{
    public HomeViewModel(ImportsViewModel imports, InventoryViewModel inventory)
    {
        Inventory = inventory;
        Imports = imports;
        imports.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName is nameof(ImportsViewModel.View) or nameof(ImportsViewModel.IsLoading) or nameof(ImportsViewModel.EmptyTitle))
            {
                OnPropertyChanged(string.Empty);
            }
        };
    }

    /// <summary>Módulo que o usuário quer abrir.</summary>
    public event Action<string>? OpenRequested;

    public ImportsViewModel Imports { get; }
    public InventoryViewModel Inventory { get; }
    public bool HasQuery => Imports.View is not null;
    public bool HasNoData => Imports.View is null && !Imports.IsLoading;
    public string Scope => Imports.View is { } view
        ? $"{view.ValueName} · {view.Result.Selection.Period.Label}{(view.HasCosts ? "" : " · base municipal")}{(view.Result.Selection.HasFilters ? " · com filtros" : "")}"
        : "";
    public Indicator? Value => Imports.View?.Hero;
    public IReadOnlyList<Indicator> Indicators => Imports.View?.Indicators ?? [];

    [RelayCommand]
    private void OpenImports() => OpenRequested?.Invoke("imports");

    [RelayCommand]
    private void OpenInventory() => OpenRequested?.Invoke("inventory");
}
