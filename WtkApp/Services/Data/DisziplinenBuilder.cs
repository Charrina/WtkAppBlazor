using WtkApp.Models;

namespace WtkApp.Services.Data;

public class DisziplinenBuilder
{
    private static readonly Dictionary<string, List<Disziplin>> AlleDisziplinen = new()
    {
        ["Gerätturnen"] =
            [
                new Disziplin { Id = 1, Name = "Boden" },
                new Disziplin { Id = 2, Name = "Pauschenpferd" },
                new Disziplin { Id = 3, Name = "Ringe" },
                new Disziplin { Id = 4, Name = "Sprung" },
                new Disziplin { Id = 5, Name = "Barren" },
                new Disziplin { Id = 6, Name = "Reck" },
                new Disziplin { Id = 7, Name = "Schwebebalken" },
                new Disziplin { Id = 8, Name = "Stufenbarren" },
            ]
    };

    private string? _currentVeranstaltungstyp;
    private bool _currentIsMännlich;
    private bool _currentIsWeiblich;
    private Alter? _currentAltersklasse;

    internal static List<Disziplin> BuildAllDisziplinen(string veranstaltungstyp)
    {
        if (veranstaltungstyp != null && AlleDisziplinen.TryGetValue(veranstaltungstyp, out var disziplinen))
        {
            return disziplinen.Select(d => new Disziplin { Id = d.Id, Name = d.Name }).ToList();
        }
        return [];
    }

    internal List<int> Build()
    {
        switch (_currentVeranstaltungstyp)
        {
            case "Gerätturnen":
                return GerätturnenDisziplinen();
            default:
                return new List<int>();
        }
    }

    private List<int> GerätturnenDisziplinen()
    {
        if (_currentIsMännlich )
        {
            if (_currentAltersklasse?.MinValue >= 10)
            {
                return new List<int> { 1, 2, 3, 4, 5, 6 };
            }
            else
            {
                return new List<int> { 1, 4, 5, 6 };
            }
        }
        if (_currentIsWeiblich)
        {
            return new List<int> { 4, 7, 8, 1 };
        }
        return new List<int>();
    }

    internal DisziplinenBuilder SetAltersklasse(Alter? altersklasse)
    {
        _currentAltersklasse = altersklasse;
        return this;
    }

    internal DisziplinenBuilder SetGeschlecht(bool männlich, bool weiblich)
    {
        _currentIsMännlich = männlich;
        _currentIsWeiblich = weiblich;
        return this;
    }

    internal DisziplinenBuilder SetVeranstaltungstyp(string veranstaltungstyp)
    {
        _currentVeranstaltungstyp = veranstaltungstyp;
        return this;
    }
}