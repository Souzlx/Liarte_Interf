using CommunityToolkit.Mvvm.ComponentModel;
using LIARTE.Design.Controls;
using LIARTE.Modules.Assistant.Domain;

namespace LIARTE.Modules.Assistant.UI.ViewModels;

/// <param name="Share">Só para desenhar a barra; o percentual exato está em <paramref name="Detail"/>.</param>
public sealed record AnswerLine(string Label, string Value, string Detail, double Share, bool HasShare);

/// <summary>Uma pergunta e a sua resposta, que só muda se o usuário corrigir a leitura.</summary>
public sealed partial class ExchangeViewModel(string question, ImportQuestion? previous) : ObservableObject
{
    [ObservableProperty]
    private bool _isWaiting = true;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasAnswer), nameof(Headline), nameof(Figures), nameof(HasFigures), nameof(Lines), nameof(HasLines), nameof(Points), nameof(HasChart), nameof(HasTable), nameof(CanOpen), nameof(Source), nameof(Notice))]
    private Answer? _answer;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasMessage))]
    private string _message = "";

    /// <summary>Trecho não reconhecido, que pode ser ensinado aqui mesmo.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanTeach), nameof(TeachLabel), nameof(LessonTitle), nameof(LessonHint))]
    private string _unknown = "";

    /// <summary>A pergunta dita de outro jeito, à espera de confirmação.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSuggestion), nameof(SuggestionLabel))]
    private string _suggestion = "";

    /// <summary>Tela em que se faz o que foi perguntado; abre só com o clique.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasScreen), nameof(ScreenLabel))]
    private AssistantCommand _screen;

    /// <summary>O que uma lição anterior mudou na leitura desta pergunta.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasLearned))]
    private string _learned = "";

    /// <summary>Uma continuação, como "e da Índia?", só vale nesta conversa: guardá-la responderia errado em outra.</summary>
    [ObservableProperty]
    private bool _canKeep = true;

    [ObservableProperty]
    private bool _isLiked;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanTeach))]
    private bool _isTeaching;

    [ObservableProperty]
    private string _meaning = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasLessonError))]
    private string _lessonError = "";

    public string Question { get; } = question;
    public ImportQuestion? Previous { get; } = previous;

    public bool HasSuggestion => Suggestion.Length > 0;
    public string SuggestionLabel => $"Você quis dizer “{Suggestion.TrimEnd('?')}”?";
    public bool HasScreen => ScreenLabel.Length > 0;
    public string ScreenLabel => Screen switch
    {
        AssistantCommand.OpenHome => "Abrir Início",
        AssistantCommand.OpenImports => "Abrir Importações",
        AssistantCommand.OpenInventory => "Abrir Estoque",
        AssistantCommand.OpenPreferences => "Abrir Preferências",
        _ => "",
    };

    public bool HasLearned => Learned.Length > 0;
    public bool HasLessonError => LessonError.Length > 0;
    public bool CanTeach => Unknown.Length > 0 && !IsTeaching;
    public string TeachLabel => $"Ensinar “{Unknown}”";
    public string LessonTitle => Unknown.Length > 0 ? $"“{Unknown}” quer dizer" : "Eu quis dizer";
    public string LessonHint => Unknown.Length > 0 ? "Ex.: acetona e MEK" : "";
    public bool HasMessage => Message.Length > 0;
    public bool HasAnswer => Answer is not null;
    public Indicator? Headline => Answer is { } answer ? Show(answer.Headline) : null;
    public IReadOnlyList<Indicator> Figures => [.. (Answer?.Figures ?? []).Select(Show)];
    public bool HasFigures => Answer?.Figures.Count > 0;
    public IReadOnlyList<AnswerLine> Lines => [.. (Answer?.Rows ?? []).Select(row => new AnswerLine(
        row.Label, row.Value, row.Detail, row.Percentage?.ToPlotValue() ?? 0, row.Percentage is not null))];
    public bool HasLines => Answer?.Rows.Count > 0;
    public IReadOnlyList<ChartPoint> Points => [.. (Answer?.Series ?? []).Select((point, index) => new ChartPoint(
        point.Month.ShortLabel, point.Value?.ToPlotValue(), point.Text, index == Answer!.Series.Count - 1))];
    public bool HasChart => Answer?.Series.Count > 1;
    public bool HasTable => Answer?.Table is not null;
    public bool CanOpen => Answer?.CanOpen == true;
    public string Notice => Answer?.Notice ?? "";
    public string Source => Answer is { Revision: { } revision } ? $"{(revision.IsSimulated ? "Dados de demonstração" : "Comex Stat")}, revisão {revision.Id}, {revision.Coverage.ShortLabel}" : "";

    private static Indicator Show(Figure figure) => new(figure.Title, figure.Value, figure.Detail, figure.Exact.Length > 0 && figure.Exact != figure.Value ? figure.Exact : null);
}
