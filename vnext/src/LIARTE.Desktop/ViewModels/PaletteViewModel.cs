using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace LIARTE.Desktop.ViewModels;

/// <summary>Algo que o "Ir para" abre ou executa.</summary>
/// <param name="Group">Título sob o qual aparece.</param>
/// <param name="Title">Nome mostrado e buscado.</param>
/// <param name="Icon">Chave do ícone nos recursos do tema.</param>
/// <param name="Keys">Atalho equivalente; vazio quando não há.</param>
/// <param name="Run">O que acontece ao escolher.</param>
/// <param name="Alias">Outro nome que também a encontra, sem aparecer.</param>
public sealed partial class PaletteEntry(string Group, string Title, string Icon, string Keys, Action Run, string Alias = "") : ObservableObject
{
    [ObservableProperty]
    private bool _isSelected;

    public string Group { get; } = Group;
    public string Title { get; } = Title;
    public string Icon { get; } = Icon;
    public IReadOnlyList<string> Keys { get; } = Shortcut.Split(Keys);
    public Action Run { get; } = Run;
    public string Key { get; } = SearchText.Key($"{Group} {Title} {Alias}");
}

/// <summary>Entradas de um mesmo título.</summary>
public sealed record PaletteGroup(string Title, IReadOnlyList<PaletteEntry> Entries);

/// <summary>"Ir para" (Ctrl+K): encontra telas, ações e consultas salvas pelo nome, só com o teclado.</summary>
public sealed partial class PaletteViewModel(Func<IReadOnlyList<PaletteEntry>> entries) : ObservableObject
{
    private IReadOnlyList<PaletteEntry> _all = [];
    private PaletteEntry[] _found = [];

    [ObservableProperty]
    private bool _isOpen;

    [ObservableProperty]
    private string _search = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsEmpty))]
    private IReadOnlyList<PaletteGroup> _groups = [];

    /// <summary>Entrada que Enter escolhe.</summary>
    [ObservableProperty]
    private PaletteEntry? _selected;

    public bool IsEmpty => Groups.Count == 0;

    [RelayCommand]
    private void Toggle()
    {
        if (IsOpen)
        {
            Close();
            return;
        }

        _all = entries();
        Search = "";
        Filter();
        IsOpen = true;
    }

    [RelayCommand]
    public void Close() => IsOpen = false;

    [RelayCommand]
    private void Run(PaletteEntry? entry)
    {
        if ((entry ?? Selected) is { } chosen)
        {
            Close();
            chosen.Run();
        }
    }

    /// <summary>Passa da última para a primeira entrada e vice-versa.</summary>
    public void Move(int offset)
    {
        if (_found.Length > 0)
        {
            Selected = _found[(Array.IndexOf(_found, Selected) + offset + _found.Length) % _found.Length];
        }
    }

    partial void OnSearchChanged(string value) => Filter();

    partial void OnSelectedChanged(PaletteEntry? oldValue, PaletteEntry? newValue)
    {
        oldValue?.IsSelected = false;
        newValue?.IsSelected = true;
    }

    private void Filter()
    {
        var terms = SearchText.Terms(Search);
        _found = [.. _all.Where(entry => terms.All(term => entry.Key.Contains(term, StringComparison.Ordinal)))];
        Groups = [.. _found.GroupBy(entry => entry.Group).Select(group => new PaletteGroup(group.Key, [.. group]))];
        Selected = _found.FirstOrDefault();
    }
}
