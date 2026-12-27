namespace LIARTE.Modules.Assistant.Domain;

/// <summary>
/// Jeitos de dizer um país. O nome sempre vem da base; aqui estão só os outros modos de chamá-lo:
/// "Kuwait" para "Coveite (Kuweit)", "República Tcheca" para "Tcheca, República", "chinesa" para "China".
/// </summary>
internal static class CountryNames
{
    /// <summary>Nomes do mesmo país. Basta a base usar um deles para os outros valerem.</summary>
    private static readonly string[][] Same = [.. new[]
    {
        "Coveite; Kuweit; Kuwait", "Barein; Bahrein; Bahrain; Barém", "Catar; Qatar", "Singapura; Cingapura", "Mianmar; Myanmar; Birmânia", "Vietnã; Vietnam; Vietname", "Tailândia; Thailândia", "Laos; República Democrática Popular do Laos",
        "Belarus; Bielorrússia; Belarússia", "Moldávia; Moldova", "Tcheca, República; Tchéquia; República Checa; Chéquia", "Eslováquia; República Eslovaca", "Rússia; Federação da Rússia; Federação Russa", "Macedônia; Macedônia do Norte", "Bósnia-Herzegovina; Bósnia e Herzegovina; Bósnia",
        "Suazilândia; Essuatíni; Eswatini", "Seicheles; Seychelles", "Maurício; Ilhas Maurício; Mauritius", "Congo, República Democrática; Congo, República Democrática do; Zaire; RDC", "Zimbábue; Zimbabwe", "Quênia; Kenya", "Botsuana; Botswana", "Malavi; Malawi", "Guiné-Bissau; Guiné Bissau",
        "Cayman, Ilhas; Caimã, Ilhas", "Saint Kitts e Nevis; São Cristóvão e Névis; São Cristóvão e Neves", "São Pedro e Miquelon; São Pedro e Miquelão", "Curaçao; Curaçau", "Trinidad e Tobago; Trinidad; Trindade e Tobago", "Virgens, Ilhas (Americanas); Ilhas Virgens Americanas", "Virgens, Ilhas (Britânicas); Ilhas Virgens Britânicas",
        "Falkland; Malvinas; Ilhas Malvinas; Ilhas Falkland", "Faroe, Ilhas; Feroe, Ilhas; Faroé, Ilhas; Féroe", "Canal, Ilhas do; Guernsey", "Bahamas; Ilhas Bahamas", "Azerbaijão; Azerbaidjão", "Quirguistão; Quirguiz; Quirguízia", "Turcomenistão; Turquemenistão", "Uzbequistão; Usbequistão", "Cazaquistão; Casaquistão",
        "Coreia do Sul; Coreia; República da Coreia", "Coreia do Norte; República Popular Democrática da Coreia", "Emirados Árabes Unidos; Emirados Árabes; Emirados; EAU", "Irã; Irão", "Iêmen; Iémen", "Omã; Oman", "Reino Unido; Grã-Bretanha", "Holanda; Países Baixos; Neerlândia", "Taiwan; Formosa", "Vaticano; Cidade do Vaticano",
        "Hong Kong; Hongkong", "Bonaire, Saint Eustatius e Saba; Bonaire", "Pacífico, Ilhas do (EUA); Ilhas do Pacífico", "Timor Leste; Timor", "Papua Nova Guiné; Papua", "Estados Unidos; Estados Unidos da América; EUA; Estados Unidos América", "China; República Popular da China", "Venezuela; República Bolivariana da Venezuela",
    }.Select(line => line.Split("; "))];

