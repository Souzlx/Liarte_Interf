using System.Globalization;
using System.Numerics;
using System.Text;
using System.Text.RegularExpressions;

namespace LIARTE.Core;

/// <summary>Razão exata. Só vira texto arredondado na apresentação; nunca passa por double.</summary>
public readonly record struct ExactRatio : IComparable<ExactRatio>
{
    private readonly BigInteger _denominator;

    private ExactRatio(BigInteger numerator, BigInteger denominator)
    {
        Numerator = numerator;
        _denominator = denominator;
    }

    public BigInteger Numerator { get; }
    public BigInteger Denominator => _denominator.IsZero ? BigInteger.One : _denominator;

    /// <summary>Denominador zero significa indisponível, nunca zero nem infinito.</summary>
    public static ExactRatio? Create(BigInteger numerator, BigInteger denominator)
    {
        if (denominator.IsZero)
        {
            return null;
        }

        var divisor = BigInteger.GreatestCommonDivisor(numerator, denominator) * denominator.Sign;
        return new ExactRatio(numerator / divisor, denominator / divisor);
    }

    /// <summary>Variação percentual; base ausente ou zero não define percentual.</summary>
    public static ExactRatio? Change(ExactRatio? current, ExactRatio? previous)
    {
        if (current is not { } now || previous is not { } before || before.Numerator.IsZero)
        {
            return null;
        }

        var scaled = before.Numerator * now.Denominator;
        return Create(((now.Numerator * before.Denominator) - scaled) * 100, scaled);
    }

    /// <summary>Inteiro escalado por 10^decimais, com metade arredondada para longe do zero.</summary>
    public BigInteger RoundScaled(int decimals)
    {
        var scaled = BigInteger.Abs(Numerator) * BigInteger.Pow(10, decimals);
        var rounded = ((scaled * 2) + Denominator) / (Denominator * 2);
        return Numerator.Sign < 0 ? -rounded : rounded;
    }

    /// <summary>Aproximação exclusiva para geometria de gráficos.</summary>
    public double ToPlotValue() => (double)RoundScaled(6) / 1_000_000d;

    public int CompareTo(ExactRatio other) => (Numerator * other.Denominator).CompareTo(other.Numerator * Denominator);

    public static implicit operator ExactRatio(BigInteger value) => new(value, BigInteger.One);
}

/// <summary>Leitura e escrita de números exatos em português: da métrica publicada pela fonte ao texto da tela.</summary>
public static partial class ExactNumbers
{
    private const int MaximumTextLength = 256;

    /// <summary>
    /// Converte a métrica publicada em centavos (duas casas), milionésimos (seis) ou quilos (nenhuma), sem arredondar.
    /// Precisão não suportada é recusada em vez de estimada.
    /// </summary>
    public static BigInteger ParsePublished(string? text, int places)
    {
        ArgumentOutOfRangeException.ThrowIfNotEqual(places is 0 or 2 or 6, true);
        text = text?.Trim();
        if (string.IsNullOrEmpty(text) || text.Length > MaximumTextLength || PublishedNumber().Match(text) is not { Success: true } match)
        {
            throw new FormatException("Métrica oficial ausente ou inválida.");
        }

        var fraction = match.Groups["fraction"].Value;
        var digits = BigInteger.Parse("0" + match.Groups["whole"].Value + fraction, NumberStyles.None, CultureInfo.InvariantCulture);
        if (match.Groups["sign"].Value == "-" && !digits.IsZero)
        {
            throw new FormatException("Métrica oficial negativa.");
        }

        var exponentText = match.Groups["exponent"].Value;
        var exponent = 0;
        if (exponentText.Length > 0 && !int.TryParse(exponentText, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out exponent))
        {
            throw new FormatException("Métrica oficial fora da capacidade numérica prevista.");
        }

        var scale = (long)exponent - fraction.Length;
        if (scale is < -256 or > 128)
        {
            throw new FormatException("Métrica oficial fora da capacidade numérica prevista.");
        }

        var shift = (int)scale + places;
        if (shift >= 0)
        {
            return digits * BigInteger.Pow(10, shift);
        }

        var units = BigInteger.DivRem(digits, BigInteger.Pow(10, -shift), out var remainder);
        return remainder.IsZero ? units : throw new FormatException("Métrica oficial fora da precisão prevista. Nenhum valor foi arredondado.");
    }

