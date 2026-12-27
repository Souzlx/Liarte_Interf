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
public sealed record UserSettings(ThemePreference Theme = ThemePreference.System);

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
