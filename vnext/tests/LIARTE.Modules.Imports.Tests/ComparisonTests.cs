using System.Globalization;
using LIARTE.Modules.Imports.Application;
using LIARTE.Modules.Imports.Domain;
using LIARTE.Modules.Imports.UI.ViewModels;

namespace LIARTE.Modules.Imports.Tests;

/// <summary>
/// Visão do ano anterior no Resumo. O esperado é recalculado dos registros da fonte com LINQ e decimal,
/// sem usar as somas, as razões nem a formatação do aplicativo.
/// </summary>
public sealed class ComparisonTests : StoreTest
{
    private static readonly CultureInfo Portuguese = CultureInfo.GetCultureInfo("pt-BR");
    private static readonly MonthRange Covered = new(new Month(2023, 1), new Month(2026, 3));

    [Theory]
    [InlineData("2025-04", "2026-03", "2024-04", "2025-03")]
    [InlineData("2026-01", "2026-03", "2025-01", "2025-03")]
    [InlineData("2026-03", "2026-03", "2025-03", "2025-03")]
    [InlineData("2025-03", "2026-03", "2023-03", "2024-03")]
    [InlineData("2024-04", "2026-03", "2022-04", "2024-03")]
    [InlineData("1998-01", "1998-12", "1997-01", "1997-12")]
    [InlineData("1997-06", "1998-05", null, null)]
    public void Periodo_anterior_tem_os_mesmos_meses_e_nao_se_sobrepoe(string start, string end, string? previousStart, string? previousEnd)
    {
        var previous = new MonthRange(Month.Parse(start), Month.Parse(end)).SameMonthsBefore();
        Assert.Equal((previousStart, previousEnd), (previous?.Start.ToString(), previous?.End.ToString()));
    }

    [Fact]
    public void Concentracao_conta_quem_completa_oitenta_por_cento()
    {
        Assert.Equal((2, "50,0", "95,0"), Describe(50, 30, 15, 5));   // exatamente 80%
        Assert.Equal((3, "50,0", "94,9"), Describe(500, 299, 150, 51));
        Assert.Equal((1, "100,0", "100,0"), Describe(7));
        Assert.Null(Concentration.Of(Build(0, 0)));
        Assert.Null(Concentration.Of(Build()));

        static (int, string, string) Describe(params int[] values)
        {
            var result = Concentration.Of(Build(values))!;
            return (result.ForMost, ExactNumbers.Format(result.Largest, 1), ExactNumbers.Format(result.TopThree, 1));
        }

        static MarketAnalysis Build(params int[] values) => MarketAnalysis.Build(
            new MonthRange(Period.End, Period.End), ImportBase.General, values.Select((value, index) => new AnalysisCell(Period.End, $"País {index}", new Aggregate(value, 0, 0, 1, 1, 0))), []);
    }

    [Fact]
    public async Task Sem_cobertura_do_periodo_anterior_nao_ha_comparacao()
    {
        await SyncAsync();
        var result = await QueryAsync();
        Assert.Null(result.Previous);
        var view = new ResultPresentation(result);
        Assert.Equal("", view.Hero.Detail);
        Assert.False(view.Comparison.HasSeries);
        Assert.Single(view.Comparison.Bars);
        Assert.All(view.Comparison.Concentrations, row => Assert.Equal("—", row.Previous));
        Assert.All(view.Comparison.AllPrices, row => Assert.Equal(("—", "—", false, false), (row.Previous, row.Change, row.IsUp, row.IsDown)));
        Assert.NotNull(view.Comparison.MissingTip);
    }

    /// <summary>Meses cobertos sem importação valem zero; sem base positiva, não há percentual.</summary>
    [Fact]
    public async Task Ano_anterior_zerado_nao_gera_percentual()
    {
        await FillAsync(0);
        Source.Facts.Add(StubSource.Fact(Covered.End, "29161220", "China", 100_00, 50));
        await SyncAllAsync();
        var view = new ResultPresentation(await Reader().QueryAsync(new Selection { Period = new MonthRange(new Month(2026, 1), Covered.End) }, null, Token));
        Assert.True(view.Comparison.HasSeries);
        Assert.Equal(("", "—", "US$ 111,00, contra US$ 0,00"), (view.Hero.Detail, view.Comparison.Value!.Change, view.Comparison.Value.Totals));
        Assert.Equal("mar/25, US$ 0,00", view.Comparison.Value.Points[^1].ReferenceText);
        Assert.Equal(0, view.Comparison.Value.Points[^1].Reference);
        Assert.False(view.Comparison.HasConcentration);
    }

