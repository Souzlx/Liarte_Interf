using LIARTE.Modules.Assistant.Domain;
using LIARTE.Modules.Imports.Application;
using LIARTE.Modules.Imports.Domain;

namespace LIARTE.Modules.Assistant.Tests;

/// <param name="Text">O que se digita.</param>
/// <param name="Expected">Pedido que originou a frase; nulo quando ela tem uma palavra que ninguém conhece.</param>
/// <param name="Form">Molde da frase, para agrupar falhas.</param>
/// <param name="Follows">Continua a pergunta anterior da lista.</param>
/// <param name="Misspelled">Tem erro de digitação: pode ser recusada, nunca entendida de outro jeito.</param>
public sealed record RandomQuestion(string Text, ImportQuestion? Expected, string Form, bool Follows = false, bool Misspelled = false);

/// <summary>
/// Sorteia primeiro o pedido e depois um jeito de dizê-lo. Assim a resposta certa é conhecida sem passar
/// pela leitura que está sendo testada. A mesma semente gera sempre as mesmas perguntas.
/// </summary>
public sealed class RandomQuestions(int seed)
{
    private static readonly MonthRange Coverage = new(new Month(2023, 1), new Month(2026, 9));

    private static readonly (string Code, string[] Names)[] Products =
    [
        ("29141100", ["a acetona"]), ("29025000", ["o estireno"]), ("29141200", ["o MEK", "a metiletilcetona", "o mek"]), ("29141300", ["o MIBK", "a metilisobutilcetona"]),
        ("29153100", ["o acetato de etila"]), ("29153300", ["o acetato de butila"]), ("29153931", ["o acetato de propila"]), ("29161220", ["o acrilato de etila"]),
        ("29161230", ["o acrilato de butila"]), ("29161410", ["o metacrilato de metila", "o MMA"]), ("29161430", ["o metacrilato de butila"]), ("28112290", ["a sílica"]),
        ("28151100", ["a soda cáustica"]), ("28252020", ["o hidróxido de lítio"]), ("29021100", ["o ciclohexano"]), ("29051220", ["o álcool isopropílico", "o isopropanol", "o IPA"]),
        ("29051210", ["o álcool propílico"]), ("29053100", ["o monoetilenoglicol", "o MEG"]), ("29094310", ["o butilglicol"]), ("29221100", ["a monoetanolamina"]),
        ("32061110", ["o dióxido de titânio"]), ("39022000", ["o poliisobutileno"]), ("39073022", ["a resina epóxi"]), ("39111029", ["a resina de petróleo"]), ("27101931", ["o óleo lubrificante"]),
    ];

    private static readonly (string Name, string[] Of)[] Countries =
    [
        ("China", ["da China"]), ("Estados Unidos", ["dos Estados Unidos", "dos EUA"]), ("Alemanha", ["da Alemanha"]), ("Coreia do Sul", ["da Coreia do Sul", "da Coreia"]), ("Índia", ["da Índia"]),
        ("Holanda", ["da Holanda", "dos Países Baixos"]), ("Bélgica", ["da Bélgica"]), ("Taiwan", ["de Taiwan"]), ("África do Sul", ["da África do Sul"]), ("Arábia Saudita", ["da Arábia Saudita"]),
    ];

    private static readonly (string Name, string[] By)[] Places =
    [
        ("0817800 - PORTO DE SANTOS", ["pelo porto de Santos", "no porto de Santos", "por Santos", "em Santos"]), ("0817600 - AEROPORTO DE GUARULHOS", ["pelo aeroporto de Guarulhos", "por Guarulhos"]),
        ("0927800 - ITAJAI", ["por Itajaí", "pelo porto de Itajaí", "em Itajaí"]), ("0917800 - PORTO DE PARANAGUA", ["por Paranaguá", "no porto de Paranaguá"]),
        ("0717600 - PORTO DO RIO DE JANEIRO", ["pelo porto do Rio de Janeiro"]), ("1017700 - PORTO DE RIO GRANDE", ["pelo porto de Rio Grande"]), ("0517800 - PORTO DE SALVADOR", ["por Salvador", "pelo porto de Salvador"]),
        ("0417902 - PORTO DE SUAPE", ["por Suape", "no porto de Suape"]),
    ];

    private static readonly (string Code, string[] To)[] States =
    [
        ("SP", ["para São Paulo", "para SP", "para o estado de São Paulo"]), ("SC", ["para Santa Catarina", "para SC", "em Santa Catarina"]), ("PR", ["para o Paraná", "para o PR", "no Paraná"]), ("RJ", ["para o Rio de Janeiro", "para o RJ"]),
        ("RS", ["para o Rio Grande do Sul", "para o RS"]), ("BA", ["para a Bahia", "na Bahia"]), ("PE", ["para Pernambuco", "em Pernambuco"]),
    ];

    /// <summary>Regiões ditas de um jeito e os países da base simulada que ficam em cada uma, escritos à mão.</summary>
    private static readonly (string Name, string[] Of, string[] Members)[] World =
    [
        ("Europa", ["da Europa"], ["Alemanha", "Bélgica", "Holanda"]), ("União Europeia", ["da União Europeia"], ["Alemanha", "Bélgica", "Holanda"]), ("Ásia sem Oriente Médio", ["da Ásia"], ["China", "Coreia do Sul", "Taiwan", "Índia"]),
        ("Oriente Médio", ["do Oriente Médio"], ["Arábia Saudita"]), ("África", ["da África"], ["África do Sul"]), ("América do Norte", ["da América do Norte"], ["Estados Unidos"]),
    ];

    private static readonly (string Name, string[] To, string[] Members)[] Nation =
    [
        ("Sudeste", ["para o Sudeste", "no Sudeste do Brasil", "para a região Sudeste"], ["RJ", "SP"]), ("Sul", ["para o Sul", "no Sul do Brasil", "para a região Sul"], ["PR", "RS", "SC"]), ("Nordeste", ["para o Nordeste", "no Nordeste do Brasil", "para a região Nordeste"], ["BA", "PE"]),
    ];

    private static readonly string[] Excepts = ["sem {0}", "exceto {0}", "tirando {0}", "sem contar {0}", "fora {0}", "excluindo {0}", "menos {0}", "desconsiderando {0}"];

    private static readonly string[] Months = ["janeiro", "fevereiro", "março", "abril", "maio", "junho", "julho", "agosto", "setembro", "outubro", "novembro", "dezembro"];
    private static readonly string[] Ordinals = ["primeiro", "segundo", "terceiro", "quarto"];
    private static readonly string[] Openings =
        ["", "", "", "", "me diga ", "por favor, ", "bom dia, ", "gostaria de saber ", "você sabe me dizer ", "quero saber ", "pode me dizer ", "oi, ", "me informe ",
        "preciso saber ", "boa tarde, ", "queria saber ", "consegue me dizer ", "me fala ", "LIARTE, ", "então, ", "uma pergunta: ", "tudo bem? ", "olá, tudo bem? ", "me responde ", "dá pra me dizer ", "estou querendo saber ", "tenho uma dúvida, ", "e aí, ", "me passa ", "sabe "];

    private static readonly string[] Endings = [" obrigado", " por favor", " pfv", " em dólares", " para o Brasil", " no Brasil", ", você sabe?", " valeu", ", por gentileza"];
    private static readonly string[] Strange = ["azul", "talvez", "bicicleta", "urgente", "contrabando", "paulatinamente", "aproximadamente", "xyz"];

    private static readonly (Measure Measure, string[] Nouns)[] Additive =
    [
        (Measure.Value, ["valor", "valor importado", "valor de importação"]), (Measure.Weight, ["volume", "peso", "volume importado", "volume de importação"]),
        (Measure.Records, ["número de importações", "número de registros", "número de compras", "quantidade de importações"]), (Measure.Freight, ["frete"]), (Measure.Fob, ["valor FOB"]),
    ];

    private static readonly (Dimension Dimension, string One, string Many, bool Feminine)[] Lists =
    [
        (Dimension.Country, "país", "países", false), (Dimension.Country, "origem", "origens", true), (Dimension.Product, "produto", "produtos", false), (Dimension.Product, "NCM", "NCMs", false),
        (Dimension.State, "estado", "estados", false), (Dimension.State, "UF", "UFs", true), (Dimension.Place, "porto", "portos", false),
    ];

    private readonly Random _random = new(seed);

    public IEnumerable<RandomQuestion> Take(int count)
    {
        while (count > 0)
        {
            var first = Create();
            yield return first;
            count--;
            for (var previous = first; count > 0 && previous.Expected is { } expected && !previous.Misspelled && Chance(35) && Continue(expected) is { } next; count--)
            {
                yield return next;
                previous = next;
            }
        }
    }

