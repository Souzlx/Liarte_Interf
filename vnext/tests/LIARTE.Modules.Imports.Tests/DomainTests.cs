using System.Numerics;
using LIARTE.Core;
using LIARTE.Modules.Imports.Domain;

namespace LIARTE.Modules.Imports.Tests;

public sealed class DomainTests
{
    [Theory]
    [InlineData("0", 2, "0")]
    [InlineData("12.34", 2, "1234")]
    [InlineData("12.3", 2, "1230")]
    [InlineData("12.3400", 2, "1234")]
    [InlineData(".5", 2, "50")]
    [InlineData("1.5e3", 2, "150000")]
    [InlineData("1234e-2", 2, "1234")]
    [InlineData("+7", 0, "7")]
    [InlineData("-0", 2, "0")]
    [InlineData("7.000", 0, "7")]
    [InlineData("0.1", 2, "10")]
    [InlineData("99999999999999999999999999.99", 2, "9999999999999999999999999999")]
    public void Metrica_e_convertida_sem_arredondar(string text, int places, string expected) =>
        Assert.Equal(BigInteger.Parse(expected), ExactNumbers.ParsePublished(text, places));

    [Theory]
    [InlineData("", 2)]
    [InlineData(null, 2)]
    [InlineData("1.234", 2)]
    [InlineData("0.5", 0)]
    [InlineData("-1", 2)]
    [InlineData("NaN", 2)]
    [InlineData("1,5", 2)]
    [InlineData("1 000", 2)]
    [InlineData("١٢", 2)]
    [InlineData("1e999999999999", 2)]
    public void Metrica_ambigua_ou_imprecisa_e_recusada(string? text, int places) =>
        Assert.Throws<FormatException>(() => ExactNumbers.ParsePublished(text, places));

    [Fact]
    public void Registro_acima_de_64_bits_e_recusado_em_vez_de_truncado()
    {
        Assert.Equal(long.MaxValue, ExactNumbers.ToStored(long.MaxValue));
        Assert.Throws<OverflowException>(() => ExactNumbers.ToStored((BigInteger)long.MaxValue + 1));
    }

    [Fact]
    public void Razao_exata_arredonda_metade_para_longe_do_zero_e_denominador_zero_e_indisponivel()
    {
        Assert.Equal("0,13", ExactNumbers.Format(ExactRatio.Create(125, 1000), 2));
        Assert.Equal("-0,13", ExactNumbers.Format(ExactRatio.Create(-125, 1000), 2));
        Assert.Equal("1.234.567,00", ExactNumbers.Format(ExactRatio.Create(1_234_567, 1), 2));
        Assert.Null(ExactRatio.Create(1, 0));
        Assert.Equal("—", ExactNumbers.Format((ExactRatio?)null, 2));
        Assert.Equal(ExactRatio.Create(1, 3), ExactRatio.Create(-2, -6));
    }

    [Fact]
    public void Variacao_sem_base_nao_define_percentual()
    {
        Assert.Null(ExactRatio.Change(ExactRatio.Create(1, 1), null));
        Assert.Null(ExactRatio.Change(ExactRatio.Create(1, 1), ExactRatio.Create(0, 1)));
        Assert.Equal("-25,0", ExactNumbers.Signed(ExactRatio.Change(ExactRatio.Create(3, 1), ExactRatio.Create(4, 1)), 1));
        Assert.Equal("+50,0", ExactNumbers.Signed(ExactRatio.Change(ExactRatio.Create(3, 1), ExactRatio.Create(2, 1)), 1));
    }

    [Fact]
    public void Meses_e_etapas_respeitam_o_ano_civil()
    {
        var range = new MonthRange(new Month(2024, 11), new Month(2026, 2));
        Assert.Equal(16, range.Count);
        Assert.Equal(["2024-11 2024-12", "2025-01 2025-12", "2026-01 2026-02"], range.CalendarYears().Select(year => $"{year.Start} {year.End}"));
        Assert.Throws<FormatException>(() => Month.Parse("2026-13"));
        Assert.Throws<FormatException>(() => Month.Parse("1996-12"));
        Assert.Throws<ArgumentException>(() => new MonthRange(new Month(2026, 2), new Month(2026, 1)));
    }

