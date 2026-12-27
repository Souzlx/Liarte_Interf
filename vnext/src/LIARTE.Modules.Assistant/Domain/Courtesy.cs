using System.Text.RegularExpressions;

namespace LIARTE.Modules.Assistant.Domain;

/// <summary>
/// Os limites da conversa. A Lia não repete nem devolve palavrões e ofensas, não os aprende e não entra em provocações.
/// Uma pergunta que venha com um palavrão ainda é respondida, porque ele não muda o que foi pedido.
/// </summary>
public static partial class Courtesy
{
    /// <summary>
    /// Só palavras sem outro sentido no comércio: "Cu" é o cobre e "Piranhas" é um município, então ficam de fora sozinhas.
    /// </summary>
    private static readonly HashSet<string> Words = [.. (
        "porra porras caralho caralhos krl krlh merda merdas bosta bostas puta putas puto putos putaria foda fodas foder fodase fodeu fodido fodida cacete cuzao cuzona buceta viado viadinho arrombado arrombada desgracado desgracada desgraca "
        + "vagabunda vagabundo vadia otario otaria imbecil imbecis babaca babacas escroto escrota idiota idiotas burra burrinha estupida trouxa pqp vsf vtnc fdp tnc fuck shit bitch").Split(' ')];

    private static readonly string[][] Phrases = [.. (
        "vai tomar no cu, vai tomar no seu cu, toma no cu, tomar no cu, enfia no cu, vai se foder, vai se ferrar, vai pra merda, vai a merda, vai para o inferno, vai pro inferno, filho da puta, filha da puta, puta que pariu, puta merda, cala a boca, cala boca, cale a boca, "
        + "que merda, uma merda, essa merda, esta merda, que porra e essa, que porra, essa porra, pra caralho, do caralho, sua burra, sua idiota, sua imbecil, sua inutil, sua lixo, voce e um lixo, voce e lixo, voce e inutil, voce e uma inutil, voce e burra, voce e uma burra, voce e idiota, voce e uma idiota")
        .Split(", ").Select(phrase => phrase.Split(' ')).OrderByDescending(phrase => phrase.Length)];

    /// <returns>O texto sem os palavrões e se havia algum.</returns>
    public static (string Text, bool Crossed) Clean(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var matches = Word().Matches(text);
        string[] keys = [.. matches.Select(match => Stretched().Replace(SearchText.Key(match.Value), "$1"))];
        var result = new System.Text.StringBuilder();
        var copied = 0;
        for (var index = 0; index < keys.Length; index++)
        {
            var phrase = Phrases.FirstOrDefault(phrase => keys.AsSpan(index).StartsWith(phrase));
            var size = phrase?.Length ?? (Words.Contains(keys[index]) ? 1 : 0);
            if (size == 0)
            {
                continue;
            }

            result.Append(text, copied, matches[index].Index - copied);
            index += size - 1;
            copied = matches[index].Index + matches[index].Length;
        }

        return copied == 0 ? (text, false) : (result.Append(text, copied, text.Length - copied).ToString().Trim(' ', ',', '.', '!', ';'), true);
    }

    public static bool Crosses(string text) => Clean(text).Crossed;

    [GeneratedRegex(@"[\p{L}\p{N}]+")]
    private static partial Regex Word();

    /// <summary>"Merdaaa" é a mesma palavra.</summary>
    [GeneratedRegex(@"(\p{L})\1+$")]
    private static partial Regex Stretched();
}