    /// <summary>Uma amostra de menos de 1.000 kg não aparece entre os preços principais, mas continua na lista completa.</summary>
    [Fact]
    public async Task Amostra_fica_fora_da_lista_curta_de_precos()
    {
        Source.Facts.Clear();
        Source.Facts.Add(StubSource.Fact(Covered.End, "29161220", "China", 100_00, 1_000));
        Source.Facts.Add(StubSource.Fact(Covered.End, "29161220", "Suíça", 900_00, 999));
        await SyncAllAsync();
        var period = new MonthRange(Covered.End, Covered.End);
        var both = new ResultPresentation(await Reader().QueryAsync(new Selection { Period = period }, null, Token)).Comparison;
        Assert.Equal(["Suíça", "China"], both.AllPrices.Select(row => row.Country));
        Assert.Equal(["China"], both.MainPrices.Select(row => row.Country));
        Assert.True(both.HasOtherPrices);

        // Quando ninguém chega a 1.000 kg, a lista não fica vazia.
        var alone = new ResultPresentation(await Reader().QueryAsync(new Selection { Period = period, Countries = ["Suíça"] }, null, Token)).Comparison;
        Assert.Equal(["Suíça"], alone.MainPrices.Select(row => row.Country));
        Assert.False(alone.HasOtherPrices);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public async Task Cada_numero_da_tela_confere_com_os_registros(int seed)
    {
        await FillAsync(seed);
        await SyncAllAsync();
        var random = new Random(seed);
        var reader = Reader();
        for (var round = 0; round < 60; round++)
        {
            var importBase = random.Next(4) == 0 ? ImportBase.Municipal : ImportBase.General;
            var start = Covered.Start.Add(random.Next(Covered.Count));
            var length = random.Next(3) == 0 ? 12 : random.Next(1, 30);
            var period = new MonthRange(start, start.Add(Math.Min(length - 1, Covered.End.Index - start.Index)));
            string[] countries = random.Next(3) == 0 ? ["China", "País 3"] : [];
            string[] codes = random.Next(3) == 0 ? [importBase == ImportBase.General ? "29161220" : "2916"] : [];
            var selection = new Selection { Period = period, Base = importBase, Countries = countries, Codes = codes };
            Check(new ResultPresentation(await reader.QueryAsync(selection, null, Token)), selection);
        }
    }

    private void Check(ResultPresentation view, Selection selection)
    {
        var place = $"{selection.Period.ShortLabel}, {selection.Base}, {string.Join('/', selection.Countries)}, {string.Join('/', selection.Codes)}";
        TradeFact[] Rows(Month start, Month end) => [.. Source.Facts.Where(fact => fact.Base == selection.Base && fact.Month >= start && fact.Month <= end
            && (selection.Countries.Count == 0 || selection.Countries.Contains(fact.Country)) && (selection.Codes.Count == 0 || selection.Codes.Contains(fact.Code)))];
        var (from, to) = (selection.Period.Start, selection.Period.End);
        var years = 1;
        while (to.Add(-12 * years) >= from)
        {
            years++;
        }

        var covered = from.Index - (12 * years) >= Covered.Start.Index;
        var now = Rows(from, to);
        TradeFact[] before = covered ? Rows(from.Add(-12 * years), to.Add(-12 * years)) : [];
        var comparison = view.Comparison;
        Assert.Equal(covered, view.Result.Previous is not null);

        // Topo.
        var suffix = years == 1 ? " sobre o ano anterior" : " sobre o período anterior";
        string Versus(decimal? change) => change is null ? "" : Percent(change) + suffix;
        Assert.Equal(Versus(Change(Cents(now), Cents(before))), view.Hero.Detail);
        Assert.Equal(Versus(Change(Kg(now), Kg(before))), view.Indicators[0].Detail);
        Assert.Equal(Versus(Change(Price(now), Price(before))), view.Indicators[1].Detail.Split('\n').FirstOrDefault(line => line.Contains("sobre", StringComparison.Ordinal)) ?? "");

        // Duas linhas: totais, cada mês e a unidade do eixo.
        Assert.Equal(covered && selection.Period.Count > 1, comparison.HasSeries);
        if (comparison.HasSeries)
        {
            foreach (var (series, measure, text, unit) in new[]
            {
                (comparison.Value!, (Func<TradeFact[], decimal>)(rows => Cents(rows) / 100), (Func<decimal, string>)Money, new Dictionary<string, decimal> { ["US$ bilhões"] = 1e9m, ["US$ milhões"] = 1e6m, ["US$ mil"] = 1e3m, ["US$"] = 1 }),
                (comparison.Weight!, Kg, Weight, new Dictionary<string, decimal> { ["milhões de toneladas"] = 1e9m, ["mil toneladas"] = 1e6m, ["toneladas"] = 1e3m, ["kg"] = 1 }),
            })
            {
                Assert.Equal(Percent(Change(measure(now), measure(before))), series.Change);
                Assert.Equal($"{text(measure(now))}, contra {text(measure(before))}", series.Totals);
                Assert.Equal(selection.Period.Count, series.Points.Count);
                var scale = unit[series.Title.Split(", em ")[1]];
                Assert.True(scale == 1 || series.Points.Max(point => Math.Max(point.Value!.Value, point.Reference!.Value)) >= 1, series.Title);
                for (var index = 0; index < series.Points.Count; index++)
                {
                    var month = from.Add(index);
                    var last = month.Add(-12 * years);
                    var (current, previous) = (measure([.. now.Where(fact => fact.Month == month)]), measure([.. before.Where(fact => fact.Month == last)]));
                    var point = series.Points[index];
                    var change = Change(current, previous);
                    Assert.Equal((month.ShortLabel, text(current)), (point.Label, point.Text));
                    Assert.Equal($"{last.ShortLabel}, {text(previous)}{(change is null ? "" : " · " + Percent(change))}", point.ReferenceText);
                    Assert.Equal((double)(current / scale), point.Value!.Value, 1e-6);
                    Assert.Equal((double)(previous / scale), point.Reference!.Value, 1e-6);
                }
            }
        }

        // Concentração.
        (string Country, decimal Cents)[] Ranking(TradeFact[] rows) => [.. rows.GroupBy(fact => fact.Country).Select(group => (group.Key, Cents([.. group]))).OrderByDescending(item => item.Item2)];
        var ranking = Ranking(now);
        Assert.Equal(ranking.Length > 1, comparison.HasConcentration);
        if (comparison.HasConcentration)
        {
            void Column(TradeFact[] rows, Func<ConcentrationRow, string> text)
            {
                var ordered = Ranking(rows);
                var total = Cents(rows);
                var count = Enumerable.Range(1, ordered.Length).First(size => ordered.Take(size).Sum(item => item.Cents) >= total * 0.8m);
                Assert.Equal(
                    [Share(ordered[0].Cents, total), Share(ordered.Take(3).Sum(item => item.Cents), total), count.ToString(Portuguese)], comparison.Concentrations.Select(text));
            }

            Column(now, row => row.Current);
            if (before.Length > 0)
            {
                Column(before, row => row.Previous);
            }

            // As duas barras mostram os mesmos países, e cada uma soma o seu total.
            Assert.Equal(before.Length > 0 ? 2 : 1, comparison.Bars.Count);
            foreach (var (bar, rows) in comparison.Bars.Zip([now, before]))
            {
                var named = new[] { bar.First, bar.Second, bar.Third }.Where(segment => segment.Name.Length > 0).ToArray();
                Assert.Equal(ranking.Take(3).Select(item => item.Country), named.Select(segment => segment.Name));
                foreach (var segment in named)
                {
                    var cents = Cents([.. rows.Where(fact => fact.Country == segment.Name)]);
                    Assert.Equal(cents > 0, segment.IsVisible);
                    Assert.Equal($"{segment.Name}: {Tiny(cents, Cents(rows))} · {Money(cents / 100)}", segment.Tip);
                }

                Assert.Equal(Cents(rows), bar.Widths.Split(',').Sum(width => decimal.Parse(width.TrimEnd('*'), CultureInfo.InvariantCulture)));
            }
        }

        // Preço por origem: todas as origens do recorte, da maior para a menor.
        Assert.Equal(ranking.Select(item => item.Cents), comparison.AllPrices.Select(row => Cents([.. now.Where(fact => fact.Country == row.Country)])));

        // A lista curta deixa de fora quem trouxe menos de 1.000 kg, a não ser que todos tenham trazido.
        OriginPrice[] heavy = [.. comparison.AllPrices.Where(row => Kg([.. now.Where(fact => fact.Country == row.Country)]) >= 1000)];
        Assert.Equal((heavy.Length > 0 ? heavy : comparison.AllPrices).Take(6), comparison.MainPrices);
        Assert.Equal(comparison.AllPrices.Count > comparison.MainPrices.Count, comparison.HasOtherPrices);
        foreach (var row in comparison.AllPrices)
        {
            TradeFact[] mine = [.. now.Where(fact => fact.Country == row.Country)];
            var (current, previous) = (Price(mine), Price([.. before.Where(fact => fact.Country == row.Country)]));
            var change = Change(current, previous);
            Assert.True((Fixed(current, 3), Fixed(previous, 3), Percent(change)) == (row.Price, row.Previous, row.Change), $"{place}: {row.Country}");
            var sign = change is { } value ? Math.Sign(Math.Round(value, 1, MidpointRounding.AwayFromZero)) : 0;
            Assert.Equal((sign > 0, sign < 0), (row.IsUp, row.IsDown));
            Assert.Equal(selection.Period.Count, row.Trend.Count);
            foreach (var (month, drawn) in selection.Period.Months.Zip(row.Trend))
            {
                var price = Price([.. mine.Where(fact => fact.Month == month)]);
                Assert.Equal(price is null, drawn is null);
                Assert.True(price is null || Math.Abs((double)price - drawn!.Value) < 1e-6, $"{place}: {row.Country} em {month}");
            }
        }
    }

    /// <summary>Doze países com valores de ordens de grandeza diferentes, meses vazios e registros sem peso.</summary>
    private Task FillAsync(int seed)
    {
        Source.Facts.Clear();
        var random = new Random(seed * 7919);
        foreach (var month in seed == 0 ? [] : Covered.Months)
        {
            for (var country = 0; country < 12; country++)
            {
                // Um código por linha: a base recusa dois registros iguais com valores diferentes.
                var first = random.Next(2);
                for (var row = random.Next(3); row > 0; row--)
                {
                    var acrylate = (first + row) % 2 == 0;
                    var name = country == 0 ? "China" : $"País {country}";
                    var kg = random.Next(12) == 0 ? 0 : random.Next(1, 40_000) * (country < 4 ? 50L : 1);
                    var cents = random.Next(1, 9_000_000) * (country < 4 ? 40L : 1);
                    Source.Facts.Add(StubSource.Fact(month, acrylate ? "29161220" : "29141100", name, cents, kg, random.Next(900_000), random.Next(20_000)));
                    Source.Facts.Add(StubSource.CityFact(month, acrylate ? "2916" : "2914", name, cents, kg));
                }
            }
        }

        return Task.CompletedTask;
    }

    private Task<SyncOutcome> SyncAllAsync() =>
        new ImportSynchronizer(Store(), Source, SyncOptions.Default with { FirstMonth = Covered.Start }, Clock).SynchronizeAsync(true, false, null, Token);

    private static decimal Cents(TradeFact[] rows) => rows.Sum(fact => (decimal)fact.FobCents + (fact.FreightCents ?? 0) + (fact.InsuranceCents ?? 0));

    private static decimal Kg(TradeFact[] rows) => rows.Sum(fact => (decimal)fact.Kg);

    private static decimal? Price(TradeFact[] rows) => Kg(rows) == 0 ? null : Cents(rows) / 100 / Kg(rows);

    private static decimal? Change(decimal? now, decimal? before) => now is null || before is null or 0 ? null : (now - before) * 100 / before;

    private static string Fixed(decimal? value, int places) =>
        value is { } number ? Math.Round(number, places, MidpointRounding.AwayFromZero).ToString("N" + places, Portuguese) : "—";

    private static string Percent(decimal? value) => value is null ? "—" : (Math.Round(value.Value, 1, MidpointRounding.AwayFromZero) > 0 ? "+" : "") + Fixed(value, 1) + " %";

    private static string Share(decimal part, decimal total) => Fixed(part * 100 / total, 1) + " %";

    private static string Tiny(decimal part, decimal total) => part > 0 && part * 100 / total < 0.05m ? "< 0,1 %" : Share(part, total);

    private static string Money(decimal dollars) => "US$ " + (dollars >= 1e9m ? Fixed(dollars / 1e9m, 2) + " bi" : dollars >= 1e6m ? Fixed(dollars / 1e6m, 2) + " mi" : dollars >= 1e3m ? Fixed(dollars / 1e3m, 2) + " mil" : Fixed(dollars, 2));

    private static string Weight(decimal kg) => kg >= 1e9m ? Fixed(kg / 1e9m, 2) + " mi t" : kg >= 1e6m ? Fixed(kg / 1e6m, 2) + " mil t" : kg >= 1e3m ? Fixed(kg / 1e3m, 2) + " t" : Fixed(kg, 0) + " kg";
}
