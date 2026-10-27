using WtkApp.Models;

namespace WtkApp.Services;

public class AutoRiegenEinteilung
{
    private readonly VeranstaltungsDbService _dbService;

    public AutoRiegenEinteilung(VeranstaltungsDbService dbService)
    {
        _dbService = dbService;
    }

    public async Task Riegeneinteilung()
    {
        await using var repo = _dbService.OpenRepo();
        var alleTeilnehmer = await repo.LoadTeilnehmerTracked();

        TeilnehmerEinteilen(alleTeilnehmer);

        await repo.SaveChangesAsync();
    }

    private static void TeilnehmerEinteilen(List<Teilnehmer> alleTeilnehmer)
    {
        // Group participants by competition ID
        var wettkampfGruppen = alleTeilnehmer
            .GroupBy(t => t.Wettkampfnummer)
            .ToList();

        int riegeNummer = 1;
        foreach (var wettkampfGruppe in wettkampfGruppen)
        {
            var teilnehmerInWettkampf = wettkampfGruppe.ToList();

            // Check if the group has more than 12 participants
            if (teilnehmerInWettkampf.Count > 12)
            {
                // Group participants by club/association
                var vereinGruppen = teilnehmerInWettkampf
                    .GroupBy(t => t.Vereinsnummer)
                    .Select(g => g.ToList())
                    .OrderByDescending(g => g.Count) // Sort by size descending for better distribution
                    .ToList();

                // Distribute club groups into teams to create equally-sized teams
                var riegen = VerteilRiegenGleichmäßig(vereinGruppen);

                // Assign team numbers to participants
                foreach (var riege in riegen)
                {
                    foreach (var teilnehmer in riege)
                    {
                        teilnehmer.Riege = riegeNummer;
                    }
                    riegeNummer++;
                }
            }
            else
            {
                // If 12 or fewer participants, assign all to team 1
                foreach (var teilnehmer in teilnehmerInWettkampf)
                {
                    teilnehmer.Riege = riegeNummer;
                }
                riegeNummer++;
            }
        }
    }

    /// <summary>
    /// Distributes club groups into teams to create as equally-sized teams as possible.
    /// Uses a greedy algorithm: always add the next club group to the team with the fewest participants.
    /// </summary>
    private static List<List<Teilnehmer>> VerteilRiegenGleichmäßig(List<List<Teilnehmer>> vereinGruppen)
    {
        if (!vereinGruppen.Any())
            return new List<List<Teilnehmer>>();

        // Start with team 1 containing the largest club group
        var riegen = new List<List<Teilnehmer>>
    {
        vereinGruppen[0]
    };

        // Distribute remaining club groups
        for (int i = 1; i < vereinGruppen.Count; i++)
        {
            // Find the team with the fewest participants
            var kleinsteRiege = riegen
                .OrderBy(r => r.Count)
                .First();

            kleinsteRiege.AddRange(vereinGruppen[i]);
        }

        return riegen;
    }
}