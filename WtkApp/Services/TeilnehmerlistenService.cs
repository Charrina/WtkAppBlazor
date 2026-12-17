using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using WtkApp.Models;
using WtkApp.Models.Dto;
using WtkApp.Services.Data;

namespace WtkApp.Services;

public class TeilnehmerlistenService
{
    private readonly VeranstaltungsDbService _veranstaltungsDbService;
    private readonly IWebHostEnvironment _webHostEnvironment;
    private readonly VeranstaltungsService _veranstaltungsService;
    private readonly AppDataRepo _appDataRepo;

    public TeilnehmerlistenService(
        VeranstaltungsDbService veranstaltungsDbService,
        IWebHostEnvironment webHostEnvironment,
        VeranstaltungsService veranstaltungsService,
        AppDataRepo appDataRepo)
    {
        _veranstaltungsDbService = veranstaltungsDbService;
        _webHostEnvironment = webHostEnvironment;
        _veranstaltungsService = veranstaltungsService;
        _appDataRepo = appDataRepo;
    }

    public async Task<string> AlleTeilnehmer(string sortierung)
    {
        if (!_veranstaltungsDbService.IsVeranstaltungOpen)
        {
            throw new InvalidOperationException("Es ist keine Veranstaltung geladen.");
        }

        var teilnehmer = _veranstaltungsDbService.LoadTeilnehmer();

        var sorted = sortierung == "alphabetisch"
            ? teilnehmer.OrderBy(t => t.Name).ThenBy(t => t.Vorname).ToList()
            : teilnehmer.OrderBy(t => t.Startnummer).ToList();

        var vereinsnummern = sorted
            .Select(t => t.Vereinsnummer)
            .Where(v => !string.IsNullOrWhiteSpace(v))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        var vereine = await _appDataRepo.GetVereine(vereinsnummern);
        var vereinsnamen = vereine.ToDictionary(
            v => v.Vereinsnummer,
            v => v.Vereinskurzname,
            StringComparer.OrdinalIgnoreCase);

        var veranstaltung = _veranstaltungsService.CurrentVeranstaltung;
        var veranstaltungsName = string.IsNullOrWhiteSpace(veranstaltung?.Name) ? "Teilnehmerliste" : veranstaltung.Name;
        var ortDatum = veranstaltung is null
            ? string.Empty
            : $"{veranstaltung.Ort}, {veranstaltung.Datum:dd.MM.yyyy}";

        var pdfBytes = Document.Create(container =>
            {
                container.Page(page =>
                {
                    page.Size(PageSizes.A4.Portrait());
                    page.Margin(1.2f, Unit.Centimetre);
                    page.PageColor(Colors.White);

                    page.Header().Column(column =>
                    {
                        column.Item().Row(row =>
                        {
                            row.RelativeItem().Text(veranstaltungsName).FontSize(16).Bold();
                            row.RelativeItem().AlignRight().Text(ortDatum).FontSize(11);
                        });
                    });

                    page.Content().PaddingTop(0.5f, Unit.Centimetre).Table(table =>
                    {
                        table.ColumnsDefinition(columns =>
                        {
                            columns.RelativeColumn(0.8f); // Startnummer
                            columns.RelativeColumn(1.5f); // Name
                            columns.RelativeColumn(1.5f); // Vorname
                            columns.RelativeColumn(0.9f); // Jahrgang
                            columns.RelativeColumn(0.8f); // Geschlecht
                            columns.RelativeColumn(1.2f); // Wettkampfnummer
                            columns.RelativeColumn(0.6f); // Riege
                            columns.RelativeColumn(1.7f); // Verein
                        });

                        table.Header(header =>
                        {
                            header.Cell().Background(Colors.Grey.Lighten1).Border(1).Padding(4).Text("#").FontSize(9).Bold();
                            header.Cell().Background(Colors.Grey.Lighten1).Border(1).Padding(4).Text("Name").FontSize(9).Bold();
                            header.Cell().Background(Colors.Grey.Lighten1).Border(1).Padding(4).Text("Vorname").FontSize(9).Bold();
                            header.Cell().Background(Colors.Grey.Lighten1).Border(1).Padding(4).Text("Jahrg.").FontSize(9).Bold();
                            header.Cell().Background(Colors.Grey.Lighten1).Border(1).Padding(4).Text("Gesch.").FontSize(9).Bold();
                            header.Cell().Background(Colors.Grey.Lighten1).Border(1).Padding(4).Text("Wettkampf").FontSize(9).Bold();
                            header.Cell().Background(Colors.Grey.Lighten1).Border(1).Padding(4).Text("Riege").FontSize(9).Bold();
                            header.Cell().Background(Colors.Grey.Lighten1).Border(1).Padding(4).Text("Verein").FontSize(9).Bold();
                        });

                        foreach (var eintrag in sorted)
                        {
                            BodyCell(table, eintrag.Startnummer.ToString());
                            BodyCell(table, eintrag.Name);
                            BodyCell(table, eintrag.Vorname);
                            BodyCell(table, eintrag.GetJahrgang());
                            BodyCell(table, eintrag.Geschlecht);
                            BodyCell(table, eintrag.Wettkampfnummer);
                            BodyCell(table, eintrag.Riege > 0 ? eintrag.Riege.ToString() : string.Empty);
                            BodyCell(table, GetVereinsname(eintrag.Vereinsnummer, vereinsnamen));
                        }
                    });
                });
            })
            .GeneratePdf();

        return SaveFile("Teilnehmer.pdf", pdfBytes);
    }

