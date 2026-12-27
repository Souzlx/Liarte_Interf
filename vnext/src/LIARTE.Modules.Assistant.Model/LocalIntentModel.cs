using System.Security.Cryptography;
using System.Text;
using LIARTE.Modules.Assistant.Application;
using LIARTE.Modules.Assistant.Domain;
using LLama;
using LLama.Common;
using LLama.Native;
using Microsoft.Extensions.Logging;

namespace LIARTE.Modules.Assistant.Model;

/// <summary>
/// Modelo de linguagem que roda no processador deste computador, sem rede. É aberto na primeira frase não entendida e
/// solto depois de um tempo parado. Sem o arquivo, ou se ele não abrir, a Lia responde só com as regras.
/// </summary>
/// <param name="file">Arquivo do modelo, ao lado do programa.</param>
/// <param name="folder">Onde guardar as instruções já processadas.</param>
/// <param name="logger">Registro técnico; a pergunta nunca entra nele.</param>
public sealed class LocalIntentModel(string file, string folder, ILogger<LocalIntentModel> logger) : IIntentModel, IDisposable
{
    public const string FileName = "lia.gguf";

    /// <summary>Abaixo disso, uma sugestão errada incomoda mais do que ajuda.</summary>
    internal const double Confidence = 0.5;
    private const int BatchTokens = 128;
    private const int MaximumFailures = 3;
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(20);

    /// <summary>Uma versão nova do LIARTE tenta de novo.</summary>
    internal static readonly string Version = typeof(LocalIntentModel).Assembly.ManifestModule.ModuleVersionId.ToString("N");

    /// <summary>Tempo parado até devolver a memória.</summary>
    internal TimeSpan Idle { get; init; } = TimeSpan.FromMinutes(10);

    internal bool IsOpen => _session is not null;

    private readonly SemaphoreSlim _turn = new(1, 1);
    private readonly CancellationTokenSource _closing = new();
    private readonly string _preparedFile = Path.Combine(folder, "preparado.bin");
    private readonly string _openFile = Path.Combine(folder, "em-uso.txt");
    private Session? _session;
    private Timer? _release;
    private volatile bool _failed;

    /// <summary>A biblioteca escreveria os seus próprios avisos fora do registro do LIARTE.</summary>
    static LocalIntentModel() => NativeLibraryConfig.All.WithLogCallback((_, _) => { });

    public async Task<Intent?> GuessAsync(string question, CancellationToken cancellationToken)
    {
        if (_failed || !File.Exists(file))
        {
            return null;
        }

        // Preparar pode demorar mais que a espera em um computador lento: continua por trás e serve à próxima pergunta.
        var work = Task.Run(() => WorkAsync(question), CancellationToken.None);
        try
        {
            return await work.WaitAsync(Limit, cancellationToken).ConfigureAwait(false);
        }
        catch (TimeoutException)
        {
            return null;
        }
    }

    public void Dispose()
    {
        _closing.Cancel();
        _turn.Wait();
        _release?.Dispose();
        _session?.Dispose();
        _session = null;
        _failed = true;
        _turn.Release();
    }

    private async Task<Intent?> WorkAsync(string question)
    {
        await _turn.WaitAsync().ConfigureAwait(false);
        try
        {
            if (_failed)
            {
                return null;
            }

            // Um erro dentro da biblioteca fecharia o programa sem passar por aqui. A marca impede que isso se repita sempre.
            Directory.CreateDirectory(folder);
            var failures = File.Exists(_openFile) && (await File.ReadAllTextAsync(_openFile).ConfigureAwait(false)).Split(' ') is [var version, var text] && version == Version && int.TryParse(text, out var count) ? count : 0;
            if (failures >= MaximumFailures)
            {
                _failed = true;
                logger.LogWarning("Modelo local desligado: o programa fechou {Count} vezes enquanto ele trabalhava", failures);
                return null;
            }

            await File.WriteAllTextAsync(_openFile, $"{Version} {failures + 1}").ConfigureAwait(false);
            _session ??= await Session.OpenAsync(file, _preparedFile, _closing.Token).ConfigureAwait(false);
            var intent = await _session.GuessAsync(question, _closing.Token).ConfigureAwait(false);
            File.Delete(_openFile);
            _release ??= new Timer(_ => Release());
            _release.Change(Idle, Timeout.InfiniteTimeSpan);
            return intent;
        }
        catch (OperationCanceledException)
        {
            File.Delete(_openFile);
            return null;
        }
        catch (Exception exception)
        {
            // Memória insuficiente, arquivo incompleto ou biblioteca bloqueada: a conversa continua sem o modelo.
            _failed = true;
            File.Delete(_openFile);
            logger.LogWarning("Modelo local não disponível: {Kind}", exception.GetType().Name);
            return null;
        }
        finally
        {
            _turn.Release();
        }
    }

    /// <summary>Devolve a memória depois de um tempo sem uso.</summary>
    private void Release()
    {
        if (_turn.Wait(0))
        {
            _session?.Dispose();
            _session = null;
            _turn.Release();
        }
    }

