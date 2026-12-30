using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using LIARTE.Modules.Assistant.UI.ViewModels;

namespace LIARTE.Modules.Assistant.UI.Views;

/// <summary>Tela da conversa. O código cuida só da rolagem, do foco e de quando há espaço para o painel.</summary>
public sealed partial class AssistantView : UserControl
{
    /// <summary>Abaixo disso o painel apertaria a conversa.</summary>
    private const double RoomForRail = 1040;

    /// <summary>Uma tabela com várias colunas precisa de mais: sem o painel, ela cabe sem rolar para o lado.</summary>
    private const double RoomForRailAndTable = 1440;
    private const double NarrowestRail = 372;
    private const double WidestRail = 460;

    private AssistantViewModel? _model;

    public AssistantView() => InitializeComponent();

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        Follow(DataContext as AssistantViewModel);
        Dispatcher.UIThread.Post(() => Input.Focus(), DispatcherPriority.Loaded);
        ShowLast();
    }

    /// <summary>Ao lado de uma tela não há painel: a própria tela mostra os números.</summary>
    protected override Size MeasureOverride(Size availableSize)
    {
        Rail.IsVisible = !Classes.Contains("narrow") && availableSize.Width >= (_model?.Overview?.Exchange.HasTable == true ? RoomForRailAndTable : RoomForRail);
        Rail.Width = Math.Clamp(Math.Round(availableSize.Width * 0.29), NarrowestRail, WidestRail);
        return base.MeasureOverride(availableSize);
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        Follow(null);
        base.OnDetachedFromVisualTree(e);
    }

    private void Follow(AssistantViewModel? model)
    {
        if (_model is not null)
        {
            _model.Advanced -= ShowLast;
            _model.PropertyChanged -= OnModelChanged;
        }

        _model = model;
        if (model is not null)
        {
            model.Advanced += ShowLast;
            model.PropertyChanged += OnModelChanged;
        }
    }

    /// <summary>Um assunto novo começa pelo título, mesmo que o anterior tenha sido rolado até o fim.</summary>
    private void OnModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(AssistantViewModel.Overview))
        {
            InvalidateMeasure();
            Rail.GetVisualDescendants().OfType<ScrollViewer>().FirstOrDefault()?.Offset = default;
        }
    }

    /// <summary>O campo da lição recebe o foco ao abrir.</summary>
    private void OnLessonAttached(object? sender, VisualTreeAttachmentEventArgs e)
    {
        if (sender is Panel panel)
        {
            panel.PropertyChanged += (_, change) =>
            {
                if (change.Property == IsVisibleProperty && panel.IsVisible)
                {
                    Dispatcher.UIThread.Post(() =>
                    {
                        panel.BringIntoView();
                        panel.GetVisualDescendants().OfType<TextBox>().FirstOrDefault()?.Focus();
                    }, DispatcherPriority.Background);
                }
            };
        }
    }

    /// <summary>Põe a última pergunta no alto: uma resposta comprida começa a ser lida pelo começo.</summary>
    private void ShowLast() => Dispatcher.UIThread.Post(() =>
    {
        UpdateLayout();
        if (Conversation.ItemCount > 0 && Conversation.ContainerFromIndex(Conversation.ItemCount - 1) is { } last)
        {
            Scroller.Offset = new Vector(0, last.Bounds.Top);
        }

        // O exemplo clicado some da tela e levaria o foco junto.
        if (TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement() is not Visual { IsEffectivelyVisible: true })
        {
            Input.Focus();
        }
    }, DispatcherPriority.Background);
}
