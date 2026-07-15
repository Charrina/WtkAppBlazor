using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using Net.Codecrete.QrCodeGenerator;
using WtkApp.Models;

namespace WtkApp.Services;

public class PrintPdfService
{
    private const float CardWidthMm = 63f;
    private const float CardHeightMm = 88f;

    private readonly IWebHostEnvironment _webHostEnvironment;

    public PrintPdfService(IWebHostEnvironment webHostEnvironment)
    {
        _webHostEnvironment = webHostEnvironment;
    }

    public string PrintUser(IEnumerable<Benutzer> benutzerListe)
    {
        var pdfBytes = GenerateUserPdf(benutzerListe);
        var pdfDir = Path.Combine(_webHostEnvironment.WebRootPath, "pdf");
        Directory.CreateDirectory(pdfDir);

        var filePath = Path.Combine(pdfDir, "user.pdf");
        File.WriteAllBytes(filePath, pdfBytes);

        return "/pdf/user.pdf";
    }

    private static byte[] GenerateUserPdf(IEnumerable<Benutzer> benutzerListe)
    {
        var liste = benutzerListe.ToList();

        return Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(5, Unit.Millimetre);
                page.PageColor(Colors.White);
                page.DefaultTextStyle(t => t.FontSize(11));

                page.Content().Table(table =>
                {
                    table.ColumnsDefinition(columns =>
                    {
                        columns.RelativeColumn();
                        columns.RelativeColumn();
                        columns.RelativeColumn();
                    });

                    foreach (var benutzer in liste)
                    {
                        var qrText = benutzer.Benutzername;
                        var qrSvg = GenerateQrCodeSvg(qrText);

                        table.Cell().AlignCenter().Element(cardContainer =>
                        {
                            cardContainer
                                .Width(CardWidthMm, Unit.Millimetre)
                                .Height(CardHeightMm, Unit.Millimetre)
                                .Padding(5)
                                .Border(0.8f)
                                .BorderColor(Colors.Grey.Lighten1)
                                .CornerRadius(6)
                                .Column(card =>
                                {
                                    card.Item().AlignCenter().Text(benutzer.Benutzername).FontSize(13).Bold();

                                    card.Item().ExtendVertical().AlignCenter().AlignMiddle().Element(qrContainer =>
                                    {
                                        if (!string.IsNullOrWhiteSpace(qrSvg))
                                        {
                                            qrContainer.Width(42, Unit.Millimetre).Height(42, Unit.Millimetre).Svg(qrSvg);
                                        }
                                        else
                                        {
                                            qrContainer.Text("QR Code nicht verfugbar").FontSize(9).FontColor(Colors.Grey.Darken1);
                                        }
                                    });
                                });
                        });
                    }
                });
            });
        }).GeneratePdf();
    }

    private static string GenerateQrCodeSvg(string content)
    {
        if (string.IsNullOrWhiteSpace(content))
        {
            return string.Empty;
        }

        var qrCode = QrCode.EncodeText(content, QrCode.Ecc.Medium);
        return qrCode.ToSvgString(4);
    }
}
