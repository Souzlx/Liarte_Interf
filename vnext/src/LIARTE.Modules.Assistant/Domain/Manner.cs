namespace LIARTE.Modules.Assistant.Domain;

/// <summary>O tom de quem conversa com a Lia.</summary>
public enum Tone
{
    Neutral,
    Casual,
    Formal,
}

/// <param name="Title">O que a Lia lembra.</param>
/// <param name="Value">Como ela lembra.</param>
public sealed record Trait(string Title, string Value);

/// <summary>
/// O que a Lia lembra de quem usa este computador: o nome, se a pessoa disser, e o tom das conversas. Guarda contagens,
/// nunca o que foi escrito, e só muda o jeito de cumprimentar. As respostas com números são iguais para todos.
/// </summary>
public sealed record Manner
{
    public const int MaximumName = 40;

    /// <summary>Com menos sinais do que isto, o tom ainda não é conhecido.</summary>
    private const int EnoughSigns = 3;

    /// <summary>Ao passar disto, as contagens caem pela metade, para o tom acompanhar uma mudança de hábito.</summary>
    private const int ManySigns = 20;

    private const string NameTitle = "Seu nome";
    private const string ToneTitle = "Seu jeito de falar";

    public static readonly Manner Unknown = new();

    public string Name { get; init; } = "";
    public int Casual { get; init; }
    public int Formal { get; init; }

    /// <summary>Último dia em que houve um cumprimento.</summary>
    public DateOnly? Greeted { get; init; }

    /// <summary>Quantas respostas já foram dadas; é o que impede duas iguais em seguida.</summary>
    public int Turn { get; init; }

    public Tone Usual() => Casual + Formal < EnoughSigns ? Tone.Neutral
        : Casual >= 2 * Formal ? Tone.Casual
        : Formal >= 2 * Casual ? Tone.Formal : Tone.Neutral;

    /// <summary>O que aparece em "Aprendido", item por item.</summary>
    public IReadOnlyList<Trait> Traits() =>
    [
        .. Name.Length > 0 ? new[] { new Trait(NameTitle, Name) } : [],
        .. Usual() == Tone.Neutral ? Array.Empty<Trait>() : [new Trait(ToneTitle, Usual() == Tone.Casual ? "Informal" : "Formal")],
    ];

    public Manner Without(Trait trait)
    {
        ArgumentNullException.ThrowIfNull(trait);
        return trait.Title == NameTitle ? this with { Name = "" } : trait.Title == ToneTitle ? this with { Casual = 0, Formal = 0 } : this;
    }

    public Manner Heard(Tone tone)
    {
        var (casual, formal) = (Casual + (tone == Tone.Casual ? 1 : 0), Formal + (tone == Tone.Formal ? 1 : 0));
        return casual + formal > ManySigns ? this with { Casual = casual / 2, Formal = formal / 2 } : this with { Casual = casual, Formal = formal };
    }

    /// <summary>Descarta o que um arquivo alterado à mão tenha de inválido.</summary>
    public Manner Checked() => new()
    {
        Name = Name is { Length: > 0 and <= MaximumName } && Name.All(character => char.IsLetter(character) || character is ' ' or '-' or '\'') ? Name : "",
        Casual = Math.Clamp(Casual, 0, ManySigns),
        Formal = Math.Clamp(Formal, 0, ManySigns),
        Greeted = Greeted,
        Turn = Math.Max(0, Turn),
    };
}
