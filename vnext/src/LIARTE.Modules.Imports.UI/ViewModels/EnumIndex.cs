using Avalonia.Data.Converters;

namespace LIARTE.Modules.Imports.UI.ViewModels;

/// <summary>Liga listas de rótulos à enumeração de mesma ordem.</summary>
public static class EnumIndex
{
    public static readonly IValueConverter Metric = Create<ChartMetric>();
    public static readonly IValueConverter Origin = Create<OriginOrder>();

    private static FuncValueConverter<T, int> Create<T>()
        where T : struct, Enum =>
        new(value => Convert.ToInt32(value, System.Globalization.CultureInfo.InvariantCulture), index => (T)Enum.ToObject(typeof(T), Math.Max(0, index)));
}
