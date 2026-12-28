using System.Text.RegularExpressions;

namespace LIARTE.Modules.Assistant.Domain;

/// <summary>Tudo o que o assistente pode fazer além de responder. Nada aqui altera dados.</summary>
public enum AssistantCommand
{
    None,
    OpenHome,
    OpenImports,
    OpenInventory,
    OpenAssistant,
    OpenPreferences,

    /// <summary>Leva a pergunta respondida para a tela de Importações.</summary>
    OpenAnswer,
    UseLightTheme,
    UseDarkTheme,
    UseSystemTheme,
    ClearConversation,
}

/// <param name="Command">Ação pedida; nenhuma quando só há uma explicação.</param>
/// <param name="Message">O que mostrar na conversa.</param>
/// <param name="Question">Em "abra as importações da China", o que deve ser respondido antes de abrir.</param>
public sealed record CommandReading(AssistantCommand Command, string Message = "", string Question = "");

/// <summary>
/// Lê pedidos como "mude para o modo escuro". Só vale quando todas as palavras são conhecidas; do contrário,
/// o texto segue para a leitura de perguntas, que diz o que não reconheceu.
/// </summary>
public static partial class CommandReader
{
    private static readonly HashSet<string> Glue = Set(
        "a o as os um uma e ou de da do das dos em na no nas nos para pra pro ao aos por favor gentileza pfv pf pfvr porfavor eu me mim voce vc que se sera tem como onde fica esta "
        + "pode podes poderia consegue conseguiria quero queria gostaria preciso precisava vamos agora entao ja so mais meu minha aqui la ai isto obrigado obrigada fazer faz faca faco");

    private static readonly HashSet<string> Opening = Set(
        "abrir abra abre abro abrisse abrindo ir va vai vou leve leva levar levasse entrar entre entra entro acessar acesse acessa acesso navegar navegue voltar volte volta volto encontro acho");

    private static readonly HashSet<string> Seeing = Set(
        "ver veja vejo mostrar mostre mostra mostrasse exibir exiba exibe consultar consulte consulto conferir confira olhar olhe checar verificar analisar analise");

    private static readonly HashSet<string> Changing = Set(
        "mudar mude muda mudo mudasse trocar troque troca troco trocasse colocar coloque coloca coloco colocasse ponha poe botar bote bota boto ativar ative ativa ativo ligar ligue liga ligo "
        + "usar use usa uso deixar deixe deixa deixo deixasse alterar altere altera altero passar passe passa selecionar selecione escolher escolha");

    private static readonly HashSet<string> Replacing = Set("mudar mude muda mudo mudasse trocar troque troca troco trocasse alterar altere altera altero");
    private static readonly HashSet<string> Leaving = Set("desativar desative desativa desativo desligar desligue desliga desligo tirar tire tira tiro remover remova sair saia sai");
    private static readonly HashSet<string> Clearing = Set("limpar limpe limpa apagar apague apaga zerar zere recomecar recomece nova novo");
    private static readonly HashSet<string> Conversation = Set("conversa conversas chat historico perguntas mensagens");
    private static readonly HashSet<string> Answered = Set("isso essa esse consulta resposta resultado recorte");
    private static readonly HashSet<string> Screens = Set("tela telas pagina modulo aba area parte menu janela secao");
    private static readonly HashSet<string> Looks = Set("tema modo aparencia cor cores fundo visual");
    private static readonly HashSet<string> Surroundings = Set("sistema windows computador padrao aplicativo app programa software interface liarte");
    private static readonly HashSet<string> Exporting = Set("exportar exporte baixar baixe gerar gere salvar salve");
    private static readonly HashSet<string> Files = Set("excel pdf planilha arquivo relatorio");
    private static readonly HashSet<string> Updating = Set("atualizar atualize sincronizar sincronize");
    private static readonly HashSet<string> Data = Set("base dados comex");

    /// <summary>"Abra a Lia" fala da tela; "abra o estoque, Lia" só chama por ela.</summary>
    private static readonly HashSet<string> Pointers = Set("a o ao da do na no para pra pro com");

    private static readonly Dictionary<string, AssistantCommand> Pages = Map(
        (AssistantCommand.OpenHome, "inicio inicial home"),
        (AssistantCommand.OpenImports, "importacoes importacao"),
        (AssistantCommand.OpenInventory, "estoque estoques inventario"),
        (AssistantCommand.OpenAssistant, "lia assistente"),
        (AssistantCommand.OpenPreferences, "preferencias preferencia configuracoes configuracao ajustes opcoes"));

    private static readonly Dictionary<string, AssistantCommand> Themes = Map(
        (AssistantCommand.UseLightTheme, "claro clara diurno light branco branca clarear clareie clareia"),
        (AssistantCommand.UseDarkTheme, "escuro escura noturno dark preto preta escurecer escureca escurece"),
        (AssistantCommand.UseSystemTheme, "automatico automatica"));