    private RandomQuestion Create()
    {
        var (form, text, question) = _random.Next(36) switch
        {
            0 or 1 or 2 => Total(),
            3 => Price(),
            4 or 5 => Ranking(),
            6 => Records(),
            7 => Counting(),
            8 => Evolution(),
            9 => Share(),
            10 => Comparison(),
            11 => Growth(),
            12 => Latest(),
            13 => Versus(),
            14 => Cities(),
            15 => Yearly(),
            16 => Several(),
            17 => Cheapest(),
            18 or 19 or 20 => Talk(),
            21 or 22 or 23 => Parts(),
            25 or 26 or 27 => Crossed(),
            28 => Led(),
            29 or 30 => Stepped(),
            31 or 32 => WithoutBoth(),
            33 or 34 or 35 => Together(),
            _ => Against(),
        };
        text = Pick(Openings) + text + (Chance(70) ? "?" : "") + (Chance(8) ? Pick(Endings) : "");
        if (question.Measure == Measure.Records)
        {
            // "Quantas importações em dólares" se contradiz.
            text = text.Replace(" em dólares", "", StringComparison.Ordinal);
        }
        return Disturb(text, question, form);
    }

    /// <summary>Jeito de digitar: sem acento, em maiúsculas, com erro ou com uma palavra desconhecida.</summary>
    private RandomQuestion Disturb(string text, ImportQuestion question, string form)
    {
        text = System.Text.RegularExpressions.Regex.Replace(text, " {2,}", " ").Replace(" ?", "?", StringComparison.Ordinal).Trim();
        if (Chance(4))
        {
            var words = text.Split(' ').ToList();
            words.Insert(_random.Next(1, words.Count + 1), Pick(Strange));
            return new RandomQuestion(string.Join(' ', words), null, "palavra desconhecida: " + form);
        }

        var misspelled = false;
        if (Chance(5))
        {
            var words = text.Split(' ');
            var long_ = Enumerable.Range(0, words.Length).Where(index => words[index].Length >= 7 && words[index].All(char.IsLetter)).ToArray();
            if (long_.Length > 0)
            {
                var index = Pick(long_);
                var at = _random.Next(1, words[index].Length - 1);
                words[index] = _random.Next(3) switch
                {
                    0 => words[index].Remove(at, 1),
                    1 => words[index].Insert(at, words[index][at].ToString()),
                    _ => words[index][..at] + words[index][at + 1] + words[index][at] + words[index][(at + 2)..],
                };
                (text, misspelled) = (string.Join(' ', words), true);
            }
        }

        if (Chance(6))
        {
            text = Abbreviate(text);
        }

        text = _random.Next(12) switch
        {
            0 or 1 or 2 => new string([.. text.Normalize(System.Text.NormalizationForm.FormD).Where(character => char.GetUnicodeCategory(character) != System.Globalization.UnicodeCategory.NonSpacingMark)]),
            3 => text.ToUpperInvariant(),
            4 or 5 or 6 => char.ToUpperInvariant(text[0]) + text[1..],
            _ => text,
        };
        return new RandomQuestion(text, question, form, Misspelled: misspelled);
    }

    private static string Abbreviate(string text)
    {
        foreach (var (whole, brief) in new[] { ("quanto", "qto"), ("quantos", "qtos"), ("quantas", "qtas"), ("qual", "ql"), ("você", "vc"), ("que", "q") })
        {
            text = System.Text.RegularExpressions.Regex.Replace(text, $@"\b{whole}\b", brief);
        }

        return text;
    }

    private static readonly (Dimension Dimension, string One)[] Times = [(Dimension.Year, "ano"), (Dimension.Month, "mês"), (Dimension.Quarter, "trimestre"), (Dimension.Semester, "semestre")];

    /// <summary>Duas listas diferentes e um recorte que não se repete em nenhuma delas.</summary>
    private ((Dimension Dimension, string One, string Many, bool Feminine) First, (Dimension Dimension, string One, string Many, bool Feminine) Second, Filters Filters) Two()
    {
        var first = Pick(Lists);
        var second = Pick(Lists.Where(list => list.Dimension != first.Dimension).ToArray());
        Filters filters;
        do
        {
            filters = Filter(first.Dimension, cuts: false);
        }
        while (second.Dimension switch { Dimension.Country => filters.Selection.Countries, Dimension.Product => filters.Selection.Codes, Dimension.State => filters.Selection.States, _ => filters.Selection.Places } is { Count: > 0 });
        return (first, second, filters);
    }

    /// <summary>Período dito, com pelo menos uma parte inteira; sem dizer, o ano usa a base toda.</summary>
    private (MonthRange Range, string Said) Whole(Dimension by)
    {
        var size = by switch { Dimension.Quarter => 3, Dimension.Semester => 6, Dimension.Year => 12, _ => 1 };
        while (true)
        {
            var (range, said) = Period(3);
            if (by is Dimension.Year or Dimension.Month && said.Length == 0)
            {
                return (by == Dimension.Year ? Coverage : range, said);
            }

            if (said.Length > 0 && range.Months.Any(month => (month.Number - 1) % size == 0 && month.Index + size - 1 <= range.End.Index))
            {
                return (range, said);
            }
        }
    }

    private (string Form, string Text, ImportQuestion Question) Crossed()
    {
        var (first, second, filters) = Two();
        var (measure, noun) = Pick((Measure.Value, "importações"), (Measure.Value, "valor importado"), (Measure.Weight, "peso"), (Measure.Records, "número de importações"), (Measure.Price, "preço médio"));
        var question = new ImportQuestion { Kind = QuestionKind.Cross, Measure = measure, By = first.Dimension, Across = second.Dimension, Rows = 10, Selection = filters.Selection };
        if (Chance(45))
        {
            var time = Pick(Times);
            filters = Filter(first.Dimension, cuts: false);
            var dated = Pick("{0} por {1} e por {2} {W}", "{0} por {2} e por {1} {W}", "{0} por {1} e {2} {W}", "{0} de cada {1} por {2} {W}", "{0} por {1} em cada {2} {W}");
            return Fill(Say(dated, noun, first.One, time.One), filters, Whole(time.Dimension), question with { Across = time.Dimension, Selection = filters.Selection });
        }

        var form = Pick("{0} por {1} e por {2} {W}", "{0} por {1} e {2} {W}", "{0} por {1} x {2} {W}", "cruze {1} com {2} {W}", "{3} e {4} {W}", "{3} por {2} {W}");
        if (form[0] != '{' || form[1] != '0')
        {
            question = question with { Measure = Measure.Value };
        }

        return Fill(Say(form, noun, first.One, second.One, first.Many, second.Many), filters, Period(), question);
    }

    private static string Say(string form, params string[] words)
    {
        for (var index = 0; index < words.Length; index++)
        {
            form = form.Replace("{" + index + "}", words[index], StringComparison.Ordinal);
        }

        return form;
    }

    /// <summary>Dois ou três números na mesma pergunta, na ordem em que foram sorteados.</summary>
    private (string Form, string Text, ImportQuestion Question) Together()
    {
        (Measure Measure, string[] Nouns)[] measures =
        [
            (Measure.Value, ["valor", "valor importado", "valor CIF", "valor total"]), (Measure.Weight, ["peso", "volume", "peso total", "peso em kg"]), (Measure.Price, ["preço", "preço médio", "preço por quilo"]),
            (Measure.Freight, ["frete", "valor do frete"]), (Measure.Insurance, ["seguro", "valor do seguro"]), (Measure.Fob, ["valor FOB"]), (Measure.Records, ["número de importações", "quantidade de registros"]),
        ];
        _random.Shuffle(measures);
        var chosen = measures[..(Chance(65) ? 2 : 3)];
        var nouns = chosen.Select(item => Pick(item.Nouns)).ToArray();
        var article = Chance(30) ? "o " : "";
        var said = string.Join(", ", nouns[..^1].Select(noun => article + noun)) + " e " + article + nouns[^1];
        said = said.Replace("o quantidade", "a quantidade", StringComparison.Ordinal);
        var question = new ImportQuestion { Kind = QuestionKind.Ranking, Measure = chosen[0].Measure, Also = [.. chosen[1..].Select(item => item.Measure)], Rows = 10, Selection = Filter(null).Selection };
        if (Chance(25))
        {
            var whole = Filter(null);
            return Fill(Say(Pick("{0} {W}", "qual {0} {W}"), said), whole, Period(), question with { Kind = QuestionKind.Total, Rows = 5, Selection = whole.Selection });
        }

        var list = Pick(Lists);
        var filters = Filter(list.Dimension);
        question = question with { By = list.Dimension, Selection = filters.Selection };
        if (Chance(35))
        {
            var time = Pick(Times);
            return Fill(Say(Pick("{0} por {1} {W}", "{0} em cada {1} {W}"), said, time.One), filters, Whole(time.Dimension), question with { By = time.Dimension, Rows = 20, Chronological = true });
        }

        if (chosen[0].Measure != Measure.Price && Chance(25))
        {
            var rows = _random.Next(2, 9);
            return Fill(Say("top {2} {1} por {0} {W}", said, list.Many, rows.ToString(System.Globalization.CultureInfo.InvariantCulture)), filters, Period(), question with { Rows = rows });
        }

        return Fill(Say(Pick("{0} por {1} {W}", "{0} de cada {1} {W}", "importações por {1} com {0} {W}"), said, list.One), filters, Period(), question);
    }

