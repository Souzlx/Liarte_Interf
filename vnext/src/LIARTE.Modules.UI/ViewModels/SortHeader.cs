using CommunityToolkit.Mvvm.Input;

namespace LIARTE.Modules.UI.ViewModels;

/// <summary>Cabeçalho que ordena uma tabela.</summary>
public sealed record SortHeader(object Column, string Title, bool IsNumeric, string Name, IRelayCommand Command)
{
    public static IReadOnlyList<SortHeader> Create<T>(T sorted, bool descending, IRelayCommand<T> command, IEnumerable<(T Column, string Title, bool IsNumeric)> columns)
        where T : struct, Enum => [.. columns.Select(item =>
        {
            var isSorted = EqualityComparer<T>.Default.Equals(item.Column, sorted);
            return new SortHeader(
                item.Column, item.Title + (isSorted ? descending ? " ↓" : " ↑" : ""), item.IsNumeric,
                $"Ordenar por {item.Title.ToLowerInvariant()}{(isSorted ? descending ? ", decrescente" : ", crescente" : "")}", command);
        })];
}
