using LIARTE.Modules.Assistant.Domain;
using LIARTE.Modules.Imports.Application;
using LIARTE.Modules.Imports.Domain;

namespace LIARTE.Modules.Assistant.Application;

/// <summary>Contrato entre a conversa e as respostas. Recebe texto e devolve uma resposta com números prontos ou o motivo da recusa.</summary>
public interface IAssistant
{
    Lessons Learned { get; }

    /// <param name="text">Pergunta digitada.</param>
    /// <param name="previous">Última pergunta respondida nesta conversa.</param>
    /// <param name="cancellationToken">Interrompe a leitura.</param>
    Task<Reply> AskAsync(string text, ImportQuestion? previous, CancellationToken cancellationToken);

    /// <summary>Guarda a lição se o significado for compreensível; devolve o motivo quando não for.</summary>
    Task<string> TeachAsync(Lesson lesson, ImportQuestion? previous, CancellationToken cancellationToken);

    void Forget(Lesson lesson);

    void Like(string question, bool liked);
}

/// <summary>Onde fica o que o usuário ensinou.</summary>
public interface ILessonStore
{
    Lessons Load();

    void Save(Lessons lessons);
}

/// <summary>
/// Responde com a base local de Importações. Não acessa a rede. Só guarda o que o usuário mandar guardar:
/// uma correção ou uma pergunta marcada como certa.
/// </summary>
public sealed class ImportAssistant(IImportReader reader, IImportSnapshotReader snapshots, ImportCatalog catalog, ILessonStore store, TimeProvider time) : IAssistant
{
    private const string MissingBase = "A base de Importações ainda não foi baixada.";
    private readonly ImportOperations _operations = new(reader, snapshots);
    private (string Digest, QuestionReader Reader)? _prepared;
    private Lessons? _learned;

    public Lessons Learned => _learned ??= store.Load();

    private DateOnly Today => DateOnly.FromDateTime(time.GetLocalNow().DateTime);

    public async Task<Reply> AskAsync(string text, ImportQuestion? previous, CancellationToken cancellationToken)
    {
        // O limite vale para o que foi digitado; uma lição pode alongar o texto.
        var (taught, used) = text.Length > QuestionReader.MaximumLength ? (text, []) : Learned.Apply(text);
        var command = text.Length > QuestionReader.MaximumLength ? null : CommandReader.Read(taught);
        if (command is { Question: "" })
        {
            // Comandos não dependem da base: abrir Preferências é o caminho para baixá-la.
            return command.Command == AssistantCommand.OpenAnswer && previous is null
                ? new Reply(null, "Faça uma pergunta antes.")
                : new Reply(null, command.Message) { Command = command.Command, Used = used };
        }

        var revision = await reader.GetActiveRevisionAsync(cancellationToken).ConfigureAwait(false);
        if (revision is null)
        {
            return new Reply(null, MissingBase);
        }

        var questions = await PrepareAsync(revision, cancellationToken).ConfigureAwait(false);
        taught = command?.Question ?? taught;
        var interpretation = questions.Read(taught, previous, Today);
        return interpretation.Question is { } question
            ? new Reply(await _operations.ExecuteAsync(question, revision, cancellationToken).ConfigureAwait(false)) { Command = command?.Command ?? AssistantCommand.None, Used = used, Follows = interpretation.Follows }
            : new Reply(null, interpretation.Message) { Used = used, Unknown = interpretation.Unknown };
    }

    public async Task<string> TeachAsync(Lesson lesson, ImportQuestion? previous, CancellationToken cancellationToken)
    {
        lesson = lesson with { Said = lesson.Said.Trim(), Meaning = lesson.Meaning.Trim() };
        if (CommandReader.Read(lesson.Meaning) is { Question: "", Command: not AssistantCommand.None })
        {
            Save(Learned.With(lesson));
            return "";
        }

        var revision = await reader.GetActiveRevisionAsync(cancellationToken).ConfigureAwait(false);
        if (revision is null)
        {
            return MissingBase;
        }

        // O significado precisa ser entendido sem ajuda de outra lição, para nenhuma depender de outra.
        var questions = await PrepareAsync(revision, cancellationToken).ConfigureAwait(false);
        var interpretation = questions.Read(lesson.Meaning, lesson.IsWholeQuestion ? previous : null, Today);
        if (interpretation.Question is null)
        {
            return interpretation.Message;
        }

        Save(Learned.With(lesson));
        return "";
    }

    public void Forget(Lesson lesson) => Save(Learned.Without(lesson));

    public void Like(string question, bool liked) => Save(Learned.WithLiked(question, liked));

    private void Save(Lessons lessons)
    {
        store.Save(lessons);
        _learned = lessons;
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
