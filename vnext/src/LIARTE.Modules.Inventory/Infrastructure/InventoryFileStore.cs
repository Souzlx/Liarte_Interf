using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using LIARTE.Modules.Inventory.Application;
using LIARTE.Modules.Inventory.Domain;

namespace LIARTE.Modules.Inventory.Infrastructure;

/// <summary>Guarda no perfil uma cópia idêntica do último arquivo aceito e das dez bases anteriores.</summary>
/// <param name="directory">Pasta de dados do perfil.</param>
/// <param name="simulated">Quando informado, só aceita bases sintéticas (verdadeiro) ou reais (falso).</param>
/// <param name="initial">Base usada enquanto nenhuma foi escolhida. Só o perfil de demonstração fornece uma.</param>
/// <param name="time">Relógio.</param>
public sealed partial class InventoryFileStore(string directory, bool? simulated = null, Func<InventoryData>? initial = null, TimeProvider? time = null) : IInventoryStore
{
    public const int MaximumCopies = 10;
    private readonly TimeProvider _time = time ?? TimeProvider.System;
    private readonly string _copies = Path.Combine(directory, "estoque-anteriores");
    private readonly string _path = Path.Combine(directory, "estoque.liarte");

    public Task<InventoryData?> LoadAsync(CancellationToken cancellationToken) => Task.Run(() =>
    {
        if (!File.Exists(_path))
        {
            return initial?.Invoke();
        }

        return InventoryReader.Read(ReadFile(_path), cancellationToken);
    }, cancellationToken);

    public Task<InventoryData> ImportAsync(string path, CancellationToken cancellationToken) => Task.Run(() => Replace(ReadFile(path), cancellationToken), cancellationToken);

    public Task<IReadOnlyList<InventoryCopy>> CopiesAsync(CancellationToken cancellationToken) => Task.Run<IReadOnlyList<InventoryCopy>>(() =>
    {
        var active = File.Exists(_path) ? Digest(ReadFile(_path)) : "";
        cancellationToken.ThrowIfCancellationRequested();
        return [.. Copies().Where(copy => copy.Digest != active).Select(copy => copy.Info)];
    }, cancellationToken);

    public Task<InventoryData> RestoreAsync(InventoryCopy copy, CancellationToken cancellationToken) => Task.Run(() =>
    {
        // Só nomes criados aqui são aceitos: o identificador nunca vira um caminho arbitrário.
        var known = Copies().FirstOrDefault(item => item.Info.Id == copy.Id) ?? throw new InventoryException("Esta base anterior não existe mais.");
        var content = ReadFile(Path.Combine(_copies, known.Info.Id));
        return Digest(content) == known.Digest ? Replace(content, cancellationToken) : throw new InventoryException("Esta base anterior foi alterada fora do LIARTE e não pode ser usada.");
    }, cancellationToken);

    private InventoryData Replace(byte[] content, CancellationToken cancellationToken)
    {
        // O que é validado é exatamente o que fica guardado, mesmo que o original mude no meio.
        var data = InventoryReader.Read(content, cancellationToken);
        if (simulated is { } expected && data.IsSimulated != expected)
        {
            throw new InventoryException(expected ? "A demonstração só abre bases sintéticas. Use o LIARTE normal para esta base." : "Esta base é de demonstração e não pode ser usada como estoque real.");
        }

        cancellationToken.ThrowIfCancellationRequested();
        try
        {
            // A troca só acontece depois que a base atual está a salvo.
            KeepActive(Digest(content), cancellationToken);
            AtomicFile.Write(_path, content);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new InventoryException("Não foi possível guardar a base de estoque. Confira o espaço em disco.", exception);
        }

        RemoveOldest();
        return data;
    }

