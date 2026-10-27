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

    public string SafeName(string name)
    {
        foreach (var c in Path.GetInvalidFileNameChars())
        {
            name = name.Replace(c, '_');
        }
        return name;
    }
}
