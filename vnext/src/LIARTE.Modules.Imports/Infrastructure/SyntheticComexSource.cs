using System.Text.Json;
using LIARTE.Core;
using LIARTE.Modules.Imports.Application;
using LIARTE.Modules.Imports.Domain;

namespace LIARTE.Modules.Imports.Infrastructure;

public enum SyntheticFault
{
    None,

    /// <summary>A conexão cai no meio da aquisição.</summary>
    ConnectionLost,

    /// <summary>A fonte recusa o pedido e solicita uma pausa curta.</summary>
    RateLimited,

    /// <summary>A publicação muda entre o início e o fim da aquisição.</summary>
    PublicationChanged,
}

/// <summary>
/// Fonte simulada e determinística, exclusiva de demonstração e testes. Países, UFs e NCMs são nomes
/// reais, mas todos os valores são inventados. Nunca acessa a rede.
/// </summary>
public sealed class SyntheticComexSource : IComexSource
{
    public const string SourceName = RevisionInfo.SimulatedPrefix + "demonstracao";
    private static readonly Month BaseMonth = new(2026, 9);

    private static readonly string[] Countries =
        ["China", "Estados Unidos", "Alemanha", "Coreia do Sul", "Índia", "Países Baixos (Holanda)", "Bélgica", "Taiwan (Formosa)", "África do Sul", "Arábia Saudita"];

    private static readonly (string State, string Urf, string City)[] Places =
    [
        ("São Paulo", "0817800 - PORTO DE SANTOS", "Santos - SP"),
        ("São Paulo", "0817600 - AEROPORTO DE GUARULHOS", "Guarulhos - SP"),
        ("Santa Catarina", "0927800 - ITAJAI", "Itajaí - SC"),
        ("Paraná", "0917800 - PORTO DE PARANAGUA", "Paranaguá - PR"),
        ("Rio de Janeiro", "0717600 - PORTO DO RIO DE JANEIRO", "Rio de Janeiro - RJ"),
        ("Rio Grande do Sul", "1017700 - PORTO DE RIO GRANDE", "Rio Grande - RS"),
        ("Bahia", "0517800 - PORTO DE SALVADOR", "Camaçari - BA"),
        ("Pernambuco", "0417902 - PORTO DE SUAPE", "Ipojuca - PE"),
    ];

    private readonly string? _statePath;
    private BasePublication? _announced;

    /// <param name="statePath">Guarda a publicação simulada atual entre execuções da demonstração.</param>
    public SyntheticComexSource(string? statePath = null)
    {
        _statePath = statePath;
        if (statePath is not null && File.Exists(statePath))
        {
            Release = Math.Clamp(JsonSerializer.Deserialize<int>(File.ReadAllBytes(statePath)), 0, 3);
        }
    }

    public string Name => SourceName;

    /// <summary>Cada publicação simulada acrescenta um mês e também revisa e exclui registros antigos.</summary>
    public int Release { get; private set; }

    /// <summary>Falha aplicada à próxima atualização; é consumida quando ocorre.</summary>
    public SyntheticFault Fault { get; set; }

    /// <summary>Demora artificial por etapa, para observar andamento e cancelamento.</summary>
    public TimeSpan Latency { get; init; }

    public void PublishNext()
    {
        Release = Math.Min(Release + 1, 3);
        if (_statePath is not null)
        {
            AtomicFile.Write(_statePath, JsonSerializer.SerializeToUtf8Bytes(Release));
        }
    }

    public Task<BasePublication> GetPublicationAsync(ImportBase importBase, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (Fault == SyntheticFault.RateLimited)
        {
            Fault = SyntheticFault.None;
            throw new SourceRateLimitException(TimeSpan.FromSeconds(15));
        }

        // A mudança só aparece depois que a publicação atual já foi informada, como numa conferência final.
        var current = new BasePublication(BaseMonth.Add(Release), new DateOnly(2026, 10, 6).AddMonths(Release));
        if (Fault == SyntheticFault.PublicationChanged && importBase == ImportBase.General && _announced == current)
        {
            Fault = SyntheticFault.None;
            _announced = null;
            return Task.FromResult(current with { Updated = current.Updated.AddDays(3) });
        }

        _announced = current;
        return Task.FromResult(current);
    }

