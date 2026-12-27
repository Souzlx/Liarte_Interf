using System.Text.RegularExpressions;

namespace LIARTE.Core;

/// <summary>Tipo do perfil. Decide a fonte dos dados e impede que dados reais e sintéticos se misturem.</summary>
public enum ProfileKind
{
    /// <summary>Perfil de trabalho. Nunca recebe dados sintéticos.</summary>
    Standard,

    /// <summary>Perfil isolado, com fonte simulada e dados sintéticos identificados.</summary>
    Demo,
}

/// <summary>
/// Armazenamento próprio do VNext. Nunca aponta para a instalação ou os dados do LIARTE Python.
/// </summary>
public sealed partial class AppProfile
{
    public const string RootFolderName = "LIARTE-VNext";

    private AppProfile(string name, ProfileKind kind, string root)
    {
        Name = name;
        Kind = kind;
        Root = root;
    }

    public string Name { get; }
    public ProfileKind Kind { get; }
    public string Root { get; }
    public bool IsDemo => Kind == ProfileKind.Demo;
    public string DataDirectory => Path.Combine(Root, "dados");
    public string LogDirectory => Path.Combine(Root, "logs");
    public string SettingsFile => Path.Combine(Root, "preferencias.json");

    /// <param name="name">Nome curto do perfil. "demo" seleciona a fonte simulada.</param>
    /// <param name="directory">Pasta explícita do perfil; omitida, usa os dados locais do usuário.</param>
    public static AppProfile Resolve(string name = "padrao", string? directory = null)
    {
        if (!NamePattern().IsMatch(name))
        {
            throw new ArgumentException("Use de 1 a 40 letras minúsculas, números ou hífens no nome do perfil.", nameof(name));
        }

        var kind = name == "demo" || name.StartsWith("demo-", StringComparison.Ordinal) ? ProfileKind.Demo : ProfileKind.Standard;
        var root = directory is null
            ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), RootFolderName, name)
            : Path.GetFullPath(directory);
        if (IsLegacyLocation(root))
        {
            throw new ArgumentException("Escolha um perfil separado dos dados do LIARTE instalado.", nameof(directory));
        }

        return new AppProfile(name, kind, root);
    }

    public void Prepare()
    {
        Directory.CreateDirectory(Root);
        Directory.CreateDirectory(DataDirectory);

        // O tipo fica gravado: abrir uma pasta de demonstração como perfil de trabalho
        // (ou o contrário) misturaria dados sintéticos e reais.
        var marker = Path.Combine(Root, "perfil.txt");
        var expected = Kind.ToString();
        if (!File.Exists(marker))
        {
            File.WriteAllText(marker, expected);
        }
        else if (File.ReadAllText(marker).Trim() != expected)
        {
            throw new InvalidOperationException("Esta pasta pertence a outro tipo de perfil. Escolha outra pasta.");
        }
    }

    private static bool IsLegacyLocation(string root)
    {
        for (var current = new DirectoryInfo(root); current is not null; current = current.Parent)
        {
            if (current.Name.StartsWith("LIARTE Desktop", StringComparison.OrdinalIgnoreCase)
                || File.Exists(Path.Combine(current.FullName, "historico_comex.sqlite3"))
                || File.Exists(Path.Combine(current.FullName, "dados", "historico_comex.sqlite3")))
            {
                return true;
            }
        }

        return false;
    }

    [GeneratedRegex("^[a-z0-9][a-z0-9-]{0,39}$")]
    private static partial Regex NamePattern();
}
