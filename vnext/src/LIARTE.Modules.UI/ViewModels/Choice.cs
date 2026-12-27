using CommunityToolkit.Mvvm.ComponentModel;

namespace LIARTE.Modules.UI.ViewModels;

/// <summary>
/// Lista de escolha única. Quando as opções trocam, a caixa de seleção emite uma seleção vazia que não é uma escolha
/// do usuário; ela é ignorada aqui para que nenhuma tela precise tratar isso.
/// </summary>
public sealed class Choice<T>(Action changed) : ObservableObject
    where T : class
{
    private T? _selected;
    private bool _switching;

    public IReadOnlyList<T> Options { get; private set; } = [];
    public bool HasChoice => Options.Count > 1;

    public T? Value => _selected;

    /// <summary>Exclusivo da caixa de seleção; o código lê <see cref="Value"/>.</summary>
    public T? Selected
    {
        get => _switching ? null : _selected;
        set
        {
            if (value is null || _switching || value.Equals(_selected))
            {
                return;
            }

            _selected = value;
            OnPropertyChanged();
            changed();
        }
    }

    /// <summary>Troca as opções sem avisar mudança. A escolha atual permanece se ainda existir.</summary>
    public void Update(IReadOnlyList<T> options, T? fallback)
    {
        _switching = true;
        OnPropertyChanged(nameof(Selected));
        Options = options;
        OnPropertyChanged(nameof(Options));
        OnPropertyChanged(nameof(HasChoice));
        _selected = _selected is { } current && options.Contains(current) ? current : fallback ?? options.FirstOrDefault();
        _switching = false;
        OnPropertyChanged(nameof(Selected));
    }
}
