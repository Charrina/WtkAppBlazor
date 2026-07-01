using WtkApp.Models;

namespace WtkApp.Services.Data;

public class DisziplinenBuilder
{
    private string? _currentVeranstaltungstyp;
    private bool _currentIsMännlich;
    private bool _currentIsWeiblich;
    private Alter? _currentAltersklasse;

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
            if (_currentAltersklasse?.MinValue > 10)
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