    private (string Form, string Text, ImportQuestion Question) Led()
    {
        var (first, second, filters) = Two();
        var the = first.Feminine ? "a" : "o";
        var rows = _random.Next(2, 6);
        var (measure, many, least, form) = Pick(
            (Measure.Value, 1, false, "qual {0} principal {1} de cada {2} {W}"), (Measure.Value, 1, false, "qual {0} maior {1} de cada {2} {W}"), (Measure.Weight, 1, false, "qual {0} maior {1} de cada {2} em peso {W}"),
            (Measure.Value, 3, false, "quais {0}s principais {3} de cada {2} {W}"), (Measure.Value, rows, false, "{0}s {4} maiores {3} por {2} {W}"), (Measure.Value, rows, false, "top {4} {3} por {2} {W}"),
            (Measure.Price, 1, true, "qual {1} tem o menor preço em cada {2} {W}"), (Measure.Price, 1, false, "qual {1} tem o maior preço em cada {2} {W}"));
        return Fill(Say(form, the, first.One, second.One, first.Many, rows.ToString(System.Globalization.CultureInfo.InvariantCulture)), filters, Period(),
            new ImportQuestion { Kind = QuestionKind.Leaders, Measure = measure, By = first.Dimension, Across = second.Dimension, Rows = many, Ascending = least, Selection = filters.Selection });
    }

    private (string Form, string Text, ImportQuestion Question) Stepped()
    {
        var time = Pick(Times);
        var filters = Filter(product: 80);
        var (measure, noun, plural) = Pick((Measure.Value, "as importações", true), (Measure.Value, "a importação", false), (Measure.Weight, "o peso", false), (Measure.Price, "o preço", false), (Measure.Records, "o número de importações", false));
        var falls = Chance(50);
        var question = new ImportQuestion { Kind = QuestionKind.Steps, Measure = measure, By = time.Dimension, Selection = filters.Selection };
        if (Chance(50))
        {
            var each = time.Dimension switch { Dimension.Month => Pick("mensal", "mês a mês", "por mês", "a cada mês", "de um mês para o outro"), Dimension.Quarter => Pick("trimestral", "por trimestre", "a cada trimestre"), Dimension.Semester => Pick("semestral", "por semestre"), _ => Pick("anual", "por ano", "a cada ano") };
            return Fill(Say(Pick("variação {0} d{1} {W}", "crescimento {0} d{1} {W}", "variação d{1} {0} {W}"), each, noun), filters, Whole(time.Dimension), question with { Rows = 20, Chronological = true });
        }

        if (Chance(50))
        {
            var verb = falls ? plural ? "caíram" : "caiu" : plural ? "subiram" : "subiu";
            var many = time.Dimension switch { Dimension.Month => "meses", _ => time.One + "s" };
            return Fill(Say(Pick("em quais {0} {1} {2} {W}", "em que {0} {1} {2} {W}"), many, noun, verb), filters, Whole(time.Dimension), question with { Rows = 20, Chronological = true, Turn = falls ? Turn.Fall : Turn.Rise });
        }

        return Fill(Say(Pick("em qual {0} {1} mais {2} {W}", "em que {0} {1} mais {2} {W}"), time.One, noun, falls ? plural ? "caíram" : "caiu" : plural ? "subiram" : "subiu"), filters, Whole(time.Dimension), question with { Turn = falls ? Turn.Fall : Turn.Rise });
    }

    private static readonly Dictionary<string, string> InState = new()
    {
        ["SP"] = "de São Paulo",
        ["SC"] = "de Santa Catarina",
        ["PR"] = "do Paraná",
        ["RJ"] = "do Rio de Janeiro",
        ["RS"] = "do Rio Grande do Sul",
        ["BA"] = "da Bahia",
        ["PE"] = "de Pernambuco",
    };

    /// <summary>Uma exclusão que não toca o recorte novo, ou que o cobre inteiro, deixa de valer.</summary>
    private static ImportQuestion Kept(ImportQuestion question) => question with
    {
        Except = [.. question.Except.Where(gone =>
        {
            bool Apart(IReadOnlyList<string> own, IReadOnlyList<string> chosen) => own.Count > 0 && chosen.Count > 0 && !own.Any(chosen.Contains);
            bool Inside(IReadOnlyList<string> own, IReadOnlyList<string> chosen) => own.Count == 0 || (chosen.Count > 0 && chosen.All(own.Contains));
            var selection = question.Selection;
            return !Apart(gone.Codes, selection.Codes) && !Apart(gone.Countries, selection.Countries) && !Apart(gone.States, selection.States)
                && !(Inside(gone.Codes, selection.Codes) && Inside(gone.Countries, selection.Countries) && Inside(gone.States, selection.States));
        })],
    };

    /// <summary>"Sem a acetona da China": sai só a combinação, em qualquer tipo de conta.</summary>
    private (string Form, string Text, ImportQuestion Question) WithoutBoth()
    {
        var product = Pick(Products);
        var country = Pick(Countries);
        var state = Chance(25) ? Pick(States) : default;
        var name = ImportCatalog.ProductName(product.Code, product.Code);
        var gone = state.Code is null
            ? new Exclusion([product.Code], [country.Name], [], [], $"{name} ({country.Name})")
            : new Exclusion([product.Code], [], [state.Code], [], $"{name} ({state.Code})");
        var said = Say(Pick(Excepts), Pick(product.Names) + " " + (state.Code is null ? Pick("", "", "que veio ", "vinda ") + Pick(country.Of) : InState[state.Code]));
        var filters = Chance(40) && state.Code is null ? new Filters(new Selection { Period = Coverage, States = ["SP"] }, "", ["para São Paulo"]) : new Filters(new Selection { Period = Coverage }, "", []);
        var question = new ImportQuestion { Kind = QuestionKind.Total, Except = [gone], Selection = filters.Selection };
        var (form, asked) = Pick(
            ("quanto importamos {W}", question), ("qual o peso importado {W}", question with { Measure = Measure.Weight }), ("importações por país {W}", question with { Kind = QuestionKind.Ranking, By = Dimension.Country }),
            ("importações por produto {W}", question with { Kind = QuestionKind.Ranking, By = Dimension.Product }), ("quantos países venderam {W}", question with { Kind = QuestionKind.Count, By = Dimension.Country }),
            ("importações por mês {W}", question with { Kind = QuestionKind.Evolution }), ("importações por produto e por país {W}", question with { Kind = QuestionKind.Cross, By = Dimension.Product, Across = Dimension.Country, Rows = 10 }),
            ("variação mensal das importações {W}", question with { Kind = QuestionKind.Steps, By = Dimension.Month, Rows = 20, Chronological = true }));
        return Fill(form + ", " + said, filters, Period(3), asked) with { Form = "sem a combinação: " + form };
    }

    private (string Form, string Text, ImportQuestion Question) Latest()
    {
        var filters = Filter(product: 100);
        var form = Pick("quando foi a última importação {F}", "qual foi a última importação {F}", "quando foi a última vez que importamos {F}", "última compra {F}", "quando foi a última compra {F}", "em que mês foi a última importação {F}");
        return Fill(form, filters, (Coverage, ""), new ImportQuestion { Kind = QuestionKind.Latest, Selection = filters.Selection });
    }

    /// <summary>Duas origens lado a lado.</summary>
    private (string Form, string Text, ImportQuestion Question) Versus()
    {
        var one = Pick(Countries);
        var other = Pick(Countries.Where(country => country.Name != one.Name).ToArray());
        var (first, second) = (Pick(one.Of), Pick(other.Of));
        static string Bare(string of) => of[(of.IndexOf(' ', StringComparison.Ordinal) + 1)..];
        var filters = Filter(Dimension.Country, product: 100, cuts: false);
        var (measure, form) = Pick<(Measure, string)>(
            (Measure.Value, $"compare as importações {first} e {second} {{W}}"), (Measure.Value, $"compare as importações {first} com as {second} {{W}}"), (Measure.Value, $"{Bare(first)} x {Bare(second)} {{W}}"),
            (Measure.Value, $"{Bare(first)} ou {Bare(second)}, quem vendeu mais {{W}}"), (Measure.Price, $"compare o preço {{F}} {first} com o {second} {{T}}"), (Measure.Price, $"qual o preço {{F}} {first} e {second} {{T}}"),
            (Measure.Weight, $"compare o volume {{F}} {first} com o {second} {{T}}"), (Measure.Value, $"quem vendeu mais {{F}}, {Bare(first)} ou {Bare(second)}, {{T}}"));
        return Fill(form, filters, Period(), new ImportQuestion { Kind = QuestionKind.Ranking, By = Dimension.Country, Measure = measure, Rows = form.Contains(" ou ", StringComparison.Ordinal) ? 5 : 20, Selection = filters.Selection with { Countries = [one.Name, other.Name] } });
    }

