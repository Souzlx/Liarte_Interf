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

    /// <summary>Esquece o nome ou o tom de quem conversa.</summary>
    void Forget(Trait trait);

    void Like(string question, bool liked);
}

/// <summary>Onde fica o que o usuário ensinou.</summary>
public interface ILessonStore
{
    Lessons Load();

    void Save(Lessons lessons);
}

/// <summary>
/// Reconhece, neste computador, o tipo de uma pergunta ou de uma conversa que as regras não entenderam. Não vê a base, não escreve texto e
/// não calcula: a frase sugerida é montada pelas regras, e a resposta de uma conversa é um texto da Lia.
/// </summary>
public interface IIntentModel
{
    /// <returns>O tipo, ou nulo quando não há modelo ou ele não tem confiança.</returns>
    Task<Intent?> GuessAsync(string question, CancellationToken cancellationToken);

    /// <returns>O que a pessoa quis dizer, ou nulo quando é outro assunto, não há modelo ou ele não tem confiança.</returns>
    Task<Topic?> SenseAsync(string said, CancellationToken cancellationToken);
}

/// <summary>
/// Responde com a base local de Importações. Não acessa a rede. Guarda o que o usuário mandar guardar, uma correção ou
/// uma pergunta marcada como certa, e o jeito de falar com ele (<see cref="Manner"/>), sem o texto das conversas.
/// </summary>
public sealed class ImportAssistant(IImportReader reader, IImportSnapshotReader snapshots, ImportCatalog catalog, ILessonStore store, IIntentModel model, TimeProvider time) : IAssistant
{
    private const string MissingBase = "A base de Importações ainda não foi baixada.";

    /// <summary>Recusas que não dizem o que fazer; a explicação de uso, quando existe, ajuda mais.</summary>
    private static readonly string[] Hints = [QuestionReader.ExportHint, QuestionReader.ExclusionHint, QuestionReader.ReasonHint, QuestionReader.ReadOnlyHint, QuestionReader.ScopeHint];

    /// <summary>Espera por uma sugestão quando a frase não fala de importações.</summary>
    private static readonly TimeSpan ElsewhereLimit = TimeSpan.FromSeconds(4);

    private readonly ImportOperations _operations = new(reader, snapshots);
    private readonly Lock _saving = new();
    private (string Digest, QuestionReader Reader)? _prepared;
    private Lessons? _learned;

    public Lessons Learned => _learned ??= store.Load();

    private DateOnly Today => DateOnly.FromDateTime(time.GetLocalNow().DateTime);

    public async Task<Reply> AskAsync(string text, ImportQuestion? previous, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(text);
        text = text.Length > QuestionReader.MaximumLength ? text : Typed.Clean(text);
        if (text.Length > QuestionReader.MaximumLength || Courtesy.Clean(text) is not { Crossed: true, Text: var clean })
        {
            return await ReadAsync(text, previous, canSuggest: true, cancellationToken).ConfigureAwait(false);
        }

        // O palavrão não muda o que foi pedido: a pergunta é respondida sem ele.
        if (SmallTalk.IsEmpty(clean) || SmallTalk.Read(clean) is not null)
        {
            return new Reply(null, Speak(new Talk([Topic.Offense]), "")) { Crossed = true };
        }

        var reply = await ReadAsync(clean, previous, canSuggest: false, cancellationToken).ConfigureAwait(false);
        return (reply.Answer, reply.Command, reply.Message) switch
        {
            (not null, _, _) => reply with { Message = SmallTalk.Remind(Learned.Manner), Crossed = true },
            _ when reply.Screen != AssistantCommand.None || reply.Informs => reply with { Crossed = true },
            (_, AssistantCommand.None, not MissingBase) => new Reply(null, "Vamos manter a conversa respeitosa. Pode fazer a pergunta de outro jeito?") { Crossed = true },
            _ => reply with { Crossed = true },
        };
    }

