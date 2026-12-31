using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace LIARTE.Desktop.ViewModels;

/// <summary>Algo que a busca abre ou executa.</summary>
/// <param name="Group">Título sob o qual aparece.</param>
/// <param name="Title">Nome mostrado e buscado.</param>
/// <param name="Icon">Chave do ícone nos recursos do tema.</param>
/// <param name="Keys">Atalho equivalente; vazio quando não há.</param>
/// <param name="Run">O que acontece ao escolher.</param>
/// <param name="Alias">Outro nome que também a encontra, sem aparecer.</param>
/// <param name="Detail">Texto à direita, também buscado.</param>
/// <param name="IsListed">Aparece antes de o usuário digitar. Produtos e países são muitos para isso.</param>
public sealed partial class PaletteEntry(string Group, string Title, string Icon, string Keys, Action Run, string Alias = "", string Detail = "", bool IsListed = true) : ObservableObject
{
    [ObservableProperty]
    private bool _isSelected;

    public string Group { get; } = Group;
    public string Title { get; } = Title;
    public string Icon { get; } = Icon;
    public IReadOnlyList<string> Keys { get; } = Shortcut.Split(Keys);
    public Action Run { get; } = Run;
    public string Detail { get; } = Detail;
    public bool HasIcon => Icon.Length > 0;
    public bool IsListed { get; } = IsListed;

    /// <summary>Palavras do nome, do outro nome e do detalhe, sem acentos.</summary>
    private readonly string[] _words = Words($"{Title} {Alias} {Detail}");
    private readonly string[] _title = Words(Title);

    /// <summary>Cada palavra digitada começa uma palavra da entrada: "al" encontra Álcool e Alemanha, não Metal.</summary>
    public bool Matches(IReadOnlyList<string> terms) => terms.All(term => _words.Any(word => word.StartsWith(term, StringComparison.Ordinal)));

    /// <summary>O nome começa pelo que foi digitado.</summary>
    public bool StartsWith(IReadOnlyList<string> terms) => terms.Any(term => _title.Length > 0 && _title[0].StartsWith(term, StringComparison.Ordinal));

    /// <summary>Palavras buscáveis de um texto. A pontuação de um NCM (2905.12.20) não conta.</summary>
    public static string[] Words(string text) =>
        [.. SearchText.Key(text).Replace(".", "", StringComparison.Ordinal).Split([.. " ,;:/()-–\"“”?!".Distinct()], StringSplitOptions.RemoveEmptyEntries)];
}

/// <summary>Entradas de um mesmo título.</summary>
public sealed record PaletteGroup(string Title, IReadOnlyList<PaletteEntry> Entries)
{
    public bool HasTitle => Title.Length > 0;
}

/// <summary>Busca do alto da janela (Ctrl+K): encontra produtos, países, telas, ações e consultas salvas pelo nome, só com o teclado. O que não for encontrado pode ser perguntado à Lia.</summary>
/// <param name="entries">Tudo o que pode ser encontrado, lido ao abrir.</param>
/// <param name="ask">Leva o texto digitado para a Lia.</param>
public sealed partial class PaletteViewModel(Func<IReadOnlyList<PaletteEntry>> entries, Action<string> ask) : ObservableObject
{
    /// <summary>Resultados por grupo; o que passa disso pede mais uma letra.</summary>
    private const int MaximumPerGroup = 8;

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

    /// <summary>Os nomes da base podem chegar com a busca já aberta. O que as setas escolheram continua escolhido.</summary>
    public void Reload()
    {
        if (!IsOpen)
        {
            return;
        }

        var chosen = _found.FirstOrDefault() == Selected ? null : Selected;
        _all = entries();
        Filter();
        if (chosen is not null)
        {
            Selected = _found.FirstOrDefault(entry => (entry.Group, entry.Title, entry.Detail) == (chosen.Group, chosen.Title, chosen.Detail)) ?? Selected;
        }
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
        var terms = PaletteEntry.Words(Search);
        var found = _all.Where(entry => terms.Length == 0 ? entry.IsListed : entry.Matches(terms)).GroupBy(entry => entry.Group)
            .Select(group => new PaletteGroup(group.Key, [.. terms.Length == 0 ? group : group.OrderByDescending(entry => entry.StartsWith(terms)).Take(MaximumPerGroup)]));
        var question = Search.Trim();
        Groups = question.Length == 0 ? [.. found] : [.. found, new PaletteGroup("", [new PaletteEntry("", $"Perguntar à Lia: {question}", "AssistantIcon", "", () => ask(question))])];
        _found = [.. Groups.SelectMany(group => group.Entries)];
        Selected = _found.FirstOrDefault();
    }
}
