namespace WtkApp.Models.Dto;

public class WtkCreateState
{
    public List<WettkampfImport> WettkampfListe { get; set; } = [];
    public List<Verein> VereinListe { get; set; } = [];
    public List<Teilnehmer> TeilnehmerListe { get; set; } = [];

    /// <summary>
    /// Fertige Wettkaempfe (z. B. aus dem JSON-Store); wenn gesetzt, werden sie direkt in die Veranstaltungs-DB übernommen
    /// </summary>
    public List<Wettkampf>? Wettkaempfe { get; set; }

    /// <summary>
    /// Fertige Disziplinen (z. B. aus dem JSON-Store); wenn gesetzt, werden sie direkt in die Veranstaltungs-DB übernommen
    /// </summary>
    public List<Disziplin>? Disziplinen { get; set; }
}