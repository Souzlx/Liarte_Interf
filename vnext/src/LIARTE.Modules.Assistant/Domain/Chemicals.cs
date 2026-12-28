namespace LIARTE.Modules.Assistant.Domain;

/// <summary>
/// Produtos que existem e não são acompanhados. "Ciclohexanol" fica a uma letra de "ciclohexano", mas é outro produto:
/// nunca é corrigido, no máximo vira uma pergunta de volta.
/// </summary>
internal static class Chemicals
{
    public static readonly HashSet<string> Others = [.. """
        metanol etanol butanol isobutanol hexanol octanol fenol glicerol sorbitol manitol xilitol ciclohexanol tolueno benzeno xileno xilenos etilbenzeno cumeno naftaleno
        hexano heptano pentano octano nonano decano butano propano metano etano isobutano ciclopentano ciclohexanona ciclopentanona isoforona acetofenona benzofenona
        etileno propileno butileno isobutileno butadieno isopreno acetileno polietileno polipropileno poliestireno polibuteno polibutadieno policarbonato poliuretano poliamida poliester policloreto polimero
        dietilenoglicol trietilenoglicol propilenoglicol dipropilenoglicol polietilenoglicol polipropilenoglicol etilglicol metilglicol butildiglicol
        dietanolamina trietanolamina etilamina dietilamina trietilamina metilamina isopropilamina anilina melamina hidrazina ureia amonia amoniaco acrilonitrila acetonitrila acrilamida caprolactama
        formol formaldeido acetaldeido paraformaldeido glutaraldeido cloroformio diclorometano tetracloroetileno percloroetileno tricloroetileno clorobenzeno
        sulfurico nitrico cloridrico fosforico fluoridrico borico acetico citrico formico adipico maleico fumarico ftalico tereftalico oxalico lactico tartarico estearico oleico palmitico laurico benzoico salicilico sulfonico propionico
        cloreto brometo iodeto fluoreto sulfato sulfito sulfeto nitrato nitrito fosfato carbonato bicarbonato silicato hipoclorito permanganato peroxido borato citrato lactato formiato propionato estearato benzoato oxalato ftalato
        sodio potassio calcio magnesio aluminio zinco ferro cobre niquel cobalto manganes cromo enxofre fosforo cloro bromo iodo hidrogenio oxigenio nitrogenio argonio helio silicio carbono grafite
        metacrilamida vinila vinilico isopropila isobutila pentila hexila octila amila benzila fenila laurila alila isoamila
        nafta querosene gasolina diesel parafina vaselina betume asfalto breu colofonia terebintina glicerina latex borracha nylon
        """.Split([' ', '\n', '\r'], StringSplitOptions.RemoveEmptyEntries)];
}
