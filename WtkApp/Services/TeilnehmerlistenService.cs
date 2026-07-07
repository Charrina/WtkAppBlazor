using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using WtkApp.Models;
using WtkApp.Services.Data;

namespace WtkApp.Services;

public class TeilnehmerlistenService
{
    private readonly VeranstaltungsDbService _veranstaltungsDbService;
    private readonly IWebHostEnvironment _webHostEnvironment;
    private readonly VeranstaltungsService _veranstaltungsService;
    private readonly AppDataRepo _appDataRepo;

    static TeilnehmerlistenService()
    {
        QuestPDF.Settings.License = LicenseType.Community;
    }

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

        var pdfDir = Path.Combine(_webHostEnvironment.WebRootPath, "pdf");
        Directory.CreateDirectory(pdfDir);

        const string filename = "teilnehmer.pdf";
        var filePath = Path.Combine(pdfDir, filename);
        File.WriteAllBytes(filePath, pdfBytes);

        return $"/pdf/{filename}";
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

    private static void BodyCell(TableDescriptor table, string text)
    {
        table.Cell()
            .Border(1)
            .Padding(3)
            .Text(text)
            .FontSize(8);
    }
}