    /// <summary>Adjetivos de quem mais aparece no comércio: "acetona chinesa", "produtos alemães".</summary>
    private static readonly Dictionary<string, string> Adjectives = new(StringComparer.Ordinal)
    {
        ["China"] = "chines chinesa chineses chinesas",
        ["Estados Unidos"] = "americano americana americanos americanas norte-americano norte-americana norte-americanos norte-americanas estadunidense estadunidenses",
        ["Alemanha"] = "alemao alema alemaes alemas",
        ["Coreia do Sul"] = "coreano coreana coreanos coreanas",
        ["Índia"] = "indiano indiana indianos indianas",
        ["Holanda"] = "holandes holandesa holandeses holandesas",
        ["Bélgica"] = "belga belgas",
        ["Taiwan"] = "taiwanes taiwanesa taiwaneses taiwanesas",
        ["Arábia Saudita"] = "saudita sauditas",
        ["Japão"] = "japones japonesa japoneses japonesas",
        ["França"] = "frances francesa franceses francesas",
        ["Itália"] = "italiano italiana italianos italianas",
        ["Espanha"] = "espanhol espanhola espanhois espanholas",
        ["Portugal"] = "portugues portuguesa portugueses portuguesas",
        ["Reino Unido"] = "britanico britanica britanicos britanicas",
        ["Inglaterra"] = "ingles inglesa ingleses inglesas",
        ["Rússia"] = "russo russa russos russas",
        ["Turquia"] = "turco turca turcos turcas",
        ["México"] = "mexicano mexicana mexicanos mexicanas",
        ["Canadá"] = "canadense canadenses",
        ["Argentina"] = "argentino argentinos argentinas",
        ["Chile"] = "chileno chilena chilenos chilenas",
        ["Colômbia"] = "colombiano colombiana colombianos colombianas",
        ["Uruguai"] = "uruguaio uruguaia uruguaios uruguaias",
        ["Paraguai"] = "paraguaio paraguaia paraguaios paraguaias",
        ["Bolívia"] = "boliviano boliviana bolivianos bolivianas",
        ["Peru"] = "peruano peruana peruanos peruanas",
        ["Venezuela"] = "venezuelano venezuelana venezuelanos venezuelanas",
        ["Suíça"] = "suico suicos suicas",
        ["Suécia"] = "sueco sueca suecos suecas",
        ["Áustria"] = "austriaco austriaca austriacos austriacas",
        ["Polônia"] = "polones polonesa poloneses polonesas",
        ["Finlândia"] = "finlandes finlandesa finlandeses finlandesas",
        ["Noruega"] = "noruegues norueguesa noruegueses norueguesas",
        ["Dinamarca"] = "dinamarques dinamarquesa dinamarqueses dinamarquesas",
        ["Irlanda"] = "irlandes irlandesa irlandeses irlandesas",
        ["Hungria"] = "hungaro hungara hungaros hungaras",
        ["Romênia"] = "romeno romena romenos romenas",
        ["Grécia"] = "grego grega gregos gregas",
        ["Ucrânia"] = "ucraniano ucraniana ucranianos ucranianas",
        ["Tcheca, República"] = "tcheco tchecos tchecas",
        ["Tailândia"] = "tailandes tailandesa tailandeses tailandesas",
        ["Malásia"] = "malaio malaia malaios malaias",
        ["Indonésia"] = "indonesio indonesios indonesias",
        ["Vietnã"] = "vietnamita vietnamitas",
        ["Israel"] = "israelense israelenses",
        ["Egito"] = "egipcio egipcia egipcios egipcias",
        ["África do Sul"] = "sul-africano sul-africana sul-africanos sul-africanas",
    };

    /// <summary>Todos os modos de dizer cada país da base, menos os que são o nome de outro país dela.</summary>
    public static (string Name, string[] Words)[] Spoken(IReadOnlyList<string> countries, Func<string, string[]> split)
    {
        var own = countries.ToDictionary(country => country, country => Written(country).Select(form => Key(split(form))).Where(key => key.Length > 0).ToHashSet(StringComparer.Ordinal), StringComparer.Ordinal);
        var forms = new List<(string Name, string[] Words)>();
        foreach (var country in countries)
        {
            var written = Written(country).Select(split).ToList();
            var others = Same.Where(group => group.Any(name => Written(name).Any(form => own[country].Contains(Key(split(form)))))).SelectMany(group => group.SelectMany(Written)).Select(split)
                .Concat(Adjectives.Where(item => Written(item.Key).Any(form => own[country].Contains(Key(split(form))))).SelectMany(item => item.Value.Split(' ')).Select(split));
            written.AddRange(others.Where(words => !own.Any(item => item.Key != country && item.Value.Contains(Key(words)))));
            forms.AddRange(written.Select(words => (country, Bare(words))).Where(form => form.Item2.Length > 0));
        }

        return [.. forms.DistinctBy(form => (form.Name, Key(form.Words)))];
    }

    /// <summary>"Congo, República Democrática" também se diz "República Democrática do Congo"; "Falkland (Malvinas)", cada um dos dois.</summary>
    private static IEnumerable<string> Written(string name)
    {
        var open = name.IndexOf('(', StringComparison.Ordinal);
        var outside = (open > 0 ? name[..open] : name).Trim();
        var inside = open > 0 ? name[(open + 1)..].TrimEnd(')', ' ') : "";
        var comma = outside.IndexOf(", ", StringComparison.Ordinal);
        var qualified = inside is "Americanas" or "Britânicas" or "EUA" || inside.StartsWith("parte", StringComparison.OrdinalIgnoreCase);
        var natural = comma > 0 ? $"{outside[(comma + 2)..]} {outside[..comma]}" : outside;
        if (qualified)
        {
            return [$"{natural} {inside}", $"{outside} {inside}"];
        }

        return inside.Length > 0 ? [natural, outside, inside] : [natural, outside];
    }

    private static string[] Bare(string[] words) => [.. words.Where(word => word is not ("de" or "do" or "da" or "dos" or "das"))];

    private static string Key(string[] words) => string.Join(' ', Bare(words));
}
