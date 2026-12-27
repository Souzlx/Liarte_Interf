using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;

namespace LIARTE.Architecture.Tests;

public sealed partial class BoundaryTests
{
    private static readonly string Source = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(ThisFile())!, "..", "..", "src"));

    [Fact]
    public void Nucleo_e_modulo_nao_conhecem_a_interface()
    {
        Assert.DoesNotContain(References(typeof(Core.AppProfile).Assembly), IsUiOrStorage);
        Assert.DoesNotContain(References(typeof(Modules.Imports.Domain.ImportCatalog).Assembly), name => name.StartsWith("Avalonia", StringComparison.Ordinal));
        Assert.DoesNotContain(References(typeof(Modules.Inventory.Domain.InventoryData).Assembly), name => name.StartsWith("Avalonia", StringComparison.Ordinal));
        Assert.DoesNotContain(References(typeof(Design.Controls.ColumnChart).Assembly), name => name.StartsWith("LIARTE", StringComparison.Ordinal) || name.StartsWith("Microsoft.Data", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("LIARTE.Modules.Imports/Domain", "Microsoft.Data.Sqlite", "System.Net.Http", "HttpClient", "Imports.Application", "Imports.Infrastructure", "Avalonia")]
    [InlineData("LIARTE.Modules.Imports/Application", "Microsoft.Data.Sqlite", "System.Net.Http", "HttpClient", "Imports.Infrastructure", "Avalonia")]
    [InlineData("LIARTE.Modules.Imports.UI", "Microsoft.Data.Sqlite", "System.Net.Http", "HttpClient", "Imports.Infrastructure", "Imports.Reports", "SELECT ")]
    [InlineData("LIARTE.Modules.Imports.Reports", "Microsoft.Data.Sqlite", "System.Net.Http", "HttpClient", "Imports.Infrastructure", "Avalonia", "SELECT ")]
    [InlineData("LIARTE.Modules.Inventory/Domain", "System.IO", "System.Net.Http", "HttpClient", "Inventory.Application", "Inventory.Infrastructure", "LIARTE.Documents", "Modules.Imports", "Avalonia")]
    [InlineData("LIARTE.Modules.Inventory/Application", "System.Net.Http", "HttpClient", "Inventory.Infrastructure", "LIARTE.Documents", "Modules.Imports", "Avalonia")]
    [InlineData("LIARTE.Modules.Inventory/Infrastructure", "System.Net.Http", "HttpClient", "Modules.Imports", "Avalonia")]
    [InlineData("LIARTE.Modules.Inventory.UI", "System.Net.Http", "HttpClient", "Inventory.Infrastructure", "LIARTE.Documents", "Modules.Imports")]
    [InlineData("LIARTE.Modules.Assistant", "Microsoft.Data.Sqlite", "System.IO", "System.Net.Http", "HttpClient", "Imports.Infrastructure", "IImportStore", "SyncCoordinator", "IBackupService", "IImportExporter", "IQuerySessionStore", "Modules.Inventory", "Avalonia")]
    [InlineData("LIARTE.Modules.Assistant.UI", "Microsoft.Data.Sqlite", "System.IO", "System.Net.Http", "HttpClient", "Infrastructure", "IImportStore", "SyncCoordinator", "IBackupService", "Modules.Inventory")]
    [InlineData("LIARTE.Modules.Assistant.Model", "Microsoft.Data.Sqlite", "System.Net", "HttpClient", "http", "Modules.Imports", "Modules.Inventory", "ImportOperations", "IImportReader", "Avalonia")]
    [InlineData("LIARTE.Modules.Imports", "Modules.Inventory", "Modules.Assistant")]
    [InlineData("LIARTE.Modules.UI", "Modules.Imports", "Modules.Inventory", "Modules.Assistant", "Microsoft.Data.Sqlite", "HttpClient")]
    [InlineData("LIARTE.Desktop/Views", "Microsoft.Data.Sqlite", "HttpClient", "Imports.Infrastructure")]
    public void Camada_nao_usa_o_que_pertence_a_outra(string folder, params string[] forbidden)
    {
        var files = Files(folder);
        Assert.NotEmpty(files);
        Assert.All(files, file =>
        {
            var text = File.ReadAllText(file);
            Assert.All(forbidden, term => Assert.False(text.Contains(term, StringComparison.Ordinal), $"{Path.GetFileName(file)} usa {term}"));
        });
    }

    /// <summary>Quem abre um arquivo precisa saber para que serve cada tipo sem procurar em outro lugar.</summary>
    [Fact]
    public void Todo_tipo_explica_para_que_serve()
    {
        List<string> missing = [];
        foreach (var file in Directory.EnumerateDirectories(Source).SelectMany(folder => Files(Path.GetFileName(folder))))
        {
            var lines = File.ReadAllLines(file);
            for (var index = 0; index < lines.Length; index++)
            {
                if (TypeDeclaration().Match(lines[index]) is { Success: true } type)
                {
                    var above = index - 1;
                    while (above >= 0 && lines[above].TrimStart().StartsWith('['))
                    {
                        above--;
                    }

                    if (above < 0 || !lines[above].TrimStart().StartsWith("///", StringComparison.Ordinal))
                    {
                        missing.Add($"{Path.GetFileName(file)}: {type.Groups["nome"].Value}");
                    }
                }
            }
        }

        Assert.True(missing.Count == 0, "Sem <summary>:\n" + string.Join('\n', missing));
    }

    /// <summary>Ponto flutuante só existe para desenhar gráficos e páginas.</summary>
    [Fact]
    public void Valores_nunca_passam_por_ponto_flutuante()
    {
        var uses = Files("LIARTE.Core").Concat(Files("LIARTE.Documents")).Concat(Files("LIARTE.Modules.Inventory")).Concat(Files("LIARTE.Modules.Imports")).Concat(Files("LIARTE.Modules.Assistant")).Concat(Files("LIARTE.Modules.Imports.Reports").Where(file => Path.GetFileName(file) != "PdfReport.cs")).SelectMany(file => File.ReadLines(file).Select(line => (File: Path.GetFileName(file), Line: line)))
            .Where(item => FloatingPoint().IsMatch(CommentsAndStrings().Replace(item.Line, "")))
            .Select(item => $"{item.File}: {item.Line.Trim()}").ToArray();
        Assert.All(uses, use => Assert.Matches("ToPlotValue|Fraction|jitter|Aproxima", use));
        Assert.DoesNotContain(" REAL", File.ReadAllText(Path.Combine(Source, "LIARTE.Modules.Imports", "Infrastructure", "Schema.cs")));
    }

    /// <summary>A rede entra por um único ponto do aplicativo, e nenhum teste usa o transporte real.</summary>
    [Fact]
    public void Fonte_real_so_e_escolhida_na_composicao()
    {
        Assert.Equal(["AppHost.cs"], Files("LIARTE.Desktop").Concat(Files("LIARTE.Modules.Imports.UI"))
            .Where(file => File.ReadAllText(file).Contains("ComexApiSource", StringComparison.Ordinal)).Select(Path.GetFileName));
        Assert.Equal(["AppHost.cs"], Files("LIARTE.Desktop").Concat(Files("LIARTE.Modules.Assistant")).Concat(Files("LIARTE.Modules.Assistant.UI"))
            .Where(file => File.ReadAllText(file).Contains("LocalIntentModel", StringComparison.Ordinal)).Select(Path.GetFileName));
        var tests = Directory.GetFiles(Path.Combine(Source, "..", "tests"), "*.cs", SearchOption.AllDirectories).Where(file => Path.GetFileName(file) != "BoundaryTests.cs");
        Assert.All(tests, file => Assert.DoesNotContain("CreateHandler()", File.ReadAllText(file)));
    }

    [Fact]
    public void Pacotes_usam_versao_central_e_arquivo_de_bloqueio() =>
        Assert.All(Directory.GetFiles(Source, "*.csproj", SearchOption.AllDirectories), project =>
        {
            Assert.DoesNotMatch("PackageReference[^>]+Version=", File.ReadAllText(project));
            Assert.True(File.Exists(Path.Combine(Path.GetDirectoryName(project)!, "packages.lock.json")), project);
        });

    private static bool IsUiOrStorage(string name) => name.StartsWith("Avalonia", StringComparison.Ordinal) || name.StartsWith("Microsoft.Data", StringComparison.Ordinal);

    private static IEnumerable<string> References(Assembly assembly) => assembly.GetReferencedAssemblies().Select(reference => reference.Name!);

    private static string[] Files(string folder) =>
        [.. Directory.GetFiles(Path.Combine(Source, folder), "*.*", SearchOption.AllDirectories).Where(file => file.EndsWith(".cs", StringComparison.Ordinal) || file.EndsWith(".axaml", StringComparison.Ordinal))];

    private static string ThisFile([CallerFilePath] string path = "") => path;

    [GeneratedRegex(@"\b(double|float|decimal)\b")]
    private static partial Regex FloatingPoint();

    [GeneratedRegex("//.*$|\"[^\"]*\"")]
    private static partial Regex CommentsAndStrings();

    [GeneratedRegex(@"^\s*(?:public|internal)\s+(?:(?:static|sealed|abstract|partial|readonly)\s+)*(?:class|record struct|record|struct|interface|enum)\s+(?<nome>\w+)")]
    private static partial Regex TypeDeclaration();
}
