using System.Diagnostics;
using System.Numerics;
using LIARTE.Modules.Imports.Application;
using LIARTE.Modules.Imports.Domain;
using LIARTE.Modules.Imports.Infrastructure;

namespace LIARTE.Tools;

/// <summary>
/// Encerra à força um processo que está atualizando a base e confere o que sobrou: a consulta precisa
/// devolver a revisão anterior inteira ou a nova inteira, com todas as linhas íntegras.
/// Cobre queda do processo; falta de energia depende do disco e não é simulada aqui.
/// </summary>
internal static class CrashTrial
{
    public static async Task UpdateAsync(string path, int records, int seed)
    {
        var store = new SqliteImportStore(path, VolumeSource.Catalog);
        var options = SyncOptions.Default with { FirstMonth = VolumeSource.Period.Start };
        await new ImportSynchronizer(store, new VolumeSource(records, seed), options).SynchronizeAsync(true, true, null, CancellationToken.None);
    }

    public static async Task<bool> RunAsync(string path, int records, int kills)
    {
        if (File.Exists(path))
        {
            throw new InvalidOperationException("O arquivo já existe. Escolha outro nome.");
        }

        var clock = Stopwatch.StartNew();
        await UpdateAsync(path, records, 0);
        var full = clock.Elapsed;
        var random = new Random(20260926);
        var (seed, killed, resumed, activations, failures) = (1, 0, 0, 0, 0);
        var previous = Expected(records, 0);
        var target = Expected(records, seed);
        while (killed < kills)
        {
            using var child = Process.Start(new ProcessStartInfo(Environment.ProcessPath!, ["atualizar", path, $"{records}", $"{seed}"]) { UseShellExecute = false })!;
            var delay = TimeSpan.FromMilliseconds(150 + (random.NextDouble() * full.TotalMilliseconds * 1.2));
            if (!child.WaitForExit(delay))
            {
                child.Kill();
                child.WaitForExit();
                killed++;
            }

            var pending = new SqliteImportStore(path, VolumeSource.Catalog).GetStatus().Pending;
            resumed += pending is { CompletedStages: > 0 } ? 1 : 0;
            var result = await new SqliteImportReader(path, VolumeSource.Catalog)
                .QueryAsync(new Selection { Period = VolumeSource.Period }, null, CancellationToken.None);
            var found = result.Analysis.Total.ValueCents;
            var intact = IsIntact(path);
            if (!intact || (found != previous && found != target))
            {
                failures++;
            }

            Console.WriteLine($"queda {killed,2} após {delay.TotalMilliseconds,5:0} ms: {(found == target ? "revisão nova" : found == previous ? "revisão anterior" : "TOTAL INESPERADO")}, " +
                $"{pending?.CompletedStages ?? 0} etapas guardadas, linhas {(intact ? "íntegras" : "DANIFICADAS")}");
            if (found == target)
            {
                activations++;
                previous = target;
                target = Expected(records, ++seed);
            }
        }

        await UpdateAsync(path, records, seed);
        Console.WriteLine($"{killed} quedas, {activations} ativações, {resumed} estados com etapas a retomar, {failures} inconsistências. Última atualização concluída normalmente.");
        return failures == 0;
    }

    private static BigInteger Expected(int records, int seed) => new VolumeSource(records, seed)
        .Generate(ImportBase.General, VolumeSource.Catalog.CodesFor(ImportBase.General), VolumeSource.Period)
        .Aggregate(BigInteger.Zero, (sum, fact) => sum + fact.FobCents + fact.FreightCents!.Value + fact.InsuranceCents!.Value);

    /// <summary>Criar uma cópia confere todas as linhas da revisão ativa contra o manifesto.</summary>
    private static bool IsIntact(string path)
    {
        var folder = Directory.CreateTempSubdirectory("liarte-queda-");
        try
        {
            return new SqliteBackupService(path, VolumeSource.Catalog, folder.FullName).EnsureBackup(CancellationToken.None) is not null;
        }
        catch (ImportStoreException)
        {
            return false;
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }
}
