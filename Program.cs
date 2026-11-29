using HighResIconPicker.UI;

namespace HighResIconPicker;

internal static class Program
{
    [STAThread]
    static void Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        Application.SetColorMode(SystemColorMode.System);

        string? targetFolder = ResolveTargetFolder(args);
        Application.Run(new MainForm(targetFolder));
    }

    private static string? ResolveTargetFolder(string[] args)
    {
        if (args.Length == 0 || string.IsNullOrWhiteSpace(args[0]))
            return null;

        string candidate = args[0].Trim().Trim('"');
        if (candidate.Length == 2 && candidate[1] == ':')
            candidate += Path.DirectorySeparatorChar;

        return Directory.Exists(candidate) ? Path.GetFullPath(candidate) : null;
    }
}
