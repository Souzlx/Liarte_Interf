using System.Diagnostics.CodeAnalysis;
using System.Globalization;

namespace LIARTE.Core;

/// <summary>Mês civil do contrato NCM (a partir de 1997), ordenável e armazenável como inteiro.</summary>
public readonly record struct Month : IComparable<Month>
{
    private static readonly string[] Names =
    [
        "Janeiro", "Fevereiro", "Março", "Abril", "Maio", "Junho",
        "Julho", "Agosto", "Setembro", "Outubro", "Novembro", "Dezembro",
    ];

    public static readonly Month First = new(1997, 1);

    public Month(int year, int number)
    {
        if (year is < 1997 or > 9999 || number is < 1 or > 12)
        {
            throw new ArgumentOutOfRangeException(nameof(year), "Informe um mês a partir de janeiro de 1997.");
        }

        Index = (year * 12) + number - 1;
    }

    /// <summary>Meses desde o ano zero. É a representação gravada no SQLite.</summary>
    public int Index { get; }
    public int Year => Index / 12;
    public int Number => (Index % 12) + 1;
    public string Name => Names[Number - 1];
    public string Label => $"{Name} de {Year:0000}";
    /// <summary>Para o meio de uma frase: em português, o nome do mês fica em minúscula.</summary>
    public string InlineLabel => Label.ToLowerInvariant();
    public string ShortLabel => $"{Names[Number - 1][..3].ToLowerInvariant()}/{Year % 100:00}";

    public static Month FromIndex(int index) => new(index / 12, (index % 12) + 1);

    public static Month FromDate(DateTimeOffset value) => new(value.Year, value.Month);

    public static Month Parse(string value) =>
        TryParse(value, out var month) ? month.Value : throw new FormatException("Informe um mês válido no formato AAAA-MM.");

    public static bool TryParse(string? value, [NotNullWhen(true)] out Month? month)
    {
        month = null;
        if (value is not { Length: 7 } || value[4] != '-'
            || !int.TryParse(value.AsSpan(0, 4), NumberStyles.None, CultureInfo.InvariantCulture, out var year)
            || !int.TryParse(value.AsSpan(5, 2), NumberStyles.None, CultureInfo.InvariantCulture, out var number)
            || year < 1997 || number is < 1 or > 12)
        {
            return false;
        }

        month = new Month(year, number);
        return true;
    }

    public Month Add(int months) => FromIndex(Index + months);

    public int CompareTo(Month other) => Index.CompareTo(other.Index);

    public override string ToString() => $"{Year:0000}-{Number:00}";

    public static bool operator <(Month left, Month right) => left.Index < right.Index;
    public static bool operator >(Month left, Month right) => left.Index > right.Index;
    public static bool operator <=(Month left, Month right) => left.Index <= right.Index;
    public static bool operator >=(Month left, Month right) => left.Index >= right.Index;
}

/// <summary>Intervalo inclusivo de meses.</summary>
public sealed record MonthRange
{
    public MonthRange(Month start, Month end)
    {
        if (start > end)
        {
            throw new ArgumentException("O mês inicial deve ser anterior ou igual ao mês final.", nameof(start));
        }

        Start = start;
        End = end;
    }

    public Month Start { get; }
    public Month End { get; }
    public int Count => End.Index - Start.Index + 1;
    public IEnumerable<Month> Months => Enumerable.Range(Start.Index, Count).Select(Month.FromIndex);
    public string Label => Start == End ? Start.Label : $"{Start.Label} a {End.InlineLabel}";
    /// <summary>Para o meio de uma frase: em português, o nome do mês fica em minúscula.</summary>
    public string InlineLabel => Label.ToLowerInvariant();
    public string ShortLabel => Start == End ? Start.ShortLabel : $"{Start.ShortLabel} – {End.ShortLabel}";

    public MonthRange Shifted(int months) => new(Start.Add(months), End.Add(months));

    /// <summary>
    /// Os mesmos meses, recuados em anos inteiros até não haver sobreposição: um ano para até 12 meses, dois para até 24.
    /// Nulo quando o recuo passaria do primeiro mês do contrato.
    /// </summary>
    public MonthRange? SameMonthsBefore()
    {
        var shift = (Count + 11) / 12 * 12;
        return Start.Index - shift < Month.First.Index ? null : Shifted(-shift);
    }

    public bool Contains(Month month) => month >= Start && month <= End;

    public bool Contains(MonthRange other) => other.Start >= Start && other.End <= End;

    /// <summary>
    /// Uma etapa por ano civil. A fonte já devolveu vazio para intervalos que cruzavam o ano
    /// e continham dados; por isso cada pedido fica dentro de um único ano.
    /// </summary>
    public IEnumerable<MonthRange> CalendarYears()
    {
        for (var year = Start.Year; year <= End.Year; year++)
        {
            var first = new Month(year, 1);
            var last = new Month(year, 12);
            yield return new MonthRange(first < Start ? Start : first, last > End ? End : last);
        }
    }
}
