using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LIARTE.Modules.Assistant.Application;
using LIARTE.Modules.Assistant.Domain;
using LIARTE.Modules.Imports.Application;
using LIARTE.Modules.Imports.Domain;
using Microsoft.Extensions.Logging;

namespace LIARTE.Modules.Assistant.UI.ViewModels;

/// <summary>Conversa da sessão. As perguntas não são gravadas em disco nem nos registros técnicos.</summary>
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

    /// <summary>Leva o recorte da resposta para a tela de Importações.</summary>
    public event Action<ImportQuestion>? OpenRequested;

    /// <summary>A última pergunta ou a sua resposta acabou de aparecer.</summary>
    public event Action? Advanced;

    public ObservableCollection<ExchangeViewModel> Exchanges { get; } = [];
    public bool IsEmpty => !HasExchanges;
    public int MaximumLength => QuestionReader.MaximumLength;

    public IReadOnlyList<string> Examples { get; } =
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
    }

    [RelayCommand]
    private void Open(ExchangeViewModel exchange)
    {
        if (exchange.Answer is { } answer)
        {
            OpenRequested?.Invoke(answer.Question);
        }
    }

    private async Task AnswerAsync(string question)
    {
        var previous = Exchanges.LastOrDefault(item => item.Answer is not null)?.Answer?.Question;
        var exchange = new ExchangeViewModel(question);
        Exchanges.Add(exchange);
        if (Exchanges.Count > MaximumExchanges)
        {
            Exchanges.RemoveAt(0);
        }

        HasExchanges = true;
        IsBusy = true;
        Advanced?.Invoke();
        using var asking = _asking = new CancellationTokenSource();
        try
        {
            var reply = await Task.Run(() => assistant.AskAsync(question, previous, asking.Token), asking.Token);
            exchange.Answer = reply.Answer;
            exchange.Message = reply.Message;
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
            if (_asking == asking)
            {
                _asking = null;
                IsBusy = false;
                Advanced?.Invoke();
            }
        }
    }
}