    private void KeepActive(string replacement, CancellationToken cancellationToken)
    {
        if (!File.Exists(_path) || ReadFile(_path) is var active && Digest(active) is var digest && digest == replacement)
        {
            return;
        }

        string name;
        try
        {
            var data = InventoryReader.Read(active, cancellationToken);
            name = string.Create(CultureInfo.InvariantCulture, $"{_time.GetUtcNow():yyyyMMdd'T'HHmmssfff'Z'}_{data.AsOf:yyyy-MM-dd}_{digest}.liarte");
        }
        catch (InventoryException)
        {
            // Uma base ilegível não pode ser reaberta aqui, mas também não é apagada.
            name = $"ilegivel_{digest}.liarte";
        }

        var repeated = Copies().Where(copy => copy.Digest == digest).ToArray();
        AtomicFile.Write(Path.Combine(_copies, name), active);
        foreach (var copy in repeated.Where(copy => copy.Info.Id != name))
        {
            File.Delete(Path.Combine(_copies, copy.Info.Id));
        }
    }

    private void RemoveOldest()
    {
        try
        {
            foreach (var copy in Copies().Skip(MaximumCopies))
            {
                File.Delete(Path.Combine(_copies, copy.Info.Id));
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Uma cópia a mais não atrapalha; a próxima troca tenta de novo.
        }
    }

    private IReadOnlyList<Copy> Copies() => !Directory.Exists(_copies) ? [] : [.. Directory.EnumerateFiles(_copies, "*.liarte").Select(path => Path.GetFileName(path))
        .Select(name => (Name: name, Match: CopyName().Match(name))).Where(item => item.Match.Success)
        .Select(item => (item.Name, Digest: item.Match.Groups["digest"].Value,
            HasDate: DateOnly.TryParseExact(item.Match.Groups["asOf"].Value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var asOf), AsOf: asOf,
            HasTime: DateTimeOffset.TryParseExact(item.Match.Groups["time"].Value, "yyyyMMdd'T'HHmmssfff'Z'", CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var time), Time: time))
        .Where(item => item is { HasDate: true, HasTime: true }).OrderByDescending(item => item.Name, StringComparer.Ordinal)
        .Select(item => new Copy(new InventoryCopy(item.Name, item.AsOf, item.Time), item.Digest))];

    private static string Digest(byte[] content) => Convert.ToHexStringLower(SHA256.HashData(content));

    [GeneratedRegex("^(?<time>[0-9]{8}T[0-9]{9}Z)_(?<asOf>[0-9]{4}-[0-9]{2}-[0-9]{2})_(?<digest>[0-9a-f]{64})\\.liarte$", RegexOptions.CultureInvariant)]
    private static partial Regex CopyName();

    private sealed record Copy(InventoryCopy Info, string Digest);

    private static byte[] ReadFile(string path)
    {
        try
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            if (stream.Length > InventoryReader.MaximumCompressed)
            {
                throw new InventoryException("A base ultrapassa o tamanho permitido.");
            }

            var content = new byte[stream.Length];
            stream.ReadExactly(content);
            return content;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new InventoryException("Não foi possível abrir o arquivo. Confira se ele ainda existe e se você tem acesso.", exception);
        }
    }
}

/// <summary>Um arquivo ausente ou danificado volta aos limites padrão; é uma preferência, não um dado.</summary>
public sealed class AlertPolicyStore(string directory) : IAlertPolicyStore
{
    private readonly string _path = Path.Combine(directory, "estoque-alertas.json");

    public AlertPolicy Load()
    {
        try
        {
            using var document = JsonDocument.Parse(File.ReadAllBytes(_path));
            return new AlertPolicy(document.RootElement.GetProperty("staleDays").GetInt32(), document.RootElement.GetProperty("coverageDays").GetInt32());
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException or KeyNotFoundException
            or InvalidOperationException or FormatException or ArgumentOutOfRangeException)
        {
            return AlertPolicy.Default;
        }
    }

    public void Save(AlertPolicy policy)
    {
        try
        {
            AtomicFile.Write(_path, JsonSerializer.SerializeToUtf8Bytes(new { staleDays = policy.StaleDays, coverageDays = policy.CoverageDays }));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Os limites continuam valendo nesta sessão.
        }
    }
}
