using System.Security.Cryptography;
using System.Text.Json;

namespace HighResIconPicker.Core;

public sealed class IconTagEntry
{
    public List<string> Tags { get; set; } = [];
    public bool Favorite { get; set; }
}

public sealed class LibraryTagRecord
{
    public string DisplayName { get; set; } = string.Empty;
    public string LastKnownPath { get; set; } = string.Empty;
    public Dictionary<int, IconTagEntry> Icons { get; set; } = [];
}

public sealed class TagDatabase
{
    public int Version { get; set; } = 1;
    public Dictionary<string, LibraryTagRecord> Libraries { get; set; } = new(StringComparer.OrdinalIgnoreCase);
}

public sealed class IconTagStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    private TagDatabase _database = new();

    public void Load()
    {
        string path = AppStoragePaths.TagsFilePath;
        if (!File.Exists(path))
        {
            _database = new TagDatabase();
            return;
        }

        try
        {
            string json = File.ReadAllText(path);
            var loaded = JsonSerializer.Deserialize<TagDatabase>(json, JsonOptions);
            _database = loaded ?? new TagDatabase();
            _database.Libraries = new Dictionary<string, LibraryTagRecord>(
                _database.Libraries ?? [],
                StringComparer.OrdinalIgnoreCase);
        }
        catch
        {
            _database = new TagDatabase();
        }
    }
    public static string ComputeLibraryKey(string filePath)
    {
        using FileStream stream = File.OpenRead(filePath);
        byte[] hash = SHA256.HashData(stream);
        return Convert.ToHexStringLower(hash);
    }

    public IReadOnlyDictionary<int, IconTagEntry> GetLibraryTags(string libraryKey)
    {
        if (string.IsNullOrEmpty(libraryKey))
            return new Dictionary<int, IconTagEntry>();

        return _database.Libraries.TryGetValue(libraryKey, out LibraryTagRecord? record)
        ? record.Icons
        : new Dictionary<int, IconTagEntry>();
    }

    public IconTagEntry? GetEntry(string libraryKey, int iconIndex)
    {
        if (string.IsNullOrEmpty(libraryKey))
            return null;

        if (_database.Libraries.TryGetValue(libraryKey, out LibraryTagRecord? record) &&
            record.Icons.TryGetValue(iconIndex, out IconTagEntry? entry))
        {
            return entry;
        }

        return null;
    }

    public void SaveEntry(
        string libraryKey,
        string filePath,
        int iconIndex,
        IEnumerable<string> rawTags,
        bool favorite)
    {
        List<string> normalizedTags = NormalizeTags(rawTags);

        if (!_database.Libraries.TryGetValue(libraryKey, out LibraryTagRecord? record))
        {
            if (normalizedTags.Count == 0 && !favorite)
                return;

            record = new LibraryTagRecord();
            _database.Libraries[libraryKey] = record;
        }

        record.DisplayName = Path.GetFileName(filePath);
        record.LastKnownPath = Path.GetFullPath(filePath);

        if (normalizedTags.Count == 0 && !favorite)
        {
            record.Icons.Remove(iconIndex);
            if (record.Icons.Count == 0)
                _database.Libraries.Remove(libraryKey);
        }
        else
        {
            record.Icons[iconIndex] = new IconTagEntry
            {
                Tags = normalizedTags,
                Favorite = favorite
            };
        }

        Save();
    }

    public static List<string> ParseTagsText(string? input)
    {
        if (string.IsNullOrWhiteSpace(input))
            return [];

        return NormalizeTags(input.Split([',', ';'], StringSplitOptions.RemoveEmptyEntries));
    }

    private static List<string> NormalizeTags(IEnumerable<string> rawTags) =>
    rawTags
    .Select(t => t.Trim())
    .Where(t => !string.IsNullOrEmpty(t))
    .Distinct(StringComparer.OrdinalIgnoreCase)
    .ToList();

    private void Save()
    {
        Directory.CreateDirectory(AppStoragePaths.DataDirectory);
        string json = JsonSerializer.Serialize(_database, JsonOptions);
        File.WriteAllText(AppStoragePaths.TagsFilePath, json);
    }
}