    private async Task<Reply> ReadAsync(string text, ImportQuestion? previous, bool canSuggest, CancellationToken cancellationToken)
    {
        // O limite vale para o que foi digitado; uma lição pode alongar o texto.
        var (taught, used) = text.Length > QuestionReader.MaximumLength ? (text, []) : Learned.Apply(text);
        taught = text.Length > QuestionReader.MaximumLength ? taught : WholeRequests.Expand(taught);
        var command = text.Length > QuestionReader.MaximumLength ? null : CommandReader.Read(taught);

        // "Claro", sozinho, concorda; "escuro" e "tema claro" pedem o tema.
        command = SmallTalk.Spoken(taught) == "claro" ? null : command;

        // "Terminei por hoje" e "você fala inglês" são conversa por inteiro: nenhuma palavra delas pede outra coisa.
        if (command is null or { Question.Length: > 0 } && text.Length <= QuestionReader.MaximumLength && SmallTalk.Read(taught) is { } plain && SmallTalk.IsPlain(plain))
        {
            return new Reply(null, Speak(plain, text)) { Used = used };
        }

        // "Como exporto?" recebe a explicação; "mude para o modo escuro" e "como abro o estoque?" são atendidos na hora.
        var help = text.Length <= QuestionReader.MaximumLength && UsageHelp.Read(taught) is { } found
            && (found.Explains || command is null or { Command: AssistantCommand.None } or { Question.Length: > 0 })
            && (found.IsSpecific || SmallTalk.Read(taught) is null) ? found : null;
        if (command is null && text.Length <= QuestionReader.MaximumLength && TradeTerms.Define(taught) is { } meaning)
        {
            return new Reply(null, $"{Greet(text)} {meaning}".TrimStart()) { Used = used, Informs = true };
        }

        if (help is { IsClear: true } || (help is not null && command is not null))
        {
            return Explain(help, text, used);
        }

        // Uma gentileza também não depende da base.
        if (command is null && help is null && text.Length <= QuestionReader.MaximumLength && SmallTalk.Read(taught) is { } talk)
        {
            return new Reply(null, Speak(talk, text)) { Used = used };
        }

        // "Preciso de licença para importar acetona?" não pede quanto foi importado.
        if (command is null && help is null && text.Length <= QuestionReader.MaximumLength && Associations.Find(taught, comesFirst: true) is { } advice)
        {
            return new Reply(null, $"{Greet(text)} {advice}".TrimStart()) { Used = used, Informs = true };
        }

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
            return (help ?? UsageHelp.Read(taught, isLoose: true)) is { } known ? Explain(known, text, used) : new Reply(null, MissingBase);
        }

        var questions = await PrepareAsync(revision, cancellationToken).ConfigureAwait(false);
        taught = command?.Question ?? taught;
        var interpretation = questions.Read(taught, previous, Today);
        if (interpretation.Informs)
        {
            return new Reply(null, $"{Greet(text)} {interpretation.Message}".TrimStart()) { Used = used, Informs = true };
        }

        if (SmallTalk.IsAboutLia(taught) && !questions.IsAboutImports(taught))
        {
            return new Reply(null, Speak(new Talk([(canSuggest ? await model.SenseAsync(taught, cancellationToken).ConfigureAwait(false) : null) ?? Topic.Life]), text)) { Used = used };
        }

