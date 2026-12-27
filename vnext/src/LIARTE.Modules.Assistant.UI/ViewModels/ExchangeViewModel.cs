using CommunityToolkit.Mvvm.ComponentModel;
using LIARTE.Design.Controls;
using LIARTE.Modules.Assistant.Domain;

namespace LIARTE.Modules.Assistant.UI.ViewModels;

/// <param name="Share">Só para desenhar a barra; o percentual exato está em <paramref name="Detail"/>.</param>
public sealed record AnswerLine(string Label, string Value, string Detail, double Share, bool HasShare);

/// <summary>Uma pergunta e a sua resposta, que não muda mesmo que a base seja atualizada depois.</summary>
public sealed partial class ExchangeViewModel(string question) : ObservableObject
{
    [ObservableProperty]
    private bool _isWaiting = true;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasAnswer), nameof(Headline), nameof(Figures), nameof(HasFigures), nameof(Lines), nameof(HasLines), nameof(Points), nameof(HasChart), nameof(Source), nameof(Notice))]
    private Answer? _answer;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasMessage))]
    private string _message = "";

    public string Question { get; } = question;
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
    public string Notice => Answer?.Notice ?? "";
    public string Source => Answer is { Revision: { } revision } ? $"{(revision.IsSimulated ? "Dados de demonstração" : "Comex Stat")}, revisão {revision.Id}, {revision.Coverage.ShortLabel}" : "";

    private static Indicator Show(Figure figure) => new(figure.Title, figure.Value, figure.Detail, figure.Exact.Length > 0 && figure.Exact != figure.Value ? figure.Exact : null);
}
