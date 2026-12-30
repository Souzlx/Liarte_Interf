using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LIARTE.Modules.Assistant.Application;
using LIARTE.Modules.Assistant.Domain;
using LIARTE.Modules.Imports.Application;
using LIARTE.Modules.Imports.Domain;
using Microsoft.Extensions.Logging;

namespace LIARTE.Modules.Assistant.UI.ViewModels;

/// <summary>Conversa da sessão. Do que foi escrito, só vai para o disco o que o usuário marcar como certo ou corrigir; nada vai para os registros técnicos.</summary>
public sealed partial class AssistantViewModel(IAssistant assistant, ILogger<AssistantViewModel> logger) : ObservableObject
{
    private const int MaximumExchanges = 50;
    private CancellationTokenSource? _asking;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(AskCommand))]
    private string _text = "";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(AskCommand), nameof(CancelCommand))]
    private bool _isBusy;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsEmpty))]
    private bool _hasExchanges;

    /// <summary>Acompanha a última resposta com números; uma conversa no meio não o muda.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasOverview))]
    private OverviewViewModel? _overview;

    /// <summary>Leva o recorte da resposta para a tela de Importações.</summary>
    public event Action<ImportQuestion>? OpenRequested;

    /// <summary>Pede à janela para abrir uma tela ou mudar o tema.</summary>
    public event Action<AssistantCommand>? CommandRequested;

    /// <summary>A última pergunta ou a sua resposta acabou de aparecer.</summary>
    public event Action? Advanced;

    public ObservableCollection<ExchangeViewModel> Exchanges { get; } = [];
    public bool IsEmpty => !HasExchanges;
    public bool HasOverview => Overview is not null;
    public int MaximumLength => QuestionReader.MaximumLength;

    /// <summary>O que o usuário marcou como certo vem antes dos exemplos prontos.</summary>
    public IReadOnlyList<string> Examples => [.. assistant.Learned.Liked.Concat(Defaults).Distinct(StringComparer.OrdinalIgnoreCase).Take(Defaults.Length)];
    public IReadOnlyList<Lesson> Lessons => [.. assistant.Learned.Corrections.Reverse()];

    /// <summary>O nome e o tom de quem conversa, que também podem ser esquecidos.</summary>
    public IReadOnlyList<Trait> Traits => assistant.Learned.Manner.Traits();
    public bool HasLearned => assistant.Learned.Corrections.Count > 0 || Traits.Count > 0;

    private static readonly string[] Defaults =
    [
        "De onde vem a acetona?",
        "Preço do estireno mês a mês",
        "Quais produtos mais cresceram?",
        "Qual a participação da China nos acetatos?",
        "Quais estados mais importam MEK?",
        "Maiores importações do último mês",
    ];

    private bool CanAsk => !IsBusy && !string.IsNullOrWhiteSpace(Text);

    [RelayCommand(CanExecute = nameof(CanAsk))]
    private Task AskAsync()
    {
        var question = Text.Trim();
        Text = "";
        return AnswerAsync(question);
    }

    [RelayCommand]
    private Task AskExampleAsync(string example) => IsBusy ? Task.CompletedTask : AnswerAsync(example);

    [RelayCommand(CanExecute = nameof(IsBusy))]
    private void Cancel() => _asking?.Cancel();

    [RelayCommand]
    private void Clear()
    {
        _asking?.Cancel();
        Exchanges.Clear();
        HasExchanges = false;
        Overview = null;
    }

    [RelayCommand]
    private void Open(ExchangeViewModel exchange)
    {
        if (exchange.Answer is { } answer)
        {
            OpenRequested?.Invoke(answer.Question);
        }
    }

    [RelayCommand]
    private void OpenScreen(ExchangeViewModel exchange) => CommandRequested?.Invoke(exchange.Screen);

    [RelayCommand]
    private void Like(ExchangeViewModel exchange) => Keep(() =>
    {
        assistant.Like(exchange.Question, !exchange.IsLiked);
        exchange.IsLiked = !exchange.IsLiked;
    }, exchange);

    /// <summary>Abre a correção: o significado de uma palavra ou a pergunta dita de outro jeito.</summary>
    [RelayCommand]
    private void Correct(ExchangeViewModel exchange)
    {
        exchange.LessonError = "";
        exchange.Meaning = exchange.Unknown.Length > 0 ? "" : exchange.Question;
        exchange.IsTeaching = !exchange.IsTeaching;
    }

    [RelayCommand]
    private Task TeachAsync(ExchangeViewModel exchange) =>
        LearnAsync(exchange, exchange.Unknown.Length > 0 ? new Lesson(exchange.Unknown, exchange.Meaning) : new Lesson(exchange.Question, exchange.Meaning, IsWholeQuestion: true));

    /// <summary>Confirmar a sugestão também a ensina: da próxima vez a mesma pergunta é respondida direto.</summary>
    [RelayCommand]
    private Task AcceptAsync(ExchangeViewModel exchange) => LearnAsync(exchange, new Lesson(exchange.Question, exchange.Suggestion, IsWholeQuestion: true));

    private async Task LearnAsync(ExchangeViewModel exchange, Lesson lesson)
    {
        if (IsBusy)
        {
            return;
        }

        try
        {
            exchange.LessonError = await assistant.TeachAsync(lesson, exchange.Previous, CancellationToken.None);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ImportStoreException)
        {
            exchange.LessonError = "Não foi possível guardar.";
            logger.LogWarning("Lição não guardada: {Message}", exception.Message);
        }

        if (exchange.HasLessonError)
        {
            return;
        }

        ShowLearned();
        exchange.IsTeaching = false;
        await AnswerAsync(exchange);
    }

    [RelayCommand]
    private void Forget(Lesson lesson) => Keep(() => assistant.Forget(lesson), null);

    [RelayCommand]
    private void ForgetTrait(Trait trait) => Keep(() => assistant.Forget(trait), null);

    private void Keep(Action change, ExchangeViewModel? exchange)
    {
        try
        {
            change();
            ShowLearned();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            exchange?.LessonError = "Não foi possível guardar.";
            logger.LogWarning("Aprendizado não guardado: {Message}", exception.Message);
        }
    }

    private void ShowLearned()
    {
        OnPropertyChanged(nameof(Examples));
        OnPropertyChanged(nameof(Lessons));
        OnPropertyChanged(nameof(Traits));
        OnPropertyChanged(nameof(HasLearned));
    }

    private static string Describe(Lesson lesson) => lesson.IsWholeQuestion ? $"Lido como “{lesson.Meaning}”" : $"“{lesson.Said}”: {lesson.Meaning}";

    private Task AnswerAsync(string question)
    {
        var previous = Exchanges.LastOrDefault(item => item.Answer is not null)?.Answer?.Question;
        var exchange = new ExchangeViewModel(question, previous) { IsLiked = assistant.Learned.Likes(question) };
        Exchanges.Add(exchange);
        if (Exchanges.Count > MaximumExchanges)
        {
            Exchanges.RemoveAt(0);
        }

        HasExchanges = true;
        return AnswerAsync(exchange);
    }

    private async Task AnswerAsync(ExchangeViewModel exchange)
    {
        IsBusy = true;
        exchange.IsWaiting = true;
        exchange.Message = exchange.Unknown = exchange.Suggestion = exchange.Learned = "";
        exchange.Screen = AssistantCommand.None;
        Advanced?.Invoke();
        var command = AssistantCommand.None;
        using var asking = _asking = new CancellationTokenSource();
        try
        {
            var reply = await Task.Run(() => assistant.AskAsync(exchange.Question, exchange.Previous, asking.Token), asking.Token);
            exchange.Answer = reply.Answer;
            exchange.Message = reply.Message;
            exchange.Unknown = reply.Unknown;
            exchange.Suggestion = reply.Suggestion;
            exchange.Screen = reply.Screen;
            exchange.CanKeep = !reply.Follows && !reply.Crossed;
            command = reply.Command;
            exchange.Learned = string.Join(" · ", reply.Used.Select(Describe));
        }
        catch (OperationCanceledException)
        {
            exchange.Message = "Cancelado.";
        }
        catch (Exception exception) when (exception is CoverageUnavailableException or ImportStoreException or ImportContractException or ArgumentException)
        {
            exchange.Message = exception.Message;

            // A pergunta não entra no registro.
            logger.LogWarning("Resposta não concluída: {Message}", exception.Message);
        }
        finally
        {
            exchange.IsWaiting = false;
            ShowLearned();
            if (_asking == asking)
            {
                _asking = null;
                IsBusy = false;
                Advanced?.Invoke();
            }
        }

        // Uma conversa limpa durante a espera não abre mais nada.
        if (Exchanges.Contains(exchange))
        {
            if (exchange.Answer is { } answer)
            {
                Overview = answer.Overview is { } overview ? new OverviewViewModel(overview, exchange) : null;
            }

            Execute(command, exchange);
        }
    }

    private void Execute(AssistantCommand command, ExchangeViewModel exchange)
    {
        switch (command)
        {
            case AssistantCommand.None:
                break;
            case AssistantCommand.ClearConversation:
                Clear();
                break;
            case AssistantCommand.OpenAnswer:
                if ((exchange.Answer?.Question ?? exchange.Previous) is { } question)
                {
                    if (question.Except.Count > 0)
                    {
                        // A tela abriria com a combinação dentro da conta, e o número não bateria com a resposta.
                        exchange.Message = "A tela de Importações não tem esse filtro.";
                        break;
                    }

                    OpenRequested?.Invoke(question);
                }

                break;
            default:
                CommandRequested?.Invoke(command);
                break;
        }
    }
}
