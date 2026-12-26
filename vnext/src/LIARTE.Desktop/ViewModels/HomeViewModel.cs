using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LIARTE.Core;
using LIARTE.Modules.Imports.UI.ViewModels;

namespace LIARTE.Desktop.ViewModels;

/// <summary>Resume a mesma consulta aberta em Importações; não calcula números próprios.</summary>
public sealed partial class HomeViewModel : ObservableObject
{
    public HomeViewModel(ModuleRegistry modules, ImportsViewModel imports)
    {
        Module = modules.Modules.Single(module => module.Key == "imports");
        Imports = imports;
        imports.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName is nameof(ImportsViewModel.View) or nameof(ImportsViewModel.IsLoading))
            {
                OnPropertyChanged(string.Empty);
            }
        };
    }

    public event Action? OpenRequested;

    public event Action? PreferencesRequested;

    public ModuleDescriptor Module { get; }
    public ImportsViewModel Imports { get; }
    public bool HasQuery => Imports.View is not null;
    public bool HasNoData => Imports.View is null && !Imports.IsLoading;
    public string Period => Imports.View?.Result.Selection.Period.Label ?? "";
    public string Scope => Imports.View is { } view
        ? $"{view.Description} · base {(view.HasCosts ? "geral" : "municipal")}{(view.Result.Selection.HasFilters ? " · com filtros" : "")}"
        : "";
    public Indicator? Value => Imports.View?.Hero;
    public IReadOnlyList<Indicator> Indicators => Imports.View?.Indicators ?? [];

    [RelayCommand]
    private void OpenImports() => OpenRequested?.Invoke();

    [RelayCommand]
    private void OpenPreferences() => PreferencesRequested?.Invoke();
}
