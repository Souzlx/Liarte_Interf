using System.Collections.Immutable;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace LIARTE.Desktop.Services;

/// <summary>Tema escolhido; "System" acompanha o Windows.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<ThemePreference>))]
public enum ThemePreference
{
    System,
    Light,
    Dark,
}

/// <summary>Preferências pessoais gravadas no perfil. Não contém dados de consulta.</summary>
/// <param name="Theme">Tema da interface.</param>
/// <param name="Scale">Tamanho da interface, em porcentagem.</param>
public sealed record UserSettings(ThemePreference Theme = ThemePreference.System, int Scale = 100)
{
    /// <summary>Tamanhos oferecidos. Um valor fora da lista, vindo do arquivo, volta a 100 %.</summary>
    public static readonly ImmutableArray<int> Scales = [100, 110, 125, 150];

    public int Scale { get; init; } = Scales.Contains(Scale) ? Scale : 100;
}

/// <summary>Preferências locais. Um arquivo ilegível volta ao padrão sem impedir a abertura.</summary>
public sealed class UserSettingsStore(string path)
{
    public UserSettings Load()
    {
        try
        {
            return File.Exists(path) ? JsonSerializer.Deserialize<UserSettings>(File.ReadAllBytes(path)) ?? new UserSettings() : new UserSettings();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
        {
            return new UserSettings();
        }
    }

    public void Save(UserSettings settings) => AtomicFile.Write(path, JsonSerializer.SerializeToUtf8Bytes(settings));
}