    /// <summary>Base municipal: município e SH4, sempre em FOB.</summary>
    private (string Form, string Text, ImportQuestion Question) Cities()
    {
        var product = Pick(Products);
        var selection = new Selection { Period = Coverage, Base = ImportBase.Municipal, Codes = [product.Code[..4]] };
        var filters = new Filters(selection, Pick(product.Names), []);
        if (Chance(50))
        {
            var (said, city) = Pick(("Santos", "Santos - SP"), ("Itajaí", "Itajaí - SC"), ("Camaçari", "Camaçari - BA"), ("Ipojuca", "Ipojuca - PE"), ("Paranaguá", "Paranaguá - PR"), ("Rio Grande", "Rio Grande - RS"));
            var (amount, one) = Pick<(Measure, string)>((Measure.Value, $"quanto importou a cidade de {said} {{W}}"), (Measure.Value, $"quanto a cidade de {said} importou {{W}}"), (Measure.Weight, $"quantos quilos a cidade de {said} importou {{W}}"), (Measure.Value, $"importações do município de {said} {{W}}"));
            return Fill(one, filters, Period(), new ImportQuestion { Kind = QuestionKind.Total, Measure = amount, Selection = selection with { Places = [city] } });
        }

        var (measure, form) = Pick<(Measure, string)>(
            (Measure.Value, "qual cidade mais importou {W}"), (Measure.Value, "quais cidades mais importaram {W}"), (Measure.Value, "quais os principais municípios {W}"), (Measure.Weight, "volume importado por cidade {W}"), (Measure.Records, "qual cidade teve o maior número de importações {W}"));
        return Fill(form, filters, Period(), new ImportQuestion { Kind = QuestionKind.Ranking, By = Dimension.Place, Measure = measure, Selection = selection });
    }

    /// <summary>Por trimestre, semestre, continente ou região do Brasil.</summary>
    private (string Form, string Text, ImportQuestion Question) Parts()
    {
        var (by, one, many) = Pick((Dimension.Quarter, "trimestre", "trimestres"), (Dimension.Semester, "semestre", "semestres"), (Dimension.Continent, "continente", "continentes"), (Dimension.Region, "região", "regiões"));
        var timed = by is Dimension.Quarter or Dimension.Semester;
        var filters = Filter(by == Dimension.Continent ? Dimension.Country : by == Dimension.Region ? Dimension.State : null, product: 80, cuts: timed);
        var (range, said) = Period(by == Dimension.Quarter ? 3 : by == Dimension.Semester ? 6 : 1);
        if (timed && said.Length == 0)
        {
            range = new MonthRange(by == Dimension.Quarter ? new Month(2025, 10) : new Month(2024, 7), Coverage.End);
        }

        if (Chance(50))
        {
            var (measure, form) = Pick<(Measure, string)>(
                (Measure.Value, $"importações por {one} {{W}}"), (Measure.Value, $"quanto importamos por {one} {{W}}"), (Measure.Weight, $"volume importado por {one} {{W}}"), (Measure.Price, $"preço por {one} {{W}}"),
                (Measure.Records, $"número de importações por {one} {{W}}"), (Measure.Value, $"valor importado a cada {one} {{W}}".Replace("a cada", "por", StringComparison.Ordinal)));
            return Fill(form, filters, (range, said), new ImportQuestion { Kind = QuestionKind.Ranking, By = by, Measure = measure, Rows = timed ? 20 : 5, Chronological = timed, Selection = filters.Selection });
        }

        var least = Chance(30);
        var size = least ? "menor" : "maior";
        var (amount, names) = Pick(Additive);
        var name = Pick(names);
        var (what, text) = Pick<(Measure, string)>(
            (amount, $"qual {one} teve o {size} {name} {{W}}"), (Measure.Price, $"qual {one} teve o {size} preço {{W}}"),
            (Measure.Value, least ? $"qual {one} teve menos importações {{W}}" : $"qual {one} teve mais importações {{W}}"));
        return Fill(text, filters, (range, said), new ImportQuestion { Kind = QuestionKind.Ranking, By = by, Measure = what, Ascending = least, Selection = filters.Selection });
    }

    private (string Form, string Text, ImportQuestion Question) Yearly()
    {
        var filters = Filter(product: 90);
        if (Chance(50))
        {
            var (amount, listed) = Pick<(Measure, string)>((Measure.Value, "importações {F} por ano"), (Measure.Value, "quanto importamos {F} por ano"), (Measure.Weight, "volume importado {F} por ano"), (Measure.Price, "preço {F} por ano"), (Measure.Records, "número de importações {F} por ano"));
            return Fill(listed, filters, (Coverage, ""), new ImportQuestion { Kind = QuestionKind.Ranking, By = Dimension.Year, Measure = amount, Rows = 20, Chronological = true, Selection = filters.Selection });
        }

        var least = Chance(30);
        var size = least ? "menor" : "maior";
        var (measure, form) = Pick<(Measure, string)>(
            (Measure.Value, $"em qual ano {(least ? "menos" : "mais")} importamos {{F}}"), (Measure.Value, $"qual ano teve o {size} valor importado {{F}}"), (Measure.Weight, $"qual foi o ano com {size} volume {{F}}"), (Measure.Records, $"em que ano tivemos o {size} número de importações {{F}}"));
        return Fill(form, filters, (Coverage, ""), new ImportQuestion { Kind = QuestionKind.Ranking, By = Dimension.Year, Measure = measure, Ascending = least, Selection = filters.Selection });
    }

    /// <summary>Dois produtos somados, ou o preço de cada um.</summary>
    private (string Form, string Text, ImportQuestion Question) Several()
    {
        var one = Pick(Products);
        var other = Pick(Products.Where(product => product.Code != one.Code).ToArray());
        var filters = Filter(Dimension.Product);
        var said = $"de {Pick(one.Names)[2..]} e {Pick("de ", "")}{Pick(other.Names)[2..]}";
        var selection = filters.Selection with { Codes = [one.Code, other.Code] };
        if (Chance(35))
        {
            return Fill($"qual o preço {said} {{W}}", filters, Period(), new ImportQuestion { Kind = QuestionKind.Ranking, By = Dimension.Product, Measure = Measure.Price, Rows = 20, Selection = selection }) with { Form = "preço de dois produtos" };
        }

        var (measure, form) = Pick<(Measure, string)>((Measure.Value, "quanto importamos "), (Measure.Weight, "quantos quilos importamos "), (Measure.Records, "quantas importações "), (Measure.Value, "valor das importações "));
        return Fill(form + said + " {W}", filters, Period(), new ImportQuestion { Kind = QuestionKind.Total, Measure = measure, Selection = selection }) with { Form = form + "de dois produtos" };
    }

    private (string Form, string Text, ImportQuestion Question) Cheapest()
    {
        var product = Pick(Products);
        var filters = new Filters(new Selection { Period = Coverage, Codes = [product.Code] }, Pick(product.Names), []);
        var least = Chance(60);
        var end = filters.Product[0];
        var cheap = least ? $"barat{end}" : $"car{end}";
        var (by, form) = Pick<(Dimension, string)>(
            (Dimension.Country, $"onde {{P}} é mais {cheap} {{T}}"), (Dimension.Country, $"de onde vem {{P}} mais {cheap} {{T}}"), (Dimension.Country, $"qual país vendeu {{P}} mais {cheap} {{T}}"), (Dimension.Country, $"quem vende {{P}} mais {cheap} {{T}}"),
            (Dimension.Country, $"qual origem tem {{P}} mais {cheap} {{T}}"), (Dimension.Month, $"em qual mês {{P}} esteve mais {cheap} {{T}}"), (Dimension.Month, $"qual foi o {(least ? "menor" : "maior")} preço {{F}} {{T}}"),
            (Dimension.Month, $"qual mês teve o {(least ? "menor" : "maior")} preço {{F}} {{T}}"), (Dimension.Place, $"por qual porto {{P}} entra mais {cheap} {{T}}"));
        return Fill(form, filters, Period(by == Dimension.Month ? 3 : 1), new ImportQuestion { Kind = QuestionKind.Ranking, By = by, Measure = Measure.Price, Ascending = least, Selection = filters.Selection });
    }

