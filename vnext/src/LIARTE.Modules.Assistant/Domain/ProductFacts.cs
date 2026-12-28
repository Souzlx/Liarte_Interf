namespace LIARTE.Modules.Assistant.Domain;

/// <summary>O que é e para que serve cada produto do catálogo, pelo NCM.</summary>
public static class ProductFacts
{
    private static readonly Dictionary<string, string> Texts = new(StringComparer.Ordinal)
    {
        ["27101931"] = "Óleo lubrificante reduz o atrito e o desgaste em motores e máquinas.",
        ["28112290"] = "Sílica é o dióxido de silício em pó, usado para reforçar borracha e dar consistência a tintas, silicones e cremes dentais.",
        ["28151100"] = "Soda cáustica é o hidróxido de sódio, base forte usada em papel e celulose, sabões, alumínio e tratamento de água.",
        ["28252020"] = "Hidróxido de lítio é usado em baterias e em graxas lubrificantes.",
        ["29021100"] = "Ciclohexano é um solvente e a matéria-prima de intermediários do náilon.",
        ["29025000"] = "Estireno é o monômero líquido usado para fazer poliestireno, ABS, borracha sintética e resinas de poliéster.",
        ["29051210"] = "Álcool propílico é um solvente usado em tintas de impressão, cosméticos e limpeza.",
        ["29051220"] = "Álcool isopropílico é um solvente que seca rápido, usado em limpeza, eletrônicos, tintas e antissépticos.",
        ["29053100"] = "Monoetilenoglicol, ou MEG, é usado em poliéster, garrafas PET, anticongelantes e fluidos de arrefecimento.",
        ["29094310"] = "Butilglicol é um solvente que se mistura com água e com óleo, usado em tintas e produtos de limpeza.",
        ["29141100"] = "Acetona é um solvente que evapora rápido, usado em tintas, colas e limpeza, e também matéria-prima de plásticos e resinas.",
        ["29141200"] = "Metiletilcetona, ou MEK, é um solvente de secagem rápida, usado em tintas, adesivos e impressão.",
        ["29141300"] = "Metilisobutilcetona, ou MIBK, é um solvente de tintas e vernizes, usado também em extração química.",
        ["29153100"] = "Acetato de etila é um solvente usado em embalagens flexíveis, tintas, adesivos e esmaltes.",
        ["29153300"] = "Acetato de butila é um solvente de tintas e vernizes, comum em pintura automotiva e de móveis.",
        ["29153931"] = "Acetato de propila é um solvente usado principalmente em tintas de impressão para embalagens.",
        ["29156019"] = "Éster de ácido butírico é um derivado usado em tintas, solventes e aromas, conforme o tipo.",
        ["29161110"] = "Ácido acrílico é matéria-prima de acrilatos e dos polímeros absorventes de fraldas.",
        ["29161220"] = "Acrilato de etila é um monômero usado em resinas para tintas, têxteis, papel e adesivos.",
        ["29161230"] = "Acrilato de butila é um monômero usado em resinas acrílicas para tintas, adesivos e selantes.",
        ["29161240"] = "Acrilato 2-etilexila é um monômero que dá flexibilidade a adesivos, fitas e tintas.",
        ["29161310"] = "Ácido metacrílico é matéria-prima de metacrilatos e de resinas para tintas e adesivos.",
        ["29161410"] = "Metacrilato de metila, ou MMA, é o monômero do acrílico, usado em chapas, resinas e tintas.",
        ["29161430"] = "Metacrilato de butila é um monômero usado em resinas acrílicas, tintas e adesivos.",
        ["29161490"] = "Outros metacrilatos reúnem monômeros sem código próprio, usados em resinas, tintas e adesivos.",
        ["29171990"] = "Ácido policarboxílico reúne ácidos usados em resinas, plastificantes, lubrificantes e tratamento de água, conforme o tipo.",
        ["29221100"] = "Monoetanolamina, ou MEA, é usada em detergentes, cosméticos, tratamento de gases e aditivos para cimento.",
        ["32061110"] = "Dióxido de titânio é o principal pigmento branco, usado em tintas, plásticos e papel.",
        ["34024200"] = "Tensoativo não iônico ajuda água e óleo a se misturarem. É usado em detergentes, cosméticos, tintas e produtos agrícolas.",
        ["38249941"] = "Aditivo anticorrosivo protege metais contra a ferrugem e outros tipos de corrosão.",
        ["39022000"] = "Poliisobutileno é um polímero pegajoso e flexível, usado em adesivos, selantes e aditivos para lubrificantes.",
        ["39073022"] = "Resina epóxi é muito aderente e resistente, usada em tintas, pisos, adesivos, eletrônicos e peças reforçadas com fibra.",
        ["39100011"] = "Óleo de silicone resiste ao calor e é usado como lubrificante, antiespumante e desmoldante e em cosméticos.",
        ["39100012"] = "Óleo de silicone resiste ao calor e é usado como lubrificante, antiespumante e desmoldante e em cosméticos.",
        ["39100019"] = "Silicone em forma primária é a matéria-prima de selantes, borrachas e revestimentos de silicone.",
        ["39111029"] = "Resina de petróleo dá adesão a colas e fitas e é usada também em tintas e borracha.",
    };

    /// <returns>Nulo para um produto incluído no catálogo pela pessoa.</returns>
    public static string? Of(string code) => Texts.GetValueOrDefault(code);
}
