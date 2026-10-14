namespace WtkApp.Models.Dto;

public class ErgebnisTableDto
{
    required public string Name { get; init; }
    required public string Vorname { get; init; }
    required public string Verein { get; init; }
    required public bool IstAK { get; init; }
    public Dictionary<string, decimal> Ergebnisse { get; private set; } = [];
    public decimal Gesamtpunkte { get; private set; } = 0;
    required public string Jahrgang { get; init; }

    internal string GetErgebnis(string? disziplin)
    {
        if (disziplin is null)
            return "00.00";

        if (Ergebnisse.TryGetValue(disziplin, out var wert))
            return wert.ToString("00.00", System.Globalization.CultureInfo.InvariantCulture);

        return "00.00";
    }

    internal string GetGesamtString()
    {
        return Gesamtpunkte.ToString("00.00", System.Globalization.CultureInfo.InvariantCulture);
    }

    internal void SetErgebnisse(List<Ergebnis> ergebnis)
    {
        Ergebnisse = ergebnis.Select(e => (Disziplin : e.Disziplin, Wert : Math.Round(e.Wert, 3, MidpointRounding.ToZero)))
                            .ToDictionary(e => e.Disziplin, e => e.Wert);
        Gesamtpunkte = Ergebnisse.Sum(e => e.Value);
    }
}