    /// <summary>
    /// Um registro isolado cabe em 64 bits; acima disso a etapa inteira é recusada, nunca truncada.
    /// Os totais usam inteiros sem limite.
    /// </summary>
    public static long ToStored(BigInteger value) =>
        value >= 0 && value <= long.MaxValue
            ? (long)value
            : throw new OverflowException("O valor do registro excede a capacidade de armazenamento por linha.");

    public static string Format(BigInteger? value) => value is { } number ? Group(number, 0) : "—";

    public static string Format(ExactRatio? value, int decimals) =>
        value is { } ratio ? Group(ratio.RoundScaled(decimals), decimals) : "—";

    public static string Signed(ExactRatio? value, int decimals) =>
        value is { } ratio && ratio.RoundScaled(decimals).Sign > 0 ? "+" + Format(value, decimals) : Format(value, decimals);

    public static string Money(BigInteger cents) => "US$ " + Group(cents, 2);

    public static string Real(BigInteger cents) => "R$ " + Group(cents, 2);

    /// <summary>Forma curta para destaques; o valor exato permanece disponível ao lado.</summary>
    public static string CompactMoney(BigInteger cents) => Compact(cents, "US$");

    public static string CompactReal(BigInteger cents) => Compact(cents, "R$");

    /// <summary>Peso em toneladas a partir de uma tonelada; abaixo disso, em quilos.</summary>
    public static string CompactWeight(BigInteger kg)
    {
        foreach (var (divisor, label) in new[] { (1_000_000_000L, "mi t"), (1_000_000L, "mil t"), (1_000L, "t") })
        {
            if (BigInteger.Abs(kg) >= divisor)
            {
                return $"{Format(ExactRatio.Create(kg, divisor), 2)} {label}";
            }
        }

        return $"{Group(kg, 0)} kg";
    }

    private static string Compact(BigInteger cents, string currency)
    {
        foreach (var (divisor, label) in new[] { (1_000_000_000L, "bi"), (1_000_000L, "mi"), (1_000L, "mil") })
        {
            if (BigInteger.Abs(cents) >= new BigInteger(divisor) * 100)
            {
                return $"{currency} {Format(ExactRatio.Create(cents, new BigInteger(divisor) * 100), 2)} {label}";
            }
        }

        return $"{currency} {Group(cents, 2)}";
    }

    private static string Group(BigInteger scaled, int decimals)
    {
        var digits = BigInteger.Abs(scaled).ToString(CultureInfo.InvariantCulture).PadLeft(decimals + 1, '0');
        var whole = digits[..^decimals];
        var builder = new StringBuilder(digits.Length + (digits.Length / 3) + 2);
        if (scaled.Sign < 0)
        {
            builder.Append('-');
        }

        for (var index = 0; index < whole.Length; index++)
        {
            if (index > 0 && (whole.Length - index) % 3 == 0)
            {
                builder.Append('.');
            }

            builder.Append(whole[index]);
        }

        return decimals == 0 ? builder.ToString() : builder.Append(',').Append(digits.AsSpan(digits.Length - decimals)).ToString();
    }

    [GeneratedRegex(@"^(?<sign>[+-]?)(?:(?<whole>[0-9]+)(?:\.(?<fraction>[0-9]*))?|\.(?<fraction>[0-9]+))(?:[eE](?<exponent>[+-]?[0-9]+))?$", RegexOptions.CultureInvariant)]
    private static partial Regex PublishedNumber();
}