        if (interpretation.Question is not { } question)
        {
            if (help is not null)
            {
                return Explain(help, text, used);
            }

            // "Bmo dia" e "obrgada" são conversa com um erro de digitação.
            var isElsewhere = interpretation.Untracked.Length == 0 && !questions.IsAboutImports(taught);
            if (isElsewhere && SmallTalk.Respell(taught) is { } meant)
            {
                return new Reply(null, Speak(meant, text)) { Used = used };
            }

            // Só depois de a leitura desistir: uma dúvida de uso nunca toma o lugar de um número.
            if ((UsageHelp.Read(taught, isDoubt: true) ?? UsageHelp.Read(taught, isLoose: true)) is { } doubt && (interpretation.IsLost || doubt.IsSpecific || Hints.Contains(interpretation.Message)))
            {
                return Explain(doubt, text, used);
            }

            if (interpretation.IsLost && UsageHelp.Mentions(taught))
            {
                return new Reply(null, UsageHelp.NotCovered) { Used = used, Informs = true };
            }

            // "Meu cachorro morreu" e "quem descobriu o Brasil?" são conversa, não uma pergunta mal escrita.
            var isCommon = CommonWords.Knows(SearchText.Key(interpretation.Unknown).Split(' ')[0]);
            if (isElsewhere && SmallTalk.Feel(taught, onlyFeelings: true) is { Topics.Count: > 0 } feeling)
            {
                return new Reply(null, Speak(feeling, text)) { Used = used };
            }

            // "Avó" e "girassol" não mudam as importações: a pergunta volta sem elas, para um clique.
            var without = questions.Without(taught, interpretation.Unknown, Today);
            var term = interpretation.IsLost ? TradeTerms.Mentioned(taught) : null;
            var suggestion = term is not null ? "" : without.Length > 0 && Associations.Knows(SearchText.Key(interpretation.Unknown)) ? without
                : canSuggest ? await SuggestAsync(questions, taught, interpretation, isElsewhere, cancellationToken).ConfigureAwait(false) : "";
            suggestion = suggestion.Length > 0 || term is not null ? suggestion : without;

            // Ninguém precisa ensinar o que é "prazo": a Lia diz o que a base tem de mais próximo.
            var related = suggestion.Length == 0 && interpretation is { IsLost: true, Untracked: "" } ? term ?? Associations.Find(taught)
                : interpretation is { Unknown: "", Untracked: "" } && suggestion.Length == 0 ? Associations.Messages.FirstOrDefault(message => message.StartsWith(interpretation.Message, StringComparison.Ordinal)) : null;
            if (isElsewhere && canSuggest && suggestion.Length == 0 && (interpretation.IsLost ? related is null || Associations.IsElsewhere(related) || !SmallTalk.Asks(taught) : related is not null && !SmallTalk.Asks(taught)) && text.Contains(' ', StringComparison.Ordinal)
                && await model.SenseAsync(taught, cancellationToken).ConfigureAwait(false) is { } sensed && (related is null || sensed != Topic.Help))
            {
                return new Reply(null, Speak(new Talk([sensed]), text)) { Used = used };
            }

            if (isElsewhere && related is null && suggestion.Length == 0 && text.Any(char.IsLetter) && interpretation.IsLost && (interpretation.Unknown.Length > 0 || text.Contains(' ', StringComparison.Ordinal)) && (isCommon || interpretation.Unknown.Length == 0 || text.Count(letter => letter == ' ') > 2))
            {
                return new Reply(null, Speak(SmallTalk.Feel(taught, onlyFeelings: false), text)) { Used = used };
            }

            var example = (isCommon || isElsewhere) && interpretation.Unknown.Length > 0 && suggestion.Length == 0 ? " Posso separar por produto, país, estado, local e mês: “acetona por país em 2025”." : "";
            return new Reply(null, $"{Greet(text)} {questions.Illustrate(related ?? interpretation.Message + example, taught, Today)}".TrimStart()) { Used = used, Unknown = isCommon || related is not null ? "" : interpretation.Unknown, Suggestion = suggestion, Informs = related is not null };
        }

