namespace LIARTE.Modules.Assistant.Domain;

/// <summary>
/// Tipos de pergunta que podem ser sugeridos para uma frase não entendida. O modelo só escolhe um deles; os nomes e o
/// período são os que as regras reconheceram na frase.
/// </summary>
public enum Intent
{
    Value,
    Weight,
    Price,
    PriceByMonth,
    WeightByMonth,
    Origins,
    Places,
    States,
    Products,
    Share,
    DearestMonth,
    CheapestMonth,
    PriceChange,
    WeightChange,
    Latest,
    Largest,
}
