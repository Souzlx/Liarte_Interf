using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;

namespace LIARTE.Desktop.Views;

/// <summary>Teclas de um atalho, uma moldura para cada.</summary>
public sealed class KeyCaps : StackPanel
{
    public static readonly StyledProperty<IReadOnlyList<string>?> KeysProperty = AvaloniaProperty.Register<KeyCaps, IReadOnlyList<string>?>(nameof(Keys));

    public KeyCaps() => (Orientation, Spacing) = (Avalonia.Layout.Orientation.Horizontal, 4);

    public IReadOnlyList<string>? Keys
    {
        get => GetValue(KeysProperty);
        set => SetValue(KeysProperty, value);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == KeysProperty)
        {
            Children.Clear();
            Children.AddRange((Keys ?? []).Select(key => new Border { Classes = { "key" }, Child = new TextBlock { Text = key, Classes = { "small" }, TextAlignment = Avalonia.Media.TextAlignment.Center } }));
            AutomationProperties.SetName(this, string.Join(" ", Keys ?? []));
        }
    }
}