    /// <summary>Jeito de conversa: pergunta de sim ou não, frase telegráfica e ordem trocada.</summary>
    private (string Form, string Text, ImportQuestion Question) Talk()
    {
        var product = Pick(Products);
        var name = Pick(product.Names);
        var (article, bare) = (name[..1], name[2..]);
        var country = Pick(Countries);
        var of = Pick(country.Of);
        var land = of[(of.IndexOf(' ', StringComparison.Ordinal) + 1)..];
        var ending = article == "a" ? "a" : "o";
        var (measure, from, form) = Pick<(Measure, bool, string)>(
            (Measure.Value, false, "teve importação de {p} {T}"), (Measure.Value, false, "importamos {p} {T}"), (Measure.Value, true, "importamos {p} {C} {T}"), (Measure.Value, true, "veio {p} {C} {T}"),
            (Measure.Value, false, "quanto de {p} foi importado {T}"), (Measure.Value, true, "quanto de {p} veio {C} {T}"), (Measure.Value, true, "quanto {C} veio de {p} {T}"), (Measure.Value, false, "{p} {T}"), (Measure.Value, true, "{p} {c} {T}"),
            (Measure.Price, false, "preço {p} {T}"), (Measure.Price, true, "preço {p} {c} {T}"), (Measure.Weight, false, "volume {p} {T}"), (Measure.Weight, false, "total em quilos de {p} {T}"), (Measure.Weight, false, "quanto importamos de {p} em kg {T}"),
            (Measure.Weight, false, "quanto importamos de {p} em toneladas {T}"), (Measure.Weight, true, "qual o peso total de {p} que veio {C} {T}"), (Measure.Price, false, "por quanto saiu {P} {T}"), (Measure.Price, false, "quanto estava {P} {T}"),
            (Measure.Price, false, "quanto pagamos no quilo d{P} {T}"), (Measure.Price, false, "quanto pagamos por quilo de {p} {T}"), (Measure.Price, false, "{P} custou quanto {T}"), (Measure.Value, true, "quanto compramos de {p} {C} {T}"),
            (Measure.Value, false, "quanto {P} movimentou {T}"), (Measure.Value, false, "foi importado quanto de {p} {T}"), (Measure.Records, false, "quantas vezes {P} foi importad{e} {T}"), (Measure.Records, false, "quantas entradas de {p} tivemos {T}"),
            (Measure.Records, true, "quantas importações {C} de {p} tiveram {T}"), (Measure.Price, true, "a que preço compramos {p} {C} {T}"), (Measure.Value, false, "qual o gasto com {p} {T}"), (Measure.Value, false, "quanto foi gasto com {p} {T}"));
        var period = Period();
        var text = form.Replace("{p}", bare, StringComparison.Ordinal).Replace("{P}", name, StringComparison.Ordinal).Replace("{C}", of, StringComparison.Ordinal).Replace("{c}", land, StringComparison.Ordinal)
            .Replace("{e}", ending, StringComparison.Ordinal).Replace("{T}", period.Said, StringComparison.Ordinal);
        var selection = new Selection { Period = period.Range, Codes = [product.Code], Countries = from ? [country.Name] : [] };
        return ("conversa: " + form, text, new ImportQuestion { Kind = QuestionKind.Total, Measure = measure, Selection = selection });
    }

    /// <summary>Um período contra o anterior, dito como referência.</summary>
    private (string Form, string Text, ImportQuestion Question) Against()
    {
        var filters = Filter(product: 90);
        var (measure, noun) = Pick<(Measure, string)>((Measure.Value, "importações"), (Measure.Weight, "volume importado"), (Measure.Value, "quanto importamos"), (Measure.Records, "número de importações"));
        var current = new MonthRange(new Month(2026, 1), Coverage.End);
        var (now, before, said) = Pick(
            (current, current.Shifted(-12), "este ano em relação ao ano passado"), (current, current.Shifted(-12), "em 2026 comparado com o ano passado"), (Year(2025), Year(2024), "em 2025 em relação ao ano anterior"),
            (Ending(1), Ending(1).Shifted(-1), "no último mês em relação ao mês anterior"), (Year(2025), Year(2024), "no ano passado contra 2024"), (Ending(1), Ending(1).Shifted(-12), "em setembro contra o mesmo mês do ano passado"));
        var (_, text, question) = Fill(noun + " {F} {T}", filters, (now, said), new ImportQuestion { Kind = QuestionKind.Comparison, Measure = measure, Baseline = before, Selection = filters.Selection });
        return ("referência: " + said, text, question);
    }

    private (string Form, string Text, ImportQuestion Question) Total()
    {
        var (measure, form) = Pick<(Measure, string)>(
            (Measure.Value, "quanto importamos {W}"), (Measure.Value, "quanto foi importado {W}"), (Measure.Value, "qual o valor importado {W}"), (Measure.Value, "qual foi o total importado {W}"),
            (Measure.Value, "total de importações {W}"), (Measure.Value, "valor das importações {W}"), (Measure.Value, "quanto o Brasil importou {W}"), (Measure.Value, "quanto compramos {W}"),
            (Measure.Value, "quanto gastamos com importações {W}"), (Measure.Value, "quanto foi a importação {W}"), (Measure.Value, "qual o valor total das compras {W}"), (Measure.Value, "quanto entrou {W}"),
            (Measure.Value, "quanto chegou {W}"), (Measure.Value, "importações {W}"), (Measure.Value, "qual foi o valor total das importações {W}"), (Measure.Value, "{T}, quanto importamos {F}"),
            (Measure.Weight, "quantos quilos importamos {W}"), (Measure.Weight, "quantas toneladas foram importadas {W}"), (Measure.Weight, "qual o peso importado {W}"), (Measure.Weight, "qual foi o volume importado {W}"),
            (Measure.Weight, "quantidade importada {W}"), (Measure.Weight, "peso total das importações {W}"), (Measure.Weight, "quantos kg entraram {W}"), (Measure.Weight, "quantas toneladas chegaram {W}"),
            (Measure.Records, "quantas importações foram feitas {W}"), (Measure.Records, "qual o número de importações {W}"), (Measure.Records, "quantas vezes importamos {W}"), (Measure.Records, "quantas compras tivemos {W}"),
            (Measure.Records, "qual foi o número total de compras {W}"), (Measure.Records, "quantos registros {W}"), (Measure.Records, "qual a quantidade de importações {W}"), (Measure.Records, "quantas cargas chegaram {W}"),
            (Measure.Freight, "quanto foi o frete {W}"), (Measure.Freight, "quanto pagamos de frete {W}"), (Measure.Freight, "qual o valor do frete {W}"), (Measure.Insurance, "qual o valor do seguro {W}"), (Measure.Fob, "qual o valor FOB {W}"));
        var filters = Filter();
        return Fill(form, filters, Period(), new ImportQuestion { Kind = QuestionKind.Total, Measure = measure, Selection = filters.Selection });
    }

    private (string Form, string Text, ImportQuestion Question) Price()
    {
        var (measure, form) = Pick<(Measure, string)>(
            (Measure.Price, "quanto custa {P} {R}"), (Measure.Price, "quanto custou {P} {R}"), (Measure.Price, "qual o preço {W}"), (Measure.Price, "qual foi o preço médio {W}"), (Measure.Price, "preço {W}"),
            (Measure.Price, "qual o preço por kg {W}"), (Measure.Price, "quanto custou o quilo {W}"), (Measure.Price, "valor por quilo {W}"), (Measure.Price, "a quanto estava o preço {W}"), (Measure.Price, "qual o custo {W}"),
            (Measure.FobPrice, "preço FOB {W}"), (Measure.FreightPrice, "qual o frete por kg {W}"));
        var filters = Filter(product: 100);
        return Fill(form, filters, Period(), new ImportQuestion { Kind = QuestionKind.Total, Measure = measure, Selection = filters.Selection });
    }

