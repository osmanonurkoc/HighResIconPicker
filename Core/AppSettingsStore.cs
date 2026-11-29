using System.Text.Json;

namespace HighResIconPicker.Core;

public sealed class AppSettings
{
    public List<string> RecentLibraries { get; set; } = [];
    public string? LastLibraryPath { get; set; }
    public int IconSize { get; set; } = 96;
    public string BackgroundMode { get; set; } = "System";
}

public sealed class AppSettingsStore
{
    private const int MaxRecentLibraries = 15;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    public AppSettings Current { get; private set; } = new();

    public void Load()
    {
        string path = AppStoragePaths.SettingsFilePath;
        if (!File.Exists(path))
        {
            Current = new AppSettings();
            return;
        }

        try
        {
            string json = File.ReadAllText(path);
            Current = JsonSerializer.Deserialize<AppSettings>(json, JsonOptions) ?? new AppSettings();
            Current.RecentLibraries ??= [];
            Current.IconSize = Math.Clamp(Current.IconSize, 48, 256);

            Current.RecentLibraries = Current.RecentLibraries
            .Where(p => !string.IsNullOrWhiteSpace(p) && File.Exists(p))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Take(MaxRecentLibraries)
            .ToList();
        }
        catch
        {
            Current = new AppSettings();
        }
    }

    public void RecordLibraryOpened(string filePath)
    {
        string fullPath = Path.GetFullPath(filePath);
        Current.LastLibraryPath = fullPath;

        Current.RecentLibraries.RemoveAll(p => string.Equals(p, fullPath, StringComparison.OrdinalIgnoreCase));
        Current.RecentLibraries.Insert(0, fullPath);

        if (Current.RecentLibraries.Count > MaxRecentLibraries)
            Current.RecentLibraries.RemoveRange(MaxRecentLibraries, Current.RecentLibraries.Count - MaxRecentLibraries);

        Save();
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(AppStoragePaths.DataDirectory);
            string json = JsonSerializer.Serialize(Current, JsonOptions);
            File.WriteAllText(AppStoragePaths.SettingsFilePath, json);
        }
        catch
        {
        }
    }
}
