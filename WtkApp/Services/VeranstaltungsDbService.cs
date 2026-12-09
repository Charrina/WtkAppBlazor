using WtkApp.Models;
using WtkApp.Services.Data;
using WtkApp.Extensions;
using Microsoft.EntityFrameworkCore;

namespace WtkApp.Services;

/// <summary>
/// Singleton-Service zum Verwalten von Veranstaltungs-Datenbanken.
/// Verwaltet die aktuell geöffnete Veranstaltungsdatei und erzeugt für jede Operation einen eigenen DbContext.
/// </summary>
public class VeranstaltungsDbService : IDisposable
{
    private readonly FileService _fileService;
    private string? _currentDbPath;
    private bool _disposed;

    public VeranstaltungsDbService(FileService fileService)
    {
        _fileService = fileService;
    }

    /// <summary>
    /// Gibt den Pfad der aktuell geöffneten Veranstaltungs-Datenbank zurück
    /// </summary>
    public string? CurrentDbPath => _currentDbPath;

    /// <summary>
    /// Gibt an, ob eine Veranstaltung geöffnet ist
    /// </summary>
    public bool IsVeranstaltungOpen => _currentDbPath != null;


    /// <summary>
    /// Speichert alle Änderungen in der aktuellen Veranstaltungs-Datenbank
    /// </summary>
    public async Task SaveChangesAsync()
    {
        if (!IsVeranstaltungOpen)
        {
            return;
        }

        await using var context = CreateContext();
        await context.SaveChangesAsync();
    }

    /// <summary>
    /// Erstellt eine neue Veranstaltungs-Datenbank-Datei und speichert Veranstaltungsdaten
    /// </summary>
    /// <param name="veranstaltung">Die Veranstaltung (Properties werden als Metadaten gespeichert)</param>
    /// <param name="teilnehmer">Liste der Teilnehmer (kann leer sein)</param>
    /// <returns>Pfad zur neuen Datenbank-Datei</returns>
    public async Task<string> CreateVeranstaltungsDb(Veranstaltung veranstaltung, List<Teilnehmer>? teilnehmer = null)
    {
        teilnehmer ??= new List<Teilnehmer>();

        var safeName = _fileService.SafeName(veranstaltung.Name);
        var veranstaltungsPath = _fileService.StdVeranstalungsPath;

        Directory.CreateDirectory(veranstaltungsPath);

        var dbPath = Path.Combine(veranstaltungsPath, $"{safeName}.db");

        // Wenn Datei bereits existiert, generiere eindeutigen Namen
        if (File.Exists(dbPath))
        {
            var counter = 1;
            dbPath = Path.Combine(veranstaltungsPath, $"{safeName}_{counter}.db");

            while (File.Exists(dbPath))
            {
                counter++;
                dbPath = Path.Combine(veranstaltungsPath, $"{safeName}_{counter}.db");
            }
        }

        // Erstelle und initialisiere die Datenbank
        using (var context = new VeranstaltungsDbContext(dbPath))
        {
            context.Initialize();
        }

        // Öffne die Veranstaltung
        OpenVeranstaltung(dbPath);

        // Konvertiere Veranstaltungs-Properties zu Metadaten
        var metadaten = ConvertVeranstaltungToMetadaten(veranstaltung);

        // Speichere Metadaten und Teilnehmer
        await SaveVeranstaltungData(metadaten, teilnehmer);

        return dbPath;
    }

    /// <summary>
    /// Konvertiert die Properties einer Veranstaltung zu Metadaten-Paaren
    /// </summary>
    private Dictionary<string, string> ConvertVeranstaltungToMetadaten(Veranstaltung veranstaltung)
    {
        return new Dictionary<string, string>
        {
            { nameof(Veranstaltung.Id), veranstaltung.Id.ToString() },
            { nameof(Veranstaltung.Name), veranstaltung.Name },
            { nameof(Veranstaltung.Ort), veranstaltung.Ort },
            { nameof(Veranstaltung.Datum), veranstaltung.Datum.ToString("O") }, // ISO 8601 Format
            { nameof(Veranstaltung.Veranstaltungstyp), veranstaltung.Veranstaltungstyp },
            { nameof(Veranstaltung.VeranstaltungsDefinitionId), veranstaltung.VeranstaltungsDefinitionId.ToString() },
            { nameof(Veranstaltung.IsTeamKampf), veranstaltung.IsTeamKampf.ToString() }
        };
    }

