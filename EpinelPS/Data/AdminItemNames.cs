using System.Text.Json;

namespace EpinelPS.Data;

// Display names of everything the admin mail page can send (client 154 locale tables). Key by locale key,
// never by numerical ID: the current static pack decides which items can be selected.
internal static class AdminItemNames
{
    private sealed record Names(string Zh, string Tw, string En, string Ja, string Ko);

    private static readonly Dictionary<string, Names> Catalog = Load();

    private static Dictionary<string, Names> Load()
    {
        using var stream = typeof(AdminItemNames).Assembly.GetManifestResourceStream("EpinelPS.Data.AdminItemNames.json");
        // Names come from the game client, so the catalog is not in this repository (see FORK.md).
        if (stream is null) return new(StringComparer.OrdinalIgnoreCase);
        var names = JsonSerializer.Deserialize<Dictionary<string, Names>>(stream)
            ?? throw new InvalidOperationException("Invalid item name catalog.");
        return new(names, StringComparer.OrdinalIgnoreCase);
    }

    public static string Resolve(string key, string? language)
    {
        var installed = LocaleNameResolver.Resolve(key, language);
        if (!string.IsNullOrWhiteSpace(installed) && installed != key) return installed;
        if (!Catalog.TryGetValue(key, out var names)) return key;
        return language?.ToLowerInvariant() switch
        {
            "zh" or "zh-cn" => names.Zh,
            "zhtw" or "zh-tw" => names.Tw,
            "ja" => names.Ja,
            "ko" => names.Ko,
            _ => names.En
        };
    }

    public static IEnumerable<string> ChineseNames(string key)
    {
        if (Catalog.TryGetValue(key, out var names))
            return [names.Zh, names.Tw];
        return [];
    }
}
