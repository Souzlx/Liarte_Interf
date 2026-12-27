namespace LIARTE.Modules.Imports.Domain;

/// <summary>Como o período de uma consulta salva acompanha a chegada de meses novos.</summary>
public enum SavedPeriod
{
    /// <summary>Sempre os mesmos meses.</summary>
    Fixed,

    /// <summary>A mesma quantidade de meses, terminando no último coberto.</summary>
    LastMonths,

    /// <summary>De janeiro até o último mês coberto.</summary>
    CurrentYear,

    /// <summary>Toda a cobertura.</summary>
    Everything,
}

/// <summary>Filtros guardados com um nome. Guarda o pedido, nunca números: ao abrir, a consulta é refeita na base local.</summary>
public sealed record SavedQuery(string Name, SavedPeriod Mode, Selection Selection)
{
    public const int MaximumQueries = 20;
    public const int MaximumName = 60;

    /// <summary>
    /// Forma de o período acompanhar a base. Só existe para um período que termina no último mês coberto;
    /// os outros são sempre fixos. Um ano civil completo conta como os últimos 12 meses.
    /// </summary>
    public static SavedPeriod Rolling(MonthRange period, MonthRange coverage) =>
        period.End != coverage.End ? SavedPeriod.Fixed
        : period.Start == coverage.Start ? SavedPeriod.Everything
        : period.Start == new Month(coverage.End.Year, 1) && period.Count is > 1 and < 12 ? SavedPeriod.CurrentYear
        : SavedPeriod.LastMonths;

    /// <summary>Consulta a fazer agora, com a cobertura atual da base.</summary>
    public Selection Resolve(MonthRange coverage)
    {
        var start = Mode switch
        {
            SavedPeriod.LastMonths => coverage.End.Add(1 - Selection.Period.Count),
            SavedPeriod.CurrentYear => new Month(coverage.End.Year, 1),
            _ => coverage.Start,
        };
        return Mode == SavedPeriod.Fixed
            ? Selection
            : Selection with { Period = new MonthRange(start < coverage.Start ? coverage.Start : start, coverage.End) };
    }

    /// <summary>A consulta mostrada é esta. A ordem e a página da tabela não mudam o recorte.</summary>
    public bool Matches(Selection shown, MonthRange coverage) =>
        Selection.Base == shown.Base
        && Resolve(coverage).Period == shown.Period
        && Selection.Search == shown.Search
        && Selection.Codes.SequenceEqual(shown.Codes, StringComparer.Ordinal)
        && Selection.Countries.SequenceEqual(shown.Countries, StringComparer.Ordinal)
        && Selection.States.SequenceEqual(shown.States, StringComparer.Ordinal)
        && Selection.Places.SequenceEqual(shown.Places, StringComparer.Ordinal);

    public bool HasName(string name) => string.Equals(SearchText.Key(Name), SearchText.Key(name.Trim()), StringComparison.Ordinal);
}