    /// <returns>Nulo quando o texto não é um comando.</returns>
    public static CommandReading? Read(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var matches = Word().Matches(text).ToArray();
        var all = matches.Select(match => SearchText.Key(match.Value)).ToArray();

        // "Bom dia, Lia, abra o estoque": só o que vem depois do cumprimento interessa.
        var start = 0;
        while (start < all.Length - 1 && (all[start] == "liarte" || SpokenName.Is(all[start]) || SpokenName.IsGreeting(all[start])))
        {
            start++;
        }

        if (all.Length == 0)
        {
            return null;
        }

        return ReadWords(WithoutCalls(all[start..])) ?? ReadOpening(text, matches, all, start);
    }

    /// <summary>Tira o nome de quem é chamada. Quando não sobra outro assunto, como em "abrir Lia", o nome é o destino.</summary>
    private static string[] WithoutCalls(string[] words)
    {
        string[] rest = [.. words.Where((word, index) => !SpokenName.Is(word) || (index > 0 && Pointers.Contains(words[index - 1])))];
        return rest.All(word => Glue.Contains(word) || Opening.Contains(word) || Seeing.Contains(word) || Changing.Contains(word) || Screens.Contains(word)) ? words : rest;
    }

    private static CommandReading? ReadWords(string[] words)
    {
        List<AssistantCommand> pages = [];
        List<AssistantCommand> themes = [];
        words = [.. words.Select(Known)];
        for (var index = 0; index < words.Length; index++)
        {
            var word = words[index];
            if (Pages.TryGetValue(word, out var page))
            {
                pages.Add(page);
            }
            else if (Theme(words, index) is { } theme)
            {
                themes.Add(theme);
            }
            else if (!IsKnown(word))
            {
                return null;
            }
        }

        bool Any(HashSet<string> set) => words.Any(set.Contains);
        var acts = Any(Opening) || Any(Changing);

        // Limpar e exportar têm palavras próprias; misturadas com outro pedido, nada é feito.
        if (Any(Clearing))
        {
            return Any(Conversation) && pages.Count + themes.Count == 0 && !Any(Answered) && !Any(Exporting) && !Any(Updating) && !Any(Leaving)
                ? new CommandReading(AssistantCommand.ClearConversation)
                : null;
        }

        if (Any(Exporting) || Any(Files))
        {
            return Any(Exporting) && themes.Count == 0 && !Any(Updating) ? new CommandReading(AssistantCommand.None, $"A exportação fica em {(pages.Contains(AssistantCommand.OpenInventory) ? "Estoque" : "Importações")}.") : null;
        }

        if (Any(Updating))
        {
            return Any(Data) || pages is [AssistantCommand.OpenImports] ? new CommandReading(AssistantCommand.None, "A atualização da base fica em Preferências.") : null;
        }

        if (Any(Conversation) || Any(Data))
        {
            return null;
        }

        if (pages.Count > 0 && themes.Count > 0)
        {
            return new CommandReading(AssistantCommand.None, "Um comando de cada vez.");
        }

        if (Any(Answered))
        {
            return Any(Opening) && !Any(Leaving) && themes.Count == 0 && pages is [] or [AssistantCommand.OpenImports]
                ? new CommandReading(AssistantCommand.OpenAnswer, Describe(AssistantCommand.OpenImports))
                : null;
        }

        if (themes.Count > 0)
        {
            return ReadTheme(words, themes, Any(Leaving));
        }

        if (pages.Distinct().Count() > 1)
        {
            return acts || Any(Seeing) ? new CommandReading(AssistantCommand.None, "Um comando de cada vez.") : null;
        }

        if (pages.Count > 0)
        {
            // "Importações" e "ver importações" são perguntas; "abrir importações" e "tela de importações", não.
            // "Lia" e "obrigado, Lia" também não pedem para abrir nada.
            var opens = !Any(Leaving) && !Any(Looks) && (acts || Any(Screens) || pages[0] switch
            {
                AssistantCommand.OpenImports => false,
                AssistantCommand.OpenAssistant => Any(Seeing),
                _ => true,
            });
            return opens ? new CommandReading(pages[0], Describe(pages[0])) : null;
        }

        return Any(Looks) && Any(Changing) ? new CommandReading(AssistantCommand.None, "Claro, escuro ou automático?") : null;
    }

