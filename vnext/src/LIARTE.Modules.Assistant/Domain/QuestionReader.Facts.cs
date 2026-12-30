using LIARTE.Modules.Imports.Domain;

namespace LIARTE.Modules.Assistant.Domain;

/// <summary>
/// Perguntas sobre a própria base: o que é CIF, de onde vêm os dados, até que mês vão, qual o NCM de um produto. Não têm
/// conta. Só valem quando a frase inteira é isso; "de onde vem a acetona" continua sendo uma pergunta de números.
/// </summary>
public sealed partial class QuestionReader
{
    private static readonly HashSet<string> Around = [.. """
        o a os as um uma me mim voce voces lia pode poderia consegue sabe diga mostre explique explica explicar fale fala falar saber quero queria gostaria preciso de do da dos das no na nos nas em
        por favor ai aqui la e ser dizer esse essa esses essas estes estas este esta ta tao isso sigla termo palavra mesmo para pra ja so entao obrigado oi ola tambem que se
        """.Split([' ', '\n', '\r'], StringSplitOptions.RemoveEmptyEntries)];

    private static readonly Dictionary<string, string> Formulas = new(StringComparer.Ordinal)
    {
        ["preco"] = "Preço médio é o valor CIF dividido pelo peso, em dólares por quilo. Na base por município, que não tem frete nem seguro, uso o FOB.",
        ["cif"] = "CIF = FOB + frete + seguro, como publicado no Comex Stat.",
        ["participacao"] = "Participação é o valor do que foi pedido dividido pelo total do mesmo recorte.",
        ["variacao"] = "Variação é a diferença entre os dois períodos dividida pelo valor do período anterior.",
    };

    private sealed partial class Reading
    {
        /// <returns>A resposta pronta, ou nulo quando a frase não é sobre a base.</returns>
        public string? Inform()
        {
            var said = Tokens.Where(token => !Around.Contains(token.Key)).Select(token => token.Key).ToList();
            return said.Count is 0 or > 8 ? null : Explained(said) ?? Sourced(said) ?? Covered(said) ?? Published(said) ?? Measured(said) ?? Followed(said) ?? Classified() ?? Described();
        }

        /// <summary>Todas as palavras são dessas, e ao menos uma de cada grupo exigido aparece.</summary>
        private static bool Only(List<string> said, string allowed, params string[] required)
        {
            var words = allowed.Split(' ');
            return said.TrueForAll(words.Contains) && Array.TrueForAll(required, group => group.Split(' ').Any(said.Contains));
        }

        private string? Explained(List<string> said)
        {
            string[] terms = [.. said.Where(Formulas.ContainsKey).Distinct(StringComparer.Ordinal)];
            var rest = said.Where(word => !Formulas.ContainsKey(word)).ToList();
            var isPriceItself = terms is ["preco"] && rest is ["medio"] && Tokens.Exists(token => token.Raw is "é" or "É") && Any("que");
            return terms.Length == 1 && (isPriceItself || Only(rest, "como qual jeito forma maneira formula conta calculo calcula calculam calculado calculada calcular faz fazem feito feita chega chegou medio valor", "calculo calcula calculam calculado calculada calcular formula conta chega"))
                ? Formulas[terms[0]] : null;
        }

        private string? Sourced(List<string> said) =>
            Only(said, "onde qual quais vem veio vieram sao tira tirou tiram pega pegou busca buscou fonte fontes origem dados numeros informacoes base usa usam", "dados numeros informacoes fonte fontes base", "onde fonte fontes origem")
                ? "Do Comex Stat, o portal de estatísticas de comércio exterior do governo federal." : null;

        private string? Covered(List<string> said) =>
            Only(said, "ate onde quando mes ano periodo qual quais ultimo ultima primeiro vai vao tem temos ha existe existem dados numeros informacoes base cobre cobertura disponivel disponiveis atualizada atualizado atualizados atualizacao sao desde comeca comecam termina terminam esta estao recente mais",
                "dados numeros informacoes base cobre cobertura disponivel disponiveis", "ate quando periodo ultimo ultima primeiro cobre cobertura atualizada atualizado atualizados atualizacao desde comeca comecam termina terminam recente")
                ? $"A base vai de {_owner._coverage.Start.InlineLabel} a {_owner._coverage.End.InlineLabel}." : null;

        /// <summary>"Já saiu outubro?" e "quando sai novembro?" perguntam pela publicação, não pelo total do mês.</summary>
        private string? Published(List<string> said) =>
            Only([.. said.Where(word => !Words.Months.ContainsKey(word) && !word.All(char.IsAsciiDigit))], "ja quando sai saiu saem sairam vai vao sair publica publicam publicou publicaram publicado publicados entra entrou entram entraram chega chegou mes meses dados numeros informacoes base",
                "sai saiu saem sairam sair publica publicam publicou publicaram publicado publicados entra entrou entram entraram chega chegou") && Any("ja", "quando", "vai", "vao") && (Any("mes", "dados", "numeros") || said.Exists(Words.Months.ContainsKey))
                ? $"A base vai de {_owner._coverage.Start.InlineLabel} a {_owner._coverage.End.InlineLabel}. Os meses entram sozinhos, depois que o Comex Stat os publica." : null;

