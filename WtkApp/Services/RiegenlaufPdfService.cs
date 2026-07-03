using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using WtkApp.Models.Dto;

namespace WtkApp.Services;

public class RiegenlaufPdfService
{
    private readonly IWebHostEnvironment _webHostEnvironment;

    static RiegenlaufPdfService()
    {
        QuestPDF.Settings.License = LicenseType.Community;
    }

    public RiegenlaufPdfService(IWebHostEnvironment webHostEnvironment)
    {
        _webHostEnvironment = webHostEnvironment;
    }

    public string SaveAndGetPdfUrl(List<GeraeteKreis> geraeteKreise)
    {
        var pdfBytes = GeneratePdf(geraeteKreise);
        var pdfDir = Path.Combine(_webHostEnvironment.WebRootPath, "pdf");
        Directory.CreateDirectory(pdfDir);
        
        var filename = $"riegenlauf.pdf";
        var filePath = Path.Combine(pdfDir, filename);
        File.WriteAllBytes(filePath, pdfBytes);
        
        return $"/pdf/{filename}";
    }

    private byte[] GeneratePdf(List<GeraeteKreis> geraeteKreise)
    {
        return Document.Create(container =>
            {
                container.Page(page =>
                {
                    page.Size(PageSizes.A4.Landscape());
                    page.Margin(1.5f, Unit.Centimetre);
                    page.PageColor(Colors.White);

                    page.Content().Column(column =>
                    {
                        for (var index = 0; index < geraeteKreise.Count; index++)
                        {
                            var kreis = geraeteKreise[index];

                            if (index > 0)
                                column.Item().PageBreak();

                            var titel = geraeteKreise.Count == 1 ? "Riegenlauf" : kreis.Name;
                            column.Item().Text(titel).FontSize(16).Bold();
                            column.Item().PaddingTop(0.5f, Unit.Centimetre);
                            column.Item().Table(table =>
                            {
                                table.ColumnsDefinition(columns =>
                                {
                                    columns.RelativeColumn(1.2f); // Durchgang-Spalte etwas breiter
                                    for (var i = 0; i < kreis.Disziplinen.Count; i++)
                                    {
                                        columns.RelativeColumn();
                                    }
                                });

                                // Header
                                table.Header(header =>
                                {
                                    header.Cell().Background(Colors.Grey.Lighten1).Padding(4)
                                        .Text("Durchgang").FontSize(9).Bold();
                                    foreach (var disziplin in kreis.Disziplinen)
                                    {
                                        header.Cell().Background(Colors.Grey.Lighten1).Padding(4)
                                            .Text(disziplin).FontSize(9).Bold().AlignCenter();
                                    }
                                });

                                // Zeilen
                                foreach (var zeile in kreis.MatrixZeilen)
                                {
                                    // Durchgang
                                    table.Cell().Border(1).Padding(4)
                                        .Text(zeile.Durchgang).FontSize(8);

                                    // Riegen-Zellen
                                    foreach (var zelle in zeile.RiegenZellen)
                                    {
                                        var nummern = string.Join(", ", zelle.RiegenNummern.Select(r => r.Nummer));
                                        table.Cell().Border(1).Padding(4)
                                            .Text(nummern).FontSize(8).AlignCenter();
                                    }
                                }
                            });
                        }
                    });
                });
            })
            .GeneratePdf();
    }
}
