namespace LIARTE.Modules.Imports.Domain;

/// <summary>
/// As duas bases são universos distintos: NCM/URF/CIF na geral e SH4/município/FOB na municipal.
/// Nenhuma consulta combina as duas.
/// </summary>
public enum ImportBase
{
    General = 0,
    Municipal = 1,
}

/// <summary>A fonte ou a base local não satisfez o contrato esperado.</summary>
public class ImportContractException(string message, Exception? inner = null) : Exception(message, inner);

/// <summary>
/// Um fato mensal publicado. Frete e seguro são nulos na base municipal porque a fonte não os
/// publica; não são zero.
/// </summary>
public sealed record TradeFact
{
    public required ImportBase Base { get; init; }
    public required Month Month { get; init; }

    /// <summary>NCM (oito dígitos) na base geral; SH4 (quatro dígitos) na municipal.</summary>
    public required string Code { get; init; }

    /// <summary>Descrição oficial recebida para a classificação naquele mês.</summary>
    public required string Description { get; init; }
    public required string State { get; init; }
    public required string Country { get; init; }

    /// <summary>URF na base geral; município fiscal na municipal.</summary>
    public required string Place { get; init; }
    public required long FobCents { get; init; }
    public long? FreightCents { get; init; }
    public long? InsuranceCents { get; init; }
    public required long Kg { get; init; }

    /// <summary>Confere o fato e devolve sua forma canônica, com rótulos limpos.</summary>
    public TradeFact Validated()
    {
        var municipal = Base == ImportBase.Municipal;
        var fact = this with
        {
            Code = municipal ? SourceLabels.Heading(Code) : SourceLabels.Ncm(Code),
            Description = SourceLabels.Clean(Description),
            State = SourceLabels.Clean(State),
            Country = SourceLabels.Clean(Country),
            Place = SourceLabels.Clean(Place),
        };
        if (fact.Description.Length == 0 || fact.State.Length == 0 || fact.Country.Length == 0 || fact.Place.Length == 0)
        {
            throw new ImportContractException("O registro possui identificação vazia.");
        }

        _ = SourceLabels.State(fact.State);
        if (FobCents < 0 || Kg < 0 || FreightCents < 0 || InsuranceCents < 0)
        {
            throw new ImportContractException("Valores e peso devem ser inteiros não negativos.");
        }

        if (municipal ? FreightCents is not null || InsuranceCents is not null : FreightCents is null || InsuranceCents is null)
        {
            throw new ImportContractException("As métricas não correspondem à base informada.");
        }

        try
        {
            _ = checked(FobCents + (FreightCents ?? 0) + (InsuranceCents ?? 0));
        }
        catch (OverflowException exception)
        {
            throw new ImportContractException("O CIF do registro excede a capacidade de armazenamento por linha.", exception);
        }

        return fact;
    }

    /// <summary>Chave da agregação mensal, na mesma ordem usada pela referência Python.</summary>
    public string Identity => Base == ImportBase.General
        ? $"[{Quote(Code)},{Quote(Month.ToString())},{Quote(State)},{Quote(Place)},{Quote(Country)}]"
        : $"[{Quote(Place)},{Quote(Month.ToString())},{Quote(State)},{Quote(Code)},{Quote(Country)}]";

    private static string Quote(string value) =>
        "\"" + value.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("\"", "\\\"", StringComparison.Ordinal) + "\"";
}