        var answer = await _operations.ExecuteAsync(question, revision, cancellationToken).ConfigureAwait(false);
        return new Reply(answer, Greet(text)) { Command = command?.Command ?? AssistantCommand.None, Used = used, Follows = interpretation.Follows };
    }

    private Reply Explain(Help help, string text, IReadOnlyList<Lesson> used) =>
        new(null, $"{Greet(text)} {help.Message}".TrimStart()) { Used = used, Informs = true, Screen = help.Screen };

    /// <summary>
    /// Primeiro, um nome parecido com o que foi escrito. O modelo só é consultado se a frase tiver nomes ou assunto que
    /// as regras possam repetir por inteiro.
    /// </summary>
    private async Task<string> SuggestAsync(QuestionReader questions, string text, Interpretation interpretation, bool isElsewhere, CancellationToken cancellationToken) =>
        questions.Respell(text, interpretation.Unknown + interpretation.Untracked, Today) is { Length: > 0 } respelled && respelled != text ? respelled
        : interpretation.IsLost && questions.CanRewrite(text, Today) && await GuessAsync(text, isElsewhere, cancellationToken).ConfigureAwait(false) is { } intent ? questions.Rewrite(text, intent, Today) : "";

    /// <summary>"Nosso cachorrinho partiu" não pergunta nada sobre a base, e quem conversa não deve esperar pelo preparo do modelo.</summary>
    private async Task<Intent?> GuessAsync(string text, bool isElsewhere, CancellationToken cancellationToken)
    {
        if (!isElsewhere)
        {
            return await model.GuessAsync(text, cancellationToken).ConfigureAwait(false);
        }

        if (!SmallTalk.Asks(text))
        {
            return null;
        }

        try
        {
            return await model.GuessAsync(text, cancellationToken).WaitAsync(ElsewhereLimit, time, cancellationToken).ConfigureAwait(false);
        }
        catch (TimeoutException)
        {
            return null;
        }
    }

    /// <summary>"Bom dia, quanto importamos da China?" recebe o cumprimento de volta, acima do número.</summary>
    private string Greet(string text)
    {
        if (SmallTalk.Opening(text) is { } talk)
        {
            return Speak(talk, text, opensQuestion: true);
        }

        if (SmallTalk.ToneOf(text) is var tone and not Tone.Neutral)
        {
            Remember(manner => manner.Heard(tone));
        }

        return "";
    }

    private string Speak(Talk talk, string text, bool opensQuestion = false)
    {
        var tone = SmallTalk.ToneOf(text);
        var said = "";
        Remember(manner =>
        {
            (said, manner) = SmallTalk.Reply(talk, tone, manner, time.GetLocalNow().DateTime, opensQuestion);
            return talk.Topics.Contains(Topic.ForgetMe) ? manner : manner.Heard(tone);
        });
        return said;
    }

    /// <summary>Sem conseguir gravar, a lembrança vale até fechar o aplicativo: não é motivo para deixar de responder.</summary>
    private void Remember(Func<Manner, Manner> change)
    {
        lock (_saving)
        {
            var lessons = Learned with { Manner = change(Learned.Manner) };
            try
            {
                Save(lessons);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                _learned = lessons;
            }
        }
    }

    public async Task<string> TeachAsync(Lesson lesson, ImportQuestion? previous, CancellationToken cancellationToken)
    {
        lesson = lesson with { Said = lesson.Said.Trim(), Meaning = lesson.Meaning.Trim() };
        if (Courtesy.Crosses(lesson.Said) || Courtesy.Crosses(lesson.Meaning))
        {
            return "Prefiro não guardar essas palavras.";
        }

        if (CommandReader.Read(lesson.Meaning) is { Question: "", Command: not AssistantCommand.None })
        {
            Change(learned => learned.With(lesson));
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
            return interpretation.Informs ? "Ensine com uma pergunta que tenha números." : interpretation.Message;
        }

        Change(learned => learned.With(lesson));
        return "";
    }

    public void Forget(Lesson lesson) => Change(learned => learned.Without(lesson));

    public void Forget(Trait trait) => Change(learned => learned with { Manner = learned.Manner.Without(trait) });

    public void Like(string question, bool liked) => Change(learned => learned.WithLiked(question, liked));

    private void Change(Func<Lessons, Lessons> change)
    {
        lock (_saving)
        {
            Save(change(Learned));
        }
    }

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
