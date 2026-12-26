using LIARTE.Modules.Imports.Application;
using LIARTE.Modules.Imports.Domain;

namespace LIARTE.Tools;

/// <summary>
/// Massa sintética de volume: distribui exatamente a quantidade pedida entre NCMs e meses, com
/// combinações de UF, URF e origem sem repetição. Os valores são inventados e reproduzíveis.
/// </summary>
internal sealed class VolumeSource(int records, int seed = 0) : IComexSource
{
    public static readonly MonthRange Period = new(new Month(2023, 1), new Month(2026, 9));
    public static readonly ImportCatalog Catalog = ImportCatalog.Default("sintetica-volume");
    private const int Countries = 50;
    private const int Places = 12;
    private const int Combinations = Countries * 27 * Places;
    private static readonly string[] States =
    [
        "Acre", "Alagoas", "Amapá", "Amazonas", "Bahia", "Ceará", "Distrito Federal", "Espírito Santo", "Goiás", "Maranhão", "Mato Grosso",
        "Mato Grosso do Sul", "Minas Gerais", "Pará", "Paraíba", "Paraná", "Pernambuco", "Piauí", "Rio de Janeiro", "Rio Grande do Norte",
        "Rio Grande do Sul", "Rondônia", "Roraima", "Santa Catarina", "São Paulo", "Sergipe", "Tocantins",
    ];

    public string Name => Catalog.Source;

    public Task<BasePublication> GetPublicationAsync(ImportBase importBase, CancellationToken cancellationToken) =>
        Task.FromResult(new BasePublication(Period.End, new DateOnly(2026, 10, 6)));

    public Task<IReadOnlyList<TradeFact>> FetchAsync(ImportBase importBase, IReadOnlyList<string> codes, MonthRange period, CancellationToken cancellationToken) =>
        Task.FromResult(Generate(importBase, codes, period));

    public IReadOnlyList<TradeFact> Generate(ImportBase importBase, IReadOnlyList<string> codes, MonthRange period)
    {
        // Nove em cada dez registros ficam na base geral.
        var municipal = importBase == ImportBase.Municipal;
        var total = municipal ? records / 10 : records - (records / 10);
        var cells = codes.Count * Period.Count;
        var facts = new List<TradeFact>();
        for (var codeIndex = 0; codeIndex < codes.Count; codeIndex++)
        {
            foreach (var month in period.Months)
            {
                var cell = (codeIndex * Period.Count) + month.Index - Period.Start.Index;
                var count = (total / cells) + (cell < total % cells ? 1 : 0);
                if (count > Combinations)
                {
                    throw new ArgumentOutOfRangeException(nameof(importBase), "Quantidade acima das combinações disponíveis.");
                }

                for (var item = 0; item < count; item++)
                {
                    // 7.919 é primo e não divide o total de combinações: a sequência não se repete.
                    var combination = (int)(((long)item * 7_919 + (cell * 31)) % Combinations);
                    var mixed = Mix(((ulong)seed << 48) ^ ((ulong)cell << 32) ^ (uint)item);
                    var kg = mixed % 53 == 0 ? 0 : (long)(mixed >> 8) % 90_000 + 1;
                    var fob = Math.Max(kg, 500) * (long)(80 + (mixed >> 24) % 900);
                    var state = States[combination / Countries % States.Length];
                    var place = combination / (Countries * States.Length);
                    facts.Add(new TradeFact
                    {
                        Base = importBase,
                        Month = month,
                        Code = codes[codeIndex],
                        Description = "Produto sintético " + codes[codeIndex],
                        State = state,
                        Country = $"País {combination % Countries:00}",
                        Place = municipal ? $"Município {place:00} - {SourceLabels.State(state)}" : $"08{place:00}000 - PORTO {place:00}",
                        FobCents = fob,
                        FreightCents = municipal ? null : fob / 12,
                        InsuranceCents = municipal ? null : fob / 400,
                        Kg = kg,
                    });
                }
            }
        }

        return facts;
    }

    private static ulong Mix(ulong value)
    {
        value += 0x9E3779B97F4A7C15UL;
        value = (value ^ (value >> 30)) * 0xBF58476D1CE4E5B9UL;
        value = (value ^ (value >> 27)) * 0x94D049BB133111EBUL;
        return value ^ (value >> 31);
    }
}
