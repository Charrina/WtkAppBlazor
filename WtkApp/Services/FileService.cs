namespace WtkApp.Services;

public class FileService
{
    /// <summary>
    /// Gets the path to the application's data directory
    /// </summary>
    /// <remarks>
    /// on windows, this will be something like C:\Users\Username\AppData\Roaming\WtkApp
    /// on linux, this will be something like /home/username/.config/WtkApp
    /// </remarks>
    public string AppDataPath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "WtkApp");

    /// <summary>
    /// Gets the path to the application's database file
    /// </summary>
    public string AppDbPath => Path.Combine(AppDataPath, "app.db");

    /// <summary>
    /// Gets the path to the directory where the standard Veranstaltungs sqlite databases are stored
    /// </summary>
    public string StdVeranstalungsPath => Path.Combine(AppDataPath, "Veranstaltungen");

    /// <summary>
    /// Gets the path to the directory where the Veranstaltungsdefinitionen (json files) are stored
    /// </summary>
    public string StdVeranstaltungsDefinitionenPath => Path.Combine(AppDataPath, "Veranstaltungsdefinitionen");

    /// <summary>
    /// Gets the path to the default files shipped in the installation directory
    /// </summary>
    public string DefaultFilesPath => Path.Combine(AppContext.BaseDirectory, "Files");

    /// <summary>
    /// Copies the default files from the installation directory to <see cref="AppDataPath"/>
    /// </summary>
    /// <param name="overwrite">if false, existing files are kept</param>
    public void CopyDefaultFiles(bool overwrite = false)
    {
        if (!Directory.Exists(DefaultFilesPath)) return;
        foreach (var file in Directory.EnumerateFiles(DefaultFilesPath, "*", SearchOption.AllDirectories))
        {
            var target = Path.Combine(AppDataPath, Path.GetRelativePath(DefaultFilesPath, file));
            if (!overwrite && File.Exists(target)) continue;
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(file, target, overwrite);
        }
    }

    public string SafeName(string name)
    {
        foreach (var c in Path.GetInvalidFileNameChars())
        {
            name = name.Replace(c, '_');
        }
        return name;
    }
}
