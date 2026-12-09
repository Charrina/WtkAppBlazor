namespace WtkApp.Services.Data;

using WtkApp.Models;

/// <summary>
/// Datenquelle fuer Wettkaempfe und Disziplinen der Einstellungsseiten
/// (Veranstaltungs-DB oder JSON-Dateien der Veranstaltungsdefinitionen)
/// </summary>
public interface IWettkampfDisziplinDaten
{
    Task<Wettkampf> CreateWettkampfAsync(int definitionId);
    Task DeleteWettkampfAsync(int id, int definitionId);
    Task<Wettkampf> DuplicateWettkampfAsync(int id, int definitionId);
    Task UpdateWettkampfdatenAsync(int id, int definitionId, string nummer, string name,
        Alter? altersklasse, bool männlich, bool weiblich, int teamStärke, int teamStärkeMax);
    Task UpdateWettkampfDisziplinenAsync(int id, int definitionId, List<int> disziplinen);
    Task<List<Disziplin>> GetAllDisziplinenAsync();
    Task UpdateDisziplinendatenAsync(int id, string? name, string? formel, string? info);
    Task<Disziplin> AddDisziplinAsync();
    Task DeleteDisziplinAsync(int id);
}
