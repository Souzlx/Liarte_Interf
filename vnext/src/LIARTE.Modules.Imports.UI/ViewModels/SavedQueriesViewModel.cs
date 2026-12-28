using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LIARTE.Modules.Imports.Application;
using LIARTE.Modules.Imports.Domain;
using Microsoft.Extensions.Logging;

namespace LIARTE.Modules.Imports.UI.ViewModels;

/// <summary>Botão de uma consulta salva; fica ativo enquanto a tela mostra exatamente aquele recorte.</summary>
public sealed partial class SavedQueryItem(SavedQuery query) : ObservableObject
{
    [ObservableProperty]
    private bool _isActive;

    public SavedQuery Query { get; } = query;
    public string Name => Query.Name;
}

/// <summary>Consultas salvas de Importações: abrir com um clique, salvar a que está na tela, renomear e excluir.</summary>
public sealed partial class SavedQueriesViewModel(ISavedQueryStore store, ILogger<SavedQueriesViewModel> logger) : ObservableObject
{
    private Selection? _shown;
    private MonthRange? _coverage;
    private string _suggestion = "";
    private SavedQuery? _opened;
    private SavedQuery? _rolling;

    /// <summary>Consulta salva que está na tela; o painel passa a editá-la.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsSaved), nameof(EditorTitle))]
    private SavedQueryItem? _active;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SaveLabel))]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    private string _name = "";

    /// <summary>O período acompanha a base em vez de ficar preso aos mesmos meses.</summary>
    [ObservableProperty]
    private bool _isRolling;

    [ObservableProperty]
    private bool _canRoll;

    [ObservableProperty]
    private string _rollingLabel = "";

    [ObservableProperty]
    private string _fixedLabel = "";

    [ObservableProperty]
    private string _error = "";

    /// <summary>Uma consulta salva foi escolhida.</summary>
    public event Action<SavedQuery>? OpenRequested;

    /// <summary>A consulta foi salva ou excluída; o painel pode fechar.</summary>
    public event Action? Finished;

    public ObservableCollection<SavedQueryItem> Items { get; } = [];
    public bool HasItems => Items.Count > 0;
    public bool IsSaved => Active is not null;
    public string EditorTitle => IsSaved ? "Consulta salva" : "Salvar consulta";

    /// <summary>Usar o nome de outra consulta a substitui; o botão avisa antes.</summary>
    public string SaveLabel => Replaced is null ? "Salvar" : "Substituir";

    private SavedQueryItem? Replaced => Items.FirstOrDefault(item => item != Active && item.Query.HasName(Name));

    public void Load(IReadOnlyList<SavedQuery> queries)
    {
        Items.Clear();
        foreach (var query in queries)
        {
            Items.Add(new SavedQueryItem(query));
        }

        Mark();
    }

    /// <summary>Informa o recorte que a tela passou a mostrar.</summary>
    public void Show(Selection shown, MonthRange coverage, FilterOptions options)
    {
        (_shown, _coverage, _suggestion) = (shown, coverage, Suggest(shown, options));
        Mark();
    }

    /// <summary>Prepara o painel para o recorte da tela.</summary>
    public void Begin()
    {
        if (_shown is not { } shown || _coverage is not { } coverage)
        {
            return;
        }

        // Editar não troca a regra: em dezembro, "o ano atual" e "os últimos 12 meses" são os mesmos meses.
        var rolling = Active?.Query is { Mode: not SavedPeriod.Fixed } saved ? saved : new SavedQuery("", SavedQuery.Rolling(shown.Period, coverage), shown);
        _rolling = rolling;
        CanRoll = rolling.Mode != SavedPeriod.Fixed;
        RollingLabel = rolling.Mode switch
        {
            SavedPeriod.Everything => "Sempre todo o período",
            SavedPeriod.CurrentYear => "Sempre o ano atual",
            _ when rolling.Selection.Period.Count == 1 => "Sempre o último mês",
            _ => $"Sempre os últimos {rolling.Selection.Period.Count} meses",
        };
        FixedLabel = $"Fixo: {shown.Period.ShortLabel}";
        IsRolling = CanRoll && Active?.Query.Mode != SavedPeriod.Fixed;
        Name = Active?.Name ?? _suggestion;
        Error = "";
    }

    [RelayCommand]
    private void Open(SavedQueryItem item)
    {
        _opened = item.Query;
        OpenRequested?.Invoke(item.Query);
    }

    private bool CanSave => !string.IsNullOrWhiteSpace(Name);

    [RelayCommand(CanExecute = nameof(CanSave))]
    private void Save()
    {
        if (_shown is not { } shown || _rolling is not { } rolling)
        {
            return;
        }

        var target = Active ?? Replaced;
        var query = IsRolling ? rolling with { Name = Name.Trim() } : new SavedQuery(Name.Trim(), SavedPeriod.Fixed, shown);
        var queries = Items.Where(item => item == target || item != Replaced).Select(item => item == target ? query : item.Query).ToList();
        if (target is null)
        {
            if (queries.Count >= SavedQuery.MaximumQueries)
            {
                Error = $"O limite é de {SavedQuery.MaximumQueries} consultas. Exclua uma para salvar outra.";
                return;
            }

            queries.Add(query);
        }

        Store(queries, query);
    }

    /// <summary>O recorte já está guardado, com qualquer nome.</summary>
    public bool Has(Selection selection, MonthRange coverage) => Items.Any(item => item.Query.Matches(selection, coverage));

    /// <summary>Guarda o recorte com o nome dado, acompanhando os meses novos, ou o tira da lista. Devolve o motivo quando não consegue.</summary>
    public string Toggle(string name, Selection selection, MonthRange coverage)
    {
        var kept = Items.Where(item => !item.Query.Matches(selection, coverage)).Select(item => item.Query).ToList();
        if (kept.Count == Items.Count)
        {
            if (kept.Count >= SavedQuery.MaximumQueries)
            {
                return $"O limite é de {SavedQuery.MaximumQueries} consultas. Exclua uma para salvar outra.";
            }

            name = name.Length <= SavedQuery.MaximumName ? name : name[..SavedQuery.MaximumName];
            kept.RemoveAll(query => query.HasName(name));
            kept.Add(new SavedQuery(name, SavedQuery.Rolling(selection.Period, coverage), selection));
        }

        Error = "";
        Store(kept, null);
        return Error;
    }

    [RelayCommand]
    private void Delete()
    {
        if (Active is { } active)
        {
            Store([.. Items.Where(item => item != active).Select(item => item.Query)], null);
        }
    }

    private void Store(IReadOnlyList<SavedQuery> queries, SavedQuery? opened)
    {
        try
        {
            store.Save(queries);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning(exception, "As consultas salvas não puderam ser gravadas.");
            Error = "Não foi possível gravar neste computador.";
            return;
        }

        _opened = opened;
        Load(queries);
        Finished?.Invoke();
    }

    /// <summary>Duas consultas podem dar no mesmo recorte; vale a que foi aberta.</summary>
    private void Mark()
    {
        var matches = _shown is { } shown && _coverage is { } coverage ? Items.Where(item => item.Query.Matches(shown, coverage)).ToArray() : [];
        Active = matches.FirstOrDefault(item => item.Query == _opened) ?? matches.FirstOrDefault();
        foreach (var item in Items)
        {
            item.IsActive = item == Active;
        }

        OnPropertyChanged(nameof(HasItems));
        OnPropertyChanged(nameof(SaveLabel));
    }

    private static string Suggest(Selection shown, FilterOptions options)
    {
        string[] codes = [.. shown.Codes.Select(code => options.Codes.FirstOrDefault(option => option.Code == code)?.Name ?? code)];
        string[] parts =
        [
            .. Part(codes, "produtos"), .. Part(shown.Countries, "origens"), .. Part(shown.States, "estados"),
            .. Part([.. shown.Places.Select(PlaceName.Of)], shown.Base == ImportBase.Municipal ? "municípios" : "locais"),
        ];
        var name = parts.Length == 0 ? "Todas as importações" : string.Join(", ", parts);
        name = shown.Base == ImportBase.Municipal ? name + " · municipal" : name;
        return name.Length <= SavedQuery.MaximumName ? name : name[..(SavedQuery.MaximumName - 1)].TrimEnd() + "…";
    }

    private static IEnumerable<string> Part(IReadOnlyList<string> values, string plural) => values.Count switch
    {
        0 => [],
        <= 2 => [string.Join(" e ", values)],
        _ => [$"{values.Count} {plural}"],
    };
}
