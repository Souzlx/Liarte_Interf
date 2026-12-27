using System.Numerics;

namespace LIARTE.Modules.Imports.Domain;

/// <summary>Quanto do valor importado depende de poucos países.</summary>
/// <param name="Leaders">Até três origens de maior valor, da maior para a menor.</param>
/// <param name="Largest">Participação percentual da maior origem.</param>
/// <param name="TopThree">Participação percentual das três maiores.</param>
/// <param name="ForMost">Menor quantidade de origens que soma ao menos 80% do valor.</param>
public sealed record Concentration(IReadOnlyList<string> Leaders, ExactRatio Largest, ExactRatio TopThree, int ForMost)
{
    /// <summary>Nulo quando o recorte não tem valor: não há participação a calcular.</summary>
    public static Concentration? Of(MarketAnalysis analysis)
    {
        var total = analysis.Total.ValueCents;
        if (total.IsZero)
        {
            return null;
        }

        var ordered = analysis.OriginsByValue;
        var sum = BigInteger.Zero;
        var count = 0;
        while (sum * 5 < total * 4)
        {
            sum += ordered[count++].Total.ValueCents;
        }

        return new Concentration(
            [.. ordered.Take(3).Select(origin => origin.Country)], ExactRatio.Create(ordered[0].Total.ValueCents * 100, total)!.Value, analysis.TopThreeShare!.Value, count);
    }
}