    public async Task<IReadOnlyList<TradeFact>> FetchAsync(
        ImportBase importBase, IReadOnlyList<string> codes, MonthRange period, CancellationToken cancellationToken)
    {
        await Task.Delay(Latency, cancellationToken).ConfigureAwait(false);

        // O ano mais recente é o último do plano: as etapas anteriores já terão sido aceitas.
        if (Fault == SyntheticFault.ConnectionLost && period.End == BaseMonth.Add(Release))
        {
            Fault = SyntheticFault.None;
            throw new SourceUnavailableException("A conexão com a fonte simulada foi interrompida durante a aquisição.");
        }

        var facts = new List<TradeFact>();
        foreach (var code in codes)
        {
            cancellationToken.ThrowIfCancellationRequested();
            foreach (var month in period.Months)
            {
                Generate(facts, importBase, code, month);
            }
        }

        return facts;
    }

    private void Generate(List<TradeFact> facts, ImportBase importBase, string code, Month month)
    {
        var product = new Sequence(Hash(code));
        var basePrice = product.Next(70, 520);
        var scale = product.Next(2_000, 60_000);
        var random = new Sequence(Hash($"{(int)importBase}|{code}|{month}"));
        var used = new HashSet<(int, int)>();
        for (var remaining = random.Next(0, 9); remaining > 0; remaining--)
        {
            var country = Math.Min(random.Next(0, Countries.Length), random.Next(0, Countries.Length));
            var place = Math.Min(random.Next(0, Places.Length), random.Next(0, Places.Length));
            if (!used.Add((country, place)))
            {
                continue;
            }

            // Uma parcela pequena vem sem peso informado, como ocorre em publicações reais.
            var kg = random.Next(0, 60) == 0 ? 0L : (long)scale * random.Next(1, 40) / 10;
            var price = basePrice + (month.Index - Month.First.Index) / 12 + random.Next(-30, 60);
            var fob = Math.Max(1, kg == 0 ? 90_000 : kg) * price;
            var revision = random.Next(0, 40);
            if (Release > 0 && revision == 0)
            {
                continue;
            }

            if (Release > 0 && revision < 3)
            {
                fob += fob / 50;
            }

            facts.Add(new TradeFact
            {
                Base = importBase,
                Month = month,
                Code = code,
                Description = importBase == ImportBase.General
                    ? $"{ImportCatalog.ProductName(code, code)} (descrição sintética)"
                    : $"Posição {code} (descrição sintética)",
                State = Places[place].State,
                Country = Countries[country],
                Place = importBase == ImportBase.General ? Places[place].Urf : Places[place].City,
                FobCents = fob,
                FreightCents = importBase == ImportBase.General ? fob * random.Next(2, 14) / 100 : null,
                InsuranceCents = importBase == ImportBase.General ? fob * random.Next(0, 6) / 1000 : null,
                Kg = kg,
            });
        }
    }

    private static ulong Hash(string text)
    {
        var hash = 14695981039346656037UL;
        foreach (var character in text)
        {
            hash = (hash ^ character) * 1099511628211UL;
        }

        return hash;
    }

    /// <summary>SplitMix64: a mesma sequência em qualquer máquina e versão do .NET.</summary>
    private sealed class Sequence(ulong state)
    {
        public int Next(int minimum, int maximum)
        {
            state += 0x9E3779B97F4A7C15UL;
            var value = state;
            value = (value ^ (value >> 30)) * 0xBF58476D1CE4E5B9UL;
            value = (value ^ (value >> 27)) * 0x94D049BB133111EBUL;
            value ^= value >> 31;
            return minimum + (int)(value % (ulong)(maximum - minimum));
        }
    }
}

/// <summary>Perfil de trabalho sem aquisição habilitada: informa a indisponibilidade em vez de simular dados.</summary>
public sealed class DisabledComexSource : IComexSource
{
    public string Name => ComexApiSource.SourceName;

    public Task<BasePublication> GetPublicationAsync(ImportBase importBase, CancellationToken cancellationToken) => throw Unavailable();

    public Task<IReadOnlyList<TradeFact>> FetchAsync(
        ImportBase importBase, IReadOnlyList<string> codes, MonthRange period, CancellationToken cancellationToken) => throw Unavailable();

    private static SourceUnavailableException Unavailable() =>
        new("A aquisição do Comex Stat ainda não está habilitada nesta versão. Nenhum dado foi baixado.");
}
