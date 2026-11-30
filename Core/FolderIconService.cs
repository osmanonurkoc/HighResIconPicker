using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace HighResIconPicker.Core;

public static class FolderIconService
{
    private const string DesktopIniName = "desktop.ini";
    private const string ExplorerClsidBase = @"Software\Microsoft\Windows\CurrentVersion\Explorer\CLSID";
    private const string UserClassesClsidBase = @"Software\Classes\CLSID";

    public static void ApplyTarget(FolderTarget target, string iconLibraryPath, int iconIndex)
    {
        ArgumentNullException.ThrowIfNull(target);

        if (string.IsNullOrWhiteSpace(iconLibraryPath) || !File.Exists(iconLibraryPath))
            throw new FileNotFoundException("Icon library file not found.", iconLibraryPath);

        if (iconIndex < 0)
            throw new ArgumentOutOfRangeException(nameof(iconIndex), "Icon index must be zero or positive.");

        string normalizedIconPath = NormalizeIconLibraryPath(iconLibraryPath);
        string iconLocation = $"{normalizedIconPath},{iconIndex}";

        if (!string.IsNullOrEmpty(target.PhysicalPath))
        {
            ValidateFolderPath(target.PhysicalPath);
            ApplyDesktopIniIcon(target.PhysicalPath, normalizedIconPath, iconIndex);
        }

        if (!string.IsNullOrEmpty(target.ExplorerClsid))
        {
            WriteExplorerClsidIcon(target.ExplorerClsid, target.ExplorerIconValueName, iconLocation);
        }
        if (target.NamespaceClsids is { Length: > 0 })
        {
            foreach (string clsid in target.NamespaceClsids)
                WriteUserClassClsidIcon(clsid, iconLocation);
        }

        NotifyShellChanged(target.PhysicalPath, includeGlobalAssocRefresh: target.Kind != FolderTargetKind.RegularFolder);
    }

    public static void ResetTarget(FolderTarget target)
    {
        ArgumentNullException.ThrowIfNull(target);

        if (!string.IsNullOrEmpty(target.ExplorerClsid))
        {
            ResetExplorerClsidIcon(target);
        }

        if (target.NamespaceClsids is { Length: > 0 })
        {
            foreach (string clsid in target.NamespaceClsids)
                DeleteUserClassClsidIcon(clsid);
        }

        if (!string.IsNullOrEmpty(target.PhysicalPath) && Directory.Exists(target.PhysicalPath))
        {
            string? nativeDefaultIcon = target.KnownFolderId.HasValue
            ? SystemFolders.TryReadNativeDefaultIcon(target.KnownFolderId.Value)
            : null;

            if (!string.IsNullOrEmpty(nativeDefaultIcon) &&
                TryParseIconLocation(nativeDefaultIcon, out string defaultFile, out int defaultIndex))
            {
                ApplyDesktopIniIcon(target.PhysicalPath, defaultFile, defaultIndex);
            }
            else
            {
                ResetDesktopIniIcon(target.PhysicalPath);
            }
        }

        NotifyShellChanged(target.PhysicalPath, includeGlobalAssocRefresh: target.Kind != FolderTargetKind.RegularFolder);
    }

    public static void ApplyIcon(string folderPath, string iconLibraryPath, int iconIndex) =>
    ApplyTarget(SystemFolders.ResolveFromPath(folderPath), iconLibraryPath, iconIndex);

    public static void ResetIcon(string folderPath) =>
    ResetTarget(SystemFolders.ResolveFromPath(folderPath));