    private (string Form, string Text, ImportQuestion Question) Ranking()
    {
        var list = Pick(Lists);
        var (which, a) = list.Feminine ? ("a", "a") : ("o", "o");
        if (Chance(15))
        {
            var months = Filter();
            var (noun, nouns) = Pick(Additive);
            return Fill(Pick("qual mês teve o maior ", "em qual mês tivemos o maior ", "qual foi o mês com maior ") + Pick(nouns) + " {W}", months, Period(minimum: 3),
                new ImportQuestion { Kind = QuestionKind.Ranking, By = Dimension.Month, Measure = noun, Selection = months.Selection });
        }

        var filters = Filter(list.Dimension);
        var least = Chance(20);
        var rows = Chance(30) ? _random.Next(2, 13) : 5;
        var (measure, names) = Pick(Additive);
        var name = Pick(names);
        var size = least ? "menor" : "maior";
        string form;
        switch (_random.Next(7))
        {
            case 0:
                form = $"qual {list.One} teve {which} {size} {name} {{W}}".Replace("teve a", "teve o", StringComparison.Ordinal);
                rows = 5;
                break;
            case 1:
                form = $"{name} por {list.One} {{W}}";
                (least, rows) = (false, 5);
                break;
            case 2:
                form = $"quais {a}s {list.Many} com {size} {name} {{W}}";
                rows = 5;
                break;
            case 3:
                form = rows == 5 ? $"quais {(list.Feminine ? "as" : "os")} principais {list.Many} {{W}}" : $"quais {(list.Feminine ? "as" : "os")} {rows} maiores {list.Many} {{W}}";
                (measure, least) = (Measure.Value, false);
                break;
            case 4:
                form = rows == 5 ? $"ranking de {list.Many} {{W}}" : $"top {rows} {list.Many} {{W}}";
                (measure, least) = (Measure.Value, false);
                break;
            case 5 when list.Dimension == Dimension.Country:
                (measure, form) = Pick<(Measure, string)>(
                    (Measure.Value, "de onde mais importamos {W}"), (Measure.Value, "de qual país mais compramos {W}"), (Measure.Value, "qual país mais vendeu {W}"), (Measure.Value, "qual o maior fornecedor {W}"),
                    (Measure.Records, "qual foi o país de onde vieram o maior número de importações {W}"), (Measure.Value, "quem mais vendeu para o Brasil {W}"), (Measure.Value, "de onde vieram as importações {W}"));
                (least, rows) = (false, 5);
                break;
            case 5 when list.Dimension == Dimension.Product && filters.Selection.Codes.Count == 0:
                (measure, form) = Pick<(Measure, string)>(
                    (Measure.Value, "o que mais importamos {W}"), (Measure.Value, "qual o produto mais importado {W}"), (Measure.Value, "quais produtos mais importamos {W}"), (Measure.Value, "o que mais compramos {W}"),
                    (Measure.Records, "quais as importações mais realizadas {W}"));
                (least, rows) = (false, 5);
                break;
            case 5 when list.Dimension == Dimension.State:
                form = Pick("qual estado mais importou {W}", "quais estados mais compraram {W}", "para onde vai a importação {W}");
                (measure, least, rows) = (Measure.Value, false, 5);
                break;
            case 5:
                form = Pick("por onde mais entra importação {W}", "qual porto recebeu mais importações {W}", "por qual porto mais importamos {W}");
                (measure, least, rows) = (Measure.Value, false, 5);
                break;
            default:
                (measure, form) = (Measure.Price, Pick($"qual {list.One} tem o {size} preço {{W}}", $"preço médio por {list.One} {{W}}"));
                (least, rows) = (least && !form.StartsWith("preço", StringComparison.Ordinal), 5);
                break;
        }

        // Preço de vários produtos juntos existe, mas ninguém pergunta assim; lista de produtos dispensa o filtro.
        return Fill(form, filters, Period(), new ImportQuestion { Kind = QuestionKind.Ranking, By = list.Dimension, Measure = measure, Ascending = least, Rows = rows, Selection = filters.Selection });
    }

    private (string Form, string Text, ImportQuestion Question) Records()
    {
        var least = Chance(20);
        var size = least ? "menor" : "maior";
        var rows = Chance(25) ? _random.Next(2, 11) : 5;
        var (measure, form) = rows != 5
            ? (Measure.Value, $"quais as {rows} {size}es {Pick("compras", "importações")} {{W}}")
            : Pick<(Measure, string)>(
                (Measure.Value, $"qual foi a {size} compra {{W}}"), (Measure.Value, $"quanto foi a {size} compra {{W}}"), (Measure.Value, $"qual a {size} importação {{W}}"), (Measure.Value, $"quanto foi a {size} importação {{W}}"),
                (Measure.Value, $"qual o valor da {size} compra {{W}}"), (Measure.Weight, $"qual o peso da {size} carga {{W}}"), (Measure.Value, $"quais foram as {size}es importações {{W}}"), (Measure.Value, $"de onde veio a {size} compra {{W}}"));
        var filters = Filter();
        return Fill(form, filters, Period(), new ImportQuestion { Kind = QuestionKind.Records, Measure = measure, Ascending = least, Rows = rows, Selection = filters.Selection });
    }

    private (string Form, string Text, ImportQuestion Question) Counting()
    {
        var list = Pick(Lists);
        var filters = Filter(list.Dimension);
        var form = list.Dimension switch
        {
            Dimension.Country => Pick("quantos países venderam {W}", "de quantos países importamos {W}", "qual o número de países que venderam {W}", "quantas origens tivemos {W}"),
            Dimension.Product => Pick("quantos produtos importamos {W}", "quantos produtos diferentes vieram {W}", "qual o número de produtos importados {W}"),
            Dimension.State => Pick("quantos estados importaram {W}", "quantos estados compraram {W}"),
            _ => Pick("quantos portos receberam importações {W}", "por quantos portos importamos {W}"),
        };
        return Fill(form, filters, Period(), new ImportQuestion { Kind = QuestionKind.Count, By = list.Dimension, Selection = filters.Selection });
    }

    private (string Form, string Text, ImportQuestion Question) Evolution()
    {
        var filters = Filter(product: 80);
        if (Chance(25))
        {
            var (average, text) = Pick<(Measure, string)>(
                (Measure.Value, "qual a média mensal de importação {W}"), (Measure.Value, "quanto importamos em média por mês {W}"), (Measure.Weight, "quantos quilos importamos em média por mês {W}"), (Measure.Records, "número médio de importações por mês {W}"));
            return Fill(text, filters, Period(minimum: 3), new ImportQuestion { Kind = QuestionKind.Average, Measure = average, Selection = filters.Selection });
        }

        var (measure, form) = Pick<(Measure, string)>(
            (Measure.Value, "importações por mês {W}"), (Measure.Value, "quanto importamos por mês {W}"), (Measure.Value, "evolução das importações {W}"), (Measure.Value, "importações mês a mês {W}"), (Measure.Value, "gráfico das importações {W}"),
            (Measure.Value, "histórico de importação {W}"), (Measure.Weight, "volume importado por mês {W}"), (Measure.Weight, "evolução do peso {W}"), (Measure.Records, "número de importações por mês {W}"), (Measure.Records, "evolução do número de importações {W}"),
            (Measure.Price, "evolução do preço {W}"), (Measure.Price, "preço mês a mês {W}"), (Measure.Price, "histórico de preços {W}"), (Measure.Price, "gráfico do preço {W}"), (Measure.Freight, "evolução do frete {W}"));
        return Fill(form, filters, Period(minimum: 3), new ImportQuestion { Kind = QuestionKind.Evolution, Measure = measure, Selection = filters.Selection });
    }

    private (string Form, string Text, ImportQuestion Question) Share()
    {
        var country = Pick(Countries);
        var filters = Filter(Dimension.Country, cuts: false);
        var of = Pick(country.Of);
        var the = (of[..2] == "de" ? "" : of[1..of.IndexOf(' ', StringComparison.Ordinal)] + " ") + of[(of.IndexOf(' ', StringComparison.Ordinal) + 1)..];
        var form = Pick($"qual a participação {of} {{W}}", $"quanto {the} representa nas importações {{W}}", $"qual o percentual {of} nas importações {{W}}", $"que porcentagem das importações vem {of} {{W}}", $"qual a fatia {of} {{W}}");
        return Fill(form, filters, Period(), new ImportQuestion { Kind = QuestionKind.Share, Selection = filters.Selection with { Countries = [country.Name] } });
    }

    private (string Form, string Text, ImportQuestion Question) Comparison()
    {
        var filters = Filter();
        var (measure, noun) = Pick<(Measure, string)>((Measure.Value, "as importações"), (Measure.Value, "o valor importado"), (Measure.Weight, "o volume importado"), (Measure.Weight, "o peso"), (Measure.Records, "o número de importações"));
        if (filters.Selection.Codes.Count == 1 && Chance(35))
        {
            (measure, noun) = (Measure.Price, "o preço");
        }

        var (before, now, older, newer) = Pair();
        if (Chance(50))
        {
            (older, newer) = (newer, older);
        }

        var form = Pick("compare " + noun + " {F} em {A} com {B}", "compare " + noun + " {F} em {A} e {B}", "diferença entre {A} e {B} n" + noun + " {F}", noun[(noun.IndexOf(' ', StringComparison.Ordinal) + 1)..] + " {F} em {A} contra {B}",
            noun[(noun.IndexOf(' ', StringComparison.Ordinal) + 1)..] + " {F} {A} x {B}", "comparar {A} com {B} {F} em " + noun[(noun.IndexOf(' ', StringComparison.Ordinal) + 1)..]);
        var kind = form;
        form = form.Replace("{A}", older, StringComparison.Ordinal).Replace("{B}", newer, StringComparison.Ordinal);
        var (_, text, question) = Fill(form, filters, (now, ""), new ImportQuestion { Kind = QuestionKind.Comparison, Measure = measure, Baseline = before, Selection = filters.Selection });
        return (kind, text, question);
    }

