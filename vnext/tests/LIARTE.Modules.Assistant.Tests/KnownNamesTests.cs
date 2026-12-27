using LIARTE.Modules.Assistant.Domain;
using LIARTE.Modules.Imports.Application;
using LIARTE.Modules.Imports.Domain;
using LIARTE.Modules.Imports.Infrastructure;

namespace LIARTE.Modules.Assistant.Tests;

/// <summary>Todo nome que a base traz precisa ser reconhecido e, se for um país, ter um continente.</summary>
public sealed class KnownNamesTests(ImportBaseFixture data)
{
    [Fact]
    public async Task Todo_nome_da_base_simulada_e_reconhecido() =>
        Assert.Empty(Failures(
            data.Questions, await data.Reader.GetOptionsAsync(data.Coverage, ImportBase.General, CancellationToken.None), await data.Reader.GetOptionsAsync(data.Coverage, ImportBase.Municipal, CancellationToken.None), data.Coverage));

    /// <summary>A tabela do Siscomex e, à parte, as variações do Comex Stat: as duas escrevem alguns países de jeitos diferentes.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void Todo_pais_da_lista_publica_e_reconhecido(int part)
    {
        using var text = new StreamReader(typeof(KnownNamesTests).Assembly.GetManifestResourceStream("paises.txt")!);
        var lines = text.ReadToEnd().ReplaceLineEndings("\n").Split("# Variações\n")[part].Split('\n', StringSplitOptions.RemoveEmptyEntries);
        var countries = new FilterOptions([], [.. lines.Where(line => line[0] != '#')], [], []);
        var failures = Failures(new QuestionReader(data.Coverage, ImportCatalog.Default("sintetica-nomes"), countries, countries), countries, countries, data.Coverage);
        Assert.True(failures.Count == 0, string.Join('\n', failures));
    }

    /// <summary>
    /// Confere uma base real sem copiar nada dela para o repositório: LIARTE_BASE aponta para uma cópia do arquivo
    /// importacoes.sqlite3. Rode depois de uma atualização que traga países ou locais novos.
    /// </summary>
    [Fact]
    public async Task Todo_nome_de_uma_base_real_e_reconhecido()
    {
        var path = Environment.GetEnvironmentVariable("LIARTE_BASE");
        Assert.SkipWhen(string.IsNullOrEmpty(path), "LIARTE_BASE não foi informada.");
        var catalog = ImportCatalog.Default(ComexApiSource.SourceName);
        var reader = new SqliteImportReader(path!, catalog);
        var coverage = (await reader.GetActiveRevisionAsync(CancellationToken.None))!.Coverage;
        var general = await reader.GetOptionsAsync(coverage, ImportBase.General, CancellationToken.None);
        var municipal = await reader.GetOptionsAsync(coverage, ImportBase.Municipal, CancellationToken.None);
        var failures = Failures(new QuestionReader(coverage, catalog, general, municipal), general, municipal, coverage);
        Assert.True(failures.Count == 0, $"{failures.Count} nomes não reconhecidos\n{string.Join('\n', failures)}");
    }

    private static List<string> Failures(QuestionReader questions, FilterOptions general, FilterOptions municipal, MonthRange coverage)
    {
        var failures = new List<string>();
        var today = new DateOnly(coverage.End.Year, coverage.End.Number, 28);
        void Check(string text, Func<Selection, IReadOnlyList<string>> filter, string expected, bool alone = true)
        {
            var interpretation = questions.Read($"importações {text} em {coverage.End.Year - 1}", null, today);
            var values = interpretation.Question is { } question ? filter(question.Selection) : [];
            var others = interpretation.Question is { } read ? read.Selection.Countries.Count + (read.Selection.Places.Count > 0 ? 0 : read.Selection.States.Count) + read.Selection.Places.Count + read.Selection.Codes.Count - values.Count : 0;
            if (!values.Contains(expected) || (alone && values.Count > 1) || others > 0)
            {
                failures.Add($"{text}: esperado {expected}; lido {(interpretation.Question is null ? interpretation.Message : QuestionTests.Describe(interpretation.Question))}");
            }
        }

        foreach (var country in general.Countries.Union(municipal.Countries).Where(name => name != "Brasil"))
        {
            Check($"de {country}", selection => selection.Countries, country);
            var plain = country.Split(" (")[0];
            if (plain.Split(", ") is [var name, var kind] && !country.Contains('('))
            {
                Check($"de {kind} {name}", selection => selection.Countries, country);
            }

            if (!Regions.Knows(country))
            {
                failures.Add($"{country}: sem continente");
            }
        }

        foreach (var state in general.States.Union(municipal.States).Where(code => code is not ("ND" or "EX")))
        {
            Check($"para {state}", selection => selection.States, state);
            Check($"para o estado {SourceLabels.StateNames.First(pair => pair.Value == state).Key.Replace("PARA", "PARÁ", StringComparison.Ordinal).Replace("PARÁIBA", "PARAIBA", StringComparison.Ordinal).Replace("PARÁNA", "PARANA", StringComparison.Ordinal)}", selection => selection.States, state);
        }

        foreach (var place in general.Places)
        {
            // Unidades da mesma cidade respondem juntas. "São Paulo" sozinho é a UF; "alfândega de São Paulo" é o local.
            var name = Application.ImportOperations.PlaceName(place);
            Check($"por {(name == "SAO PAULO" ? "alfândega de " : "")}{name}", selection => selection.Places, place, alone: false);
        }

        foreach (var place in municipal.Places)
        {
            Check($"da cidade de {place}", selection => selection.Places, place);
        }

        return failures;
    }
}
