using Microsoft.EntityFrameworkCore;
using WtkApp.Models;
using WtkApp.Services.Data;

namespace WtkApp.Services;

public class VeranstaltungsService
{
    private readonly object _sync = new();
    private Veranstaltung? _currentVeranstaltung;
    private int? _currentVeranstaltungId;

    private readonly IDbContextFactory<AppDataDbContext> _dbContextFactory;
    private readonly VeranstaltungsDbService _veranstaltungsDbService;

    public event Action? CurrentVeranstaltungChanged;

    public VeranstaltungsService(IDbContextFactory<AppDataDbContext> dbContextFactory, VeranstaltungsDbService veranstaltungsDbService)
    {
        _dbContextFactory = dbContextFactory;
        _veranstaltungsDbService = veranstaltungsDbService;
    }

    public Veranstaltung? CurrentVeranstaltung
    {
        get
        {
            lock (_sync)
            {
                return _currentVeranstaltung;
            }
        }
    }

    public async Task LoadVeranstaltungAsync(int id)
    {
        await using var dbContext = await _dbContextFactory.CreateDbContextAsync();

        var loaded = await dbContext.Veranstaltungen
            .AsNoTracking()
            .FirstOrDefaultAsync(v => v.Id == id);

        lock (_sync)
        {
            // Schließe alte Veranstaltungs-DB, falls vorhanden
            if (_currentVeranstaltung != null && !string.IsNullOrWhiteSpace(_currentVeranstaltung.VeranstaltungsDbPath))
            {
                _veranstaltungsDbService.CloseVeranstaltung();
            }

            // Öffne neue Veranstaltungs-DB, falls DBPath vorhanden
            if (loaded != null && !string.IsNullOrWhiteSpace(loaded.VeranstaltungsDbPath))
            {
                _veranstaltungsDbService.OpenVeranstaltung(loaded.VeranstaltungsDbPath);
                var metadaten = _veranstaltungsDbService.LoadVeranstaltungMetadaten();
                if (metadaten.TryGetValue(nameof(Veranstaltung.IsTeamKampf), out var isTeamKampf))
                {
                    if (!bool.TryParse(isTeamKampf, out var parsedIsTeamKampf))
                    {
                        throw new InvalidOperationException("Die Teamkampf-Einstellung der Veranstaltung ist ungültig.");
                    }

                    loaded.IsTeamKampf = parsedIsTeamKampf;
                }
            }

            _currentVeranstaltung = loaded;
            _currentVeranstaltungId = loaded?.Id;
        }

        CurrentVeranstaltungChanged?.Invoke();
    }

    public async Task UpdateVeranstaltungsdatenAsync(string name, string ort, DateTime datum, bool isTeamKampf)
    {
        int veranstaltungId;
        lock (_sync)
        {
            veranstaltungId = _currentVeranstaltungId
                ?? throw new InvalidOperationException("Es ist keine Veranstaltung aktiv.");
        }

        await using var dbContext = await _dbContextFactory.CreateDbContextAsync();
        var veranstaltung = await dbContext.Veranstaltungen.FindAsync(veranstaltungId)
            ?? throw new InvalidOperationException("Die aktive Veranstaltung wurde nicht gefunden.");

        veranstaltung.Name = name;
        veranstaltung.Ort = ort;
        veranstaltung.Datum = datum;
        await dbContext.SaveChangesAsync();

        await _veranstaltungsDbService.SaveVeranstaltungMetadaten(new Dictionary<string, string>
        {
            { nameof(Veranstaltung.IsTeamKampf), isTeamKampf.ToString() }
        });

        lock (_sync)
        {
            if (_currentVeranstaltungId == veranstaltungId && _currentVeranstaltung is not null)
            {
                _currentVeranstaltung.Name = name;
                _currentVeranstaltung.Ort = ort;
                _currentVeranstaltung.Datum = datum;
                _currentVeranstaltung.IsTeamKampf = isTeamKampf;
            }
        }
    }

    public void Clear()
    {
        lock (_sync)
        {
            // Schließe Veranstaltungs-DB
            if (_currentVeranstaltung != null && !string.IsNullOrWhiteSpace(_currentVeranstaltung.VeranstaltungsDbPath))
            {
                _veranstaltungsDbService.CloseVeranstaltung();
            }

            _currentVeranstaltung = null;
            _currentVeranstaltungId = null;
        }

        CurrentVeranstaltungChanged?.Invoke();
    }

    public async Task DeleteVeranstaltungAsync(int id)
    {
        // Schließe die Veranstaltung, falls sie gerade aktiv ist
        if (_currentVeranstaltungId == id)
        {
            Clear();
        }

        await using var dbContext = await _dbContextFactory.CreateDbContextAsync();
        var veranstaltung = await dbContext.Veranstaltungen.FindAsync(id);
        
        if (veranstaltung != null)
        {
            // Lösche die Datenbankdatei, falls vorhanden
            if (!string.IsNullOrWhiteSpace(veranstaltung.VeranstaltungsDbPath) && File.Exists(veranstaltung.VeranstaltungsDbPath))
            {
                try
                {
                    File.Delete(veranstaltung.VeranstaltungsDbPath);
                }
                catch
                {
                    // Ignoriere Fehler beim Löschen der Datei
                }
            }

            // Lösche den Datensatz aus der Datenbank
            dbContext.Veranstaltungen.Remove(veranstaltung);
            await dbContext.SaveChangesAsync();
        }
    }
}
