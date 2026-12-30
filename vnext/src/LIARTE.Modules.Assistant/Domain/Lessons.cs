using System.Text.RegularExpressions;

namespace LIARTE.Modules.Assistant.Domain;

/// <param name="Said">Palavra, expressão ou pergunta inteira que não foi bem entendida.</param>
/// <param name="Meaning">O que o usuário disse que ela significa, em palavras que o assistente já entende.</param>
/// <param name="IsWholeQuestion">Só vale para a pergunta inteira, não para um trecho.</param>
public sealed record Lesson(string Said, string Meaning, bool IsWholeQuestion = false);

/// <summary>
/// O que o usuário ensinou. Muda só a leitura da pergunta: uma lição troca palavras por outras já conhecidas
/// e nunca contém um número nem altera uma conta.
/// </summary>
public sealed partial record Lessons
{
    public const int MaximumLessons = 500;
    public const int MaximumLiked = 50;

    public static readonly Lessons None = new();

    public IReadOnlyList<Lesson> Corrections { get; init; } = [];

    /// <summary>Perguntas marcadas como certas, da mais recente para a mais antiga.</summary>
    public IReadOnlyList<string> Liked { get; init; } = [];

    /// <summary>Como falar com quem usa este computador.</summary>
    public Manner Manner { get; init; } = Manner.Unknown;

    /// <summary>Ensinar de novo a mesma expressão substitui o significado anterior.</summary>
    public Lessons With(Lesson lesson) =>
        this with { Corrections = [.. Corrections.Where(item => !IsSame(item, lesson)).Append(lesson).TakeLast(MaximumLessons)] };

    public Lessons Without(Lesson lesson) => this with { Corrections = [.. Corrections.Where(item => !IsSame(item, lesson))] };

    public Lessons WithLiked(string question, bool liked)
    {
        var others = Liked.Where(item => !Keys(item).SequenceEqual(Keys(question)));
        return this with { Liked = liked ? [question, .. others.Take(MaximumLiked - 1)] : [.. others] };
    }

    public bool Likes(string question) => Liked.Any(item => Keys(item).SequenceEqual(Keys(question)));

    /// <summary>Aplica as lições uma única vez: o significado de uma não é lido por outra.</summary>
    public (string Text, IReadOnlyList<Lesson> Used) Apply(string text)
    {
        var words = Word().Matches(text).ToArray();
        var keys = Keys(text);
        if (Corrections.FirstOrDefault(lesson => lesson.IsWholeQuestion && Keys(lesson.Said).SequenceEqual(keys)) is { } whole)
        {
            return (whole.Meaning, [whole]);
        }

        var parts = Corrections.Where(lesson => !lesson.IsWholeQuestion).Select(lesson => (Lesson: lesson, Keys: Keys(lesson.Said)))
            .Where(item => item.Keys.Length > 0).OrderByDescending(item => item.Keys.Length).ToArray();
        var result = new System.Text.StringBuilder();
        List<Lesson> used = [];
        var copied = 0;
        for (var index = 0; index < words.Length; index++)
        {
            var match = parts.FirstOrDefault(item => keys.AsSpan(index).StartsWith(item.Keys));
            if (match.Lesson is null)
            {
                continue;
            }

            var last = words[index + match.Keys.Length - 1];
            result.Append(text, copied, words[index].Index - copied).Append(match.Lesson.Meaning);
            copied = last.Index + last.Length;
            index += match.Keys.Length - 1;
            if (!used.Contains(match.Lesson))
            {
                used.Add(match.Lesson);
            }
        }

        return (result.Append(text, copied, text.Length - copied).ToString(), used);
    }

    private static bool IsSame(Lesson left, Lesson right) => left.IsWholeQuestion == right.IsWholeQuestion && Keys(left.Said).SequenceEqual(Keys(right.Said));

    private static string[] Keys(string text) => [.. Word().Matches(Typed.Clean(text)).Select(match => QuestionReader.Singular(SearchText.Key(match.Value)))];

    [GeneratedRegex(@"[\p{L}\p{N}]+|%")]
    private static partial Regex Word();
}
