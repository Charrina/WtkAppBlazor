namespace WtkApp.Models;

public class Wettkampf
{
    public int Id { get; set; }
    public int VeranstaltungsDefinitionId { get; set; }

    public string Wettkampfnummer { get; set; } = string.Empty;
    public string Wettkampfname { get; set; } = string.Empty;
    public string WettkampfID { get; set; } = string.Empty;
    public List<int> Disziplinen { get; set; } = [];
    public bool Männlich { get; set; }
    public bool Weiblich { get; set; }
    public int TeamStärke { get; set; }
    public int TeamStärkeMax { get; set; }
    public Alter? Altersklasse { get; set; }

    internal bool AlterPassend(int alter)
    {
        if (Altersklasse is null)
            return false;
        return alter >= Altersklasse.MinValue && alter <= Altersklasse.MaxValue;
    }
}

