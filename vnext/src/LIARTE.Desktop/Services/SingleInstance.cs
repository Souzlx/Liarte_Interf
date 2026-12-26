using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;

namespace LIARTE.Desktop.Services;

/// <summary>
/// Uma janela por perfil. Abrir o aplicativo outra vez traz a janela existente para a frente, e uma
/// atualização nunca encerra uma janela em uso.
/// </summary>
internal sealed partial class SingleInstance : IDisposable
{
    private const int AnyProcess = -1;
    private readonly EventWaitHandle? _signal;
    private readonly RegisteredWaitHandle? _wait;

    private SingleInstance(EventWaitHandle? signal)
    {
        _signal = signal;
        _wait = signal is null ? null : ThreadPool.RegisterWaitForSingleObject(signal, (_, _) => Activated?.Invoke(), null, Timeout.Infinite, executeOnlyOnce: false);
    }

    /// <summary>Emitido em uma thread de trabalho quando alguém tenta abrir o mesmo perfil.</summary>
    public event Action? Activated;

    /// <returns>Nulo quando o perfil já está aberto; nesse caso, a outra janela foi avisada.</returns>
    public static SingleInstance? TryAcquire(string profileRoot)
    {
        if (!OperatingSystem.IsWindows())
        {
            return new SingleInstance(null);
        }

        var key = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(profileRoot.ToUpperInvariant())))[..16];
        var signal = new EventWaitHandle(false, EventResetMode.AutoReset, $@"Local\LIARTE.App.{key}", out var created);
        if (created)
        {
            return new SingleInstance(signal);
        }

        // Só quem recebeu o clique pode ceder o primeiro plano.
        _ = AllowSetForegroundWindow(AnyProcess);
        signal.Set();
        signal.Dispose();
        return null;
    }

    public void Dispose()
    {
        _wait?.Unregister(null);
        _signal?.Dispose();
    }

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool AllowSetForegroundWindow(int processId);
}