    private static CommandReading? ReadTheme(string[] words, List<AssistantCommand> themes, bool leaves)
    {
        var chosen = themes[^1];
        if (themes.Distinct().Count() > 1)
        {
            // "Do claro para o escuro" diz o destino; "claro ou escuro", não.
            var destination = Array.FindLastIndex(words, word => word is "para" or "pra" or "pro");
            var after = Enumerable.Range(0, words.Length).Where(index => index > destination).Select(index => Theme(words, index)).OfType<AssistantCommand>().Distinct().ToArray();
            if (destination < 0 || after.Length != 1)
            {
                return new CommandReading(AssistantCommand.None, "Claro, escuro ou automático?");
            }

            chosen = after[0];
        }
        else if (leaves)
        {
            if (chosen == AssistantCommand.UseSystemTheme)
            {
                return new CommandReading(AssistantCommand.None, "Claro ou escuro?");
            }

            chosen = chosen == AssistantCommand.UseDarkTheme ? AssistantCommand.UseLightTheme : AssistantCommand.UseDarkTheme;
        }

        return new CommandReading(chosen, Describe(chosen));
    }

    /// <summary>"Abra as importações da China em 2025": o resto é lido como pergunta e aberto na tela.</summary>
    private static CommandReading? ReadOpening(string text, Match[] matches, string[] words, int start)
    {
        var verb = start;
        while (verb < words.Length && (Glue.Contains(words[verb]) || SpokenName.Is(words[verb])))
        {
            verb++;
        }

        if (verb >= words.Length - 1 || !Opening.Contains(words[verb]))
        {
            return null;
        }

        // "Vai cair?" não é um pedido para abrir; "vá para" é.
        var next = verb + 1;
        if (words[next] is "para" or "pra" or "pro")
        {
            next++;
        }
        else if (words[verb] is not ("abrir" or "abra" or "abre" or "abrisse"))
        {
            return null;
        }

        return next < words.Length ? new CommandReading(AssistantCommand.OpenAnswer, Question: text[matches[next].Index..]) : null;
    }

    private static AssistantCommand? Theme(string[] words, int index)
    {
        var word = words[index];
        if (Themes.TryGetValue(word, out var theme))
        {
            return theme;
        }

        var previous = index > 0 ? words[index - 1] : "";
        if (previous is "modo" or "tema" && word is "dia" or "noite")
        {
            return word == "dia" ? AssistantCommand.UseLightTheme : AssistantCommand.UseDarkTheme;
        }

        // "O tema do Windows" é acompanhar o computador; "deixe o sistema escuro" fala do próprio aplicativo.
        // Já "mudar a cor do sistema" não diz para qual.
        var asksWhich = word is "sistema" or "computador" && words.Take(index).Any(Replacing.Contains) && !words.Take(index).Any(item => item is "para" or "pra" or "pro");
        return word is "windows" or "sistema" or "computador" or "padrao" && !asksWhich && words.Take(index).Any(Looks.Contains) && !words.Any(Themes.ContainsKey) ? AssistantCommand.UseSystemTheme : null;
    }

    /// <summary>"Config" e "preferensias": a forma curta, ou o nome de tela ou de tema com o mesmo som.</summary>
    private static string Known(string word)
    {
        if (word is "config" or "configs" or "prefs")
        {
            return "preferencias";
        }

        if (word.Length < 5 || IsKnown(word) || Pages.ContainsKey(word) || Themes.ContainsKey(word))
        {
            return word;
        }

        var sound = Spelling.Sound(word);
        string[] near = [.. Pages.Keys.Concat(Themes.Keys).Where(name => name.Length >= 5 && Spelling.Sound(name) == sound).Take(2)];
        return near.Length == 1 ? near[0] : word;
    }

    private static bool IsKnown(string word) =>
        Glue.Contains(word) || Opening.Contains(word) || Seeing.Contains(word) || Changing.Contains(word) || Leaving.Contains(word) || Clearing.Contains(word) || Conversation.Contains(word)
        || Answered.Contains(word) || Screens.Contains(word) || Looks.Contains(word) || Surroundings.Contains(word) || Exporting.Contains(word) || Files.Contains(word) || Updating.Contains(word) || Data.Contains(word);

    private static string Describe(AssistantCommand command) => command switch
    {
        AssistantCommand.OpenHome => "Início aberto.",
        AssistantCommand.OpenImports => "Importações abertas.",
        AssistantCommand.OpenInventory => "Estoque aberto.",
        AssistantCommand.OpenAssistant => $"{SpokenName.Name} aberta.",
        AssistantCommand.OpenPreferences => "Preferências abertas.",
        AssistantCommand.UseLightTheme => "Modo claro.",
        AssistantCommand.UseDarkTheme => "Modo escuro.",
        AssistantCommand.UseSystemTheme => "Modo automático.",
        _ => "",
    };

    private static HashSet<string> Set(string words) => words.Split(' ').ToHashSet(StringComparer.Ordinal);

    private static Dictionary<string, AssistantCommand> Map(params (AssistantCommand Command, string Words)[] groups) =>
        groups.SelectMany(group => group.Words.Split(' ').Select(word => (word, group.Command))).ToDictionary(pair => pair.word, pair => pair.Command, StringComparer.Ordinal);

    [GeneratedRegex(@"[\p{L}\p{N}]+")]
    private static partial Regex Word();
}
