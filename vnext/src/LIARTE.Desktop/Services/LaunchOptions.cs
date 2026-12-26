using System.Runtime.InteropServices;
using LIARTE.Core;

namespace LIARTE.Desktop.Services;

/// <param name="Updates">Pasta com pacotes para ensaiar a atualização; nulo usa as versões publicadas.</param>
internal sealed record LaunchOptions(AppProfile Profile, string? Updates)
{
    /// <summary>
    /// --profile NOME seleciona o perfil ("demo" usa a fonte simulada); --data-dir PASTA define onde ele fica;
    /// --updates PASTA troca a origem das atualizações.
    /// </summary>
    public static LaunchOptions Parse(IReadOnlyList<string> arguments)
    {
        var name = "padrao";
        string? directory = null;
        string? updates = null;
        for (var index = 0; index < arguments.Count; index += 2)
        {
            if (index + 1 >= arguments.Count)
            {
                throw new ArgumentException($"Falta o valor de {arguments[index]}.");
            }

            switch (arguments[index])
            {
                case "--profile":
                    name = arguments[index + 1];
                    break;
                case "--data-dir":
                    directory = arguments[index + 1];
                    break;
                case "--updates":
                    updates = Path.GetFullPath(arguments[index + 1]);
                    break;
                default:
                    throw new ArgumentException($"Opção desconhecida: {arguments[index]}. Use --profile NOME, --data-dir PASTA ou --updates PASTA.");
            }
        }

        return new LaunchOptions(AppProfile.Resolve(name, directory), updates);
    }
}

/// <summary>Antes da interface existir, a única forma confiável de avisar é a caixa do Windows.</summary>
internal static partial class StartupFailure
{
    private const uint ErrorIcon = 0x10;

    public static int Show(string message)
    {
        if (OperatingSystem.IsWindows())
        {
            _ = MessageBox(0, message, "LIARTE", ErrorIcon);
        }
        else
        {
            Console.Error.WriteLine(message);
        }

        return 1;
    }

    [LibraryImport("user32.dll", EntryPoint = "MessageBoxW", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int MessageBox(nint owner, string text, string caption, uint type);
}
