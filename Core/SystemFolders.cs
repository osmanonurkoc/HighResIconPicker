using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace HighResIconPicker.Core;

public enum FolderTargetKind
{
    RegularFolder,
    UserKnownFolder,
    SystemVirtualFolder
}

public sealed record FolderTarget(
    string DisplayName,
    FolderTargetKind Kind,
    string? PhysicalPath,
    Guid? KnownFolderId = null,
    string? ExplorerClsid = null,
    string? ExplorerIconValueName = null,
    string[]? NamespaceClsids = null,
    string? FallbackDefaultIcon = null)
{
    public bool IsValid =>
    Kind == FolderTargetKind.SystemVirtualFolder
    ? !string.IsNullOrEmpty(ExplorerClsid)
    : !string.IsNullOrEmpty(PhysicalPath) && Directory.Exists(PhysicalPath);

    public string DisplayLocation =>
    !string.IsNullOrEmpty(PhysicalPath)
    ? PhysicalPath
    : $"[System] {DisplayName}";

    public override string ToString() => DisplayName;
}

public static class SystemFolders
{
    private const string FolderDescriptionsBaseKey =
    @"SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\FolderDescriptions";

    private sealed record KnownFolderSpec(
        string DisplayName,
        Guid FolderId,
        string[] NamespaceClsids);

    private static readonly KnownFolderSpec[] UserFolderSpecs =
    [
        new(
            "Desktop",
            new Guid("B4BFCC3A-DB2C-424C-B029-7FE99A87C641"),
            ["{B4BFCC3A-DB2C-424C-B029-7FE99A87C641}"]),
            new(
                "Documents",
                new Guid("FDD39AD0-238F-46AF-ADB4-6C85480369C7"),
                ["{d3162b92-9365-467a-956b-92703aca08af}", "{A8CDFF1C-4878-43be-B5FD-F8091C1C60D0}"]),
                new(
                    "Downloads",
                    new Guid("374DE290-123F-4565-9164-39C4925E467B"),
                    ["{088e3905-0323-4b02-9826-5d99428e115f}", "{374DE290-123F-4565-9164-39C4925E467B}"]),
                    new(
                        "Pictures",
                        new Guid("33E28130-4E1E-4676-835A-98395C3BC3BB"),
                        ["{24ad3ad4-a569-4530-98e1-ab02f9417aa8}", "{3ADD1653-EB32-4cb0-BBD7-DFA0ABB5ACCA}"]),
                        new(
                            "Music",
                            new Guid("4BD8D571-6D19-48D3-BE97-422220080E43"),
                            ["{3dfdf296-dbec-4fb4-81d1-6a3438bcf4de}", "{1CF1260C-4DD0-4ebb-811F-33C572699FDE}"]),
                            new(
                                "Videos",
                                new Guid("18989B1D-99B5-455B-841C-AB7C74E4DDFC"),
                                ["{f86fa3ab-70d2-4fc7-9c99-fcbf05467f3a}", "{A0953C92-50DC-43bf-BE83-3742FED03C9C}"]),
                                new(
                                    "3D Objects",
                                    new Guid("31C0DD25-9439-4F12-BF41-7FF4C38722AC"),
                                    ["{0DB7E03F-FC29-4DC6-9020-FF41B59E513A}"]),
                                    new("Favorites", new Guid("1777F761-68AD-4D8A-87BD-30B759FA33DD"), []),
                                    new("Links", new Guid("BFB9D5E0-C6A9-404C-B2B2-AE6DB6AF4968"), []),
                                    new("Contacts", new Guid("56784854-C6CB-462B-8169-88E350ACB882"), []),
                                    new("Saved Games", new Guid("4C5C32FF-BB9D-43B0-B5B4-2D72E54EAAA4"), []),
                                    new("Searches", new Guid("7D1D3A04-DEBB-4115-95CF-2F29DA2920DA"), [])
    ];

