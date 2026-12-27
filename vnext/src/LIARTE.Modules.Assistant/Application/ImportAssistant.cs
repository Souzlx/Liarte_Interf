using LIARTE.Modules.Assistant.Domain;
using LIARTE.Modules.Imports.Application;
using LIARTE.Modules.Imports.Domain;

namespace LIARTE.Modules.Assistant.Application;

public interface IAssistant
{
    /// <param name="text">Pergunta digitada.</param>
    /// <param name="previous">Última pergunta respondida nesta conversa.</param>
    /// <param name="cancellationToken">Interrompe a leitura.</param>
    Task<Reply> AskAsync(string text, ImportQuestion? previous, CancellationToken cancellationToken);
}

/// <summary>Responde com a base local de Importações. Não acessa a rede, não grava e não guarda as perguntas.</summary>
public sealed class ImportAssistant(IImportReader reader, IImportSnapshotReader snapshots, ImportCatalog catalog, TimeProvider time) : IAssistant
{
    private readonly ImportOperations _operations = new(reader, snapshots);
    private (string Digest, QuestionReader Reader)? _prepared;

    public async Task<Reply> AskAsync(string text, ImportQuestion? previous, CancellationToken cancellationToken)
    {
        var revision = await reader.GetActiveRevisionAsync(cancellationToken).ConfigureAwait(false);
        if (revision is null)
        {
            return new Reply(null, "A base de Importações ainda não foi baixada.");
        }

        var questions = await PrepareAsync(revision, cancellationToken).ConfigureAwait(false);
        var interpretation = questions.Read(text, previous, DateOnly.FromDateTime(time.GetLocalNow().DateTime));
        return interpretation.Question is { } question
            ? new Reply(await _operations.ExecuteAsync(question, revision, cancellationToken).ConfigureAwait(false))
            : new Reply(null, interpretation.Message);
    }

    /// <summary>Os nomes conhecidos vêm da própria revisão, então mudam com ela.</summary>
    private async Task<QuestionReader> PrepareAsync(RevisionInfo revision, CancellationToken cancellationToken)
    {
        if (_prepared is { } prepared && prepared.Digest == revision.Digest)
        {
            return prepared.Reader;
        }

        var general = await reader.GetOptionsAsync(revision.Coverage, ImportBase.General, cancellationToken).ConfigureAwait(false);
        var municipal = await reader.GetOptionsAsync(revision.Coverage, ImportBase.Municipal, cancellationToken).ConfigureAwait(false);
        var questions = await Task.Run(() => new QuestionReader(revision.Coverage, catalog, general, municipal), cancellationToken).ConfigureAwait(false);
        _prepared = (revision.Digest, questions);
        return questions;
    }
}