    public async Task<string> GruppierteTeilnehmer(string gruppierung)
    {
        if (!_veranstaltungsDbService.IsVeranstaltungOpen)
        {
            throw new InvalidOperationException("Es ist keine Veranstaltung geladen.");
        }

        var teilnehmer = _veranstaltungsDbService.LoadTeilnehmer();

        var vereinsnummern = teilnehmer
            .Select(t => t.Vereinsnummer)
            .Where(v => !string.IsNullOrWhiteSpace(v))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        var vereine = await _appDataRepo.GetVereine(vereinsnummern);
        var vereinsnamen = vereine.ToDictionary(
            v => v.Vereinsnummer,
            v => v.Vereinskurzname,
            StringComparer.OrdinalIgnoreCase);

        var wettkampfNummern = teilnehmer
            .Select(t => t.Wettkampfnummer)
            .Where(w => !string.IsNullOrWhiteSpace(w))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        var definition = await _appDataRepo.GetVeranstaltungsDefinition(_veranstaltungsService?.CurrentVeranstaltung?.VeranstaltungsDefinitionId);

        var gruppen = gruppierung switch
        {
            "wettkampf" => teilnehmer
                .OrderBy(t => t.Wettkampfnummer)
                .ThenBy(t => t.Vereinsnummer)
                .ThenBy(t => t.GetJahrgang())
                .ThenBy(t => t.Name)
                .ThenBy(t => t.Vorname)
                .GroupBy(t => string.IsNullOrWhiteSpace(t.Wettkampfnummer) ? "Ohne Wettkampf" : GetWettkampfInfo(t.Wettkampfnummer, definition.Wettkaempfe))
                .ToList(),
            "verein" => teilnehmer
                .OrderBy(t => t.Vereinsnummer)
                .ThenBy(t => t.GetJahrgang())
                .ThenBy(t => t.Name)
                .ThenBy(t => t.Vorname)
                .GroupBy(t => string.IsNullOrWhiteSpace(t.Vereinsnummer) ? "Ohne Verein" : GetVereinsname(t.Vereinsnummer, vereinsnamen))
                .ToList(),
            _ => teilnehmer
                .OrderBy(t => t.Riege)
                .ThenBy(t => t.Vereinsnummer)
                .ThenBy(t => t.GetJahrgang())
                .ThenBy(t => t.Name)
                .ThenBy(t => t.Vorname)
                .GroupBy(t => t.Riege > 0 ? $"Riege {t.Riege}" : "Ohne Riege")
                .ToList()
        };

        var veranstaltung = _veranstaltungsService?.CurrentVeranstaltung;
        var veranstaltungsName = string.IsNullOrWhiteSpace(veranstaltung?.Name) ? "Teilnehmerliste" : veranstaltung.Name;
        var ortDatum = veranstaltung is null
            ? string.Empty
            : $"{veranstaltung.Ort}, {veranstaltung.Datum:dd.MM.yyyy}";
        var gruppierungLabel = gruppierung switch
        {
            "wettkampf" => "Wettkampf",
            "verein" => "Verein",
            _ => "Riege"
        };

        var pdfBytes = Document.Create(container =>
            {
                container.Page(page =>
                {
                    page.Size(PageSizes.A4.Portrait());
                    page.Margin(1.2f, Unit.Centimetre);
                    page.PageColor(Colors.White);

                    page.Header().Column(column =>
                    {
                        column.Item().Row(row =>
                        {
                            row.RelativeItem().Text(veranstaltungsName).FontSize(16).Bold();
                            row.RelativeItem().AlignRight().Text(ortDatum).FontSize(11);
                        });
                    });

                    page.Content().Column(content =>
                    {
                        foreach (var gruppe in gruppen)
                        {
                            content.Item().PaddingTop(0.35f, Unit.Centimetre).Text(gruppe.Key).FontSize(12).Bold();
                            content.Item().PaddingBottom(0.1f, Unit.Centimetre).Table(table =>
                            {
                                table.ColumnsDefinition(columns =>
                                {
                                    columns.RelativeColumn(0.8f);
                                    columns.RelativeColumn(1.5f);
                                    columns.RelativeColumn(1.5f);
                                    columns.RelativeColumn(0.9f);
                                    columns.RelativeColumn(0.8f);
                                    columns.RelativeColumn(1.2f);
                                    columns.RelativeColumn(0.6f);
                                    columns.RelativeColumn(1.7f);
                                });

                                table.Header(header =>
                                {
                                    header.Cell().Background(Colors.Grey.Lighten1).Border(1).Padding(4).Text("#").FontSize(9).Bold();
                                    header.Cell().Background(Colors.Grey.Lighten1).Border(1).Padding(4).Text("Name").FontSize(9).Bold();
                                    header.Cell().Background(Colors.Grey.Lighten1).Border(1).Padding(4).Text("Vorname").FontSize(9).Bold();
                                    header.Cell().Background(Colors.Grey.Lighten1).Border(1).Padding(4).Text("Jahrg.").FontSize(9).Bold();
                                    header.Cell().Background(Colors.Grey.Lighten1).Border(1).Padding(4).Text("Gesch.").FontSize(9).Bold();
                                    header.Cell().Background(Colors.Grey.Lighten1).Border(1).Padding(4).Text("Wettkampf").FontSize(9).Bold();
                                    header.Cell().Background(Colors.Grey.Lighten1).Border(1).Padding(4).Text("Riege").FontSize(9).Bold();
                                    header.Cell().Background(Colors.Grey.Lighten1).Border(1).Padding(4).Text("Verein").FontSize(9).Bold();
                                });

                                foreach (var eintrag in gruppe)
                                {
                                    BodyCell(table, eintrag.Startnummer.ToString());
                                    BodyCell(table, eintrag.Name);
                                    BodyCell(table, eintrag.Vorname);
                                    BodyCell(table, eintrag.GetJahrgang());
                                    BodyCell(table, eintrag.Geschlecht);
                                    BodyCell(table, eintrag.Wettkampfnummer);
                                    BodyCell(table, eintrag.Riege > 0 ? eintrag.Riege.ToString() : string.Empty);
                                    BodyCell(table, GetVereinsname(eintrag.Vereinsnummer, vereinsnamen));
                                }
                            });
                        }
                    });
                });
            })
            .GeneratePdf();

        return SaveFile("Teilnehmer.pdf", pdfBytes);
    }
    public async Task<string> Riegenkarte(bool seitenUmbruch, bool mitTabelle)
    {
        if (!_veranstaltungsDbService.IsVeranstaltungOpen)
        {
            throw new InvalidOperationException("Es ist keine Veranstaltung geladen.");
        }

        var teilnehmer = _veranstaltungsDbService.LoadTeilnehmer();

        var vereinsnummern = teilnehmer
            .Select(t => t.Vereinsnummer)
            .Where(v => !string.IsNullOrWhiteSpace(v))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        var vereine = await _appDataRepo.GetVereine(vereinsnummern);
        var vereinsnamen = vereine.ToDictionary(
            v => v.Vereinsnummer,
            v => v.Vereinskurzname,
            StringComparer.OrdinalIgnoreCase);


        var gruppen = teilnehmer
                .OrderBy(t => t.Riege)
                .ThenBy(t => t.Vereinsnummer)
                .ThenBy(t => t.GetJahrgang())
                .ThenBy(t => t.Name)
                .ThenBy(t => t.Vorname)
                .GroupBy(t => t.Riege > 0 ? $"Riege {t.Riege}" : "Ohne Riege")
                .ToList();
        var lastGruppenKey = gruppen.LastOrDefault()?.Key;

        var veranstaltung = _veranstaltungsService?.CurrentVeranstaltung;
        var veranstaltungsName = string.IsNullOrWhiteSpace(veranstaltung?.Name) ? "Teilnehmerliste" : veranstaltung.Name;
        var ortDatum = veranstaltung is null
            ? string.Empty
            : $"{veranstaltung.Ort}, {veranstaltung.Datum:dd.MM.yyyy}";

        var definition = await _appDataRepo.GetVeranstaltungsDefinition(_veranstaltungsService?.CurrentVeranstaltung?.VeranstaltungsDefinitionId);
        var allDiszis = await _appDataRepo.GetDisziplinenByIdsAsync(definition.Wettkaempfe.SelectMany(w => w.Disziplinen).Distinct().ToList());
        var diszilookup = allDiszis.ToDictionary(d => d.Id, d => d.Name);

        var pdfBytes = Document.Create(container =>
        {
            container.Page(page =>
            {
                if (mitTabelle)
                    page.Size(PageSizes.A4.Landscape());
                else
                    page.Size(PageSizes.A4.Portrait());
                page.Margin(1.2f, Unit.Centimetre);
                page.PageColor(Colors.White);

                page.Header().Column(column =>
                {
                    column.Item().Row(row =>
                    {
                        row.RelativeItem().Text(veranstaltungsName).FontSize(16).Bold();
                        row.RelativeItem().AlignRight().Text(ortDatum).FontSize(11);
                    });
                });

                page.Content().Column(content =>
                {
                    foreach (var gruppe in gruppen)
                    {

                        var wettkampfNummern = gruppe
                            .Select(t => t.Wettkampfnummer)
                            .Where(w => !string.IsNullOrWhiteSpace(w))
                            .Distinct(StringComparer.OrdinalIgnoreCase)
                            .ToList();
                        var disziplinIds = definition.Wettkaempfe.Where(w => wettkampfNummern.Contains(w.Wettkampfnummer, StringComparer.OrdinalIgnoreCase))
                            .SelectMany(w => w.Disziplinen)
                            .Distinct()
                            .ToList();

                        content.Item().PaddingTop(0.35f, Unit.Centimetre).Text(gruppe.Key).FontSize(12).Bold();
                        content.Item().PaddingBottom(0.1f, Unit.Centimetre).Table(table =>
                        {
                            table.ColumnsDefinition(columns =>
                            {
                                columns.RelativeColumn(0.5f);
                                columns.RelativeColumn(1f);
                                columns.RelativeColumn(1f);
                                if (vereinsnummern.Count > 1)
                                    columns.RelativeColumn(1.7f);
                                columns.RelativeColumn(0.65f);
                                if (mitTabelle)
                                {
                                    foreach (var disziplinId in disziplinIds)
                                        columns.RelativeColumn(1f);
                                }
                            });

                            table.Header(header =>
                            {
                                header.Cell().Background(Colors.Grey.Lighten1).Border(1).Padding(4).Text("#").FontSize(9).Bold();
                                header.Cell().Background(Colors.Grey.Lighten1).Border(1).Padding(4).Text("Name").FontSize(9).Bold();
                                header.Cell().Background(Colors.Grey.Lighten1).Border(1).Padding(4).Text("Vorname").FontSize(9).Bold();
                                if (vereinsnummern.Count > 1)
                                    header.Cell().Background(Colors.Grey.Lighten1).Border(1).Padding(4).Text("Verein").FontSize(9).Bold();
                                header.Cell().Background(Colors.Grey.Lighten1).Border(1).Padding(4).Text("Jahrg.").FontSize(9).Bold();
                                if (mitTabelle)
                                {
                                    foreach (var disziplinId in disziplinIds)
                                    {
                                        var disziplinName = diszilookup.TryGetValue(disziplinId, out var name);
                                        if (!disziplinName)
                                            name = disziplinId.ToString();

                                        header.Cell().Background(Colors.Grey.Lighten1).Border(1).Padding(4).Text(name).FontSize(9).Bold();
                                    }
                                }
                            });

                            foreach (var eintrag in gruppe)
                            {
                                BodyCell(table, eintrag.Startnummer.ToString());
                                BodyCell(table, eintrag.Name);
                                BodyCell(table, eintrag.Vorname);
                                if (vereinsnummern.Count > 1)
                                    BodyCell(table, GetVereinsname(eintrag.Vereinsnummer, vereinsnamen));
                                BodyCell(table, eintrag.GetJahrgang());
                                if (mitTabelle)
                                {
                                    foreach (var disziplinId in disziplinIds)
                                        BodyCell(table, string.Empty);
                                }
                            }
                        });
                        if (seitenUmbruch && gruppe.Key != lastGruppenKey)
                        {
                            content.Item().PageBreak();
                        }
                    }
                });
            });
        }).GeneratePdf();
        return SaveFile("Riegenliste.pdf", pdfBytes);
    }

