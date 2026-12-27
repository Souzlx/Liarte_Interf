using Avalonia.Data.Converters;

namespace LIARTE.Modules.UI.Views;

/// <summary>Conversões simples usadas pelas telas.</summary>
public static class Converters
{
    public static readonly IValueConverter Opacity = new FuncValueConverter<bool, double>(visible => visible ? 1 : 0);
}
