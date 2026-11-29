using Microsoft.Win32;

namespace HighResIconPicker.Core;

public static class ContextMenuRegistrar
{
    private const string VerbKeyName = "HighResIconPicker";
    private const string MenuLabel = "Choose High-Res Icon...";

    private const string DirectoryShellPath = $@"Software\Classes\Directory\shell\{VerbKeyName}";
    private const string DirectoryBackgroundShellPath = $@"Software\Classes\Directory\Background\shell\{VerbKeyName}";

    public static bool IsRegistered()
    {
        using RegistryKey? dirKey = Registry.CurrentUser.OpenSubKey(DirectoryShellPath);
        using RegistryKey? bgKey = Registry.CurrentUser.OpenSubKey(DirectoryBackgroundShellPath);
        return dirKey is not null && bgKey is not null;
    }

    public static void Register()
    {
        string? exePath = Environment.ProcessPath;
        if (string.IsNullOrWhiteSpace(exePath) || !File.Exists(exePath))
            throw new InvalidOperationException("Unable to resolve the current executable path.");

        RegisterVerb(DirectoryShellPath, exePath, "\"%1\"");
        RegisterVerb(DirectoryBackgroundShellPath, exePath, "\"%V\"");
    }

    public static void Unregister()
    {
        Registry.CurrentUser.DeleteSubKeyTree(DirectoryShellPath, throwOnMissingSubKey: false);
        Registry.CurrentUser.DeleteSubKeyTree(DirectoryBackgroundShellPath, throwOnMissingSubKey: false);
    }

    private static void RegisterVerb(string registryPath, string exePath, string targetArgument)
    {
        using RegistryKey verbKey = Registry.CurrentUser.CreateSubKey(registryPath)
        ?? throw new InvalidOperationException($"Failed to create registry key: HKCU\\{registryPath}");

        verbKey.SetValue(null, MenuLabel);
        verbKey.SetValue("Icon", $"\"{exePath}\",0");

        using RegistryKey commandKey = verbKey.CreateSubKey("command")
        ?? throw new InvalidOperationException($"Failed to create command subkey under: HKCU\\{registryPath}");

        commandKey.SetValue(null, $"\"{exePath}\" {targetArgument}");
    }
}
