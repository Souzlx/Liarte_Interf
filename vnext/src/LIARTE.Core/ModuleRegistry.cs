using System.Text.RegularExpressions;

namespace LIARTE.Core;

/// <summary>Descreve um módulo do produto. Disponibilidade não é permissão de usuário.</summary>
public sealed record ModuleDescriptor(string Key, string Title, string Description, bool IsAvailable);

/// <summary>Somente módulos registrados e disponíveis podem ser abertos pelo shell.</summary>
public sealed partial class ModuleRegistry
{
    private static readonly HashSet<string> Reserved = ["home", "settings", "help"];
    private readonly Dictionary<string, ModuleDescriptor> _modules = new(StringComparer.Ordinal);

    public ModuleRegistry(IEnumerable<ModuleDescriptor> modules)
    {
        foreach (var module in modules)
        {
            if (!KeyPattern().IsMatch(module.Key) || Reserved.Contains(module.Key)
                || string.IsNullOrWhiteSpace(module.Title) || string.IsNullOrWhiteSpace(module.Description)
                || !_modules.TryAdd(module.Key, module))
            {
                throw new ArgumentException($"Cadastro de módulo inválido: '{module.Key}'.", nameof(modules));
            }
        }
    }

    public IReadOnlyCollection<ModuleDescriptor> Modules => _modules.Values;

    public bool CanOpen(string key) => _modules.TryGetValue(key, out var module) && module.IsAvailable;

    [GeneratedRegex("^[a-z][a-z0-9_]{0,39}$")]
    private static partial Regex KeyPattern();
}
