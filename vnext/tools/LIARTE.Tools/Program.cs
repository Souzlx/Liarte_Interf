using System.Globalization;
using LIARTE.Modules.Imports.Application;
using LIARTE.Tools;

// Ferramentas de desenvolvimento. Trabalham só com dados sintéticos e arquivos informados.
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
        default:
            Console.Error.WriteLine("""
                Uso:
                  semear ARQUIVO.sqlite3 REGISTROS     cria uma base sintética
                  medir ARQUIVO.sqlite3 REPETICOES     mede consultas (mediana e P95, em ms)
                  primeira-consulta ARQUIVO.sqlite3    mede uma consulta em um processo novo
                  atualizar ARQUIVO.sqlite3 REGISTROS SEMENTE       refaz a base com outra massa
                  ensaio-queda ARQUIVO.sqlite3 REGISTROS QUEDAS     derruba atualizações e confere a base
                  exportar ARQUIVO.jsonl REGISTROS     grava as mesmas linhas para a referência Python
                """);
            return 2;
    }
}
catch (Exception exception) when (exception is IOException or InvalidOperationException or FormatException or ImportStoreException or CoverageUnavailableException)
{
    Console.Error.WriteLine(exception.Message);
    return 1;
}
