namespace WtkApp.Models.Dto;

public class WtkCreateState
{
    public List<WettkampfImport> WettkampfListe { get; set; } = [];
    public List<Verein> VereinListe { get; set; } = [];
    public List<Teilnehmer> TeilnehmerListe { get; set; } = [];
}