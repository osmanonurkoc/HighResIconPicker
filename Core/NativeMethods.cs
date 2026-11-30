using System.Runtime.InteropServices;

namespace HighResIconPicker.Core;

internal static class NativeMethods
{
    // Icon extraction constants
    internal const uint InvalidIconCount = uint.MaxValue; // 0xFFFFFFFF
    internal const uint LoadLibraryAsDatafile = 0x00000002;
    internal const uint LoadLibraryAsImageResource = 0x00000020;
    internal static readonly nint RtGroupIcon = 14;

    // Folder custom settings constants
    internal const uint FcsRead = 0x00000001;
    internal const uint FcsForceWrite = 0x00000002;
    internal const uint FcsmIconFile = 0x00000010;

    // Shell change notification constants
    internal const uint ShcneAttributes = 0x00000800;
    internal const uint ShcneUpdateDir = 0x00001000;
    internal const uint ShcneUpdateItem = 0x00002000;
    internal const uint ShcneAssocChanged = 0x08000000;
    internal const uint ShcnfIdList = 0x0000;
    internal const uint ShcnfPathW = 0x0005;
    internal const uint ShcnfFlushNoWait = 0x2000;

    internal delegate bool EnumResNameProc(nint hModule, nint lpszType, nint lpszName, nint lParam);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    internal struct SHFOLDERCUSTOMSETTINGS
    {
        public uint dwSize;
        public uint dwMask;
        public nint pvid;

        [MarshalAs(UnmanagedType.LPWStr)]
        public string? pszWebViewTemplate;
        public uint cchWebViewTemplate;

        [MarshalAs(UnmanagedType.LPWStr)]
        public string? pszWebViewTemplateVersion;

        [MarshalAs(UnmanagedType.LPWStr)]
        public string? pszInfoTip;
        public uint cchInfoTip;

        public nint pclsid;
        public uint dwFlags;

        [MarshalAs(UnmanagedType.LPWStr)]
        public string? pszIconFile;
        public uint cchIconFile;
        public int iIconIndex;

        [MarshalAs(UnmanagedType.LPWStr)]
        public string? pszLogo;
        public uint cchLogo;
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    internal static extern uint PrivateExtractIconsW(
        string lpszFile,
        int nIconIndex,
        int cxIcon,
        int cyIcon,
        [Out] nint[]? phicon,
        [Out] uint[]? piconid,
        uint nIcons,
        uint flags);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool DestroyIcon(nint hIcon);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    internal static extern nint LoadLibraryExW(string lpLibFileName, nint hFile, uint dwFlags);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool FreeLibrary(nint hModule);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool EnumResourceNamesW(
        nint hModule,
        nint lpType,
        EnumResNameProc lpEnumFunc,
        nint lParam);

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    internal static extern int SHGetSetFolderCustomSettings(
        ref SHFOLDERCUSTOMSETTINGS pfcs,
        string pszPath,
        uint dwReadWrite);

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    internal static extern int SHGetKnownFolderPath(
        [MarshalAs(UnmanagedType.LPStruct)] Guid rfid,
                                                    uint dwFlags,
                                                    nint hToken,
                                                    out nint ppszPath);

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    internal static extern void SHChangeNotify(
        uint wEventId,
        uint uFlags,
        string? dwItem1,
        string? dwItem2);

    [DllImport("shell32.dll")]
    internal static extern void SHChangeNotify(
        uint wEventId,
        uint uFlags,
        nint dwItem1,
        nint dwItem2);

    internal static bool IsIntResource(nint value) => ((nuint)value >> 16) == 0;
}
