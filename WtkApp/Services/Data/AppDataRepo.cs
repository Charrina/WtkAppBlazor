namespace WtkApp.Services.Data;

using Microsoft.EntityFrameworkCore;
using WtkApp.Models;
using WtkApp.Models.Dto;

public class AppDataRepo : IWettkampfDisziplinDaten
{
    private readonly AppDataDbContext _context;
    private readonly VeranstaltungsService _veranstaltungsService;
    private readonly IDbContextFactory<AppDataDbContext> _contextFactory;
    private readonly VeranstaltungsDbService _veranstaltungsDbService;

    public AppDataRepo(AppDataDbContext context,
        VeranstaltungsService veranstaltungsService,
        IDbContextFactory<AppDataDbContext> contextFactory,
        VeranstaltungsDbService veranstaltungsDbService)
    {
        _context = context;
        _veranstaltungsService = veranstaltungsService;
        _contextFactory = contextFactory;
        _veranstaltungsDbService = veranstaltungsDbService;
    }

    /// <summary>
    /// Erzeugt einen Context auf die aktuell geöffnete Veranstaltungs-DB (Wettkaempfe, Disziplinen)
    /// </summary>
    private VeranstaltungsDbContext CreateVeranstaltungsContext() => _veranstaltungsDbService.CreateContext();

    /// <summary>
    /// Befüllt die Wettkaempfe der Definitionen aus der aktuell geöffneten Veranstaltungs-DB
    /// </summary>
    private async Task FillWettkaempfeAsync(IEnumerable<VeranstaltungsDefinition> definitionen)
    {
        var liste = definitionen.ToList();
        foreach (var definition in liste)
        {
            definition.Wettkaempfe = [];
        }

        if (!_veranstaltungsDbService.IsVeranstaltungOpen || liste.Count == 0)
        {
            return;
        }

        await using var vContext = CreateVeranstaltungsContext();
        var wettkaempfe = await vContext.Wettkaempfe.AsNoTracking().ToListAsync();
        foreach (var definition in liste)
        {
            definition.Wettkaempfe = wettkaempfe
                .Where(w => w.VeranstaltungsDefinitionId == definition.Id)
                .ToList();
        }
    }

    public async Task SaveChangesAsync()
    {
        await _context.SaveChangesAsync();
    }

    public async Task<string?> GetMetaDataValueAsync(string name)
    {
        return await _context.Metadaten
            .AsNoTracking()
            .Where(metadata => metadata.Name == name)
            .Select(metadata => metadata.Wert)
            .FirstOrDefaultAsync();
    }

    public async Task SaveMetaDataValueAsync(string name, string value)
    {
        var metadata = await _context.Metadaten.FirstOrDefaultAsync(item => item.Name == name);
        if (metadata is null)
        {
            _context.Metadaten.Add(new MetaData { Name = name, Wert = value });
        }
        else
        {
            metadata.Wert = value;
        }

        await _context.SaveChangesAsync();
    }

    public async Task<List<UrkundenTemplate>> GetUrkundenTemplatesAsync()
    {
        return await _context.UrkundenTemplates
            .AsNoTracking()
            .OrderBy(t => t.Name)
            .ToListAsync();
    }

    public async Task<UrkundenTemplate?> GetUrkundenTemplateAsync(Guid id)
    {
        return await _context.UrkundenTemplates
            .AsNoTracking()
            .FirstOrDefaultAsync(t => t.Id == id);
    }

    public async Task SaveUrkundenTemplateAsync(UrkundenTemplate template)
    {
        template.LastModified = DateTime.UtcNow;

        var existing = await _context.UrkundenTemplates.FirstOrDefaultAsync(t => t.Id == template.Id);
        if (existing is null)
        {
            await _context.UrkundenTemplates.AddAsync(template);
        }
        else
        {
            existing.Name = template.Name;
            existing.Felder = template.Felder;
            existing.LastModified = template.LastModified;
            _context.UrkundenTemplates.Update(existing);
        }

        await _context.SaveChangesAsync();
    }

    public async Task DeleteUrkundenTemplateAsync(UrkundenTemplate template)
    {
        var existing = await _context.UrkundenTemplates.FirstOrDefaultAsync(t => t.Id == template.Id);
        if (existing is null)
        {
            return;
        }

        _context.UrkundenTemplates.Remove(existing);
        await _context.SaveChangesAsync();
    }