        private static string? Measured(List<string> said) =>
            Only(said, "qual quais moeda unidade unidades medida dolar dolares real reais valor valores preco precos numeros dados base esta estao", "moeda unidade unidades dolar dolares reais", "moeda unidade unidades valor valores preco precos numeros dados base")
                ? "Valores em dólares, peso em quilos e preço em dólares por quilo." : null;

        private string? Followed(List<string> said)
        {
            if (!Only(said, "qual quais quantos lista listar liste produtos produto itens sao tem temos ha existem acompanha acompanham acompanhamos acompanhados acompanhado monitora monitoram monitoramos monitorados conhece cadastrados disponiveis base catalogo gente nos liarte todos",
                "produtos itens", "acompanha acompanham acompanhamos acompanhados monitora monitoram monitoramos monitorados conhece cadastrados disponiveis base catalogo"))
            {
                return null;
            }

            string[] names = [.. _owner._catalog.Codes.Select(code => ImportCatalog.ProductName(code, code)).Distinct(StringComparer.Ordinal).Order(StringComparer.CurrentCultureIgnoreCase)];
            return $"São {names.Length} produtos: {string.Join(", ", names.Select(name => name.ToLowerInvariant()))}.";
        }

        /// <summary>"Qual o NCM da acetona?" e "que produto é o 29141100?".</summary>
        private string? Classified()
        {
            if (!Any("ncm", "ncms", "codigo", "codigos", "classificacao", "qual", "que"))
            {
                return null;
            }

            try
            {
                ReadCodes();
                ReadProducts();
                Settle();
                var byCode = _codes.Count == 1 && Tokens.Exists(token => token.Key == _codes[0]);
                var rest = Tokens.Where((token, index) => !_used[index] && !Around.Contains(token.Key)).Select(token => token.Key).ToList();
                var asksCode = !byCode && Any("ncm", "ncms", "codigo", "codigos", "classificacao") && Only(rest, "qual quais ncm ncms codigo codigos classificacao fiscal numero produto");
                var asksName = byCode && Any("qual", "que") && Tokens.Exists(token => token.Raw is "é" or "É" || token.Key is "produto") && Only(rest, "qual ncm codigo produto nome corresponde refere significa");
                return _isMunicipal || _codes.Count is 0 or > 5 || !(asksCode || asksName) ? null
                    : string.Join("; ", _codes.GroupBy(code => ImportCatalog.ProductName(code, code), StringComparer.Ordinal)
                        .Select(name => $"{name.Key}: NCM {string.Join(" e ", name.Select(code => $"{code[..4]}.{code[4..6]}.{code[6..]}"))}")) + ".";
            }
            catch (NotUnderstoodException)
            {
                return null;
            }
        }

        /// <summary>"O que é acetona?" e "para que serve o MEK?".</summary>
        private string? Described()
        {
            if (!Any("que", "serve", "servem", "usa", "usam", "uso", "usos", "usada", "usado", "utiliza", "utilizada", "utilizado", "utilidade", "aplicacao", "aplicacoes", "significa", "conceito", "definicao", "explica", "explique", "finalidade", "funcao"))
            {
                return null;
            }

            // "O que é benzeno?": conhecido, mas fora da lista.
            var other = Tokens.FindIndex(token => Chemicals.Others.Contains(token.Key) || CommonWords.Goods.Contains(token.Key));
            if (other >= 0 && Only(Tokens.Where((_, index) => index != other).Select(token => token.Key).Where(word => !Around.Contains(word)).ToList(), "onde qual quais como produto serve servem usa usado usada utilidade significa conceito definicao finalidade funcao para pra"))
            {
                return $"“{Capital(Tokens[other].Raw)}” não está entre os produtos acompanhados.";
            }

            try
            {
                ReadCodes();
                ReadProducts();
                Settle();
                var rest = Tokens.Where((_, index) => !_used[index]).Select(token => token.Key).Where(word => !Around.Contains(word)).ToList();
                var asks = rest.Exists(word => word is not ("onde" or "qual" or "quais" or "como" or "produto" or "produtos" or "quimico" or "solvente")) || Tokens.Zip(Tokens.Skip(1)).Any(pair => pair.First.Key == "que" && pair.Second.Raw is "é" or "É" or "são");
                return _isMunicipal || _codes.Count is 0 or > 4 || !asks || !Only(rest, "onde qual quais como produto produtos quimico solvente serve servem usa usam uso usos usada usado usar utiliza utilizada utilizado utilidade aplicacao aplicacoes significa conceito definicao explica explique finalidade funcao faz feita feito")
                    ? null : string.Join(' ', _codes.Select(ProductFacts.Of).OfType<string>().Distinct(StringComparer.Ordinal)) is { Length: > 0 } facts ? facts : null;
            }
            catch (NotUnderstoodException)
            {
                return null;
            }
        }
    }
}
