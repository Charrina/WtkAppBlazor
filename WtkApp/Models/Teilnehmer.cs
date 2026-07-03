namespace WtkApp.Models;

public class Teilnehmer
{
    public int Startnummer { get; set; }
    public int Riege { get; set; }
    public string Wettkampfnummer { get; set; } = string.Empty;
    public string PersonID { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Vorname { get; set; } = string.Empty;
    public string Geburt { get; set; } = string.Empty;
    public string Geschlecht { get; set; } = string.Empty;
    public string Vereinsnummer { get; set; } = string.Empty;
    public bool IstAK { get; set; }
    public bool Fehlt { get; set; }

    public string GetJahrgang()
    {
        if (string.IsNullOrWhiteSpace(Geburt))
        {
            return string.Empty;
        }

        if (Geburt.Length >= 4 && int.TryParse(Geburt[..4], out var jahrgang))
        {
            return jahrgang.ToString();
        }

        if (DateTime.TryParse(Geburt, out var geburtsdatum))
        {
            return geburtsdatum.Year.ToString();
        }

        return Geburt;
    }
}
