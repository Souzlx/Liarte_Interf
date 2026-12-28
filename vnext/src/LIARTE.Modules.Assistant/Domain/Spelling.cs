using System.Text;

namespace LIARTE.Modules.Assistant.Domain;

/// <summary>Compara palavras pelo som, para reconhecer quem escreve como fala: "asetona", "kímico", "importassão".</summary>
internal static class Spelling
{
    /// <summary>
    /// As trocas mais comuns do português viram a mesma letra: s, ss, c, ç e z; x e ch; g e j; e e i; o e u; n e m.
    /// O resultado não é uma pronúncia, só serve para comparar.
    /// </summary>
    /// <param name="key">Sem acentos e em minúsculas.</param>
    public static string Sound(string key)
    {
        var text = key.Replace("ch", "x", StringComparison.Ordinal).Replace("ph", "f", StringComparison.Ordinal).Replace("qu", "k", StringComparison.Ordinal).Replace("sc", "s", StringComparison.Ordinal);
        var sound = new StringBuilder(text.Length);
        for (var index = 0; index < text.Length; index++)
        {
            var next = index + 1 < text.Length ? text[index + 1] : '\0';
            var letter = text[index] switch
            {
                'c' or 'z' => 's',
                'q' => 'k',
                'e' or 'y' => 'i',
                'o' => 'u',
                'w' => 'v',
                'm' => 'n',
                'g' when next is 'e' or 'i' or 'y' => 'j',
                'l' when next is not ('a' or 'e' or 'i' or 'o' or 'u' or 'y' or 'h' or 'l') => 'u',
                'h' => '\0',
                var other => other,
            };
            if (letter != '\0' && (sound.Length == 0 || sound[^1] != letter))
            {
                sound.Append(letter);
            }
        }

        return sound.ToString();
    }

    /// <summary>Letras trocadas, a mais, a menos ou fora de ordem entre as duas palavras.</summary>
    public static int Distance(string left, string right)
    {
        var rows = new int[left.Length + 1, right.Length + 1];
        for (var row = 0; row <= left.Length; row++)
        {
            for (var column = 0; column <= right.Length; column++)
            {
                if (row == 0 || column == 0)
                {
                    rows[row, column] = row + column;
                    continue;
                }

                var same = left[row - 1] == right[column - 1];
                rows[row, column] = Math.Min(Math.Min(rows[row - 1, column], rows[row, column - 1]) + 1, rows[row - 1, column - 1] + (same ? 0 : 1));
                if (row > 1 && column > 1 && left[row - 1] == right[column - 2] && left[row - 2] == right[column - 1])
                {
                    rows[row, column] = Math.Min(rows[row, column], rows[row - 2, column - 2] + 1);
                }
            }
        }

        return rows[left.Length, right.Length];
    }
}
