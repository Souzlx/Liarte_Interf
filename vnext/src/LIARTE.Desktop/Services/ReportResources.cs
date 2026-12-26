using Avalonia.Platform;
using LIARTE.Modules.Imports.Reports;

namespace LIARTE.Desktop.Services;

/// <summary>Marca e fontes do aplicativo, para que o PDF seja igual em qualquer computador.</summary>
internal static class ReportResources
{
    public static ReportAssets Load() => new(
        Read("avares://LIARTE.Desktop/Assets/liarte-logo-transparente.png"),
        Read("avares://Avalonia.Fonts.Inter/Assets/Inter-Regular.ttf"),
        Read("avares://Avalonia.Fonts.Inter/Assets/Inter-Bold.ttf"));

    private static byte[] Read(string uri)
    {
        using var stream = AssetLoader.Open(new Uri(uri));
        using var buffer = new MemoryStream();
        stream.CopyTo(buffer);
        return buffer.ToArray();
    }
}
