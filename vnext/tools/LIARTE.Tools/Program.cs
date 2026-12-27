using System.Globalization;
using LIARTE.Modules.Imports.Application;
using LIARTE.Modules.Imports.Domain;
using LIARTE.Modules.Imports.Infrastructure;
using LIARTE.Tools;

// Ferramentas de desenvolvimento. Só as homologações com "--comex-real" acessam a rede; o restante usa dados sintéticos.
Console.OutputEncoding = System.Text.Encoding.UTF8;
try
{
    switch (args)
    {
        case ["semear", var path, var records]:
            await Benchmark.SeedAsync(path, int.Parse(records, CultureInfo.InvariantCulture));
            return 0;
        case ["medir", var path, var repetitions]:
            await Benchmark.MeasureAsync(path, int.Parse(repetitions, CultureInfo.InvariantCulture));
            return 0;
        case ["primeira-consulta", var path]:
            await Benchmark.ColdAsync(path);
            return 0;
        case ["atualizar", var path, var records, var seed]:
            await CrashTrial.UpdateAsync(path, int.Parse(records, CultureInfo.InvariantCulture), int.Parse(seed, CultureInfo.InvariantCulture));
            return 0;
        case ["ensaio-queda", var path, var records, var kills]:
            return await CrashTrial.RunAsync(path, int.Parse(records, CultureInfo.InvariantCulture), int.Parse(kills, CultureInfo.InvariantCulture)) ? 0 : 1;
        case ["exportar", var path, var records]:
            Benchmark.Export(path, int.Parse(records, CultureInfo.InvariantCulture));
            return 0;
        case ["medir-exportacao", var path, var destination, var logo]:
            await Benchmark.ExportReportAsync(path, destination, logo);
            return 0;
        case ["homologar", var folder, var ncm, var start, "--ensaio", var rows]:
            using (var document = System.Text.Json.JsonDocument.Parse(await File.ReadAllBytesAsync(rows)))
            {
                return await Homologation.RunAsync(
                    folder, ncm, Month.Parse(start), new SimulatedComexHandler(document.RootElement), true, Console.Out, CancellationToken.None) ? 0 : 1;
            }

        case ["homologar", var folder, var ncm, var start, "--comex-real"]:
            return await Homologation.RunAsync(folder, ncm, Month.Parse(start), ComexApiSource.CreateHandler(), false, Console.Out, CancellationToken.None) ? 0 : 1;
        case ["homologar-catalogo", var folder, "--comex-real"]:
            return await Homologation.RunCatalogAsync(folder, ComexApiSource.CreateHandler(), false, Console.Out, CancellationToken.None) ? 0 : 1;
        case ["conferir-estoque", var path, var expected]:
            return await InventoryTrial.RunAsync(path, expected) ? 0 : 1;
        default:
            Console.Error.WriteLine("""
                Uso:
                  semear ARQUIVO.sqlite3 REGISTROS     cria uma base sintética
                  medir ARQUIVO.sqlite3 REPETICOES     mede consultas (mediana e P95, em ms)
                  primeira-consulta ARQUIVO.sqlite3    mede uma consulta em um processo novo
                  atualizar ARQUIVO.sqlite3 REGISTROS SEMENTE       refaz a base com outra massa
                  ensaio-queda ARQUIVO.sqlite3 REGISTROS QUEDAS     derruba atualizações e confere a base
                  exportar ARQUIVO.jsonl REGISTROS     grava as mesmas linhas para a referência Python
                  medir-exportacao ARQUIVO.sqlite3 DESTINO.xlsx|.pdf MARCA.png      exporta 12 meses
                  homologar PASTA NCM MES --ensaio LINHAS.json      ensaia a homologação sem rede
                  homologar PASTA NCM MES --comex-real              consulta o Comex Stat (exige autorização)
                  homologar-catalogo PASTA --comex-real             carga integral, cerca de 64 pedidos (exige autorização)
                  conferir-estoque BASE.liarte ESPERADO.json        compara com a referência Python, sem exibir dados
                """);
            return 2;
    }
}
catch (Exception exception) when (exception is IOException or InvalidOperationException or FormatException or ImportStoreException or CoverageUnavailableException or SourceUnavailableException or ImportContractException or LIARTE.Modules.Inventory.Domain.InventoryException)
{
    Console.Error.WriteLine(exception.Message);
    return 1;
}
