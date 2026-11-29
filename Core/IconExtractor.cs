using System.Runtime.InteropServices;

namespace HighResIconPicker.Core;

public sealed record ExtractedIcon(
    int Index,
    uint ResourceId,
    string? ResourceName,
    Bitmap Bitmap) : IDisposable
    {
        public void Dispose() => Bitmap.Dispose();
    }

    public static class IconExtractor
    {
        public static readonly string[] SupportedExtensions =
        [".icl", ".dll", ".exe", ".mun", ".ico", ".cpl", ".ocx"];

        public static int GetIconCount(string filePath)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
            if (!File.Exists(filePath))
                throw new FileNotFoundException("Icon library file not found.", filePath);

            uint count = NativeMethods.PrivateExtractIconsW(
                filePath, 0, 0, 0, null, null, 0, 0);

            return count == NativeMethods.InvalidIconCount ? 0 : (int)count;
        }

        public static List<ExtractedIcon> ExtractRange(
            string filePath,
            int startIndex,
            int count,
            int size = 256,
            IReadOnlyList<string?>? resourceNames = null)
        {
            if (count <= 0)
                return [];

            size = Math.Clamp(size, 16, 256);

            var handles = new nint[count];
            var ids = new uint[count];
            var results = new List<ExtractedIcon>(count);

            uint extracted = NativeMethods.PrivateExtractIconsW(
                filePath, startIndex, size, size, handles, ids, (uint)count, 0);

            if (extracted == NativeMethods.InvalidIconCount || extracted == 0)
                return results;

            try
            {
                int limit = Math.Min((int)extracted, count);
                for (int i = 0; i < limit; i++)
                {
                    if (handles[i] == nint.Zero)
                        continue;

                    using var icon = Icon.FromHandle(handles[i]);
                    var bitmap = icon.ToBitmap();

                    int globalIndex = startIndex + i;
                    string? name = resourceNames is not null && globalIndex < resourceNames.Count
                    ? resourceNames[globalIndex]
                    : null;

                    results.Add(new ExtractedIcon(globalIndex, ids[i], name, bitmap));
                }
            }
            finally
            {
                foreach (nint hIcon in handles)
                {
                    if (hIcon != nint.Zero)
                        NativeMethods.DestroyIcon(hIcon);
                }
            }

            return results;
        }

        public static ExtractedIcon? ExtractSingle(
            string filePath,
            int index,
            int size = 256,
            string? resourceName = null)
        {
            var list = ExtractRange(filePath, index, 1, size);
            if (list.Count == 0)
                return null;

            var item = list[0];
            return resourceName is not null ? item with { ResourceName = resourceName } : item;
        }

        public static List<string?> TryReadResourceNames(string filePath)
        {
            var names = new List<string?>();
            nint hModule = NativeMethods.LoadLibraryExW(
                filePath,
                nint.Zero,
                NativeMethods.LoadLibraryAsDatafile | NativeMethods.LoadLibraryAsImageResource);

            if (hModule == nint.Zero)
                return names;

            try
            {
                NativeMethods.EnumResourceNamesW(
                    hModule,
                    NativeMethods.RtGroupIcon,
                    (_, _, lpszName, _) =>
                    {
                        names.Add(NativeMethods.IsIntResource(lpszName)
                        ? null
                        : Marshal.PtrToStringUni(lpszName));
                        return true;
                    },
                    nint.Zero);
            }
            finally
            {
                NativeMethods.FreeLibrary(hModule);
            }

            return names;
        }
    }
