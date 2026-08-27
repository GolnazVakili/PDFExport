using System.IO;

namespace PDFExport.Services;

internal static class LastSharedParameterStore
{
    private static string FilePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "PDFExport",
        "lastsharedparams.txt");

    public static (string? Path, string? Group) Load()
    {
        try
        {
            if (!File.Exists(FilePath))
            {
                return (null, null);
            }

            string[] lines = File.ReadAllLines(FilePath);
            string? path = lines.ElementAtOrDefault(0)?.Trim();
            string? group = lines.ElementAtOrDefault(1)?.Trim();
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
            {
                return (null, null);
            }

            return (path, group);
        }
        catch
        {
            return (null, null);
        }
    }

    public static void Save(string path, string? group)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            File.WriteAllLines(FilePath, [path, group ?? string.Empty]);
        }
        catch
        {
            // Non-fatal.
        }
    }
}