    public static List<FolderTarget> GetAvailableTargets()
    {
        var targets = new List<FolderTarget>();

        string userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        if (!string.IsNullOrEmpty(userProfile) && Directory.Exists(userProfile))
        {
            targets.Add(new FolderTarget(
                DisplayName: $"Home ({Path.GetFileName(userProfile)})",
                                         Kind: FolderTargetKind.UserKnownFolder,
                                         PhysicalPath: Path.GetFullPath(userProfile),
                                         KnownFolderId: new Guid("5E6C858F-0E22-4760-9AFE-EA3317B67173"),
                                         ExplorerClsid: "{59031a47-3f72-44a7-89c5-5595fe6b30ee}"));
        }

        foreach (KnownFolderSpec spec in UserFolderSpecs)
        {
            string? path = TryGetKnownFolderPath(spec.FolderId);
            if (!string.IsNullOrEmpty(path) && Directory.Exists(path))
            {
                targets.Add(new FolderTarget(
                    DisplayName: $"User · {spec.DisplayName}",
                    Kind: FolderTargetKind.UserKnownFolder,
                    PhysicalPath: Path.GetFullPath(path),
                                             KnownFolderId: spec.FolderId,
                                             NamespaceClsids: spec.NamespaceClsids));
            }
        }

        targets.Add(new FolderTarget(
            DisplayName: "System · This PC",
            Kind: FolderTargetKind.SystemVirtualFolder,
            PhysicalPath: null,
            ExplorerClsid: "{20D04FE0-3AEA-1069-A2D8-08002B30309D}"));

        targets.Add(new FolderTarget(
            DisplayName: "System · Recycle Bin (Empty)",
                                     Kind: FolderTargetKind.SystemVirtualFolder,
                                     PhysicalPath: null,
                                     ExplorerClsid: "{645FF040-5081-101B-9F08-00AA002F954E}",
                                     ExplorerIconValueName: "empty",
                                     FallbackDefaultIcon: @"%SystemRoot%\System32\imageres.dll,-55"));

        targets.Add(new FolderTarget(
            DisplayName: "System · Recycle Bin (Full)",
                                     Kind: FolderTargetKind.SystemVirtualFolder,
                                     PhysicalPath: null,
                                     ExplorerClsid: "{645FF040-5081-101B-9F08-00AA002F954E}",
                                     ExplorerIconValueName: "full",
                                     FallbackDefaultIcon: @"%SystemRoot%\System32\imageres.dll,-54"));

        targets.Add(new FolderTarget(
            DisplayName: "System · Network",
            Kind: FolderTargetKind.SystemVirtualFolder,
            PhysicalPath: null,
            ExplorerClsid: "{F02C1A0D-BE21-4350-88B0-7367FC96EF3C}"));

        targets.Add(new FolderTarget(
            DisplayName: "System · Control Panel",
            Kind: FolderTargetKind.SystemVirtualFolder,
            PhysicalPath: null,
            ExplorerClsid: "{5399E694-6CE5-4D6C-8FCE-1D8870FDCBA0}"));

        return targets;
    }

    public static FolderTarget ResolveFromPath(string folderPath)
    {
        string normalized = TrimTrailingSeparators(Path.GetFullPath(folderPath));

        foreach (FolderTarget target in GetAvailableTargets())
        {
            if (string.IsNullOrEmpty(target.PhysicalPath))
                continue;

            string candidate = TrimTrailingSeparators(target.PhysicalPath);
            if (string.Equals(normalized, candidate, StringComparison.OrdinalIgnoreCase))
                return target;
        }

        string name = Path.GetFileName(normalized);
        if (string.IsNullOrEmpty(name))
            name = normalized;

        return new FolderTarget(
            DisplayName: name,
            Kind: FolderTargetKind.RegularFolder,
            PhysicalPath: Path.GetFullPath(folderPath));
    }

    public static string? TryReadNativeDefaultIcon(Guid knownFolderId)
    {
        string subKey = $@"{FolderDescriptionsBaseKey}\{{{knownFolderId:D}}}";
        using RegistryKey? key = Registry.LocalMachine.OpenSubKey(subKey);
        return key?.GetValue("Icon") as string;
    }

    public static string? TryReadClsidSystemDefaultIcon(string clsid, string? valueName = null)
    {
        string subKey = $@"SOFTWARE\Classes\CLSID\{clsid}\DefaultIcon";
        using RegistryKey? key = Registry.LocalMachine.OpenSubKey(subKey);
        return key?.GetValue(valueName) as string;
    }

    private static string? TryGetKnownFolderPath(Guid folderId)
    {
        int hr = NativeMethods.SHGetKnownFolderPath(folderId, 0, nint.Zero, out nint ptr);
        if (hr != 0 || ptr == nint.Zero)
            return null;

        try
        {
            return Marshal.PtrToStringUni(ptr);
        }
        finally
        {
            Marshal.FreeCoTaskMem(ptr);
        }
    }

    private static string TrimTrailingSeparators(string path)
    {
        string trimmed = path.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        return trimmed.Length == 2 && trimmed[1] == ':'
        ? trimmed + Path.DirectorySeparatorChar
        : trimmed;
    }
}