    private (string Form, string Text, ImportQuestion Question) Growth()
    {
        var year = _random.Next(2024, 2027);
        var period = new MonthRange(new Month(year, 1), year == 2026 ? Coverage.End : new Month(year, 12));
        (MonthRange, string) said = (period, year == 2026 ? Pick("em 2026", "este ano", "neste ano") : year == 2025 ? Pick("em 2025", "no ano passado", "no ano de 2025") : "em 2024");
        if (Chance(40))
        {
            var list = Pick(Lists);
            var some = Filter(list.Dimension);
            var falls = Chance(50);
            var (amount, form) = Pick<(Measure, string)>(
                (Measure.Value, falls ? $"quais {list.Many} mais caíram {{W}}" : $"quais {list.Many} mais cresceram {{W}}"), (Measure.Value, falls ? $"qual {list.One} teve a maior queda {{W}}" : $"qual {list.One} teve o maior crescimento {{W}}"),
                (Measure.Weight, falls ? $"quais {list.Many} mais caíram em volume {{W}}" : $"quais {list.Many} mais cresceram em volume {{W}}"));
            return Fill(form, some, said, new ImportQuestion { Kind = QuestionKind.Comparison, By = list.Dimension, Measure = amount, Ascending = falls, Baseline = period.Shifted(-12), Selection = some.Selection });
        }

        var declines = Chance(50);
        var filters = Filter(product: 100);
        var (measure, text) = Pick<(Measure, string)>(
            (Measure.Value, declines ? "as importações caíram {W}" : "as importações cresceram {W}"), (Measure.Value, declines ? "quanto caiu a importação {W}" : "quanto cresceu a importação {W}"), (Measure.Price, declines ? "o preço caiu {W}" : "o preço subiu {W}"),
            (Measure.Price, declines ? "quanto caiu o preço {W}" : "quanto aumentou o preço {W}"), (Measure.Weight, declines ? "o volume importado diminuiu {W}" : "o volume importado aumentou {W}"), (Measure.Records, declines ? "o número de importações caiu {W}" : "o número de importações aumentou {W}"));
        return Fill(text, filters, said, new ImportQuestion { Kind = QuestionKind.Comparison, Measure = measure, Ascending = declines, Baseline = period.Shifted(-12), Selection = filters.Selection });
    }

    private RandomQuestion? Continue(ImportQuestion previous)
    {
        if (previous.Kind is not (QuestionKind.Total or QuestionKind.Ranking or QuestionKind.Records or QuestionKind.Share))
        {
            return null;
        }

        var selection = previous.Selection;
        for (var attempt = 0; attempt < 8; attempt++)
        {
            switch (_random.Next(6))
            {
                case 0:
                case 1:
                    var (period, said) = Period();
                    if (said.Length > 0 && (period.Count > 2 || previous.By != Dimension.Month))
                    {
                        return Next(Pick("e {0}?", "e {0}", "agora {0}", "tá, e {0}?", "ok, e {0}?", "mas e {0}?", "certo, e {0}?", "e como foi {0}?", "beleza, e {0}?"), said, previous with { Selection = selection with { Period = period } }, "período");
                    }

                    break;
                case 2 when previous.By != Dimension.Product:
                    var product = Pick(Products);
                    var name = Pick(product.Names)[2..];
                    return Next(Pick("agora só de {0}", "e de {0}?", "só {0}", "e {0}?", "ok, e de {0}?", "e quanto a {0}?", "agora com {0}", "agora me mostra só de {0}", "quero só de {0}", "troca para {0}", "e no caso de {0}?"), name, previous with { Selection = selection with { Codes = [selection.Base == ImportBase.Municipal ? product.Code[..4] : product.Code] } }, "produto");
                case 3 when previous.By is not (Dimension.Country or Dimension.Continent):
                    var country = Pick(Countries);
                    return Next(Pick("e {0}?", "só {0}", "agora só {0}", "tá, e {0}?", "e só {0}?", "quero só {0}", "mas e {0}?", "agora me mostra só {0}", "e no caso {0}?"), Pick(country.Of), previous with { Cuts = Uncut(previous, Dimension.Country), Selection = selection with { Countries = [country.Name] } }, "origem");
                case 5 when selection.Countries.Count == 0 && previous.Kind != QuestionKind.Share && Chance(50):
                    var gone = Pick(Countries);
                    var of_ = Pick(gone.Of);
                    return Next(Pick("e sem {0}?", "sem {0}", "e tirando {0}?", "agora sem {0}", "e fora {0}?", "exceto {0}", "tira {0}", "ok, e sem {0}?"), of_.StartsWith("de ", StringComparison.Ordinal) ? of_[3..] : of_[1..],
                        previous with { Cuts = new Dictionary<Dimension, Cut>(previous.Cuts) { [Dimension.Country] = new Cut([], [gone.Name]) }, Selection = selection with { Countries = [.. Countries.Select(item => item.Name).Where(item => item != gone.Name)] } }, "exclusão");
                case 4 when previous.Kind == QuestionKind.Total || (previous.Kind == QuestionKind.Ranking && previous.Rows == 5):
                    var list = Pick(Lists);
                    if (list.Dimension != previous.By && Cleared(selection, list.Dimension).HasFilters == selection.HasFilters && Same(Cleared(selection, list.Dimension), selection))
                    {
                        return Next(Pick("e por {0}?", "por {0}", "agora por {0}"), list.One, previous with { Kind = QuestionKind.Ranking, By = list.Dimension, Rows = previous.Also.Count > 0 && previous.Kind == QuestionKind.Total ? 10 : previous.Rows }, "lista");
                    }

                    break;
                case 5 when previous.Kind is QuestionKind.Total or QuestionKind.Ranking && !(previous.Also.Count > 0 && previous.By == Dimension.Month):
                    var (measure, words) = Pick<(Measure, string)>((Measure.Weight, "em quilos"), (Measure.Weight, "em volume"), (Measure.Records, "em número de importações"), (Measure.Value, "em valor"), (Measure.Weight, "o peso"), selection.Base == ImportBase.Municipal ? (Measure.Weight, "em peso") : (Measure.Freight, "o frete"));
                    return Next(Pick("e {0}?", "agora {0}"), words, previous with { Measure = measure, Also = [] }, "medida");
            }
        }

        return null;
    }

    private static RandomQuestion Next(string form, string said, ImportQuestion question, string kind) =>
        new(string.Format(System.Globalization.CultureInfo.InvariantCulture, form, said), Kept(question), $"continuação ({kind}): {form}", Follows: true);

    private static Dictionary<Dimension, Cut> Uncut(ImportQuestion question, Dimension dimension) => question.Cuts.Where(pair => pair.Key != dimension).ToDictionary();

    private static bool Same(Selection left, Selection right) =>
        left.Codes.Count == right.Codes.Count && left.Countries.Count == right.Countries.Count && left.States.Count == right.States.Count && left.Places.Count == right.Places.Count;

    private static Selection Cleared(Selection selection, Dimension dimension) => dimension switch
    {
        Dimension.Country => selection with { Countries = [] },
        Dimension.Product => selection with { Codes = [] },
        Dimension.State => selection with { States = [] },
        Dimension.Place => selection with { Places = [] },
        _ => selection,
    };

    private sealed record Filters(Selection Selection, string Product, IReadOnlyList<string> Others)
    {
        public Dictionary<Dimension, Cut> Cuts { get; init; } = [];
    }

    /// <summary>Um filtro de região ou uma exclusão, que também cabem em uma lista por país: "qual o maior país sem a China".</summary>
    private Filters Cutting(Filters filters, bool country, bool state)
    {
        var selection = filters.Selection;
        var others = filters.Others.ToList();
        var cuts = new Dictionary<Dimension, Cut>();
        static string The(string of) => of.Split(' ', 2) is ["de", var bare] ? bare : of[1..];
        if (country && Chance(55))
        {
            var area = Pick(World);
            var chosen = Pick(Countries);
            var second = Pick(Countries.Where(item => item.Name != chosen.Name).ToArray());
            var except = Pick(Excepts);
            var all = Countries.Select(item => item.Name).ToArray();
            switch (_random.Next(5))
            {
                case 0:
                case 1:
                    others.Add(Pick(area.Of));
                    (selection, cuts[Dimension.Country]) = (selection with { Countries = area.Members }, new Cut([area.Name], []));
                    break;
                case 2:
                    others.Add(string.Format(System.Globalization.CultureInfo.InvariantCulture, except, The(Pick(chosen.Of))));
                    (selection, cuts[Dimension.Country]) = (selection with { Countries = [.. all.Where(name => name != chosen.Name)] }, new Cut([], [chosen.Name]));
                    break;
                case 3:
                    others.Add(Pick("sem {0} e {1}", "tirando {0} e {1}", "exceto {0} e {1}", "sem {0} nem {1}").Replace("{0}", The(Pick(chosen.Of)), StringComparison.Ordinal).Replace("{1}", The(Pick(second.Of)), StringComparison.Ordinal));
                    (selection, cuts[Dimension.Country]) = (selection with { Countries = [.. all.Where(name => name != chosen.Name && name != second.Name)] }, new Cut([], [chosen.Name, second.Name]));
                    break;
                default:
                    others.Add(Pick("que não veio ", "que não vieram ", "fora ", "sem as ") + Pick(area.Of));
                    (selection, cuts[Dimension.Country]) = (selection with { Countries = [.. all.Except(area.Members)] }, new Cut([], [area.Name]));
                    break;
            }
        }

        if (state && selection.Places.Count == 0 && Chance(cuts.Count == 0 ? 60 : 15))
        {
            var area = Pick(Nation);
            others.Add(Pick(area.To));
            (selection, cuts[Dimension.State]) = (selection with { States = area.Members }, new Cut([area.Name], []));
        }

        return filters with { Selection = selection, Others = others, Cuts = cuts };
    }