    public async Task<string> Siegerliste(bool seitenUmbruch, bool mitTabelle, string? wettkampfnummer = null)
    {
        if (!_veranstaltungsDbService.IsVeranstaltungOpen)
        {
            throw new InvalidOperationException("Es ist keine Veranstaltung geladen.");
        }

        var definition = await _appDataRepo.GetVeranstaltungsDefinition(_veranstaltungsService?.CurrentVeranstaltung?.VeranstaltungsDefinitionId);
        var teilnehmer = _veranstaltungsDbService.LoadTeilnehmer();
        var gefilterteTeilnehmer = string.IsNullOrWhiteSpace(wettkampfnummer)
            ? teilnehmer
            : teilnehmer.Where(t => string.Equals(t.Wettkampfnummer, wettkampfnummer, StringComparison.OrdinalIgnoreCase)).ToList();

        var vereinsnummern = gefilterteTeilnehmer
            .Select(t => t.Vereinsnummer)
            .Where(v => !string.IsNullOrWhiteSpace(v))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        var vereine = await _appDataRepo.GetVereine(vereinsnummern);
        var vereinsnamen = vereine.ToDictionary(
            v => v.Vereinsnummer,
            v => v.Vereinskurzname,
            StringComparer.OrdinalIgnoreCase);


        var gruppen = gefilterteTeilnehmer
                .OrderBy(t => t.Wettkampfnummer)
                .GroupBy(t => string.IsNullOrWhiteSpace(t.Wettkampfnummer) ? "Ohne Wettkampf" : t.Wettkampfnummer)
                .ToList();
        var lastGruppenKey = gruppen.LastOrDefault()?.Key;

        var veranstaltung = _veranstaltungsService?.CurrentVeranstaltung;
        var veranstaltungsName = string.IsNullOrWhiteSpace(veranstaltung?.Name) ? "Teilnehmerliste" : veranstaltung.Name;
        var ortDatum = veranstaltung is null
            ? string.Empty
            : $"{veranstaltung.Ort}, {veranstaltung.Datum:dd.MM.yyyy}";

        var allDiszis = await _appDataRepo.GetDisziplinenByIdsAsync(definition.Wettkaempfe.SelectMany(w => w.Disziplinen).Distinct().ToList());
        var diszilookup = allDiszis.ToDictionary(d => d.Id, d => d.Name);

        var pdfBytes = Document.Create(container =>
        {
            container.Page(page =>
            {
                if (mitTabelle)
                    page.Size(PageSizes.A4.Landscape());
                else
                    page.Size(PageSizes.A4.Portrait());
                page.Margin(1.2f, Unit.Centimetre);
                page.PageColor(Colors.White);

                page.Header().Column(column =>
                {
                    column.Item().Row(row =>
                    {
                        row.RelativeItem().Text(veranstaltungsName).FontSize(16).Bold();
                        row.RelativeItem().AlignRight().Text(ortDatum).FontSize(11);
                    });
                });

                page.Content().Column(async content =>
                {
                    foreach (var gruppe in gruppen)
                    {

                        var disziplinIds = definition.Wettkaempfe.First(w => w.Wettkampfnummer == gruppe.Key)
                            .Disziplinen;
                        var ergebnisse = _veranstaltungsDbService.GetErgebnisseByTeilnehmerIdsAsync(gruppe.Select(t => t.PersonID).ToList())
                                    .Result
                                    .GroupBy(e => e.PersonId);
                        var ergebnisTable = new List<ErgebnisTableDto>();
                        foreach (var teilnehmer in gruppe)
                        {
                            var ergebnis = ergebnisse.FirstOrDefault(e => e.Key == teilnehmer.PersonID);
                            var ergebnisDto = new ErgebnisTableDto
                            {
                                Name = teilnehmer.Name,
                                Vorname = teilnehmer.Vorname,
                                Verein = GetVereinsname(teilnehmer.Vereinsnummer, vereinsnamen),
                                IstAK = teilnehmer.IstAK,
                                Jahrgang = teilnehmer.GetJahrgang()
                            };
                            ergebnisDto.SetErgebnisse(ergebnis?.ToList() ?? []);
                            ergebnisTable.Add(ergebnisDto);
                        }
                        ergebnisTable = ergebnisTable
                            .OrderBy(e => e.IstAK)
                            .ThenByDescending(e => e.Gesamtpunkte)
                            .ToList();

                        content.Item()
                                .PaddingTop(0.35f, Unit.Centimetre)
                                .Text(GetWettkampfInfo(gruppe.Key, definition.Wettkaempfe))
                                .FontSize(12)
                                .Bold();
                        content.Item().PaddingBottom(0.1f, Unit.Centimetre).Table(table =>
                        {
                            table.ColumnsDefinition(columns =>
                            {
                                columns.RelativeColumn(0.5f);
                                columns.RelativeColumn(1f);
                                columns.RelativeColumn(1f);
                                if (vereinsnummern.Count > 1)
                                    columns.RelativeColumn(1.7f);
                                columns.RelativeColumn(0.65f);
                                if (mitTabelle)
                                {
                                    foreach (var disziplinId in disziplinIds)
                                        columns.RelativeColumn(1f);
                                }
                                //gesamtpunkte
                                columns.RelativeColumn(1f);
                            });

                            table.Header(header =>
                            {
                                header.Cell().Background(Colors.Grey.Lighten1).Border(1).Padding(4).Text("Platz").FontSize(9).Bold();
                                header.Cell().Background(Colors.Grey.Lighten1).Border(1).Padding(4).Text("Name").FontSize(9).Bold();
                                header.Cell().Background(Colors.Grey.Lighten1).Border(1).Padding(4).Text("Vorname").FontSize(9).Bold();
                                if (vereinsnummern.Count > 1)
                                    header.Cell().Background(Colors.Grey.Lighten1).Border(1).Padding(4).Text("Verein").FontSize(9).Bold();
                                header.Cell().Background(Colors.Grey.Lighten1).Border(1).Padding(4).Text("Jahrg.").FontSize(9).Bold();
                                if (mitTabelle)
                                {
                                    foreach (var disziplinId in disziplinIds)
                                    {
                                        var disziplinName = diszilookup.TryGetValue(disziplinId, out var name);
                                        if (!disziplinName)
                                            name = disziplinId.ToString();

                                        header.Cell().Background(Colors.Grey.Lighten1).Border(1).Padding(4).Text(name).FontSize(9).Bold();
                                    }
                                }
                                header.Cell().Background(Colors.Grey.Lighten1).Border(1).Padding(4).Text("Gesamt").FontSize(9).Bold();
                            });

                            foreach(var current in ergebnisTable)
                            {
                                var place = current.IstAK
                                    ? "AK"
                                    : (ergebnisTable.Count(p => !p.IstAK && p.Gesamtpunkte > current.Gesamtpunkte) + 1).ToString();
                                BodyCell(table, place);
                                BodyCell(table, current.Name);
                                BodyCell(table, current.Vorname);
                                if (vereinsnummern.Count > 1)
                                    BodyCell(table, current.Verein);
                                BodyCell(table, current.Jahrgang);
                                if (mitTabelle)
                                {
                                    foreach (var disziplinId in disziplinIds)
                                        BodyCell(table, current.GetErgebnis(diszilookup[disziplinId]));
                                }
                                BodyCell(table, current.GetGesamtString());
                            }
                        });
                        if (seitenUmbruch && gruppe.Key != lastGruppenKey)
                        {
                            content.Item().PageBreak();
                        }
                    }
                });
            });
        }).GeneratePdf();
        return SaveFile("Siegerliste.pdf", pdfBytes);
    }

