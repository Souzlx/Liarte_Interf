using System.Text;
using LIARTE.Modules.Assistant.Application;
using LLama;
using LLama.Common;
using LLama.Native;
using LLama.Sampling;
using Microsoft.Extensions.Logging;

namespace LIARTE.Modules.Assistant.Model;

/// <summary>
/// Modelo de linguagem que roda no processador deste computador, sem rede. É carregado na primeira frase não entendida;
/// sem o arquivo, ou se ele não abrir, a Lia responde só com as regras.
/// </summary>
public sealed class LocalRephraser(string file, ILogger<LocalRephraser> logger) : IRephraser, IDisposable
{
    public const string FileName = "lia.gguf";
    private const int MaximumTokens = 64;
    private const uint ContextTokens = 2048;
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(20);

    private readonly SemaphoreSlim _turn = new(1, 1);
    /// <summary>A biblioteca escreveria os seus próprios avisos fora do registro do LIARTE.</summary>
    static LocalRephraser() => NativeLibraryConfig.All.WithLogCallback((_, _) => { });

    private LLamaWeights? _weights;
    private bool _failed;

    public async Task<string> RephraseAsync(string question, CancellationToken cancellationToken)
    {
        if (_failed || !File.Exists(file))
        {
            return "";
        }

        await _turn.WaitAsync(cancellationToken).ConfigureAwait(false);
        using var limited = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        try
        {
            var parameters = Parameters();
            _weights ??= await LLamaWeights.LoadFromFileAsync(parameters, cancellationToken).ConfigureAwait(false);
            limited.CancelAfter(Limit);
            return await WriteAsync(_weights, parameters, question, limited.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return "";
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // Memória insuficiente, arquivo incompleto ou biblioteca bloqueada: a conversa continua sem o modelo. A pergunta não entra no registro.
            _failed = true;
            logger.LogWarning("Modelo local não disponível: {Kind}", exception.GetType().Name);
            return "";
        }
        finally
        {
            _turn.Release();
        }
    }

    public void Dispose()
    {
        _weights?.Dispose();
        _turn.Dispose();
    }

    /// <summary>Metade dos processadores lógicos: o computador continua respondendo enquanto a Lia pensa.</summary>
    private ModelParams Parameters()
    {
        var threads = Math.Clamp(Environment.ProcessorCount / 2, 1, 8);
        return new ModelParams(file) { ContextSize = ContextTokens, GpuLayerCount = 0, Threads = threads, BatchThreads = threads };
    }

    private static async Task<string> WriteAsync(LLamaWeights weights, ModelParams parameters, string question, CancellationToken cancellationToken)
    {
        using var sampling = new GreedySamplingPipeline { Grammar = new Grammar(RephrasePrompt.Grammar, "root") };
        var inference = new InferenceParams { MaxTokens = MaximumTokens, SamplingPipeline = sampling };
        var written = new StringBuilder();
        await foreach (var part in new StatelessExecutor(weights, parameters).InferAsync(RephrasePrompt.For(question), inference, cancellationToken).ConfigureAwait(false))
        {
            written.Append(part);
        }

        return RephrasePrompt.Read(written.ToString());
    }
}
