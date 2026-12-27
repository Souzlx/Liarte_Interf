namespace LIARTE.Modules.UI.ViewModels;

/// <param name="Title">Nome do número.</param>
/// <param name="Value">Forma curta.</param>
/// <param name="Detail">Só quando muda a leitura do número.</param>
/// <param name="Exact">Valor completo, sem arredondar.</param>
public sealed record Indicator(string Title, string Value, string Detail = "", string? Exact = null);