    public async Task<string> SiegerlisteMannschaft(bool seitenUmbruch, bool mitTabelle, string? wettkampfnummer = null)
    {
        if (!_veranstaltungsDbService.IsVeranstaltungOpen)
        {
            throw new InvalidOperationException("Es ist keine Veranstaltung geladen.");
        }

        var definition = await _appDataRepo.GetVeranstaltungsDefinition(_veranstaltungsService?.CurrentVeranstaltung?.VeranstaltungsDefinitionId);
        var mannschaftswettkaempfe = definition.Wettkaempfe
            .Where(w => w.TeamStärke > 0)
            .Where(w => string.IsNullOrWhiteSpace(wettkampfnummer) ||
                        string.Equals(w.Wettkampfnummer, wettkampfnummer, StringComparison.OrdinalIgnoreCase))
            .OrderBy(w => w.Wettkampfnummer, StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (mannschaftswettkaempfe.Count == 0)
        {
            throw new InvalidOperationException("Für den ausgewählten Wettkampf ist keine Mannschaftswertung eingerichtet.");
        }

        var wettkampfnummern = mannschaftswettkaempfe
            .Select(w => w.Wettkampfnummer)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var teilnehmer = _veranstaltungsDbService.LoadTeilnehmer()
            .Where(t => wettkampfnummern.Contains(t.Wettkampfnummer))
            .Where(t => t.Teamnummer > 0 && !t.IstAK && !t.Fehlt)
            .ToList();

        var vereinsnummern = teilnehmer
            .Select(t => t.Vereinsnummer)
            .Where(v => !string.IsNullOrWhiteSpace(v))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        var vereine = await _appDataRepo.GetVereine(vereinsnummern);
        var vereinsnamen = vereine.ToDictionary(
            v => v.Vereinsnummer,
            v => v.Vereinskurzname,
            StringComparer.OrdinalIgnoreCase);

        var ergebnisse = await _veranstaltungsDbService.GetErgebnisseByTeilnehmerIdsAsync(
            teilnehmer.Select(t => t.PersonID).ToList());
        var ergebnisseNachTeilnehmer = ergebnisse
            .GroupBy(e => e.PersonId)
            .ToDictionary(
                g => g.Key,
                g => g.GroupBy(e => e.Disziplin, StringComparer.OrdinalIgnoreCase)
                    .ToDictionary(
                        disziplin => disziplin.Key,
                        disziplin => disziplin.Sum(e => Math.Round(e.Wert, 3, MidpointRounding.ToZero)),
                        StringComparer.OrdinalIgnoreCase));

        var disziplinIds = mannschaftswettkaempfe
            .SelectMany(w => w.Disziplinen)
            .Distinct()
            .ToList();
        var disziplinen = await _appDataRepo.GetDisziplinenByIdsAsync(disziplinIds);
        var disziplinNamen = disziplinen.ToDictionary(d => d.Id, d => d.Name ?? d.Id.ToString());

        var wettkampfErgebnisse = new List<(Wettkampf Wettkampf, List<MannschaftsErgebnis> Mannschaften)>();
        foreach (var wettkampf in mannschaftswettkaempfe)
        {
            var disziplinNamenDesWettkampfs = wettkampf.Disziplinen
                .Select(id => disziplinNamen.TryGetValue(id, out var name) ? name : id.ToString())
                .ToList();
            var takeCount = wettkampf.TeamStärke > 0 ? wettkampf.TeamStärke : int.MaxValue;

            var mannschaften = teilnehmer
                .Where(t => string.Equals(t.Wettkampfnummer, wettkampf.Wettkampfnummer, StringComparison.OrdinalIgnoreCase))
                .GroupBy(t => new { t.Vereinsnummer, t.Teamnummer })
                .Select(team =>
                {
                    var teamMitglieder = team
                        .Select(t =>
                        {
                            var punkte = ergebnisseNachTeilnehmer.TryGetValue(t.PersonID, out var personErgebnisse)
                                ? personErgebnisse
                                : new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase);
                            var gesamtpunkte = disziplinNamenDesWettkampfs.Sum(name => punkte.TryGetValue(name, out var wert) ? wert : 0m);
                            return new MannschaftsTeilnehmer(
                                t,
                                punkte,
                                gesamtpunkte);
                        })
                        .OrderBy(m => m.Teilnehmer.Name, StringComparer.OrdinalIgnoreCase)
                        .ThenBy(m => m.Teilnehmer.Vorname, StringComparer.OrdinalIgnoreCase)
                        .ToList();

                    var mannschaftsDisziplinen = disziplinNamenDesWettkampfs.ToDictionary(
                        name => name,
                        name => teamMitglieder
                            .Select(m => m.Punkte.TryGetValue(name, out var wert) ? wert : 0m)
                            .OrderByDescending(wert => wert)
                            .Take(takeCount)
                            .Sum(),
                        StringComparer.OrdinalIgnoreCase);

                    var gewerteteTeilnehmerProDisziplin = disziplinNamenDesWettkampfs.ToDictionary(
                        name => name,
                        name => teamMitglieder
                            .OrderByDescending(m => m.Punkte.TryGetValue(name, out var wert) ? wert : 0m)
                            .Take(takeCount)
                            .Select(m => m.Teilnehmer.PersonID)
                            .ToHashSet(StringComparer.OrdinalIgnoreCase),
                        StringComparer.OrdinalIgnoreCase);

                    return new MannschaftsErgebnis(
                        team.Key.Teamnummer,
                        GetVereinsname(team.Key.Vereinsnummer, vereinsnamen),
                        teamMitglieder,
                        mannschaftsDisziplinen,
                        mannschaftsDisziplinen.Values.Sum(),
                        gewerteteTeilnehmerProDisziplin);
                })
                .OrderByDescending(m => m.Gesamtpunkte)
                .ThenBy(m => m.Verein, StringComparer.OrdinalIgnoreCase)
                .ThenBy(m => m.Teamnummer)
                .ToList();

            wettkampfErgebnisse.Add((wettkampf, mannschaften));
        }

        var veranstaltung = _veranstaltungsService?.CurrentVeranstaltung;
        var veranstaltungsName = string.IsNullOrWhiteSpace(veranstaltung?.Name) ? "Mannschafts-Siegerliste" : veranstaltung.Name;
        var ortDatum = veranstaltung is null
            ? string.Empty
            : $"{veranstaltung.Ort}, {veranstaltung.Datum:dd.MM.yyyy}";

        var pdfBytes = Document.Create(container =>
        {
            container.Page(page =>
            {
                if (mitTabelle)
                    page.Size(PageSizes.A4.Landscape());
                else
                    page.Size(PageSizes.A4.Portrait());
                page.Margin(1.2f, Unit.Centimetre);
                page.PageColor(Colors.White);

                page.Header().Column(column =>
                {
                    column.Item().Row(row =>
                    {
                        row.RelativeItem().Text(veranstaltungsName).FontSize(16).Bold();
                        row.RelativeItem().AlignRight().Text(ortDatum).FontSize(11);
                    });
                });

                page.Content().Column(content =>
                {
                    for (var index = 0; index < wettkampfErgebnisse.Count; index++)
                    {
                        var (wettkampf, mannschaften) = wettkampfErgebnisse[index];
                        content.Item()
                            .PaddingTop(0.35f, Unit.Centimetre)
                            .Text(GetWettkampfInfo(wettkampf.Wettkampfnummer, definition.Wettkaempfe))
                            .FontSize(12)
                            .Bold();

                        if (mannschaften.Count == 0)
                        {
                            content.Item().Text("Keine Mannschaften mit gültiger Mannschaftsnummer vorhanden.").FontSize(9);
                        }
                        else
                        {
                            foreach (var mannschaft in mannschaften)
                            {
                                var platz = (mannschaften.Count(m => m.Gesamtpunkte > mannschaft.Gesamtpunkte) + 1).ToString();
                                content.Item()
                                    .PaddingTop(0.35f, Unit.Centimetre)
                                    .Text($"{platz}. Platz: {mannschaft.Verein} – Mannschaft {mannschaft.Teamnummer}")
                                    .FontSize(10)
                                    .Bold();

                                content.Item().PaddingBottom(0.1f, Unit.Centimetre).Table(table =>
                                {
                                    table.ColumnsDefinition(columns =>
                                    {
                                        columns.RelativeColumn(2f);
                                        if (mitTabelle)
                                        {
                                            foreach (var _ in wettkampf.Disziplinen)
                                                columns.RelativeColumn(1f);
                                        }
                                        columns.RelativeColumn(1f);
                                    });

                                    table.Header(header =>
                                    {
                                        header.Cell().Background(Colors.Grey.Lighten1).Border(1).Padding(4).Text("Teilnehmer").FontSize(9).Bold();
                                        if (mitTabelle)
                                        {
                                            foreach (var disziplinId in wettkampf.Disziplinen)
                                            {
                                                var name = disziplinNamen.TryGetValue(disziplinId, out var disziplinName)
                                                    ? disziplinName
                                                    : disziplinId.ToString();
                                                header.Cell().Background(Colors.Grey.Lighten1).Border(1).Padding(4).Text(name).FontSize(9).Bold();
                                            }
                                        }
                                        header.Cell().Background(Colors.Grey.Lighten1).Border(1).Padding(4).Text("Gesamt").FontSize(9).Bold();
                                    });

                                    foreach (var mitglied in mannschaft.Mitglieder)
                                    {
                                        var teilnehmerName = string.IsNullOrWhiteSpace(mitglied.Teilnehmer.Vorname)
                                            ? mitglied.Teilnehmer.Name
                                            : $"{mitglied.Teilnehmer.Vorname} {mitglied.Teilnehmer.Name}";
                                        BodyCell(table, teilnehmerName);

                                        if (mitTabelle)
                                        {
                                            foreach (var disziplinId in wettkampf.Disziplinen)
                                            {
                                                var name = disziplinNamen.TryGetValue(disziplinId, out var disziplinName)
                                                    ? disziplinName
                                                    : disziplinId.ToString();

                                                var isGewertet = mannschaft.GewerteteTeilnehmerProDisziplin.TryGetValue(name, out var gewertete)
                                                    && gewertete.Contains(mitglied.Teilnehmer.PersonID);

                                                var wertText = mitglied.Punkte.TryGetValue(name, out var wert)
                                                    ? wert.ToString("00.00", System.Globalization.CultureInfo.InvariantCulture)
                                                    : "00.00";

                                                BodyCell(table, wertText, strikethrough: !isGewertet);
                                            }
                                        }

                                        BodyCell(table, mitglied.Gesamtpunkte.ToString("00.00", System.Globalization.CultureInfo.InvariantCulture));
                                    }

                                    BoldBodyCell(table, "Mannschaft");
                                    if (mitTabelle)
                                    {
                                        foreach (var disziplinId in wettkampf.Disziplinen)
                                        {
                                            var name = disziplinNamen.TryGetValue(disziplinId, out var disziplinName)
                                                ? disziplinName
                                                : disziplinId.ToString();
                                            BoldBodyCell(table, mannschaft.Disziplinen.TryGetValue(name, out var wert)
                                                ? wert.ToString("00.00", System.Globalization.CultureInfo.InvariantCulture)
                                                : "00.00");
                                        }
                                    }
                                    BoldBodyCell(table, mannschaft.Gesamtpunkte.ToString("00.00", System.Globalization.CultureInfo.InvariantCulture));
                                });
                            }
                        }

                        if (seitenUmbruch && index < wettkampfErgebnisse.Count - 1)
                        {
                            content.Item().PageBreak();
                        }
                    }
                });
            });
        }).GeneratePdf();

        return SaveFile("Mannschafts-Siegerliste.pdf", pdfBytes);
    }