    /// <summary>
    /// Öffnet eine Veranstaltungs-Datenbank und speichert den DbContext für wiederholte Nutzung
    /// </summary>
    /// <param name="dbPath">Pfad zur Veranstaltungs-Datenbank</param>
    public void OpenVeranstaltung(string dbPath)
    {
        if (!File.Exists(dbPath))
        {
            throw new FileNotFoundException($"Veranstaltungs-Datenbankdatei nicht gefunden: {dbPath}");
        }

        // Schließe vorherige Veranstaltung
        CloseVeranstaltung();

        _currentDbPath = dbPath;

        // Initialisiere die Datenbankstruktur
        using var context = CreateContext();
        context.Initialize();
    }

    /// <summary>
    /// Schließt die aktuell geöffnete Veranstaltung
    /// </summary>
    public void CloseVeranstaltung()
    {
        _currentDbPath = null;
    }

    /// <summary>
    /// Speichert Veranstaltungsdaten als Metadaten-Paare
    /// </summary>
    public async Task SaveVeranstaltungMetadaten(Dictionary<string, string> metadaten)
    {
        EnsureVeranstaltungOpen();

        await using var context = CreateContext();

        foreach (var kvp in metadaten)
        {
            var existing = context.Metadaten
                .FirstOrDefault(m => m.Name == kvp.Key);

            if (existing != null)
            {
                existing.Wert = kvp.Value;
            }
            else
            {
                context.Metadaten.Add(new MetaData
                {
                    Name = kvp.Key,
                    Wert = kvp.Value
                });
            }
        }

        await context.SaveChangesAsync();
    }

    /// <summary>
    /// Lädt Veranstaltungsdaten aus den Metadaten
    /// </summary>
    public Dictionary<string, string> LoadVeranstaltungMetadaten()
    {
        EnsureVeranstaltungOpen();

        using var context = CreateContext();
        return context.Metadaten
            .AsNoTracking()
            .ToDictionary(m => m.Name, m => m.Wert);
    }

    /// <summary>
    /// Speichert Teilnehmer für eine Veranstaltung
    /// </summary>
    public async Task SaveTeilnehmer(List<Teilnehmer> teilnehmer)
    {
        EnsureVeranstaltungOpen();

        var startnummer = 1;
        foreach (var eintrag in teilnehmer)
        {
            eintrag.Startnummer = startnummer;
            startnummer++;
        }

        await using var context = CreateContext();
        context.Teilnehmer.RemoveRange(context.Teilnehmer);
        context.Teilnehmer.AddRange(teilnehmer);

        await context.SaveChangesAsync();
    }

    /// <summary>
    /// Lädt Teilnehmer aus der Veranstaltungs-Datenbank
    /// </summary>
    public List<Teilnehmer> LoadTeilnehmer()
    {
        EnsureVeranstaltungOpen();

        using var context = CreateContext();
        return context.Teilnehmer
            .AsNoTracking()
            .OrderBy(t => t.Startnummer)
            .ToList();
    }

    public async Task UpdateTeilnehmerFlags(string personId, bool istAk, bool fehlt)
    {
        EnsureVeranstaltungOpen();

        await using var context = CreateContext();
        var teilnehmer = await context.Teilnehmer
            .FirstOrDefaultAsync(t => t.PersonID == personId);

        if (teilnehmer is null)
        {
            throw new InvalidOperationException($"Teilnehmer mit PersonID '{personId}' nicht gefunden.");
        }

        teilnehmer.IstAK = istAk;
        teilnehmer.Fehlt = fehlt;

        await context.SaveChangesAsync();
    }

    public async Task UpdateTeilnehmerRiege(string personId, int riege)
    {
        EnsureVeranstaltungOpen();

        await using var context = CreateContext();
        var teilnehmer = await context.Teilnehmer
            .FirstOrDefaultAsync(t => t.PersonID == personId);

        if (teilnehmer is null)
        {
            throw new InvalidOperationException($"Teilnehmer mit PersonID '{personId}' nicht gefunden.");
        }

        teilnehmer.Riege = Math.Max(0, riege);

        await context.SaveChangesAsync();
    }

