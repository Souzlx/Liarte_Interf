using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using LIARTE.Modules.Assistant.UI.ViewModels;

namespace LIARTE.Modules.Assistant.UI.Views;

/// <summary>Tela da conversa. O código cuida só da rolagem e do foco.</summary>
public sealed partial class AssistantView : UserControl
{
    private AssistantViewModel? _model;

    public AssistantView() => InitializeComponent();

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        Follow(DataContext as AssistantViewModel);
        Dispatcher.UIThread.Post(() => Input.Focus(), DispatcherPriority.Loaded);
        ShowLast();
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
        }

        _model = model;
        if (model is not null)
        {
            model.Advanced += ShowLast;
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
