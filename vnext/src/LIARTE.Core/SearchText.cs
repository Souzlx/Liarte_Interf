using System.Globalization;
using System.Text;

namespace LIARTE.Core;

/// <summary>Chave de busca sem acentos nem diferença de maiúsculas, igual à regra do LIARTE Python.</summary>
public static class SearchText
{
    public static string Key(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        var folded = value.ToLowerInvariant().Replace("ß", "ss", StringComparison.Ordinal).Normalize(NormalizationForm.FormKD);
        var builder = new StringBuilder(folded.Length);
        foreach (var character in folded)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(character) != UnicodeCategory.NonSpacingMark)
            {
                builder.Append(character);
            }
        }

        return builder.ToString();
    }

    public static IReadOnlyList<string> Terms(string search) =>
        [.. Key(search).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)];
}
