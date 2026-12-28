using System.Numerics;
using LIARTE.Modules.Imports.Domain;

namespace LIARTE.Modules.Imports.UI.ViewModels;

/// <summary>Unidade de um eixo, escolhida pelo maior valor desenhado, e o divisor que leva os valores a ela.</summary>
/// <param name="Unit">Nome escrito ao lado do gráfico.</param>
/// <param name="Divisor">Quantos centavos ou quilos valem uma unidade.</param>
internal sealed record PlotScale(string Unit, BigInteger Divisor)
{
    private static readonly string[] MoneyUnits = ["US$ bilhões", "US$ milhões", "US$ mil", "US$"];
    private static readonly string[] WeightUnits = ["milhões de toneladas", "mil toneladas", "toneladas", "kg"];

    public static PlotScale OfMoney(IEnumerable<BigInteger> cents) => Of(cents, 100, MoneyUnits);

    public static PlotScale OfWeight(IEnumerable<BigInteger> kg) => Of(kg, 1, WeightUnits);

    public ExactRatio Scale(BigInteger value) => ExactRatio.Create(value, Divisor)!.Value;

    private static PlotScale Of(IEnumerable<BigInteger> values, int scale, string[] units)
    {
        var maximum = values.DefaultIfEmpty().Max();
        var divisor = new BigInteger(1_000_000_000) * scale;
        var unit = 0;
        while (unit < units.Length - 1 && maximum < divisor)
        {
            divisor /= 1000;
            unit++;
        }

        return new PlotScale(units[unit], divisor);
    }
}
