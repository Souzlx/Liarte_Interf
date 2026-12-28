using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace LIARTE.Modules.UI.ViewModels;

/// <summary>Item marcável de um filtro.</summary>
public sealed partial class FilterOption(string value, string label) : ObservableObject
{
    [ObservableProperty]
    private bool _isSelected;

    public string Value { get; } = value;
    public string Label { get; } = label;
}

/// <summary>Seleção múltipla em rascunho: nada é consultado até "Aplicar".</summary>
public sealed partial class MultiSelectFilter(string title, Func<Task> apply) : ObservableObject
{
    private const int VisibleLimit = 300;
    private const int SearchableFrom = 9;
    private IReadOnlyList<FilterOption> _options = [];

    [ObservableProperty]
    private string _title = title;

    [ObservableProperty]
    private string _summary = "";

    /// <summary>Há um filtro aplicado; o botão se destaca dos que mostram tudo.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsShown))]
    private bool _isActive;

    /// <summary>A tela quer o botão à vista mesmo sem filtro em uso.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsShown))]
    private bool _isPinned;

    [ObservableProperty]
    private string _search = "";

    [ObservableProperty]
    private string _hint = "";

    /// <summary>Filtrar por uma lista de um item só não muda nada; quem usa pode escondê-la.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsShown))]
    private bool _hasChoice;

    /// <summary>Listas curtas aparecem inteiras, sem busca.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ListHeight), nameof(ListWidth))]
    private bool _hasSearch;

    /// <summary>Um filtro em uso aparece sempre, para poder ser visto e retirado.</summary>
    public bool IsShown => IsActive || (IsPinned && HasChoice);

    public double ListHeight => HasSearch ? 400 : double.NaN;
    public double ListWidth => HasSearch ? 340 : 240;

    /// <summary>Valores aplicados à consulta.</summary>
    public IReadOnlyList<string> Values { get; private set; } = [];

    public ObservableCollection<FilterOption> Visible { get; } = [];

    /// <summary>Valores aplicados que deixaram de existir no período continuam visíveis para poderem ser removidos.</summary>
    public void Update(IEnumerable<FilterOption> options, IReadOnlyList<string> values)
    {
        var known = options.ToList();
        var present = known.Select(option => option.Value).ToHashSet(StringComparer.Ordinal);
        known.AddRange(values.Where(value => !present.Contains(value)).Select(value => new FilterOption(value, value + " · sem registros no período")));
        _options = known;
        (HasChoice, HasSearch) = (known.Count > 1, known.Count >= SearchableFrom);
        Values = values;
        Summary = values.Count switch
        {
            0 => Title,
            1 => known.First(option => option.Value == values[0]).Label,
            _ => $"{Title}: {values.Count}",
        };
        IsActive = values.Count > 0;
        Begin();
    }

    public void Begin()
    {
        var applied = Values.ToHashSet(StringComparer.Ordinal);
        foreach (var option in _options)
        {
            option.IsSelected = applied.Contains(option.Value);
        }

        Search = "";
        Filter();
    }

    partial void OnSearchChanged(string value) => Filter();

    [RelayCommand]
    private void Clear()
    {
        foreach (var option in _options)
        {
            option.IsSelected = false;
        }
    }

    [RelayCommand]
    private Task ApplyAsync()
    {
        Values = [.. _options.Where(option => option.IsSelected).Select(option => option.Value)];
        return apply();
    }

    private void Filter()
    {
        var key = SearchText.Key(Search.Trim());
        var matches = _options.Where(option => SearchText.Key(option.Label).Contains(key, StringComparison.Ordinal)).ToArray();
        Visible.Clear();
        foreach (var option in matches.OrderByDescending(option => option.IsSelected).Take(VisibleLimit))
        {
            Visible.Add(option);
        }

        Hint = matches.Length == 0 ? "Nenhuma opção encontrada."
            : matches.Length > VisibleLimit ? $"Mostrando {VisibleLimit} de {matches.Length}. Use a busca para refinar." : "";
    }
}

/// <summary>Mês nas listas de início e fim do período.</summary>
public sealed record MonthOption(Month Month)
{
    public override string ToString() => Month.Label;
}

/// <summary>Filtro de período. A escolha só vale depois de aplicada.</summary>
public sealed partial class PeriodFilter(Func<Task> apply) : ObservableObject
{
    private MonthRange? _coverage;

    [ObservableProperty]
    private IReadOnlyList<MonthOption> _months = [];

    [ObservableProperty]
    private MonthOption? _start;

    [ObservableProperty]
    private MonthOption? _end;

    [ObservableProperty]
    private string _summary = "Período";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ApplyCommand))]
    private string _error = "";

    public MonthRange? Value { get; private set; }

    public void Update(MonthRange coverage, MonthRange value)
    {
        if (_coverage != coverage)
        {
            _coverage = coverage;
            Months = [.. coverage.Months.Reverse().Select(month => new MonthOption(month))];
        }

        Value = value;
        Summary = value.ShortLabel;
        Begin();
    }

    public void Begin()
    {
        if (Value is { } value)
        {
            Start = new MonthOption(value.Start);
            End = new MonthOption(value.End);
        }
    }

    partial void OnStartChanged(MonthOption? value) => Validate();

    partial void OnEndChanged(MonthOption? value) => Validate();

    private void Validate() => Error = Start is null || End is null ? "Escolha o mês inicial e o final."
        : Start.Month > End.Month ? "O mês inicial deve ser anterior ou igual ao final." : "";

    private bool CanApply() => Error.Length == 0;

    [RelayCommand(CanExecute = nameof(CanApply))]
    private Task ApplyAsync()
    {
        Value = new MonthRange(Start!.Month, End!.Month);
        return apply();
    }

    /// <summary>Meses contados a partir do último coberto; zero seleciona toda a cobertura e -1 o ano civil.</summary>
    [RelayCommand]
    private void Preset(string months)
    {
        if (_coverage is not { } coverage)
        {
            return;
        }

        var count = int.Parse(months, System.Globalization.CultureInfo.InvariantCulture);
        var start = count switch
        {
            0 => coverage.Start,
            -1 => new Month(coverage.End.Year, 1),
            _ => Default(coverage, count).Start,
        };
        Start = new MonthOption(start < coverage.Start ? coverage.Start : start);
        End = new MonthOption(coverage.End);
    }

    public static MonthRange Default(MonthRange coverage, int months = 12) =>
        new(coverage.Count <= months ? coverage.Start : coverage.End.Add(1 - months), coverage.End);
}