    private sealed record MannschaftsTeilnehmer(
        Teilnehmer Teilnehmer,
        Dictionary<string, decimal> Punkte,
        decimal Gesamtpunkte);

    private sealed record MannschaftsErgebnis(
        int Teamnummer,
        string Verein,
        List<MannschaftsTeilnehmer> Mitglieder,
        Dictionary<string, decimal> Disziplinen,
        decimal Gesamtpunkte,
        Dictionary<string, HashSet<string>> GewerteteTeilnehmerProDisziplin);

    private string GetWettkampfInfo(string wettkampfnummer, List<Wettkampf> wettkaempfe)
    {
        if (string.IsNullOrWhiteSpace(wettkampfnummer))
        {
            return string.Empty;
        }

        var wettkampf = wettkaempfe.FirstOrDefault(w => string.Equals(w.Wettkampfnummer, wettkampfnummer, StringComparison.OrdinalIgnoreCase));
        if (wettkampf is null)
        {
            return wettkampfnummer;
        }

        return $"{wettkampf.Wettkampfnummer} / {(wettkampf.Männlich ? "m" : "w")} / {wettkampf.Altersklasse?.Jahrgänge}";
    }

    private static string GetVereinsname(string vereinsnummer, Dictionary<string, string> vereinsnamen)
    {
        if (string.IsNullOrWhiteSpace(vereinsnummer))
        {
            return string.Empty;
        }

        if (vereinsnamen.TryGetValue(vereinsnummer, out var name) && !string.IsNullOrWhiteSpace(name))
        {
            return name;
        }

        return vereinsnummer;
    }

    private static void BodyCell(TableDescriptor table, string text, bool strikethrough = false)
    {
        var textDescriptor = table.Cell()
            .Border(1)
            .Padding(3)
            .Text(text)
            .FontSize(8);

        if (strikethrough)
        {
            textDescriptor.Strikethrough();
        }
    }

    private static void BoldBodyCell(TableDescriptor table, string text)
    {
        table.Cell()
            .Background(Colors.Grey.Lighten2)
            .Border(1)
            .Padding(3)
            .Text(text)
            .FontSize(8)
            .Bold();
    }

    private string SaveFile(string filename, byte[] pdfBytes)
    {
        var pdfDir = Path.Combine(_webHostEnvironment.WebRootPath, "pdf");
        Directory.CreateDirectory(pdfDir);

        var filePath = Path.Combine(pdfDir, filename);
        File.WriteAllBytes(filePath, pdfBytes);

        return $"/pdf/{filename}";
    }
}