    public async Task UpdateTeilnehmerTeamnummer(string personId, int teamnummer)
    {
        EnsureVeranstaltungOpen();

        await using var context = CreateContext();
        var teilnehmer = await context.Teilnehmer
            .FirstOrDefaultAsync(t => t.PersonID == personId);

        if (teilnehmer is null)
        {
            throw new InvalidOperationException($"Teilnehmer mit PersonID '{personId}' nicht gefunden.");
        }

        teilnehmer.Teamnummer = Math.Max(0, teamnummer);

        await context.SaveChangesAsync();
    }

    /// <summary>
    /// Öffnet ein Repo mit eigenem DbContext (Unit of Work). Änderungen werden nur mit SaveChangesAsync gespeichert.
    /// </summary>
    public VeranstaltungsRepo OpenRepo()
    {
        EnsureVeranstaltungOpen();
        return new VeranstaltungsRepo(CreateContext());
    }

    public async Task UpdateTeilnehmer(Teilnehmer updatedTeilnehmer)
    {
        EnsureVeranstaltungOpen();

        await using var context = CreateContext();
        var teilnehmer = await context.Teilnehmer
            .FirstOrDefaultAsync(t => t.PersonID == updatedTeilnehmer.PersonID);

        if (teilnehmer is null)
        {
            throw new InvalidOperationException($"Teilnehmer mit PersonID '{updatedTeilnehmer.PersonID}' nicht gefunden.");
        }

        teilnehmer.Startnummer = updatedTeilnehmer.Startnummer;
        teilnehmer.Teamnummer = updatedTeilnehmer.Teamnummer;
        teilnehmer.Wettkampfnummer = updatedTeilnehmer.Wettkampfnummer;
        teilnehmer.Name = updatedTeilnehmer.Name;
        teilnehmer.Vorname = updatedTeilnehmer.Vorname;
        teilnehmer.Geburt = updatedTeilnehmer.Geburt;
        teilnehmer.Geschlecht = updatedTeilnehmer.Geschlecht;
        teilnehmer.Vereinsnummer = updatedTeilnehmer.Vereinsnummer;
        teilnehmer.IstAK = updatedTeilnehmer.IstAK;
        teilnehmer.Fehlt = updatedTeilnehmer.Fehlt;

        await context.SaveChangesAsync();
    }

    public async Task DeleteTeilnehmer(string personId)
    {
        EnsureVeranstaltungOpen();

        await using var context = CreateContext();
        var teilnehmer = await context.Teilnehmer
            .FirstOrDefaultAsync(t => t.PersonID == personId);

        if (teilnehmer is null)
        {
            throw new InvalidOperationException($"Teilnehmer mit PersonID '{personId}' nicht gefunden.");
        }

        var ergebnisse = await context.Ergebnisse
            .Where(e => e.PersonId == personId)
            .ToListAsync();

        context.Ergebnisse.RemoveRange(ergebnisse);
        context.Teilnehmer.Remove(teilnehmer);
        await context.SaveChangesAsync();
    }

    public async Task AddTeilnehmer(Teilnehmer newTeilnehmer)
    {
        EnsureVeranstaltungOpen();

        if (string.IsNullOrWhiteSpace(newTeilnehmer.PersonID))
        {
            newTeilnehmer.PersonID = Guid.NewGuid().ToString("N");
        }

        await using var context = CreateContext();

        if (await context.Teilnehmer.AnyAsync(t => t.PersonID == newTeilnehmer.PersonID))
        {
            throw new InvalidOperationException($"Teilnehmer mit PersonID '{newTeilnehmer.PersonID}' existiert bereits.");
        }

        var nextStartnummer = await context.Teilnehmer
            .Select(t => (int?)t.Startnummer)
            .MaxAsync() ?? 0;

        newTeilnehmer.Startnummer = nextStartnummer + 1;

        context.Teilnehmer.Add(newTeilnehmer);
        await context.SaveChangesAsync();
    }

    public List<Benutzer> LoadBenutzer()
    {
        EnsureVeranstaltungOpen();

        using var context = CreateContext();
        return context.Benutzer
            .AsNoTracking()
            .OrderBy(b => b.Benutzername)
            .ToList();
    }