    /// <summary>O modelo aberto, com as instruções já processadas.</summary>
    private sealed class Session : IDisposable
    {
        private readonly LLamaWeights _weights;
        private readonly LLamaContext _context;
        private readonly LLamaBatch _batch = new();
        private readonly LLamaToken[] _labels;
        private LLamaContext.State? _prepared;
        private int _position;

        private Session(LLamaWeights weights, ModelParams parameters)
        {
            _weights = weights;
            _context = weights.CreateContext(parameters);
            _labels = [.. IntentPrompt.Labels.Select(item => _context.Tokenize(item.Label, addBos: false, special: false)[0])];
            if (_labels.Distinct().Count() != _labels.Length)
            {
                throw new InvalidDataException("Dois rótulos começam igual neste modelo.");
            }
        }

        public static async Task<Session> OpenAsync(string file, string preparedFile, CancellationToken cancellationToken)
        {
            // Metade dos processadores lógicos: o computador continua respondendo enquanto a Lia pensa.
            var threads = Math.Clamp(Environment.ProcessorCount / 2, 1, 8);
            var parameters = new ModelParams(file) { ContextSize = 2048, BatchSize = BatchTokens, GpuLayerCount = 0, Threads = threads, BatchThreads = threads };
            var session = new Session(await LLamaWeights.LoadFromFileAsync(parameters, cancellationToken).ConfigureAwait(false), parameters);
            try
            {
                await session.PrepareAsync(file, preparedFile, cancellationToken).ConfigureAwait(false);
                return session;
            }
            catch
            {
                session.Dispose();
                throw;
            }
        }

        public async Task<Intent?> GuessAsync(string question, CancellationToken cancellationToken)
        {
            _context.LoadState(_prepared!);
            var opening = _position;
            try
            {
                await FeedAsync(_context.Tokenize(IntentPrompt.For(question), addBos: false, special: true), cancellationToken).ConfigureAwait(false);
            }
            finally
            {
                _position = opening;
            }

            var scores = Scores();
            var best = Enumerable.Range(0, scores.Length).MaxBy(index => scores[index]);
            return scores[best] >= Confidence ? IntentPrompt.Labels[best].Intent : null;
        }

        public void Dispose()
        {
            _prepared?.Dispose();
            _context.Dispose();
            _weights.Dispose();
        }

        /// <summary>Processa as instruções uma vez por computador; depois, lê do disco o que já foi feito, se estiver inteiro.</summary>
        private async Task PrepareAsync(string file, string preparedFile, CancellationToken cancellationToken)
        {
            var tokens = _context.Tokenize(IntentPrompt.Opening, addBos: false, special: true);
            var key = SHA256.HashData(Encoding.UTF8.GetBytes($"{typeof(LLamaContext).Assembly.GetName().Version}|{new FileInfo(file).Length}|{File.GetLastWriteTimeUtc(file).Ticks}|{IntentPrompt.Opening}"));
            if (File.Exists(preparedFile))
            {
                var saved = await File.ReadAllBytesAsync(preparedFile, cancellationToken).ConfigureAwait(false);
                if (saved.Length > 64 && saved.AsSpan(0, 32).SequenceEqual(key) && saved.AsSpan(32, 32).SequenceEqual(SHA256.HashData(saved.AsSpan(64))))
                {
                    using var stream = new MemoryStream(saved, 64, saved.Length - 64);
                    _prepared = await LLamaContext.State.LoadAsync(stream).ConfigureAwait(false);
                    _position = tokens.Length;
                    return;
                }
            }

            await FeedAsync(tokens, cancellationToken).ConfigureAwait(false);
            _prepared = _context.GetState();
            using var state = new MemoryStream();
            await _prepared.SaveAsync(state).ConfigureAwait(false);
            var content = state.ToArray();
            var temporary = preparedFile + ".tmp";
            await File.WriteAllBytesAsync(temporary, [.. key, .. SHA256.HashData(content), .. content], cancellationToken).ConfigureAwait(false);
            File.Move(temporary, preparedFile, overwrite: true);
        }

        private async Task FeedAsync(LLamaToken[] tokens, CancellationToken cancellationToken)
        {
            for (var start = 0; start < tokens.Length; start += BatchTokens)
            {
                cancellationToken.ThrowIfCancellationRequested();
                _batch.Clear();
                foreach (var index in Enumerable.Range(start, Math.Min(BatchTokens, tokens.Length - start)))
                {
                    _batch.Add(tokens[index], _position++, LLamaSeqId.Zero, index == tokens.Length - 1);
                }

                if (await _context.DecodeAsync(_batch, CancellationToken.None).ConfigureAwait(false) is not DecodeResult.Ok and var result)
                {
                    throw new InvalidOperationException($"Leitura interrompida: {result}.");
                }
            }
        }

        /// <summary>Quanto o modelo aposta em cada rótulo, somando um.</summary>
        private double[] Scores()
        {
            var logits = _context.NativeHandle.GetLogitsIth(_batch.TokenCount - 1);
            var chosen = new double[_labels.Length];
            for (var index = 0; index < chosen.Length; index++)
            {
                chosen[index] = logits[(int)_labels[index]];
            }

            var highest = chosen.Max();
            var total = chosen.Sum(value => Math.Exp(value - highest));
            return [.. chosen.Select(value => Math.Exp(value - highest) / total)];
        }
    }
}
