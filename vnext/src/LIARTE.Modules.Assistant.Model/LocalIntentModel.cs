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

    /// <summary>Numa conversa não há o que confirmar: a resposta já é a resposta.</summary>
    internal const double TalkConfidence = 0.8;

    /// <summary>Diante de uma chance de alguém estar em perigo, melhor acolher à toa do que ignorar.</summary>
    internal const double DistressConfidence = 0.5;
    private const int BatchTokens = 128;

    /// <summary>Cabe a maior das instruções e a frase.</summary>
    private const int ContextTokens = 3072;
    private const int MaximumFailures = 3;
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(20);

    /// <summary>Uma conversa espera menos que uma pergunta.</summary>
    private static readonly TimeSpan TalkLimit = TimeSpan.FromSeconds(6);

    /// <summary>Uma versão nova do LIARTE tenta de novo.</summary>
    internal static readonly string Version = typeof(LocalIntentModel).Assembly.ManifestModule.ModuleVersionId.ToString("N");

    /// <summary>Tempo parado até devolver a memória.</summary>
    internal TimeSpan Idle { get; init; } = TimeSpan.FromMinutes(10);

    internal bool IsOpen => _session is not null;

    private readonly SemaphoreSlim _turn = new(1, 1);
    private readonly CancellationTokenSource _closing = new();
    private readonly string _openFile = Path.Combine(folder, "em-uso.txt");
    private Session? _session;
    private Timer? _release;
    private volatile bool _failed;

    /// <summary>A biblioteca escreveria os seus próprios avisos fora do registro do LIARTE.</summary>
    static LocalIntentModel() => NativeLibraryConfig.All.WithLogCallback((_, _) => { });

    public async Task<Intent?> GuessAsync(string question, CancellationToken cancellationToken)
    {
        var scores = await AskAsync(IntentPrompt.Prompt, question, Limit, cancellationToken).ConfigureAwait(false);
        var best = Array.IndexOf(scores, scores.DefaultIfEmpty().Max());
        return best >= 0 && scores[best] >= Confidence ? IntentPrompt.Labels[best].Intent : null;
    }

    public async Task<Topic?> SenseAsync(string said, CancellationToken cancellationToken)
    {
        var scores = await AskAsync(TalkPrompt.Prompt, said, TalkLimit, cancellationToken).ConfigureAwait(false);
        if (scores.Length == 0)
        {
            return null;
        }

        var best = Array.IndexOf(scores, scores.Max());
        return scores[Array.FindIndex(TalkPrompt.Labels, item => item.Topic == Topic.Distress)] >= DistressConfidence ? Topic.Distress
            : scores[best] >= TalkConfidence ? TalkPrompt.Labels[best].Topic : null;
    }

    /// <returns>Quanto o modelo aposta em cada rótulo; vazio quando ele não está disponível.</returns>
    private async Task<double[]> AskAsync(ClosedPrompt prompt, string said, TimeSpan limit, CancellationToken cancellationToken)
    {
        if (_failed || !File.Exists(file))
        {
            return [];
        }

        // Preparar pode demorar mais que a espera em um computador lento: continua por trás e serve à próxima pergunta.
        var work = Task.Run(() => WorkAsync(prompt, said), CancellationToken.None);
        try
        {
            return await work.WaitAsync(limit, cancellationToken).ConfigureAwait(false);
        }
        catch (TimeoutException)
        {
            return [];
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

    private async Task<double[]> WorkAsync(ClosedPrompt prompt, string said)
    {
        await _turn.WaitAsync().ConfigureAwait(false);
        try
        {
            if (_failed)
            {
                return [];
            }

            // Um erro dentro da biblioteca fecharia o programa sem passar por aqui. A marca impede que isso se repita sempre.
            Directory.CreateDirectory(folder);
            var failures = File.Exists(_openFile) && (await File.ReadAllTextAsync(_openFile).ConfigureAwait(false)).Split(' ') is [var version, var text] && version == Version && int.TryParse(text, out var count) ? count : 0;
            if (failures >= MaximumFailures)
            {
                _failed = true;
                logger.LogWarning("Modelo local desligado: o programa fechou {Count} vezes enquanto ele trabalhava", failures);
                return [];
            }

            await File.WriteAllTextAsync(_openFile, $"{Version} {failures + 1}").ConfigureAwait(false);
            _session ??= await Session.OpenAsync(file, folder, _closing.Token).ConfigureAwait(false);
            var scores = await _session.AskAsync(prompt, said, _closing.Token).ConfigureAwait(false);
            File.Delete(_openFile);
            _release ??= new Timer(_ => Release());
            _release.Change(Idle, Timeout.InfiniteTimeSpan);
            return scores;
        }
        catch (OperationCanceledException)
        {
            File.Delete(_openFile);
            return [];
        }
        catch (Exception exception)
        {
            // Memória insuficiente, arquivo incompleto ou biblioteca bloqueada: a conversa continua sem o modelo.
            _failed = true;
            File.Delete(_openFile);
            logger.LogWarning("Modelo local não disponível: {Kind}", exception.GetType().Name);
            return [];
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

    /// <summary>O modelo aberto, com as instruções de cada escolha processadas no primeiro uso.</summary>
    private sealed class Session : IDisposable
    {
        private readonly LLamaWeights _weights;
        private readonly LLamaContext _context;
        private readonly LLamaBatch _batch = new();
        private readonly string _file;
        private readonly string _folder;
        private readonly Dictionary<string, Prepared> _prepared = new(StringComparer.Ordinal);
        private int _position;

        private Session(LLamaWeights weights, ModelParams parameters, string file, string folder)
        {
            (_weights, _file, _folder) = (weights, file, folder);
            _context = weights.CreateContext(parameters);
        }

        public static async Task<Session> OpenAsync(string file, string folder, CancellationToken cancellationToken)
        {
            // Metade dos processadores lógicos: o computador continua respondendo enquanto a Lia pensa.
            var threads = Math.Clamp(Environment.ProcessorCount / 2, 1, 8);
            var parameters = new ModelParams(file) { ContextSize = ContextTokens, BatchSize = BatchTokens, GpuLayerCount = 0, Threads = threads, BatchThreads = threads };
            return new Session(await LLamaWeights.LoadFromFileAsync(parameters, cancellationToken).ConfigureAwait(false), parameters, file, folder);
        }

        public async Task<double[]> AskAsync(ClosedPrompt prompt, string said, CancellationToken cancellationToken)
        {
            if (!_prepared.TryGetValue(prompt.File, out var prepared))
            {
                prepared = await PrepareAsync(prompt, cancellationToken).ConfigureAwait(false);
                _prepared.Add(prompt.File, prepared);
            }

            _context.LoadState(prepared.State);
            _position = prepared.Length;
            await FeedAsync(_context.Tokenize(ClosedPrompt.For(said), addBos: false, special: true), cancellationToken).ConfigureAwait(false);
            return Scores(prepared.Labels);
        }

        public void Dispose()
        {
            foreach (var prepared in _prepared.Values)
            {
                prepared.State.Dispose();
            }

            _context.Dispose();
            _weights.Dispose();
        }

        /// <summary>Processa as instruções uma vez por computador; depois, lê do disco o que já foi feito, se estiver inteiro.</summary>
        private async Task<Prepared> PrepareAsync(ClosedPrompt prompt, CancellationToken cancellationToken)
        {
            LLamaToken[] labels = [.. prompt.Labels.Select(label => _context.Tokenize(label, addBos: false, special: false)[0])];
            if (labels.Distinct().Count() != labels.Length)
            {
                throw new InvalidDataException("Dois rótulos começam igual neste modelo.");
            }

            var preparedFile = Path.Combine(_folder, prompt.File);
            var tokens = _context.Tokenize(prompt.Opening, addBos: false, special: true);
            var key = SHA256.HashData(Encoding.UTF8.GetBytes($"{typeof(LLamaContext).Assembly.GetName().Version}|{ContextTokens}|{new FileInfo(_file).Length}|{File.GetLastWriteTimeUtc(_file).Ticks}|{prompt.Opening}"));
            if (File.Exists(preparedFile))
            {
                var saved = await File.ReadAllBytesAsync(preparedFile, cancellationToken).ConfigureAwait(false);
                if (saved.Length > 64 && saved.AsSpan(0, 32).SequenceEqual(key) && saved.AsSpan(32, 32).SequenceEqual(SHA256.HashData(saved.AsSpan(64))))
                {
                    using var stream = new MemoryStream(saved, 64, saved.Length - 64);
                    return new Prepared(labels, await LLamaContext.State.LoadAsync(stream).ConfigureAwait(false), tokens.Length);
                }
            }

            // Outra escolha pode ter passado por aqui: o contexto recomeça vazio.
            _context.NativeHandle.MemoryClear();
            _position = 0;
            await FeedAsync(tokens, cancellationToken).ConfigureAwait(false);
            var prepared = _context.GetState();
            using var state = new MemoryStream();
            await prepared.SaveAsync(state).ConfigureAwait(false);
            var content = state.ToArray();
            var temporary = preparedFile + ".tmp";
            await File.WriteAllBytesAsync(temporary, [.. key, .. SHA256.HashData(content), .. content], cancellationToken).ConfigureAwait(false);
            File.Move(temporary, preparedFile, overwrite: true);
            return new Prepared(labels, prepared, tokens.Length);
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
        private double[] Scores(LLamaToken[] labels)
        {
            var logits = _context.NativeHandle.GetLogitsIth(_batch.TokenCount - 1);
            var chosen = new double[labels.Length];
            for (var index = 0; index < chosen.Length; index++)
            {
                chosen[index] = logits[(int)labels[index]];
            }

            var highest = chosen.Max();
            var total = chosen.Sum(value => Math.Exp(value - highest));
            return [.. chosen.Select(value => Math.Exp(value - highest) / total)];
        }

        /// <param name="Labels">A primeira parte de cada rótulo.</param>
        /// <param name="State">O contexto depois das instruções.</param>
        /// <param name="Length">Quantas partes as instruções ocupam.</param>
        private sealed record Prepared(LLamaToken[] Labels, LLamaContext.State State, int Length);
    }
}
