using System.Globalization;
using System.Text.RegularExpressions;
using LIARTE.Modules.Imports.Domain;

namespace LIARTE.Modules.Assistant.Domain;

/// <summary>Monta outro jeito de dizer uma pergunta não entendida, só com os nomes e o período que ela já trazia.</summary>
public sealed partial class QuestionReader
{
    /// <summary>Há o que aproveitar na frase, e nada nela que pudesse sumir sem aviso.</summary>
    public bool CanRewrite(string text, DateOnly today) => Recognize(text, today) is { Complete: true };

    /// <returns>A frase pronta, ou vazio se ela não pedisse exatamente os mesmos nomes e período.</returns>
    public string Rewrite(string text, Intent intent, DateOnly today)
    {
        if (Recognize(text, today) is not { Complete: true } said || said.Write(intent) is not { Length: > 0 and <= MaximumLength } written)
        {
            return "";
        }

        return Recognize(written, today)?.Names == said.Names && Read(written, null, today).Question is not null ? written : "";
    }

    /// <summary>A frase fala de um produto, um lugar, um período ou uma medida, e não só de outro assunto.</summary>
    public bool IsAboutImports(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return Trade().IsMatch(SearchText.Key(text)) || Split(SearchText.Key(text)).Any(word =>
            (word.Length > 3 && !CommonWords.Knows(word) && (_productWords.Contains(word) || _productWords.Contains(Singular(word)) || _names.ContainsKey(word))) || Chemicals.Others.Contains(word));
    }

    /// <summary>O exemplo de uma resposta com o produto de que a pessoa falou: "preço da acetona" vira "preço de estireno".</summary>
    public string Illustrate(string message, string text, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(message);
        return Recognize(text, today)?.Parts.Where(part => part.Dimension == Dimension.Product).ToArray() is [{ Name: { Length: > 1 and < 40 } name, Article: var article }] && SearchText.Key(name) != "acetona" && !char.IsAsciiDigit(name[0])
            ? message.Replace("da acetona", (article.Length > 0 ? "d" + article : "de") + " " + name, StringComparison.Ordinal)
                .Replace("na acetona", (article.Length > 0 ? "n" + article : "em") + " " + name, StringComparison.Ordinal).Replace("acetona", name, StringComparison.Ordinal)
            : message;
    }

    [GeneratedRegex(@"\b(import|export|compr|vend|fornec|prec|valor|peso|quilo|kg|tonelad|frete|segur|carga|mercadoria|produto|ncm|sh4|pais|estado|uf|porto|aeroporto|origem|origens|gast|cust|pag|aduan|impost|dolar|us\$|usd|reais|regiao|municip|base|dados|numeros|consulta|filtro|tela|grafico|tabela|relatorio|liarte|19\d\d|20\d\d|janeiro|fevereiro|marco|abril|maio|junho|julho|agosto|setembro|outubro|novembro|dezembro|trimestre|semestre|mensal|anual|particip|compar|varia|cresc|caiu|subiu|soma|media|total|percent)|\d+\s*%")]
    private static partial Regex Trade();

    private Recognized? Recognize(string text, DateOnly today)
    {
        if (text.Length > MaximumLength)
        {
            return null;
        }

        try
        {
            return new Reading(this, text, today).Recognize();
        }
        catch (NotUnderstoodException)
        {
            return null;
        }
    }

    /// <param name="Complete">Pode ser reescrita sem perder um nome, uma exclusão ou um segundo período.</param>
    /// <param name="Names">Tudo o que foi reconhecido, para comparar duas frases.</param>
    /// <param name="Parts">Nome como foi escrito, com o artigo que o acompanhava.</param>
    /// <param name="Period">Período por extenso, já com a preposição.</param>
    private sealed record Recognized(bool Complete, string Names, IReadOnlyList<(Dimension Dimension, string Article, string Name)> Parts, string Period)
    {
        public string Write(Intent intent)
        {
            Dimension? listed = intent switch
            {
                Intent.Origins => Dimension.Country,
                Intent.Places => Dimension.Place,
                Intent.States => Dimension.State,
                Intent.Products => Dimension.Product,
                _ => null,
            };
            if (Parts.Any(part => part.Dimension == listed) || (intent == Intent.Share && !Parts.Any(part => part.Dimension == Dimension.Country)))
            {
                return "";
            }

            var opening = intent switch
            {
                Intent.Value => "Valor importado",
                Intent.Weight => "Peso importado",
                Intent.Price => "Preço médio",
                Intent.PriceByMonth => "Preço mês a mês",
                Intent.WeightByMonth => "Peso mês a mês",
                Intent.Origins => "Principais origens",
                Intent.Places => "Principais portos",
                Intent.States => "Principais estados",
                Intent.Products => "Principais produtos",
                Intent.Share => "Participação",
                Intent.DearestMonth => "Mês com maior preço",
                Intent.CheapestMonth => "Mês com menor preço",
                Intent.PriceChange => "Variação do preço",
                Intent.WeightChange => "Variação do peso",
                Intent.Latest => "Última importação",
                Intent.Largest => "Maiores importações",
                _ => throw new ArgumentOutOfRangeException(nameof(intent)),
            };
            string[] phrases = intent == Intent.Share
                ? [Say(Dimension.Country, "d"), Say(Dimension.Product, "n"), Say(Dimension.State, "para "), Say(Dimension.Place, "n")]
                : [Say(Dimension.Product, "d"), Say(Dimension.Country, "d"), Say(Dimension.State, "para "), Say(Dimension.Place, "n")];
            return string.Join(' ', phrases.Prepend(opening).Append(Period).Where(phrase => phrase.Length > 0));
        }

