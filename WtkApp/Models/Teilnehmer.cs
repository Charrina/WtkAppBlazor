namespace WtkApp.Models;

public class Teilnehmer
{
    public int Startnummer { get; set; }
    public int Riege { get; set; }
    public int Teamnummer { get; set; }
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

        //cut if input is to long
        if (Geburt.Length >= 4 && int.TryParse(Geburt[..4], out var jahrgang))
        {
            return jahrgang.ToString();
        }

        // Handle two-digit year input (e.g., "26" for 2026)
        if (Geburt.Length == 2 && int.TryParse(Geburt, out jahrgang))
        {
            var currentYear = DateTime.Now.Year - 2000;//2026 -> 26
            if (jahrgang > currentYear)
            {
                jahrgang += 1900; // Adjust for previous century
            }
            else
            {
                jahrgang += 2000; // Adjust for current century
            }

            return jahrgang.ToString();
        }

        // full date input
        if (DateTime.TryParse(Geburt, out var geburtsdatum))
        {
            return geburtsdatum.Year.ToString();
        }

        return Geburt;
    }

    public int GetAlter()
    {
        return int.TryParse(GetJahrgang(), out var jahrgang)
            ? DateTime.Now.Year - jahrgang
            : 0;
    }
}
