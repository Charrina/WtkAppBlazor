using WtkApp.Models;

namespace WtkApp.Services;

public sealed record MannschaftsnummerValidationResult(bool IsValid, string? ErrorMessage = null)
{
    public static MannschaftsnummerValidationResult Valid { get; } = new(true);
}

public static class MannschaftsnummerValidator
{
    public static MannschaftsnummerValidationResult Validate(
        IEnumerable<Teilnehmer> teilnehmer,
        IEnumerable<Wettkampf> wettkaempfe,
        Teilnehmer candidate)
    {
        if (candidate.Teamnummer <= 0)
        {
            return MannschaftsnummerValidationResult.Valid;
        }

        var wettkampf = wettkaempfe.FirstOrDefault(w =>
            string.Equals(w.Wettkampfnummer, candidate.Wettkampfnummer, StringComparison.OrdinalIgnoreCase));

        if (wettkampf is null)
        {
            return MannschaftsnummerValidationResult.Valid;
        }

        var teilnehmerDerMannschaft = teilnehmer
            .Where(t => !t.IstAK)
            .Where(t => t.Teamnummer == candidate.Teamnummer)
            .Where(t => string.Equals(t.Wettkampfnummer, candidate.Wettkampfnummer, StringComparison.OrdinalIgnoreCase))
            .Where(t => string.Equals(t.Vereinsnummer, candidate.Vereinsnummer, StringComparison.OrdinalIgnoreCase))
            .Where(t => t.PersonID != candidate.PersonID)
            .Append(candidate)
            .Where(t => !t.IstAK)
            .Where(t => t.Teamnummer > 0)
            .Count();

        if (wettkampf.TeamStärkeMax > 0 && teilnehmerDerMannschaft > wettkampf.TeamStärkeMax)
        {
            return new MannschaftsnummerValidationResult(
                false,
                $"Die Mannschaft {candidate.Teamnummer} darf in Wettkampfklasse {candidate.Wettkampfnummer} " +
                $"für diesen Verein höchstens {wettkampf.TeamStärkeMax} Teilnehmer haben.");
        }

        return MannschaftsnummerValidationResult.Valid;
    }
}