    public async Task<int> AddVeranstaltungAsync(Veranstaltung veranstaltung, WtkCreateState wtkCreateState)
    {
        // Vergleiche und aktualisiere Vereine
        CompareAndUpdateVereine(wtkCreateState);

        if (wtkCreateState.Wettkaempfe != null || wtkCreateState.Disziplinen != null)
        {
            // Fertige Wettkaempfe/Disziplinen (z. B. aus dem JSON-Store) direkt übernehmen
            await _veranstaltungsDbService.SaveWettkaempfeUndDisziplinenAsync(
                wtkCreateState.Wettkaempfe ?? [], wtkCreateState.Disziplinen ?? []);
        }
        else
        {
            int veranstaltungsDefinitionId = CompareAndUpdateVeranstaltungsDefinition(veranstaltung, wtkCreateState);
            veranstaltung.VeranstaltungsDefinitionId = veranstaltungsDefinitionId;
            await _veranstaltungsDbService.SaveVeranstaltungMetadaten(new Dictionary<string, string>
            {
                { nameof(Veranstaltung.VeranstaltungsDefinitionId), veranstaltungsDefinitionId.ToString() }
            });
        }

        await _context.Veranstaltungen.AddAsync(veranstaltung);
        await _context.SaveChangesAsync();

        return veranstaltung.Id;
    }

    private void CompareAndUpdateVereine(WtkCreateState wtkCreateState)
    {
        foreach (var importedVerein in wtkCreateState.VereinListe)
        {
            if (string.IsNullOrWhiteSpace(importedVerein.VereinsID))
            {
                continue; // Überspringe Vereine ohne VereinsID
            }

            // Prüfe, ob Verein bereits existiert
            var existingVerein = _context.Vereine
                .FirstOrDefault(v => v.VereinsID == importedVerein.VereinsID);

            if (existingVerein != null)
            {
                // Update existing Verein
                existingVerein.Vereinskurzname = importedVerein.Vereinskurzname;
                existingVerein.Vereinsnummer = importedVerein.Vereinsnummer;
                existingVerein.AdminName = importedVerein.AdminName;
                existingVerein.AdminVorname = importedVerein.AdminVorname;
                existingVerein.AdminTelefon = importedVerein.AdminTelefon;
                existingVerein.AdminEmail = importedVerein.AdminEmail;

                _context.Vereine.Update(existingVerein);
            }
            else
            {
                // Füge neuen Verein hinzu
                _context.Vereine.Add(importedVerein);
            }
        }

        _context.SaveChanges();
    }

    private int CompareAndUpdateVeranstaltungsDefinition(Veranstaltung veranstaltung, WtkCreateState wtkCreateState)
    {
        var definition = _context.VeranstaltungsDefinitionen
            .FirstOrDefault(v => v.Id == veranstaltung.VeranstaltungsDefinitionId);

        if (definition == null)
        {
            // Create new definition
            definition = new VeranstaltungsDefinition
            {
                Name = veranstaltung.Veranstaltungstyp,
                KnownNames = [veranstaltung.Veranstaltungstyp]
            };
            _context.VeranstaltungsDefinitionen.Add(definition);
            _context.SaveChanges();
        }

        // Wettkaempfe und Disziplinen werden in der Veranstaltungs-DB gespeichert
        using var vContext = CreateVeranstaltungsContext();

        var importedWettkaempfe = MapWettkampfImport(wtkCreateState.WettkampfListe, veranstaltung.Veranstaltungstyp, true);
        foreach (var importedWettkampf in importedWettkaempfe)
        {
            importedWettkampf.VeranstaltungsDefinitionId = definition.Id;
            var existingWettkampf = vContext.Wettkaempfe
                .FirstOrDefault(w => w.WettkampfID == importedWettkampf.WettkampfID);

            if (existingWettkampf != null)
            {
                existingWettkampf.Wettkampfnummer = importedWettkampf.Wettkampfnummer;
                existingWettkampf.Wettkampfname = importedWettkampf.Wettkampfname;
                existingWettkampf.Männlich = importedWettkampf.Männlich;
                existingWettkampf.Weiblich = importedWettkampf.Weiblich;
            }
            else
            {
                vContext.Wettkaempfe.Add(importedWettkampf);
            }
        }

        var alleDisziplinen = DisziplinenBuilder.BuildAllDisziplinen(veranstaltung.Veranstaltungstyp);
        var existingIds = vContext.Disziplinen.Select(d => d.Id).ToHashSet();
        vContext.Disziplinen.AddRange(alleDisziplinen.Where(d => !existingIds.Contains(d.Id)));
        vContext.SaveChanges();

        return definition.Id;
    }

