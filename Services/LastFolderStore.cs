using System.IO;

namespace PDFExport.Services;

internal static class LastFolderStore
{
    private static string FilePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "PDFExport",
        "lastfolder.txt");

    public static string? Load()
    {
        try
        {
            if (File.Exists(FilePath))
            {
                string folder = File.ReadAllText(FilePath).Trim();
                if (Directory.Exists(folder))
                {
                    return folder;
                }
            }
        }
        catch
        {
            // Ignore corrupt or inaccessible settings.
        }

        return null;
    }

    public static void Save(string folder)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            File.WriteAllText(FilePath, folder);
        }
        catch
        {
            // Non-fatal.
        }
    }
}
