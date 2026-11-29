using System.Runtime.InteropServices;

namespace HighResIconPicker.Core;

public static class FolderIconService
{
    private const string DesktopIniName = "desktop.ini";

    public static void ApplyIcon(string folderPath, string iconLibraryPath, int iconIndex)
    {
        ValidateFolderPath(folderPath);

        if (string.IsNullOrWhiteSpace(iconLibraryPath) || !File.Exists(iconLibraryPath))
            throw new FileNotFoundException("Icon library file not found.", iconLibraryPath);

        if (iconIndex < 0)
            throw new ArgumentOutOfRangeException(nameof(iconIndex), "Icon index must be zero or positive.");

        string normalizedIconPath = NormalizeIconLibraryPath(iconLibraryPath);

        var settings = new NativeMethods.SHFOLDERCUSTOMSETTINGS
        {
            dwSize = (uint)Marshal.SizeOf<NativeMethods.SHFOLDERCUSTOMSETTINGS>(),
            dwMask = NativeMethods.FcsmIconFile,
            pszIconFile = normalizedIconPath,
            cchIconFile = 0,
            iIconIndex = iconIndex
        };

        int hr = NativeMethods.SHGetSetFolderCustomSettings(
            ref settings,
            folderPath,
            NativeMethods.FcsForceWrite);

        if (hr != 0)
            Marshal.ThrowExceptionForHR(hr);

        EnsureDesktopIniAndFolderAttributes(folderPath);
        NotifyShellFolderChanged(folderPath);
    }

    public static void ResetIcon(string folderPath)
    {
        ValidateFolderPath(folderPath);

        var settings = new NativeMethods.SHFOLDERCUSTOMSETTINGS
        {
            dwSize = (uint)Marshal.SizeOf<NativeMethods.SHFOLDERCUSTOMSETTINGS>(),
            dwMask = NativeMethods.FcsmIconFile,
            pszIconFile = null,
            cchIconFile = 0,
            iIconIndex = 0
        };

        _ = NativeMethods.SHGetSetFolderCustomSettings(
            ref settings,
            folderPath,
            NativeMethods.FcsForceWrite);

        CleanupDesktopIniIconEntries(folderPath);
        NotifyShellFolderChanged(folderPath);
    }

    private static string NormalizeIconLibraryPath(string iconLibraryPath)
    {
        string fullPath = Path.GetFullPath(iconLibraryPath);

        if (fullPath.EndsWith(".mun", StringComparison.OrdinalIgnoreCase))
        {
            string fileNameWithoutMun = Path.GetFileNameWithoutExtension(fullPath);
            string system32Candidate = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.System),
                                                    fileNameWithoutMun);

            if (File.Exists(system32Candidate))
                return system32Candidate;
        }

        return fullPath;
    }

    private static void EnsureDesktopIniAndFolderAttributes(string folderPath)
    {
        FileAttributes folderAttrs = File.GetAttributes(folderPath);
        if ((folderAttrs & FileAttributes.ReadOnly) == 0)
            File.SetAttributes(folderPath, folderAttrs | FileAttributes.ReadOnly);

        string desktopIniPath = Path.Combine(folderPath, DesktopIniName);
        if (File.Exists(desktopIniPath))
        {
            FileAttributes iniAttrs = File.GetAttributes(desktopIniPath);
            File.SetAttributes(desktopIniPath, iniAttrs | FileAttributes.Hidden | FileAttributes.System);
        }
    }

    private static void CleanupDesktopIniIconEntries(string folderPath)
    {
        string desktopIniPath = Path.Combine(folderPath, DesktopIniName);
        if (!File.Exists(desktopIniPath))
        {
            ClearFolderReadOnlyAttribute(folderPath);
            return;
        }

        string[] lines = File.ReadAllLines(desktopIniPath);
        var remainingLines = new List<string>(lines.Length);
        bool hasNonIconSettings = false;

        foreach (string rawLine in lines)
        {
            string trimmed = rawLine.Trim();

            if (trimmed.StartsWith("IconResource=", StringComparison.OrdinalIgnoreCase) ||
                trimmed.StartsWith("IconFile=", StringComparison.OrdinalIgnoreCase) ||
                trimmed.StartsWith("IconIndex=", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            remainingLines.Add(rawLine);

            if (!string.IsNullOrEmpty(trimmed) &&
                !trimmed.StartsWith('[') &&
                !trimmed.StartsWith(';') &&
                trimmed.Contains('='))
            {
                hasNonIconSettings = true;
            }
        }

        File.SetAttributes(desktopIniPath, FileAttributes.Normal);

        if (!hasNonIconSettings)
        {
            File.Delete(desktopIniPath);
            ClearFolderReadOnlyAttribute(folderPath);
        }
        else
        {
            File.WriteAllLines(desktopIniPath, remainingLines);
            File.SetAttributes(desktopIniPath, FileAttributes.Hidden | FileAttributes.System);
        }
    }

    private static void ClearFolderReadOnlyAttribute(string folderPath)
    {
        FileAttributes attrs = File.GetAttributes(folderPath);
        if ((attrs & FileAttributes.ReadOnly) != 0)
            File.SetAttributes(folderPath, attrs & ~FileAttributes.ReadOnly);
    }

    private static void NotifyShellFolderChanged(string folderPath)
    {
        const uint flags = NativeMethods.ShcnfPathW | NativeMethods.ShcnfFlushNoWait;
        string desktopIniPath = Path.Combine(folderPath, DesktopIniName);

        NativeMethods.SHChangeNotify(NativeMethods.ShcneAttributes, flags, folderPath, null);
        NativeMethods.SHChangeNotify(NativeMethods.ShcneUpdateItem, flags, folderPath, null);
        NativeMethods.SHChangeNotify(NativeMethods.ShcneUpdateItem, flags, desktopIniPath, null);

        string? parentPath = Directory.GetParent(folderPath)?.FullName;
        if (!string.IsNullOrEmpty(parentPath))
            NativeMethods.SHChangeNotify(NativeMethods.ShcneUpdateDir, flags, parentPath, null);
    }

    private static void ValidateFolderPath(string folderPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(folderPath);
        if (!Directory.Exists(folderPath))
            throw new DirectoryNotFoundException($"Target folder not found: {folderPath}");
    }
}