    private List<Wettkampf> MapWettkampfImport(List<WettkampfImport> wettkampfListe, string veranstaltungstyp, bool fillDisziplinen)
    {
        var result = new List<Wettkampf>();
        foreach (var wettkampfImport in wettkampfListe)
        {
            var infos = ParseWettkampfInfo(wettkampfImport.Wettkampfname, veranstaltungstyp);
            var alter = new Alter(infos.alter);
            var wettkampf = new Wettkampf
            {
                Wettkampfname = infos.name,
                Disziplinen = fillDisziplinen ? FillDisziplinen(veranstaltungstyp, alter, infos.m, infos.w) : [],
                Altersklasse = alter,
                Männlich = infos.m,
                Weiblich = infos.w,
                Wettkampfnummer = wettkampfImport.Wettkampfnummer,
                WettkampfID = wettkampfImport.WettkampfID
            };
            // Map other properties as needed
            result.Add(wettkampf);
        }
        return result;
    }

    private (string name, string alter, bool m, bool w) ParseWettkampfInfo(string wettkampfname, string veranstaltungstyp)
    {
        string name = wettkampfname;
        bool m = false;
        bool w = false;
        string alter = "";

        // Remove veranstaltungstyp from wettkampfname
        if (!string.IsNullOrEmpty(veranstaltungstyp))
        {
            name = name.Replace(veranstaltungstyp, "").Trim();
        }

        // Check for gender indicators
        if (System.Text.RegularExpressions.Regex.IsMatch(name, @"\bm\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase) || 
            name.Contains("männlich", StringComparison.OrdinalIgnoreCase))
        {
            m = true;
            name = System.Text.RegularExpressions.Regex.Replace(name, @"\bm\b", "", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            name = name.Replace("männlich", "", StringComparison.OrdinalIgnoreCase);
            name = name.Trim();
        }

        if (System.Text.RegularExpressions.Regex.IsMatch(name, @"\bw\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase) || 
            name.Contains("weiblich", StringComparison.OrdinalIgnoreCase))
        {
            w = true;
            name = System.Text.RegularExpressions.Regex.Replace(name, @"\bw\b", "", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            name = name.Replace("weiblich", "", StringComparison.OrdinalIgnoreCase);
            name = name.Trim();
        }
        

        // Extract age from patterns like 8, 12/13, 14-17
        var agePattern = @"\b(\d+(?:/\d+)?(?:-\d+)?)\b";
        var match = System.Text.RegularExpressions.Regex.Match(name, agePattern);
        if (match.Success)
        {
            alter = match.Groups[1].Value;
            name = name.Replace(match.Value, "").Trim();
        }

        return (name, alter, m, w);
    }

    private List<int> FillDisziplinen(string veranstaltungstyp, Alter? altersklasse, bool männlich, bool weiblich)
    {
        DisziplinenBuilder builder = new DisziplinenBuilder();
        builder.SetVeranstaltungstyp(veranstaltungstyp);
        builder.SetAltersklasse(altersklasse);
        builder.SetGeschlecht(männlich, weiblich);
        return builder.Build();
    }

    public async Task<List<VeranstaltungsDefinition>> GetVeranstaltungsDefinitionenAsync()
    {
        var definitionen = await _context.VeranstaltungsDefinitionen
            .AsNoTracking()
            .ToListAsync();
        await FillWettkaempfeAsync(definitionen);
        return definitionen;
    }

    public async Task<VeranstaltungsDefinition> CreateVeranstaltungsDefinitionAsync(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        await using var context = await _contextFactory.CreateDbContextAsync();
        var definition = new VeranstaltungsDefinition { Name = name };
        await context.VeranstaltungsDefinitionen.AddAsync(definition);
        await context.SaveChangesAsync();
        return definition;
    }

    public async Task UpdateVeranstaltungsDefinitionNameAsync(int id, string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        await using var context = await _contextFactory.CreateDbContextAsync();
        var definition = await context.VeranstaltungsDefinitionen
            .FirstOrDefaultAsync(item => item.Id == id)
            ?? throw new InvalidOperationException("Die Veranstaltungsdefinition wurde nicht gefunden.");

        definition.Name = name.Trim();
        await context.SaveChangesAsync();
    }

    public async Task<Wettkampf> CreateWettkampfAsync(int definitionId)
    {
        await using var context = await _contextFactory.CreateDbContextAsync();
        var definitionExists = await context.VeranstaltungsDefinitionen
            .AnyAsync(item => item.Id == definitionId);
        if (!definitionExists)
        {
            throw new InvalidOperationException("Die Veranstaltungsdefinition wurde nicht gefunden.");
        }

        await using var vContext = CreateVeranstaltungsContext();
        var wettkampf = new Wettkampf { VeranstaltungsDefinitionId = definitionId };
        await vContext.Wettkaempfe.AddAsync(wettkampf);
        await vContext.SaveChangesAsync();
        return wettkampf;
    }

    public async Task DeleteWettkampfAsync(int id, int definitionId)
    {
        await using var context = CreateVeranstaltungsContext();
        var wettkampf = await context.Wettkaempfe
            .FirstOrDefaultAsync(w => w.Id == id && w.VeranstaltungsDefinitionId == definitionId)
            ?? throw new InvalidOperationException("Der Wettkampf wurde nicht gefunden.");

        context.Wettkaempfe.Remove(wettkampf);
        await context.SaveChangesAsync();
    }

    public async Task<Wettkampf> DuplicateWettkampfAsync(int id, int definitionId)
    {
        await using var context = CreateVeranstaltungsContext();
        var vorlage = await context.Wettkaempfe
            .AsNoTracking()
            .FirstOrDefaultAsync(w => w.Id == id && w.VeranstaltungsDefinitionId == definitionId)
            ?? throw new InvalidOperationException("Der zu duplizierende Wettkampf wurde nicht gefunden.");

        var kopie = new Wettkampf
        {
            VeranstaltungsDefinitionId = vorlage.VeranstaltungsDefinitionId,
            Wettkampfnummer = vorlage.Wettkampfnummer,
            Wettkampfname = vorlage.Wettkampfname,
            WettkampfID = vorlage.WettkampfID,
            Disziplinen = [.. vorlage.Disziplinen],
            Männlich = vorlage.Männlich,
            Weiblich = vorlage.Weiblich,
            TeamStärke = vorlage.TeamStärke,
            TeamStärkeMax = vorlage.TeamStärkeMax,
            Altersklasse = vorlage.Altersklasse
        };
        await context.Wettkaempfe.AddAsync(kopie);
        await context.SaveChangesAsync();
        return kopie;
    }

    public async Task UpdateWettkampfdatenAsync(int id, int definitionId, string nummer, string name,
        Alter? altersklasse, bool männlich, bool weiblich, int teamStärke, int teamStärkeMax)
    {
        await using var context = CreateVeranstaltungsContext();
        var wettkampf = await context.Wettkaempfe
            .FirstOrDefaultAsync(w => w.Id == id && w.VeranstaltungsDefinitionId == definitionId)
            ?? throw new InvalidOperationException("Der Wettkampf wurde nicht gefunden.");

        wettkampf.Wettkampfnummer = nummer;
        wettkampf.Wettkampfname = name;
        wettkampf.Altersklasse = altersklasse;
        wettkampf.Männlich = männlich;
        wettkampf.Weiblich = weiblich;
        wettkampf.TeamStärke = teamStärke;
        wettkampf.TeamStärkeMax = teamStärkeMax;
        context.Entry(wettkampf).Property(w => w.Altersklasse).IsModified = true;
        await context.SaveChangesAsync();
    }

    public async Task UpdateWettkampfDisziplinenAsync(int id, int definitionId, List<int> disziplinen)
    {
        await using var context = CreateVeranstaltungsContext();
        var wettkampf = await context.Wettkaempfe
            .FirstOrDefaultAsync(w => w.Id == id && w.VeranstaltungsDefinitionId == definitionId)
            ?? throw new InvalidOperationException("Der Wettkampf wurde nicht gefunden.");

        wettkampf.Disziplinen = [.. disziplinen];
        await context.SaveChangesAsync();
    }

    /// <summary>
    /// Holt Vereine basierend auf einer Liste von Vereinsnummern
    /// </summary>
    public async Task<List<Verein>> GetVereine(List<string> vereinsnummern)
    {
        if (vereinsnummern == null || vereinsnummern.Count == 0)
        {
            return [];
        }

        return await _context.Vereine
            .AsNoTracking()
            .Where(v => vereinsnummern.Contains(v.Vereinsnummer))
            .ToListAsync();
    }

    public async Task<List<Verein>> GetAllVereine()
    {
        return await _context.Vereine
            .AsNoTracking()
            .ToListAsync();
    }

    public async Task<List<Disziplin>> GetAllDisziplinenAsync()
    {
        if (!_veranstaltungsDbService.IsVeranstaltungOpen)
        {
            return [];
        }

        await using var context = CreateVeranstaltungsContext();
        return await context.Disziplinen
            .AsNoTracking()
            .ToListAsync();
    }

    public async Task UpdateDisziplinendatenAsync(int id, string? name, string? formel, string? info)
    {
        await using var context = CreateVeranstaltungsContext();
        var disziplin = await context.Disziplinen.FirstOrDefaultAsync(d => d.Id == id)
            ?? throw new InvalidOperationException("Die Disziplin wurde nicht gefunden.");

        disziplin.Name = name;
        disziplin.Formel = formel;
        disziplin.Info = info;
        await context.SaveChangesAsync();
    }

    public async Task<Disziplin> AddDisziplinAsync()
    {
        await using var context = CreateVeranstaltungsContext();
        var disziplin = new Disziplin { Name = "neue disziplin" };
        context.Disziplinen.Add(disziplin);
        await context.SaveChangesAsync();
        return disziplin;
    }

    public async Task DeleteDisziplinAsync(int id)
    {
        await using var context = CreateVeranstaltungsContext();
        await using var transaction = await context.Database.BeginTransactionAsync();
        var disziplin = await context.Disziplinen.FirstOrDefaultAsync(d => d.Id == id)
            ?? throw new InvalidOperationException("Die Disziplin wurde nicht gefunden.");

        var wettkaempfe = await context.Wettkaempfe.ToListAsync();
        foreach (var wettkampf in wettkaempfe)
        {
            wettkampf.Disziplinen.RemoveAll(disziplinId => disziplinId == id);
        }

        context.Disziplinen.Remove(disziplin);
        await context.SaveChangesAsync();
        await transaction.CommitAsync();
    }

    public async Task<List<Disziplin>> GetDisziplinenByIdsAsync(List<int> disziplinIds)
    {
        if (disziplinIds == null || disziplinIds.Count == 0 || !_veranstaltungsDbService.IsVeranstaltungOpen)
        {
            return [];
        }

        await using var context = CreateVeranstaltungsContext();
        return await context.Disziplinen
            .AsNoTracking()
            .Where(d => disziplinIds.Contains(d.Id))
            .ToListAsync();
    }

    public static string GetGeschlecht(string wettkampfname, string wettkampfnummer)
    {
        var matchText = wettkampfname ?? string.Empty;

        if (string.IsNullOrWhiteSpace(matchText) && !string.IsNullOrWhiteSpace(wettkampfnummer))
        {
            matchText = wettkampfnummer;
        }

        if (System.Text.RegularExpressions.Regex.IsMatch(matchText, @"\bm\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase) ||
            matchText.Contains("männlich", StringComparison.OrdinalIgnoreCase))
        {
            return "m";
        }

        if (System.Text.RegularExpressions.Regex.IsMatch(matchText, @"\bw\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase) ||
            matchText.Contains("weiblich", StringComparison.OrdinalIgnoreCase))
        {
            return "w";
        }

        return string.Empty;
    }

    internal async Task<VeranstaltungsDefinition> GetVeranstaltungsDefinition(int? veranstaltungsDefinitionId)
    {
        if (veranstaltungsDefinitionId == null)
        {
            throw new ArgumentNullException(nameof(veranstaltungsDefinitionId));
        }

        var definition = await _context.VeranstaltungsDefinitionen
            .AsNoTracking()
            .FirstOrDefaultAsync(vd => vd.Id == veranstaltungsDefinitionId.Value);

        if (definition == null)
        {
            throw new InvalidOperationException($"Veranstaltungsdefinition mit ID {veranstaltungsDefinitionId} nicht gefunden.");
        }

        await FillWettkaempfeAsync([definition]);

        return definition;
    }
    public async Task<List<Wettkampf>> GetWettkaempfeAsync()
    {
        var veranstaltung = _veranstaltungsService.CurrentVeranstaltung;
        if (veranstaltung?.VeranstaltungsDefinitionId is int defId)
        {

            var definition = await GetVeranstaltungsDefinition(defId);

            return definition.Wettkaempfe
                .OrderBy(w => w.Wettkampfnummer, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }
        return [];
    }
}
