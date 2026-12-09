using System.ComponentModel.DataAnnotations.Schema;

namespace WtkApp.Models;

public class Veranstaltung
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Ort { get; set; } = string.Empty;
    public DateTime Datum { get; set; } = DateTime.Today;
    public string Veranstaltungstyp { get; set; } = string.Empty;
    public int VeranstaltungsDefinitionId { get; set; }
    [NotMapped]
    public bool IsTeamKampf { get; set; }
    public string ShortDate => Datum.ToString("dd.MM.yyyy");
    public string VeranstaltungsDbPath { get; set; } = string.Empty;
}
