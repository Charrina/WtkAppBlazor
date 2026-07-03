using System.Text.Json;
using WtkApp.Models;
using WtkApp.Models.Dto;
using WtkApp.Services.Data;

namespace WtkApp.Services;

public class RiegenlaufService
{
    private readonly VeranstaltungsService _veranstaltungsService;
    private readonly VeranstaltungsDbService _veranstaltungsDbService;
    private readonly AppDataRepo _appDataRepo;

    private static readonly Dictionary<int, string> DisziplinNamen = new()
    {
        [1] = "Boden",
        [2] = "Pauschenpferd",
        [3] = "Ringe",
        [4] = "Sprung",
        [5] = "Barren",
        [6] = "Reck",
        [7] = "Balken",
        [8] = "Stufenbarren"
    };

    public RiegenlaufService(
        VeranstaltungsService veranstaltungsService,
        VeranstaltungsDbService veranstaltungsDbService,
        AppDataRepo appDataRepo)
    {
        _veranstaltungsService = veranstaltungsService;
        _veranstaltungsDbService = veranstaltungsDbService;
        _appDataRepo = appDataRepo;
    }

    public async Task<RiegenlaufState> LoadStateAsync()
    {
        var veranstaltung = _veranstaltungsService.CurrentVeranstaltung;
        if (veranstaltung is null)
        {
            throw new InvalidOperationException("Es ist keine Veranstaltung geladen.");
        }

        if (!_veranstaltungsDbService.IsVeranstaltungOpen)
        {
            throw new InvalidOperationException("Für diese Veranstaltung ist keine Teilnehmer-Datenbank geöffnet.");
        }

        var teilnehmer = _veranstaltungsDbService.LoadTeilnehmer();
        var riegenloseCount = teilnehmer.Count(t => t.Riege <= 0);

        var verwendeteRiegennummern = teilnehmer
            .Where(t => t.Riege > 0)
            .Select(t => $"R{t.Riege}")
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(r => r, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var verwendeteDisziplinen = await CollectDisziplinenAsync(veranstaltung, teilnehmer);

        var state = new RiegenlaufState
        {
            Teilnehmeranzahl = teilnehmer.Count - riegenloseCount,
            Riegenanzahl = verwendeteRiegennummern.Count,
            VerwendeteRiegennummern = verwendeteRiegennummern,
            VerwendeteDisziplinen = verwendeteDisziplinen,
            PageInfo = riegenloseCount > 0
                ? $"Es gibt {riegenloseCount} Teilnehmer ohne Riege."
                : string.Empty,
            AnzahlGeraeteKreise = DetermineKreisCount(verwendeteRiegennummern.Count, verwendeteDisziplinen.Count)
        };

        var savedKreise = await TryLoadFromFileAsync();
        if (savedKreise.Count > 0)
        {
            state.GeraeteKreise = savedKreise;
            state.AnzahlGeraeteKreise = savedKreise.Count;
            state.SelectedKreisIndex = 0;
            SetSelectedKreis(state.GeraeteKreise, state.SelectedKreisIndex);
        }

        return state;
    }

    public List<GeraeteKreis> CreateKreise(int anzahlKreise, IReadOnlyList<string> riegenNummern, IReadOnlyList<string> disziplinen)
    {
        var result = new List<GeraeteKreis>();

        if (anzahlKreise < 1)
        {
            anzahlKreise = 1;
        }

        if (riegenNummern.Count == 0 || disziplinen.Count == 0)
        {
            return result;
        }

        var index = 0;
        for (var i = 0; i < anzahlKreise; i++)
        {
            var maxRiegen = riegenNummern.Count / anzahlKreise;
            if (i < (riegenNummern.Count % anzahlKreise))
            {
                maxRiegen++;
            }

            var slice = riegenNummern.Skip(index).Take(maxRiegen).ToList();
            index += maxRiegen;

            result.Add(CreateKreis(slice, disziplinen, i + 1));
        }

        SetSelectedKreis(result, 0);
        return result;
    }

    public async Task SaveKreiseAsync(List<GeraeteKreis> kreise)
    {
        var dbPath = _veranstaltungsDbService.CurrentDbPath;
        if (string.IsNullOrWhiteSpace(dbPath))
        {
            throw new InvalidOperationException("Kein Datenbankpfad verfügbar.");
        }

        var layoutPath = GetLayoutPath(dbPath);
        var entries = FlattenEntries(kreise);
        var json = JsonSerializer.Serialize(entries, new JsonSerializerOptions { WriteIndented = true });
        await File.WriteAllTextAsync(layoutPath, json);
    }

    public void SelectKreis(List<GeraeteKreis> kreise, int index)
    {
        SetSelectedKreis(kreise, index);
    }

    public void MoveDisziplin(List<GeraeteKreis> kreise, int oldIndex, int newIndex, bool updateMatrix)
    {
        if (oldIndex < 0 || newIndex < 0 || oldIndex == newIndex)
        {
            return;
        }

        foreach (var kreis in kreise)
        {
            if (oldIndex >= kreis.Disziplinen.Count || newIndex >= kreis.Disziplinen.Count)
            {
                continue;
            }

            var item = kreis.Disziplinen[oldIndex];
            kreis.Disziplinen.RemoveAt(oldIndex);
            kreis.Disziplinen.Insert(newIndex, item);

            if (!updateMatrix)
            {
                continue;
            }

            foreach (var zeile in kreis.MatrixZeilen)
            {
                if (oldIndex >= zeile.RiegenZellen.Count || newIndex >= zeile.RiegenZellen.Count)
                {
                    continue;
                }

                var zelle = zeile.RiegenZellen[oldIndex];
                zeile.RiegenZellen.RemoveAt(oldIndex);
                zeile.RiegenZellen.Insert(newIndex, zelle);
            }
        }
    }

    public void MoveRiege(RiegenlaufZelle from, RiegenlaufZelle target, string nummer)
    {
        if (ReferenceEquals(from, target) || string.IsNullOrWhiteSpace(nummer))
        {
            return;
        }

        var sourceItem = from.RiegenNummern.FirstOrDefault(r => string.Equals(r.Nummer, nummer, StringComparison.OrdinalIgnoreCase));
        if (sourceItem is null)
        {
            return;
        }

        from.RiegenNummern.Remove(sourceItem);

        var exists = target.RiegenNummern.Any(r => string.Equals(r.Nummer, nummer, StringComparison.OrdinalIgnoreCase));
        if (!exists)
        {
            sourceItem.IsSelected = false;
            target.RiegenNummern.Add(sourceItem);
        }
    }

    public void ToggleSelection(List<GeraeteKreis> kreise, RiegenNummerItem clicked)
    {
        foreach (var kreis in kreise)
        {
            foreach (var zeile in kreis.MatrixZeilen)
            {
                foreach (var zelle in zeile.RiegenZellen)
                {
                    foreach (var riege in zelle.RiegenNummern)
                    {
                        if (!ReferenceEquals(riege, clicked))
                        {
                            riege.IsSelected = false;
                        }
                    }
                }
            }
        }

        clicked.IsSelected = !clicked.IsSelected;
    }

    public void DeleteSelectedRiege(List<GeraeteKreis> kreise)
    {
        foreach (var kreis in kreise)
        {
            foreach (var zeile in kreis.MatrixZeilen)
            {
                foreach (var zelle in zeile.RiegenZellen)
                {
                    var selected = zelle.RiegenNummern.FirstOrDefault(r => r.IsSelected);
                    if (selected is not null)
                    {
                        zelle.RiegenNummern.Remove(selected);
                        return;
                    }
                }
            }
        }
    }

    private async Task<List<string>> CollectDisziplinenAsync(Veranstaltung veranstaltung, List<Teilnehmer> teilnehmer)
    {
        var definitions = await _appDataRepo.GetVeranstaltungsDefinitionenAsync();
        var definition = definitions.FirstOrDefault(d => d.Id == veranstaltung.VeranstaltungsDefinitionId);

        if (definition is null)
        {
            return [];
        }

        var wettkampfnummern = teilnehmer
            .Where(t => !string.IsNullOrWhiteSpace(t.Wettkampfnummer))
            .Select(t => t.Wettkampfnummer)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var disziplinIds = definition.Wettkaempfe
            .Where(w => wettkampfnummern.Contains(w.Wettkampfnummer))
            .SelectMany(w => w.Disziplinen)
            .Distinct()
            .ToList();

        return disziplinIds
            .Select(GetDisziplinName)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static string GetDisziplinName(int id)
    {
        return DisziplinNamen.TryGetValue(id, out var name)
            ? name
            : $"Disziplin {id}";
    }

    private static int DetermineKreisCount(int riegen, int disziplinen)
    {
        if (riegen == 0 || disziplinen == 0)
        {
            return 1;
        }

        var count = (int)Math.Round((double)riegen / disziplinen, MidpointRounding.AwayFromZero);
        return Math.Max(1, count);
    }

    private GeraeteKreis CreateKreis(List<string> riegenListe, IReadOnlyList<string> disziplinen, int kreisNummer)
    {
        var baseDisziplinen = disziplinen.Where(d => !string.Equals(d, "Pause", StringComparison.OrdinalIgnoreCase)).ToList();
        var anzahlDisziplinen = baseDisziplinen.Count;
        var anzahlRiegen = riegenListe.Count;

        var kreis = new GeraeteKreis
        {
            Name = $"Gerätekreis {kreisNummer}",
            Disziplinen = []
        };

        if (anzahlDisziplinen == 0 || anzahlRiegen == 0)
        {
            return kreis;
        }

        var hatPause = anzahlRiegen > anzahlDisziplinen;
        var anzahlStationen = anzahlDisziplinen;

        foreach (var disziplin in baseDisziplinen)
        {
            kreis.Disziplinen.Add(disziplin);
        }

        if (hatPause)
        {
            kreis.Disziplinen.Add("Pause");
            anzahlStationen++;
        }

        for (var i = anzahlRiegen; i < anzahlDisziplinen; i++)
        {
            riegenListe.Add(string.Empty);
        }

        anzahlRiegen = riegenListe.Count;
        var durchgangsAnzahl = Math.Max(anzahlRiegen, anzahlStationen);
        var riegenUeberCount = anzahlRiegen - anzahlDisziplinen;

        for (var durchgang = 0; durchgang < durchgangsAnzahl; durchgang++)
        {
            var zeile = new RiegenlaufZeile
            {
                Durchgang = $"Durchgang {durchgang + 1}",
                RiegenZellen = []
            };

            var riegenIndex = 0;
            for (var disziplin = 0; disziplin < anzahlDisziplinen; disziplin++)
            {
                riegenIndex = ((anzahlRiegen - durchgang) + disziplin) % anzahlRiegen;
                var riege = riegenListe[riegenIndex];
                var zelle = new RiegenlaufZelle();

                if (!string.IsNullOrWhiteSpace(riege))
                {
                    zelle.RiegenNummern.Add(new RiegenNummerItem { Nummer = riege });
                }

                zeile.RiegenZellen.Add(zelle);
            }

            if (riegenUeberCount > 0)
            {
                riegenIndex++;
                var pauseZelle = new RiegenlaufZelle();

                for (var i = 0; i < riegenUeberCount; i++)
                {
                    var riege = riegenListe[(riegenIndex + i) % anzahlRiegen];
                    if (!string.IsNullOrWhiteSpace(riege))
                    {
                        pauseZelle.RiegenNummern.Add(new RiegenNummerItem { Nummer = riege });
                    }
                }

                zeile.RiegenZellen.Add(pauseZelle);
            }

            kreis.MatrixZeilen.Add(zeile);
        }

        return kreis;
    }

    private static void SetSelectedKreis(List<GeraeteKreis> kreise, int index)
    {
        if (kreise.Count == 0)
        {
            return;
        }

        var boundedIndex = Math.Clamp(index, 0, kreise.Count - 1);
        for (var i = 0; i < kreise.Count; i++)
        {
            kreise[i].IsSelected = i == boundedIndex;
        }
    }

    private async Task<List<GeraeteKreis>> TryLoadFromFileAsync()
    {
        var dbPath = _veranstaltungsDbService.CurrentDbPath;
        if (string.IsNullOrWhiteSpace(dbPath))
        {
            return [];
        }

        var layoutPath = GetLayoutPath(dbPath);
        if (!File.Exists(layoutPath))
        {
            return [];
        }

        var json = await File.ReadAllTextAsync(layoutPath);
        var entries = JsonSerializer.Deserialize<List<RiegenlaufEintrag>>(json) ?? [];

        return BuildKreiseFromEntries(entries);
    }

    private static List<RiegenlaufEintrag> FlattenEntries(List<GeraeteKreis> kreise)
    {
        var entries = new List<RiegenlaufEintrag>();

        for (var k = 0; k < kreise.Count; k++)
        {
            var kreis = kreise[k];

            for (var z = 0; z < kreis.MatrixZeilen.Count; z++)
            {
                var zeile = kreis.MatrixZeilen[z];

                for (var d = 0; d < zeile.RiegenZellen.Count; d++)
                {
                    var zelle = zeile.RiegenZellen[d];
                    var disziplin = d < kreis.Disziplinen.Count ? kreis.Disziplinen[d] : string.Empty;

                    entries.Add(new RiegenlaufEintrag
                    {
                        GeraeteKreis = k + 1,
                        Durchgang = z + 1,
                        Disziplin = disziplin,
                        DisziplinIndex = d,
                        RiegenNummern = string.Join(',', zelle.RiegenNummern.Select(r => r.Nummer))
                    });
                }
            }
        }

        return entries;
    }

    private static List<GeraeteKreis> BuildKreiseFromEntries(List<RiegenlaufEintrag> entries)
    {
        if (entries.Count == 0)
        {
            return [];
        }

        var result = new List<GeraeteKreis>();

        foreach (var kreisGroup in entries.GroupBy(e => e.GeraeteKreis).OrderBy(g => g.Key))
        {
            var kreis = new GeraeteKreis
            {
                Name = $"Gerätekreis {kreisGroup.Key}",
                Disziplinen = [],
                MatrixZeilen = []
            };

            var disziplinen = kreisGroup
                .Where(e => e.Durchgang == 1)
                .OrderBy(e => e.DisziplinIndex)
                .Select(e => e.Disziplin)
                .ToList();

            kreis.Disziplinen.AddRange(disziplinen);

            foreach (var durchgangGroup in kreisGroup.GroupBy(e => e.Durchgang).OrderBy(g => g.Key))
            {
                var zeile = new RiegenlaufZeile
                {
                    Durchgang = $"Durchgang {durchgangGroup.Key}",
                    RiegenZellen = []
                };

                foreach (var entry in durchgangGroup.OrderBy(e => e.DisziplinIndex))
                {
                    var zelle = new RiegenlaufZelle();
                    var nummern = (entry.RiegenNummern ?? string.Empty)
                        .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

                    foreach (var nummer in nummern)
                    {
                        zelle.RiegenNummern.Add(new RiegenNummerItem { Nummer = nummer });
                    }

                    zeile.RiegenZellen.Add(zelle);
                }

                kreis.MatrixZeilen.Add(zeile);
            }

            result.Add(kreis);
        }

        SetSelectedKreis(result, 0);
        return result;
    }

    private static string GetLayoutPath(string dbPath)
    {
        return $"{dbPath}.riegenlauf.json";
    }
}