    private static void ApplyDesktopIniIcon(string folderPath, string iconFilePath, int iconIndex)
    {
        string desktopIniPath = Path.Combine(folderPath, DesktopIniName);
        PrepareDesktopIniForWrite(desktopIniPath);

        var settings = new NativeMethods.SHFOLDERCUSTOMSETTINGS
        {
            dwSize = (uint)Marshal.SizeOf<NativeMethods.SHFOLDERCUSTOMSETTINGS>(),
            dwMask = NativeMethods.FcsmIconFile,
            pszIconFile = iconFilePath,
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
    }

    private static void ResetDesktopIniIcon(string folderPath)
    {
        string desktopIniPath = Path.Combine(folderPath, DesktopIniName);
        PrepareDesktopIniForWrite(desktopIniPath);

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
    }

    private static void WriteExplorerClsidIcon(string clsid, string? valueName, string iconLocation)
    {
        string keyPath = $@"{ExplorerClsidBase}\{clsid}\DefaultIcon";
        using RegistryKey key = Registry.CurrentUser.CreateSubKey(keyPath)
        ?? throw new InvalidOperationException($"Failed to create registry key: HKCU\\{keyPath}");

        key.SetValue(valueName, iconLocation, RegistryValueKind.ExpandString);
        if (string.Equals(valueName, "empty", StringComparison.OrdinalIgnoreCase))
            key.SetValue(null, iconLocation, RegistryValueKind.ExpandString);
    }

    private static void ResetExplorerClsidIcon(FolderTarget target)
    {
        string clsid = target.ExplorerClsid!;
        string keyPath = $@"{ExplorerClsidBase}\{clsid}\DefaultIcon";

        if (!string.IsNullOrEmpty(target.ExplorerIconValueName))
        {
            string? defaultValue =
            SystemFolders.TryReadClsidSystemDefaultIcon(clsid, target.ExplorerIconValueName)
            ?? target.FallbackDefaultIcon;

            if (!string.IsNullOrEmpty(defaultValue))
            {
                using RegistryKey key = Registry.CurrentUser.CreateSubKey(keyPath)
                ?? throw new InvalidOperationException($"Failed to open registry key: HKCU\\{keyPath}");

                key.SetValue(target.ExplorerIconValueName, defaultValue, RegistryValueKind.ExpandString);
                if (string.Equals(target.ExplorerIconValueName, "empty", StringComparison.OrdinalIgnoreCase))
                    key.SetValue(null, defaultValue, RegistryValueKind.ExpandString);
            }
            return;
        }

        Registry.CurrentUser.DeleteSubKeyTree(keyPath, throwOnMissingSubKey: false);
    }

    private static void WriteUserClassClsidIcon(string clsid, string iconLocation)
    {
        string keyPath = $@"{UserClassesClsidBase}\{clsid}\DefaultIcon";
        using RegistryKey key = Registry.CurrentUser.CreateSubKey(keyPath)
        ?? throw new InvalidOperationException($"Failed to create registry key: HKCU\\{keyPath}");

        key.SetValue(null, iconLocation, RegistryValueKind.ExpandString);
    }

    private static void DeleteUserClassClsidIcon(string clsid)
    {
        string clsidPath = $@"{UserClassesClsidBase}\{clsid}";
        string defaultIconPath = $@"{clsidPath}\DefaultIcon";

        Registry.CurrentUser.DeleteSubKeyTree(defaultIconPath, throwOnMissingSubKey: false);

        // Clean up the parent CLSID key only if it has no remaining subkeys or values.
        using RegistryKey? parentKey = Registry.CurrentUser.OpenSubKey(clsidPath);
        if (parentKey is not null && parentKey.SubKeyCount == 0 && parentKey.ValueCount == 0)
            Registry.CurrentUser.DeleteSubKey(clsidPath, throwOnMissingSubKey: false);
    }

    private static void PrepareDesktopIniForWrite(string desktopIniPath)
    {
        if (!File.Exists(desktopIniPath))
            return;

        FileAttributes attrs = File.GetAttributes(desktopIniPath);
        if ((attrs & FileAttributes.ReadOnly) != 0)
            File.SetAttributes(desktopIniPath, attrs & ~FileAttributes.ReadOnly);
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

    private static bool TryParseIconLocation(string rawLocation, out string filePath, out int iconIndex)
    {
        filePath = string.Empty;
        iconIndex = 0;

        int commaIndex = rawLocation.LastIndexOf(',');
        if (commaIndex <= 0)
            return false;

        string filePart = rawLocation[..commaIndex].Trim().Trim('"');
        string indexPart = rawLocation[(commaIndex + 1)..].Trim();

        if (string.IsNullOrEmpty(filePart) || !int.TryParse(indexPart, out iconIndex))
            return false;

        filePath = filePart;
        return true;
    }

    private static void EnsureDesktopIniAndFolderAttributes(string folderPath)
    {
        // Explorer checks ReadOnly (or System) on the folder before honoring desktop.ini.
        FileAttributes folderAttrs = File.GetAttributes(folderPath);
        if ((folderAttrs & (FileAttributes.ReadOnly | FileAttributes.System)) == 0)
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

    private static void NotifyShellChanged(string? folderPath, bool includeGlobalAssocRefresh)
    {
        const uint flags = NativeMethods.ShcnfPathW | NativeMethods.ShcnfFlushNoWait;

        if (!string.IsNullOrEmpty(folderPath))
        {
            string desktopIniPath = Path.Combine(folderPath, DesktopIniName);

            NativeMethods.SHChangeNotify(NativeMethods.ShcneAttributes, flags, folderPath, null);
            NativeMethods.SHChangeNotify(NativeMethods.ShcneUpdateItem, flags, folderPath, null);
            NativeMethods.SHChangeNotify(NativeMethods.ShcneUpdateItem, flags, desktopIniPath, null);

            string? parentPath = Directory.GetParent(folderPath)?.FullName;
            if (!string.IsNullOrEmpty(parentPath))
                NativeMethods.SHChangeNotify(NativeMethods.ShcneUpdateDir, flags, parentPath, null);
        }

        if (includeGlobalAssocRefresh)
        {
            NativeMethods.SHChangeNotify(
                NativeMethods.ShcneAssocChanged,
                NativeMethods.ShcnfIdList,
                nint.Zero,
                nint.Zero);
        }
    }

    private static void ValidateFolderPath(string folderPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(folderPath);
        if (!Directory.Exists(folderPath))
            throw new DirectoryNotFoundException($"Target folder not found: {folderPath}");
    }
}
