using LIARTE.Modules.Imports.Application;
using LIARTE.Modules.Imports.Domain;

namespace LIARTE.Modules.Imports.Tests;

/// <summary>Período que acompanha a base, comparação com a tela e gravação das consultas salvas.</summary>
public sealed class SavedQueryTests : StoreTest
{
    private static MonthRange Range(string start, string end) => new(Month.Parse(start), Month.Parse(end));

    [Theory]
    [InlineData("2025-10", "2026-09", SavedPeriod.LastMonths, "2025-11", "2026-10", "2026-02", "2027-01")]
    [InlineData("2026-09", "2026-09", SavedPeriod.LastMonths, "2026-10", "2026-10", "2027-01", "2027-01")]
    [InlineData("2026-01", "2026-09", SavedPeriod.CurrentYear, "2026-01", "2026-10", "2027-01", "2027-01")]
    [InlineData("2023-01", "2026-09", SavedPeriod.Everything, "2023-01", "2026-10", "2023-01", "2027-01")]
    [InlineData("2024-01", "2024-12", SavedPeriod.Fixed, "2024-01", "2024-12", "2024-01", "2024-12")]
    public void Periodo_acompanha_a_chegada_de_meses(string start, string end, SavedPeriod mode, string start1, string end1, string start4, string end4)
    {
        var coverage = Range("2023-01", "2026-09");
        var selection = new Selection { Period = Range(start, end) };
        Assert.Equal(mode, SavedQuery.Rolling(selection.Period, coverage));
        var query = new SavedQuery("a", mode, selection);
        Assert.Equal(selection.Period, query.Resolve(coverage).Period);
        Assert.Equal(Range(start1, end1), query.Resolve(Range("2023-01", "2026-10")).Period);
        Assert.Equal(Range(start4, end4), query.Resolve(Range("2023-01", "2027-01")).Period);
    }

    [Fact]
    public void Base_mais_curta_limita_o_inicio_e_ano_completo_vale_como_doze_meses()
    {
        var query = new SavedQuery("a", SavedPeriod.LastMonths, new Selection { Period = Range("2025-10", "2026-09") });
        Assert.Equal(Range("2026-05", "2026-09"), query.Resolve(Range("2026-05", "2026-09")).Period);
        Assert.Equal(SavedPeriod.LastMonths, SavedQuery.Rolling(Range("2026-01", "2026-12"), Range("2023-01", "2026-12")));
    }

    [Fact]
    public void So_o_recorte_decide_se_a_tela_mostra_a_consulta()
    {
        var coverage = Range("2023-01", "2026-09");
        var selection = new Selection { Period = Range("2025-10", "2026-09"), Countries = ["China"], Codes = ["29161220"] };
        var query = new SavedQuery("a", SavedPeriod.LastMonths, selection);
        Assert.True(query.Matches(selection with { Countries = ["China"], Page = 3, PageSize = 200, Sort = SortColumn.Cif, Descending = true }, coverage));
        Selection[] others =
        [
            selection with { Countries = [] }, selection with { Countries = ["Alemanha", "China"] }, selection with { Codes = [] }, selection with { States = ["SP"] },
            selection with { Places = ["SANTOS"] }, selection with { Search = "x" }, selection with { Base = ImportBase.Municipal }, selection with { Period = Range("2025-09", "2026-09") },
        ];
        Assert.All(others, other => Assert.False(query.Matches(other, coverage)));
    }

    [Fact]
    public void Gravacao_preserva_tudo_e_ignora_so_o_que_e_invalido()
    {
        var path = Path.Combine(Folder, "consultas-salvas.json");
        var store = new JsonSavedQueryStore(path);
        Assert.Empty(store.Load());
        var selection = new Selection
        {
            Period = Range("2025-10", "2026-09"),
            Countries = ["Países Baixos (Holanda)"],
            Codes = ["99999999"],
            States = ["SP"],
            Places = ["SANTOS"],
            Search = "ácido",
            Sort = SortColumn.Cif,
            Descending = true,
        };
        store.Save([new SavedQuery("Holanda", SavedPeriod.LastMonths, selection), new SavedQuery("Municipal", SavedPeriod.Fixed, new Selection { Period = selection.Period, Base = ImportBase.Municipal, Codes = ["2916"] })]);
        var loaded = store.Load();
        Assert.Equal(["Holanda", "Municipal"], loaded.Select(query => query.Name));
        Assert.True(loaded[0].Matches(selection, Range("2023-01", "2026-09")));
        Assert.Equal((SavedPeriod.LastMonths, SortColumn.Cif, true, "ácido"), (loaded[0].Mode, loaded[0].Selection.Sort, loaded[0].Selection.Descending, loaded[0].Selection.Search));
        Assert.Equal((ImportBase.Municipal, SavedPeriod.Fixed), (loaded[1].Selection.Base, loaded[1].Mode));

        // Uma entrada estragada à mão não leva as outras.
        var text = File.ReadAllText(path);
        File.WriteAllText(path, text.Replace("\"2916\"", "\"29\"", StringComparison.Ordinal));
        Assert.Equal("Holanda", Assert.Single(store.Load()).Name);
    }

    [Theory]
    [InlineData("isto não é json")]
    [InlineData("""{"Schema":2,"Queries":[]}""")]
    [InlineData("""{"Schema":1}""")]
    public void Arquivo_ilegivel_e_guardado_antes_de_recomecar(string content)
    {
        var path = Path.Combine(Folder, "consultas-salvas.json");
        File.WriteAllText(path, content);
        var store = new JsonSavedQueryStore(path);
        Assert.Empty(store.Load());
        store.Save([]);
        Assert.Equal(content, File.ReadAllText(path + ".ilegivel"));
        Assert.Empty(store.Load());
    }
}