        /// <summary>"da China e do Japão"; sem artigo na frase, "de acetona" e "em Santos".</summary>
        private string Say(Dimension dimension, string preposition) => string.Join(" e ", Parts.Where(part => part.Dimension == dimension).Select(part =>
            preposition.EndsWith(' ') ? preposition + part.Name : $"{(part.Article.Length > 0 ? preposition + part.Article : preposition == "d" ? "de" : "em")} {part.Name}"));
    }

    private sealed partial class Reading
    {
        private static readonly CultureInfo Portuguese = CultureInfo.GetCultureInfo("pt-BR");

        /// <summary>Só os nomes e o período, sem decidir o que foi perguntado.</summary>
        public Recognized Recognize()
        {
            RefuseOtherSubjects();
            ReadCodes();
            ReadPlaces(qualifiedOnly: true);
            ReadStates();
            ReadRegions();
            ReadCountries();
            ReadProducts();
            ReadPlaces(qualifiedOnly: false);
            Settle();
            var periods = ReadPeriods();
            var hasProduct = _mentions.Exists(mention => mention.Dimension == Dimension.Product);
            var hasSubject = _mentions.Count > 0 || Any(Words.Subject) || Any(Words.Company);
            var isPlain = !_isMunicipal && _without.Count == 0 && _except.Count == 0 && !Any(Words.Without) && !Any(Words.Compare) && periods.Count < 2 && _reference == Reference.None;
            var names = string.Join('|', _mentions.Select(mention => $"{mention.Dimension}:{mention.Region}:{string.Join(',', mention.Values.Order(StringComparer.Ordinal))}").Order(StringComparer.Ordinal).Concat(periods.Select(period => period.ShortLabel)));
            return new Recognized(
                hasSubject && isPlain && !Enumerable.Range(0, Tokens.Count).Any(index => MayBeName(index, hasProduct)), names,
                [.. _mentions.OrderBy(mention => mention.Start).Select(mention => (mention.Dimension, ArticleBefore(mention.Start), Written(mention)))],
                periods.Count == 0 ? "" : Spell(periods[0]));
        }

        /// <summary>"Zorbital" ou, sem nenhum produto conhecido, "do zorbital": deixar de fora responderia a outra pergunta.</summary>
        private bool MayBeName(int index, bool hasProduct) =>
            index > 0 && !_used[index] && !_owner._vocabulary.Contains(Tokens[index].Key)
            && ((!_isShouting && char.IsUpper(Tokens[index].Raw[0])) || (!hasProduct && Tokens[index - 1].Key is "de" or "do" or "da" or "dos" or "das"));

        private string Written(Mention mention) =>
            string.Concat(Tokens[mention.Start..mention.End].Select((token, index) => (index == 0 ? "" : token.Before) + token.Raw));

        private string ArticleBefore(int index) => index == 0 ? "" : Tokens[index - 1].Key switch
        {
            "o" or "do" or "no" or "pelo" or "ao" => "o",
            "a" or "da" or "na" or "pela" => "a",
            "os" or "dos" or "nos" or "pelos" or "aos" => "os",
            "as" or "das" or "nas" or "pelas" => "as",
            _ => "",
        };

        private string Spell(MonthRange period)
        {
            static string Name(Month month) => $"{Portuguese.DateTimeFormat.GetMonthName(month.Number)} de {month.Year}";
            return period == Clip(Year(period.Start.Year)) ? $"em {period.Start.Year}"
                : period.Count == 1 ? $"em {Name(period.Start)}"
                : $"de {Name(period.Start)} a {Name(period.End)}";
        }
    }
}
