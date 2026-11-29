namespace HighResIconPicker.Core;

public static class AppStoragePaths
{
    private const string AppFolderName = "HighResIconPicker";
    private const string SettingsFileName = "settings.json";
    private const string TagsFileName = "tags.json";

    public static string DataDirectory { get; } = ResolveDataDirectory();
    public static string SettingsFilePath => Path.Combine(DataDirectory, SettingsFileName);
    public static string TagsFilePath => Path.Combine(DataDirectory, TagsFileName);

    private static string ResolveDataDirectory()
    {
        string baseDir = AppContext.BaseDirectory;
        if (File.Exists(Path.Combine(baseDir, SettingsFileName)) ||
            File.Exists(Path.Combine(baseDir, TagsFileName)))
        {
            return baseDir;
        }

        string localAppData = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                                           AppFolderName);

        Directory.CreateDirectory(localAppData);
        return localAppData;
    }
}