    public Benutzer? LoadBenutzerById(int benutzerId)
    {
        EnsureVeranstaltungOpen();

        using var context = CreateContext();
        return context.Benutzer
            .AsNoTracking()
            .FirstOrDefault(b => b.Id == benutzerId);
    }

    public async Task SaveBenutzerAsync(Benutzer benutzer)
    {
        EnsureVeranstaltungOpen();

        if (string.IsNullOrWhiteSpace(benutzer.Benutzername))
        {
            throw new ArgumentException("Benutzername darf nicht leer sein.", nameof(benutzer));
        }

        if (benutzer.Key == Guid.Empty)
        {
            benutzer.Key = Guid.NewGuid();
        }

        benutzer.Benutzername = benutzer.Benutzername.Trim();

        await using var context = CreateContext();
        var duplicateExists = await context.Benutzer
            .AnyAsync(b => b.Benutzername == benutzer.Benutzername && b.Id != benutzer.Id);

        if (duplicateExists)
        {
            throw new InvalidOperationException($"Benutzer '{benutzer.Benutzername}' existiert bereits.");
        }

        if (benutzer.Id == 0)
        {
            context.Benutzer.Add(benutzer);
        }
        else
        {
            var existing = await context.Benutzer
                .FirstOrDefaultAsync(b => b.Id == benutzer.Id);

            if (existing is null)
            {
                throw new InvalidOperationException($"Benutzer mit Id '{benutzer.Id}' nicht gefunden.");
            }

            existing.Benutzername = benutzer.Benutzername;
            existing.Rolle = benutzer.Rolle;
            existing.Key = benutzer.Key;
            existing.Optionen = benutzer.Optionen;
        }

        await context.SaveChangesAsync();
    }

    public async Task DeleteBenutzerAsync(int benutzerId)
    {
        EnsureVeranstaltungOpen();

        await using var context = CreateContext();
        var benutzer = await context.Benutzer
            .FirstOrDefaultAsync(b => b.Id == benutzerId);

        if (benutzer is null)
        {
            throw new InvalidOperationException($"Benutzer mit Id '{benutzerId}' nicht gefunden.");
        }

        context.Benutzer.Remove(benutzer);
        await context.SaveChangesAsync();
    }

    public Dictionary<string, decimal> LoadErgebnisse()
    {
        EnsureVeranstaltungOpen();

        using var context = CreateContext();
        return context.Ergebnisse
            .AsNoTracking()
            .Where(e => !string.IsNullOrWhiteSpace(e.PersonId) && !string.IsNullOrWhiteSpace(e.Disziplin))
            .ToDictionary(
                e => BuildErgebnisKey(e.PersonId, e.Disziplin),
                e => e.Wert,
                StringComparer.OrdinalIgnoreCase);
    }

    public Dictionary<string, decimal> LoadErgebnisseByPersonIds(IReadOnlyCollection<string> personIds)
    {
        EnsureVeranstaltungOpen();

        if (personIds.Count == 0)
        {
            return new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase);
        }