    [Theory]
    [InlineData("São Paulo", "SP")]
    [InlineData("sp", "SP")]
    [InlineData("  RIO  GRANDE DO SUL ", "RS")]
    [InlineData("Não Declarada", "ND")]
    [InlineData("Exterior", "EX")]
    public void Uf_e_normalizada(string label, string expected) => Assert.Equal(expected, SourceLabels.State(label));

    [Fact]
    public void Uf_desconhecida_interrompe_a_carga() => Assert.Throws<ImportContractException>(() => SourceLabels.State("Atlântida"));

    [Fact]
    public void Ncm_e_SH4_nao_se_confundem()
    {
        Assert.Equal("01012100", SourceLabels.Ncm("1012100"));
        Assert.Equal("29161220", SourceLabels.Ncm("2916.12.20"));
        Assert.Equal("0101", SourceLabels.Heading("101"));
        Assert.Throws<FormatException>(() => SourceLabels.Ncm("2916"));
        Assert.Throws<FormatException>(() => SourceLabels.Heading("29161220"));
        Assert.Throws<ArgumentException>(() => new Selection
        {
            Period = new MonthRange(new Month(2026, 1), new Month(2026, 1)),
            Base = ImportBase.Municipal,
            Codes = ["29161220"],
        }.Validated());
    }

    [Fact]
    public void Base_municipal_nao_aceita_frete_nem_ordena_por_CIF()
    {
        var fact = StubSource.CityFact(new Month(2026, 1), "2916", "China", 1, 1);
        Assert.Throws<ImportContractException>(() => (fact with { FreightCents = 0, InsuranceCents = 0 }).Validated());
        Assert.Throws<ArgumentException>(() => new Selection
        {
            Period = new MonthRange(new Month(2026, 1), new Month(2026, 1)),
            Base = ImportBase.Municipal,
            Sort = SortColumn.Cif,
        }.Validated());
    }

    [Fact]
    public void Media_ponderada_nao_e_media_de_medias_e_sem_peso_nao_tem_preco()
    {
        var month = new Month(2026, 1);
        var analysis = MarketAnalysis.Build(new MonthRange(month, month), ImportBase.General,
        [
            new AnalysisCell(month, "A", new Aggregate(100_00, 0, 0, 1, 1, 0)),
            new AnalysisCell(month, "B", new Aggregate(100_00, 0, 0, 99, 1, 0)),
            new AnalysisCell(month, "C", new Aggregate(50_00, 0, 0, 0, 1, 50_00)),
        ], [new CodeLabel("1", "P")]);
        Assert.Equal(ExactRatio.Create(250, 100), analysis.Total.UnitPrice);
        Assert.Null(analysis.Origins.Single(origin => origin.Country == "C").Total.UnitPrice);
        Assert.Equal(50_00, analysis.Total.UnweighedCents);
        Assert.Null(analysis.Months[0].Rolling);
    }

    [Fact]
    public void Catalogo_padrao_tem_os_35_NCMs_e_identidade_ligada_a_fonte()
    {
        var catalog = ImportCatalog.Default("a");
        Assert.Equal(35, catalog.Codes.Count);
        Assert.DoesNotContain("29161110", catalog.Codes);
        Assert.NotEqual(catalog.Key, ImportCatalog.Default("b").Key);
    }

    [Fact]
    public void Perfil_recusa_pasta_do_LIARTE_instalado_e_troca_de_tipo()
    {
        var folder = Path.Combine(Path.GetTempPath(), "liarte-vnext-testes", Guid.NewGuid().ToString("N"));
        try
        {
            AppProfile.Resolve("demo", folder).Prepare();
            Assert.Throws<InvalidOperationException>(() => AppProfile.Resolve("padrao", folder).Prepare());
            Assert.Throws<ArgumentException>(() => AppProfile.Resolve("../x"));
            var legacy = Directory.CreateDirectory(Path.Combine(folder, "LIARTE Desktop")).FullName;
            Assert.Throws<ArgumentException>(() => AppProfile.Resolve("demo", Path.Combine(legacy, "novo")));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }
}