    private Filters Filter(Dimension? without = null, int product = 65, bool cuts = true)
    {
        var plain = Plain(without, product);
        return cuts && Chance(18) ? Cutting(plain, plain.Selection.Countries.Count == 0, plain.Selection.States.Count == 0) : plain;
    }

    private Filters Plain(Dimension? without, int product)
    {
        var selection = new Selection { Period = Coverage };
        var name = "";
        List<string> others = [];
        if (without != Dimension.Product && Chance(product))
        {
            var chosen = Pick(Products);
            (name, selection) = (Pick(chosen.Names), selection with { Codes = [chosen.Code] });
        }

        if (without != Dimension.Country && Chance(35))
        {
            var chosen = Pick(Countries);
            var of = Pick(chosen.Of);
            others.Add(Pick("", "", "vindo ", "que veio ", "importado ") + of);
            selection = selection with { Countries = [chosen.Name] };
        }

        if (without != Dimension.Place && Chance(18))
        {
            var chosen = Pick(Places);
            others.Add(Pick(chosen.By));
            selection = selection with { Places = [chosen.Name] };
        }
        else if (without != Dimension.State && Chance(18))
        {
            var chosen = Pick(States);
            others.Add(Pick(chosen.To));
            selection = selection with { States = [chosen.Code] };
        }

        return new Filters(selection, name, others);
    }

    /// <summary>{W}: tudo, em qualquer ordem; {F}: sem o período; {T}: só o período; {P}: o produto com artigo; {R}: o resto.</summary>
    private (string Form, string Text, ImportQuestion Question) Fill(string form, Filters filters, (MonthRange Range, string Said) period, ImportQuestion question)
    {
        List<string> parts = filters.Product.Length > 0 ? [Chance(50) ? "de " + filters.Product[2..] : "d" + filters.Product] : [];
        var rest = filters.Others.ToArray();
        _random.Shuffle(rest);
        var text = form.Replace("{F}", string.Join(' ', parts.Concat(rest)), StringComparison.Ordinal).Replace("{T}", period.Said, StringComparison.Ordinal);
        var all = parts.Concat(rest).ToList();
        all.Insert(_random.Next(all.Count + 1), period.Said);
        var others = rest.ToList();
        others.Insert(_random.Next(others.Count + 1), period.Said);
        if (text.Contains("{W}", StringComparison.Ordinal) && period.Said.Length > 0 && !period.Said.StartsWith('d') && Chance(12))
        {
            // "Em 2025, quanto importamos de acetona?"
            all.Remove(period.Said);
            (text, form) = ($"{period.Said}, {text}", "período antes: " + form);
        }

        text = text.Replace("{W}", string.Join(' ', all), StringComparison.Ordinal).Replace("{P}", filters.Product, StringComparison.Ordinal).Replace("{R}", string.Join(' ', others), StringComparison.Ordinal);
        return (form, text, (question with { Cuts = filters.Cuts, Selection = question.Selection with { Period = period.Range } }).Validated());
    }

    private (MonthRange Range, string Said) Period(int minimum = 1)
    {
        while (true)
        {
            var (range, said) = Said();
            if (range.Count >= minimum && Coverage.Contains(range))
            {
                return (range, said);
            }
        }
    }

    private (MonthRange Range, string Said) Said()
    {
        var year = _random.Next(2023, 2026);
        var month = _random.Next(1, 13);
        var last = month + _random.Next(1, 6);
        switch (_random.Next(16))
        {
            case 0:
            case 1:
                return (Ending(12), "");
            case 2:
            case 3:
                return (Year(year), Pick($"em {year}", $"no ano de {year}", $"durante {year}", $"em todo o ano de {year}", $"de {year}"));
            case 4:
                return (new MonthRange(new Month(2026, 1), Coverage.End), Pick("em 2026", "este ano", "neste ano", "esse ano", "no ano de 2026"));
            case 5:
                return (Year(2025), Pick("no ano passado", "ano passado", "do ano passado"));
            case 6:
                var recent = new Month(month <= Coverage.End.Number ? 2026 : 2025, month);
                return (new MonthRange(recent, recent), Pick($"em {Months[month - 1]}", $"no mês de {Months[month - 1]}"));
            case 7:
            case 8:
                var single = new Month(year, month);
                return (new MonthRange(single, single), Pick($"em {Months[month - 1]} de {year}", $"no mês de {Months[month - 1]} de {year}", $"em {Months[month - 1][..3]}/{year % 100}", $"em {month:00}/{year}", $"em {Months[month - 1]} do ano de {year}"));
            case 9:
                return (Ending(1), Pick("no último mês", "no mês mais recente"));
            case 10:
                var count = Pick(2, 3, 4, 6, 8, 10, 12, 18, 24);
                return (Ending(count), Pick($"nos últimos {count} meses", $"dos últimos {count} meses"));
            case 11:
                return Pick((Ending(3), "no último trimestre"), (Ending(6), "no último semestre"), (Ending(24), "nos últimos 2 anos"), (Ending(24), "nos últimos dois anos"));
            case 12:
                var half = _random.Next(2);
                return (new MonthRange(new Month(year, (half * 6) + 1), new Month(year, (half * 6) + 6)), Pick($"no {Ordinals[half]} semestre de {year}", $"no {half + 1}º semestre de {year}"));
            case 13:
                var quarter = _random.Next(4);
                return (new MonthRange(new Month(year, (quarter * 3) + 1), new Month(year, (quarter * 3) + 3)), Pick($"no {Ordinals[quarter]} trimestre de {year}", $"no {quarter + 1}º trimestre de {year}", $"no {quarter + 1}T{year % 100}"));
            case 14 when last <= 12:
                return (new MonthRange(new Month(year, month), new Month(year, last)), Pick($"de {Months[month - 1]} a {Months[last - 1]} de {year}", $"entre {Months[month - 1]} e {Months[last - 1]} de {year}", $"de {Months[month - 1]} até {Months[last - 1]} de {year}"));
            case 15:
                return Pick((new MonthRange(new Month(year, 1), Coverage.End), $"desde {year}"), (new MonthRange(new Month(year, month), Coverage.End), $"desde {Months[month - 1]} de {year}"), (new MonthRange(new Month(2023, 1), new Month(2025, 12)), "de 2023 a 2025"));
            default:
                return (Ending(12), "");
        }
    }

    private (MonthRange Before, MonthRange Now, string Older, string Newer) Pair()
    {
        var month = _random.Next(1, 13);
        var year = _random.Next(2023, 2025);
        switch (_random.Next(6))
        {
            case 4:
                var part = _random.Next(3);
                return (Quarter(year, part), Quarter(year, part + 1), $"o {Ordinals[part]} trimestre de {year}", $"o {Ordinals[part + 1]} trimestre de {year}");
            case 5:
                var same = _random.Next(4);
                return (Quarter(year, same), Quarter(year + 1, same), $"o {same + 1}º trimestre de {year}", $"o {same + 1}º trimestre de {year + 1}");
            case 0:
                return (Year(year), Year(year + 1), $"{year}", $"{year + 1}");
            case 1:
                return (new MonthRange(new Month(2025, 1), new Month(2025, 9)), new MonthRange(new Month(2026, 1), Coverage.End), "2025", "2026");
            case 2:
                var (first, second) = (new Month(year, month), new Month(year + 1, month));
                return (new MonthRange(first, first), new MonthRange(second, second), $"{Months[month - 1]} de {year}", $"{Months[month - 1]} de {year + 1}");
            default:
                var next = month % 12 == 0 ? new Month(year + 1, 1) : new Month(year, month + 1);
                return (new MonthRange(new Month(year, month), new Month(year, month)), new MonthRange(next, next), $"{Months[month - 1]} de {year}", $"{Months[next.Number - 1]} de {next.Year}");
        }
    }

    private static MonthRange Quarter(int year, int part) => new(new Month(year, (part * 3) + 1), new Month(year, (part * 3) + 3));

    private static MonthRange Year(int year) => new(new Month(year, 1), new Month(year, 12));

    private static MonthRange Ending(int months) => new(Coverage.End.Add(1 - months), Coverage.End);

    private bool Chance(int percent) => _random.Next(100) < percent;

    private T Pick<T>(params ReadOnlySpan<T> options) => options[_random.Next(options.Length)];
}