        using var context = CreateContext();
        return context.Ergebnisse
            .AsNoTracking()
            .Where(e => personIds.Contains(e.PersonId)
                        && !string.IsNullOrWhiteSpace(e.PersonId)
                        && !string.IsNullOrWhiteSpace(e.Disziplin))
            .ToDictionary(
                e => BuildErgebnisKey(e.PersonId, e.Disziplin),
                e => e.Wert,
                StringComparer.OrdinalIgnoreCase);
    }

    public async Task<int> ClearErgebnisseAsync()
    {
        EnsureVeranstaltungOpen();

        await using var context = CreateContext();
        return await context.Ergebnisse.ExecuteDeleteAsync();
    }

    public async Task<string> SaveErgebnisAsync(string personId, string disziplin, string? wert, string? format = null)
    {
        EnsureVeranstaltungOpen();

        if (string.IsNullOrWhiteSpace(personId) || string.IsNullOrWhiteSpace(disziplin))
        {
            return string.Empty;
        }

        await using var context = CreateContext();
        var existing = await context.Ergebnisse
            .FirstOrDefaultAsync(e => e.PersonId == personId && e.Disziplin == disziplin);

        // Wenn wert leer/null: löschen und leeren String zurückgeben
        if (string.IsNullOrWhiteSpace(wert))
        {
            if (existing is not null)
            {
                context.Ergebnisse.Remove(existing);
                await context.SaveChangesAsync();
            }
            return string.Empty;
        }

        // Normalisierung und Parsing
        var normalizedValue = wert;
        if (!string.IsNullOrWhiteSpace(format) && !wert.TryNormalizeByFormat(format, out normalizedValue))
        {
            throw new ArgumentException($"Eingabe '{wert}' passt nicht zum Format {format}.");
        }

        if (!normalizedValue.TryParseNormalizedDecimal(out var numericValue))
        {
            throw new ArgumentException($"Eingabe '{normalizedValue}' konnte nicht als Zahl gelesen werden.");
        }

        if (numericValue < 0m || numericValue > 20m)
        {
            throw new ArgumentOutOfRangeException(nameof(numericValue), "Ergebniswert muss zwischen 0 und 20 liegen.");
        }

        // Speichern
        if (existing is null)
        {
            context.Ergebnisse.Add(new Ergebnis
            {
                PersonId = personId,
                Disziplin = disziplin,
                Wert = numericValue
            });
        }
        else
        {
            existing.Wert = numericValue;
        }

        await context.SaveChangesAsync();

        // Formatierter Rückgabewert
        return numericValue.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// Speichert Veranstaltungsdaten (Metadaten + Teilnehmer)
    /// </summary>
    public async Task SaveVeranstaltungData(
        Dictionary<string, string> metadaten,
        List<Teilnehmer> teilnehmer)
    {
        await SaveVeranstaltungMetadaten(metadaten);
        await SaveTeilnehmer(teilnehmer);
    }

    /// <summary>
    /// Übernimmt Wettkaempfe und Disziplinen (z. B. aus dem JSON-Store) in die aktuelle Veranstaltungs-DB
    /// </summary>
    public async Task SaveWettkaempfeUndDisziplinenAsync(List<Wettkampf> wettkaempfe, List<Disziplin> disziplinen)
    {
        EnsureVeranstaltungOpen();

        await using var context = CreateContext();
        var existingDisziplinIds = context.Disziplinen.Select(d => d.Id).ToHashSet();
        context.Disziplinen.AddRange(disziplinen.Where(d => !existingDisziplinIds.Contains(d.Id)));

        var existingWettkampfIds = context.Wettkaempfe.Select(w => w.Id).ToHashSet();
        context.Wettkaempfe.AddRange(wettkaempfe.Where(w => !existingWettkampfIds.Contains(w.Id)));

        await context.SaveChangesAsync();
    }

    /// <summary>
    /// Überprüft, ob eine Veranstaltung geöffnet ist, wirft eine Exception, wenn nicht
    /// </summary>
    private void EnsureVeranstaltungOpen()
    {
        if (!IsVeranstaltungOpen)
        {
            throw new InvalidOperationException("Keine Veranstaltung geöffnet. Rufen Sie zuerst OpenVeranstaltung() auf.");
        }
    }

    internal VeranstaltungsDbContext CreateContext()
    {
        if (string.IsNullOrWhiteSpace(_currentDbPath))
        {
            throw new InvalidOperationException("Keine Veranstaltung geöffnet. Rufen Sie zuerst OpenVeranstaltung() auf.");
        }

        return new VeranstaltungsDbContext(_currentDbPath);
    }

    private static string BuildErgebnisKey(string personId, string disziplin)
    {
        return $"{personId}::{disziplin}";
    }

    /// <summary>
    /// Gibt Ressourcen frei
    /// </summary>
    public void Dispose()
    {
        if (!_disposed)
        {
            CloseVeranstaltung();
            _disposed = true;
        }
        GC.SuppressFinalize(this);
    }

    internal async Task<List<Ergebnis>> GetErgebnisseByTeilnehmerIdsAsync(List<string> teilnehmerIds)
    {
        if (teilnehmerIds == null || teilnehmerIds.Count == 0)
        {
            throw new ArgumentNullException(nameof(teilnehmerIds));
        }

        await using var context = CreateContext();
        var ergebnisse = await context.Ergebnisse
            .Where(e => teilnehmerIds.Contains(e.PersonId))
            .ToListAsync();

        return ergebnisse;
    }
}
