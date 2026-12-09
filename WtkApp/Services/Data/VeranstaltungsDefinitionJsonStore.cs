namespace WtkApp.Services.Data;

using System.Text.Json;
using System.Text.Json.Serialization;
using WtkApp.Models;

/// <summary>
/// Verwaltet Wettkaempfe und Disziplinen der Veranstaltungsdefinitionen als JSON-Dateien
/// in AppDataPath/Veranstaltungsdefinitionen (wird verwendet, wenn keine Veranstaltung geöffnet ist)
/// </summary>
public class VeranstaltungsDefinitionJsonStore : IWettkampfDisziplinDaten
{
    private static readonly SemaphoreSlim Sperre = new(1, 1);

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Converters = { new AlterJsonConverter() }
    };

    private readonly FileService _fileService;

    public VeranstaltungsDefinitionJsonStore(FileService fileService)
    {
        _fileService = fileService;
    }

    private string DisziplinenPath => Path.Combine(_fileService.StdVeranstaltungsDefinitionenPath, "Disziplinen.json");

    private string DefinitionPath(int definitionId) =>
        Path.Combine(_fileService.StdVeranstaltungsDefinitionenPath, $"{definitionId}.json");

    public async Task<List<Wettkampf>> GetWettkaempfeAsync(int definitionId)
    {
        await Sperre.WaitAsync();
        try
        {
            return await LoadWettkaempfeAsync(definitionId);
        }
        finally
        {
            Sperre.Release();
        }
    }

    public Task<Wettkampf> CreateWettkampfAsync(int definitionId) =>
        UpdateWettkaempfeAsync(definitionId, wettkaempfe =>
        {
            var neu = new Wettkampf
            {
                Id = wettkaempfe.Count == 0 ? 1 : wettkaempfe.Max(w => w.Id) + 1,
                VeranstaltungsDefinitionId = definitionId
            };
            wettkaempfe.Add(neu);
            return neu;
        });

    public Task DeleteWettkampfAsync(int id, int definitionId) =>
        UpdateWettkaempfeAsync(definitionId, wettkaempfe =>
            wettkaempfe.RemoveAll(w => w.Id == id) > 0
                ? true
                : throw new InvalidOperationException("Der Wettkampf wurde nicht gefunden."));

    public Task<Wettkampf> DuplicateWettkampfAsync(int id, int definitionId) =>
        UpdateWettkaempfeAsync(definitionId, wettkaempfe =>
        {
            var v = FindWettkampf(wettkaempfe, id);
            var k = new Wettkampf
            {
                Id = wettkaempfe.Max(w => w.Id) + 1,
                VeranstaltungsDefinitionId = definitionId,
                Wettkampfnummer = v.Wettkampfnummer,
                Wettkampfname = v.Wettkampfname,
                WettkampfID = v.WettkampfID,
                Disziplinen = [.. v.Disziplinen],
                Männlich = v.Männlich,
                Weiblich = v.Weiblich,
                TeamStärke = v.TeamStärke,
                TeamStärkeMax = v.TeamStärkeMax,
                Altersklasse = v.Altersklasse is null ? null : new Alter(v.Altersklasse.GetString())
            };
            wettkaempfe.Add(k);
            return k;
        });

    public Task UpdateWettkampfdatenAsync(int id, int definitionId, string nummer, string name,
        Alter? altersklasse, bool männlich, bool weiblich, int teamStärke, int teamStärkeMax) =>
        UpdateWettkaempfeAsync(definitionId, wettkaempfe =>
        {
            var w = FindWettkampf(wettkaempfe, id);
            w.Wettkampfnummer = nummer;
            w.Wettkampfname = name;
            w.Altersklasse = altersklasse;
            w.Männlich = männlich;
            w.Weiblich = weiblich;
            w.TeamStärke = teamStärke;
            w.TeamStärkeMax = teamStärkeMax;
            return true;
        });

    public Task UpdateWettkampfDisziplinenAsync(int id, int definitionId, List<int> disziplinen) =>
        UpdateWettkaempfeAsync(definitionId, wettkaempfe =>
        {
            FindWettkampf(wettkaempfe, id).Disziplinen = [.. disziplinen];
            return true;
        });

    public Task<List<Disziplin>> GetAllDisziplinenAsync() => GetDisziplinenAsync();

    public Task UpdateDisziplinendatenAsync(int id, string? name, string? formel, string? info) =>
        UpdateDisziplinenAsync(disziplinen =>
        {
            var d = disziplinen.FirstOrDefault(item => item.Id == id)
                ?? throw new InvalidOperationException("Die Disziplin wurde nicht gefunden.");
            d.Name = name;
            d.Formel = formel;
            d.Info = info;
            return true;
        });

    public Task<Disziplin> AddDisziplinAsync() =>
        UpdateDisziplinenAsync(disziplinen =>
        {
            var neu = new Disziplin
            {
                Id = disziplinen.Count == 0 ? 1 : disziplinen.Max(d => d.Id) + 1,
                Name = "neue disziplin"
            };
            disziplinen.Add(neu);
            return neu;
        });

    public async Task DeleteDisziplinAsync(int id)
    {
        await UpdateDisziplinenAsync(disziplinen =>
            disziplinen.RemoveAll(d => d.Id == id) > 0
                ? true
                : throw new InvalidOperationException("Die Disziplin wurde nicht gefunden."));
        await RemoveDisziplinFromWettkaempfenAsync(id);
    }

    private static Wettkampf FindWettkampf(List<Wettkampf> wettkaempfe, int id) =>
        wettkaempfe.FirstOrDefault(item => item.Id == id)
        ?? throw new InvalidOperationException("Der Wettkampf wurde nicht gefunden.");

    private async Task<T> UpdateWettkaempfeAsync<T>(int definitionId, Func<List<Wettkampf>, T> aktion)
    {
        await Sperre.WaitAsync();
        try
        {
            var inhalt = await LoadAsync<DefinitionDatei>(DefinitionPath(definitionId))
                ?? throw new InvalidOperationException("Die Veranstaltungsdefinition wurde nicht gefunden.");
            var ergebnis = aktion(inhalt.Wettkaempfe);
            foreach (var wettkampf in inhalt.Wettkaempfe)
            {
                wettkampf.VeranstaltungsDefinitionId = definitionId;
            }
            await SaveAsync(DefinitionPath(definitionId), inhalt);
            return ergebnis;
        }
        finally
        {
            Sperre.Release();
        }
    }

    /// <summary>
    /// Liefert alle Veranstaltungsdefinitionen ({Id}.json) inkl. ihrer Wettkaempfe
    /// </summary>
    public async Task<List<VeranstaltungsDefinition>> GetVeranstaltungsDefinitionenAsync()
    {
        await Sperre.WaitAsync();
        try
        {
            var result = new List<VeranstaltungsDefinition>();
            if (!Directory.Exists(_fileService.StdVeranstaltungsDefinitionenPath))
            {
                return result;
            }

            foreach (var datei in Directory.GetFiles(_fileService.StdVeranstaltungsDefinitionenPath, "*.json"))
            {
                if (!int.TryParse(Path.GetFileNameWithoutExtension(datei), out var id))
                {
                    continue;
                }

                var inhalt = await LoadAsync<DefinitionDatei>(datei) ?? new DefinitionDatei();
                foreach (var wettkampf in inhalt.Wettkaempfe)
                {
                    wettkampf.VeranstaltungsDefinitionId = id;
                }
                result.Add(new VeranstaltungsDefinition
                {
                    Id = id,
                    Name = string.IsNullOrWhiteSpace(inhalt.Name) ? $"Definition {id}" : inhalt.Name,
                    Wettkaempfe = inhalt.Wettkaempfe
                });
            }
            return result;
        }
        finally
        {
            Sperre.Release();
        }
    }

    public async Task<VeranstaltungsDefinition> CreateVeranstaltungsDefinitionAsync(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        await Sperre.WaitAsync();
        try
        {
            var ids = Directory.Exists(_fileService.StdVeranstaltungsDefinitionenPath)
                ? Directory.GetFiles(_fileService.StdVeranstaltungsDefinitionenPath, "*.json")
                    .Select(d => int.TryParse(Path.GetFileNameWithoutExtension(d), out var i) ? i : 0)
                    .ToList()
                : [];
            var id = ids.Count == 0 ? 1 : ids.Max() + 1;
            await SaveAsync(DefinitionPath(id), new DefinitionDatei { Name = name.Trim() });
            return new VeranstaltungsDefinition { Id = id, Name = name.Trim() };
        }
        finally
        {
            Sperre.Release();
        }
    }

    public async Task UpdateVeranstaltungsDefinitionNameAsync(int id, string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        await Sperre.WaitAsync();
        try
        {
            var inhalt = await LoadAsync<DefinitionDatei>(DefinitionPath(id))
                ?? throw new InvalidOperationException("Die Veranstaltungsdefinition wurde nicht gefunden.");
            inhalt.Name = name.Trim();
            await SaveAsync(DefinitionPath(id), inhalt);
        }
        finally
        {
            Sperre.Release();
        }
    }

    private async Task<List<Disziplin>> GetDisziplinenAsync()
    {
        await Sperre.WaitAsync();
        try
        {
            return await LoadAsync<List<Disziplin>>(DisziplinenPath) ?? [];
        }
        finally
        {
            Sperre.Release();
        }
    }

    private async Task<T> UpdateDisziplinenAsync<T>(Func<List<Disziplin>, T> aktion)
    {
        await Sperre.WaitAsync();
        try
        {
            var disziplinen = await LoadAsync<List<Disziplin>>(DisziplinenPath) ?? [];
            var ergebnis = aktion(disziplinen);
            await SaveAsync(DisziplinenPath, disziplinen);
            return ergebnis;
        }
        finally
        {
            Sperre.Release();
        }
    }

    /// <summary>
    /// Entfernt eine Disziplin aus allen Wettkaempfen aller Definitionsdateien
    /// </summary>
    private async Task RemoveDisziplinFromWettkaempfenAsync(int disziplinId)
    {
        await Sperre.WaitAsync();
        try
        {
            if (!Directory.Exists(_fileService.StdVeranstaltungsDefinitionenPath))
            {
                return;
            }

            foreach (var datei in Directory.GetFiles(_fileService.StdVeranstaltungsDefinitionenPath, "*.json"))
            {
                if (!int.TryParse(Path.GetFileNameWithoutExtension(datei), out _))
                {
                    continue;
                }

                var inhalt = await LoadAsync<DefinitionDatei>(datei);
                if (inhalt is null || !inhalt.Wettkaempfe.Any(w => w.Disziplinen.Contains(disziplinId)))
                {
                    continue;
                }

                foreach (var wettkampf in inhalt.Wettkaempfe)
                {
                    wettkampf.Disziplinen.RemoveAll(id => id == disziplinId);
                }
                await SaveAsync(datei, inhalt);
            }
        }
        finally
        {
            Sperre.Release();
        }
    }

    private async Task<List<Wettkampf>> LoadWettkaempfeAsync(int definitionId)
    {
        var inhalt = await LoadAsync<DefinitionDatei>(DefinitionPath(definitionId));
        var wettkaempfe = inhalt?.Wettkaempfe ?? [];
        foreach (var wettkampf in wettkaempfe)
        {
            wettkampf.VeranstaltungsDefinitionId = definitionId;
        }
        return wettkaempfe;
    }

    private static async Task<T?> LoadAsync<T>(string path) where T : class
    {
        if (!File.Exists(path))
        {
            return null;
        }

        await using var stream = File.OpenRead(path);
        return await JsonSerializer.DeserializeAsync<T>(stream, JsonOptions);
    }

    private static async Task SaveAsync<T>(string path, T inhalt)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var tempPath = path + ".tmp";
        await using (var stream = File.Create(tempPath))
        {
            await JsonSerializer.SerializeAsync(stream, inhalt, JsonOptions);
        }
        File.Move(tempPath, path, true);
    }

    private sealed class DefinitionDatei
    {
        public string Name { get; set; } = string.Empty;
        public List<Wettkampf> Wettkaempfe { get; set; } = [];
    }

    private sealed class AlterJsonConverter : JsonConverter<Alter>
    {
        public override Alter? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            return reader.TokenType == JsonTokenType.String ? new Alter(reader.GetString() ?? string.Empty) : null;
        }

        public override void Write(Utf8JsonWriter writer, Alter value, JsonSerializerOptions options)
        {
            writer.WriteStringValue(value.GetString());
        }
    }
}
