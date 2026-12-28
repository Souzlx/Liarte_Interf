using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace LIARTE.Modules.UI.ViewModels;

/// <summary>Guarda as colunas que o usuário escondeu em cada tabela.</summary>
public interface IColumnStore
{
    IReadOnlyList<string> Load(string table);

    void Save(string table, IReadOnlyList<string> hidden);
}

/// <summary>Coluna de uma tabela.</summary>
/// <param name="Key">Nome gravado na preferência; não muda com o título.</param>
/// <param name="Title">Título do cabeçalho.</param>
/// <param name="Width">Largura fixa ("88") ou proporcional ("1.5*").</param>
public sealed record TableColumn(string Key, string Title, string Width);

/// <summary>Coluna no menu, marcada quando aparece.</summary>
public sealed partial class ColumnChoice(TableColumn column, bool isShown, bool canHide, Action changed) : ObservableObject
{
    [ObservableProperty]
    private bool _isShown = isShown;

    public TableColumn Column { get; } = column;
    public string Title => Column.Title;

    /// <summary>A primeira coluna diz de que é a linha e fica sempre.</summary>
    public bool CanHide { get; } = canHide;

    partial void OnIsShownChanged(bool value) => changed();
}

/// <summary>Colunas visíveis de uma tabela. A escolha vale para sempre, até ser mudada.</summary>
public sealed partial class ColumnSet(IColumnStore store, string table) : ObservableObject
{
    /// <summary>Largura mínima de uma unidade proporcional; abaixo dela a tabela rola para o lado.</summary>
    private const double StarWidth = 96;
    private readonly HashSet<string> _hidden = [.. store.Load(table)];
    private bool _isUpdating;

    [ObservableProperty]
    private IReadOnlyList<ColumnChoice> _choices = [];

    /// <summary>Larguras de todas as colunas para as linhas; as escondidas têm zero.</summary>
    [ObservableProperty]
    private string _rowWidths = "";

    /// <summary>Larguras só das visíveis, para o cabeçalho.</summary>
    [ObservableProperty]
    private string _headerWidths = "";

    [ObservableProperty]
    private double _minimumWidth;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ShowAllCommand))]
    private bool _hasHidden;

    /// <summary>O usuário mostrou ou escondeu uma coluna.</summary>
    public event Action? Changed;

    public void Use(IReadOnlyList<TableColumn> columns)
    {
        if (!Choices.Select(choice => choice.Column).SequenceEqual(columns))
        {
            Choices = [.. columns.Select((column, index) => new ColumnChoice(column, index == 0 || !_hidden.Contains(column.Key), index > 0, OnChoiceChanged))];
        }

        Resolve();
    }

    public bool IsShown(string key) => Choices.Any(choice => choice.Column.Key == key && choice.IsShown);

    [RelayCommand(CanExecute = nameof(HasHidden))]
    private void ShowAll()
    {
        _isUpdating = true;
        foreach (var choice in Choices)
        {
            choice.IsShown = true;
        }

        _isUpdating = false;
        OnChoiceChanged();
    }

    private void OnChoiceChanged()
    {
        if (_isUpdating)
        {
            return;
        }

        // Uma coluna que não existe nesta base continua como estava.
        foreach (var choice in Choices)
        {
            _ = choice.IsShown ? _hidden.Remove(choice.Column.Key) : _hidden.Add(choice.Column.Key);
        }

        store.Save(table, [.. _hidden.Order(StringComparer.Ordinal)]);
        Resolve();
        Changed?.Invoke();
    }

    private void Resolve()
    {
        var shown = Choices.Where(choice => choice.IsShown).Select(choice => choice.Column.Width).ToArray();
        RowWidths = string.Join(',', Choices.Select(choice => choice.IsShown ? choice.Column.Width : "0"));
        HeaderWidths = string.Join(',', shown);
        MinimumWidth = shown.Sum(width => width.EndsWith('*') ? StarWidth * double.Parse(width.AsSpan(0, width.Length - 1), CultureInfo.InvariantCulture) : double.Parse(width, CultureInfo.InvariantCulture));
        HasHidden = shown.Length < Choices.Count;
    }
}
