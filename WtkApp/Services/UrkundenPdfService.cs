using System.Globalization;
using System.Buffers.Binary;
using System.Security;
using System.Text;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using WtkApp.Models;
using WtkApp.Services.Data;

namespace WtkApp.Services;

public class UrkundenPdfService
{
    private const float CanvasWidth = 794;
    private const float CanvasHeight = 1123;
    private const string LastSelectedTemplateMetaDataKey = "LastSelectedUrkundenTemplateId";
    private const string UrkundenBackgroundImageMetaDataKey = "UrkundenTemplateBackgroundImage";
    private readonly IWebHostEnvironment _webHostEnvironment;
    private readonly TextVariablenService _textVariablenService;
    private readonly AppDataRepo _appDataRepo;
    private readonly VeranstaltungsDbService _veranstaltungsDbService;

    public UrkundenPdfService(
        IWebHostEnvironment webHostEnvironment,
        TextVariablenService textVariablenService,
        AppDataRepo appDataRepo,
        VeranstaltungsDbService veranstaltungsDbService)
    {
        _webHostEnvironment = webHostEnvironment;
        _textVariablenService = textVariablenService;
        _appDataRepo = appDataRepo;
        _veranstaltungsDbService = veranstaltungsDbService;
    }

    public async Task<UrkundenPdfResult> CreatePdfAsync(
        IReadOnlyCollection<Teilnehmer> teilnehmer,
        bool includeBackgroundImage,
        bool ignoreZeroPointParticipants)
    {
        if (teilnehmer.Count == 0)
        {
            throw new ArgumentException("Es gibt keine Teilnehmer für die Urkunde.", nameof(teilnehmer));
        }

        var template = await GetSelectedTemplateAsync();
        var veranstaltungsMetadaten = _veranstaltungsDbService.IsVeranstaltungOpen
            ? _veranstaltungsDbService.LoadVeranstaltungMetadaten()
            : new Dictionary<string, string>();
        var backgroundImagePath = includeBackgroundImage
            ? await _appDataRepo.GetMetaDataValueAsync(UrkundenBackgroundImageMetaDataKey)
            : null;
        var backgroundImage = LoadImage(backgroundImagePath);
        var fieldImages = template.Felder
            .Where(field => field.Typ == "Bildfeld" && !string.IsNullOrWhiteSpace(field.Pfad))
            .ToDictionary(field => field.Id, field => LoadImage(field.Pfad)!);
        var rankings = await GetParticipantRankingsAsync(teilnehmer);
        var participants = teilnehmer
            .Where(person => !ignoreZeroPointParticipants || rankings[person.PersonID].Total != 0m)
            .OrderBy(person => person.IstAK)
            .ThenByDescending(person => rankings[person.PersonID].Total)
            .ThenBy(person => person.Startnummer)
            .ToList();

        if (participants.Count == 0)
        {
            throw new InvalidOperationException("Alle ausgewählten Teilnehmer haben 0 Punkte und wurden ignoriert.");
        }

        var pdfBytes = Document.Create(document =>
        {
            foreach (var person in participants)
            {
                document.Page(page =>
                {
                    page.Size(PageSizes.A4);
                    page.Margin(0);
                    page.PageColor(Colors.White);
                    page.Content().Svg(CreatePageSvg(
                        person,
                        template,
                        backgroundImage,
                        fieldImages,
                        veranstaltungsMetadaten,
                        rankings[person.PersonID]));
                });
            }
        }).GeneratePdf();

        var pdfDirectory = Path.Combine(_webHostEnvironment.WebRootPath, "pdf");
        Directory.CreateDirectory(pdfDirectory);

        var fileName = $"urkunden-{Guid.NewGuid():N}.pdf";
        File.WriteAllBytes(Path.Combine(pdfDirectory, fileName), pdfBytes);
        return new UrkundenPdfResult($"/pdf/{fileName}", participants.Count);
    }

    private async Task<UrkundenTemplate> GetSelectedTemplateAsync()
    {
        var templates = await _appDataRepo.GetUrkundenTemplatesAsync();
        var savedTemplateId = await _appDataRepo.GetMetaDataValueAsync(LastSelectedTemplateMetaDataKey);
        var selectedTemplate = Guid.TryParse(savedTemplateId, out var templateId)
            ? templates.FirstOrDefault(template => template.Id == templateId)
            : null;

        return selectedTemplate
            ?? templates.FirstOrDefault()
            ?? throw new InvalidOperationException(
                "Es ist keine Urkundenvorlage vorhanden. Lege zuerst unter „Urkunden Template“ eine Vorlage an.");
    }

    private async Task<Dictionary<string, ParticipantRanking>> GetParticipantRankingsAsync(
        IReadOnlyCollection<Teilnehmer> selectedParticipants)
    {
        if (!_veranstaltungsDbService.IsVeranstaltungOpen)
        {
            throw new InvalidOperationException("Es ist keine Veranstaltung geöffnet.");
        }

        var selectedCompetitionNumbers = selectedParticipants
            .Select(person => person.Wettkampfnummer)
            .ToHashSet(StringComparer.Ordinal);
        var competitionParticipants = _veranstaltungsDbService.LoadTeilnehmer()
            .Where(person => selectedCompetitionNumbers.Contains(person.Wettkampfnummer))
            .ToList();
        var personIds = competitionParticipants
            .Select(person => person.PersonID)
            .Where(personId => !string.IsNullOrWhiteSpace(personId))
            .Distinct(StringComparer.Ordinal)
            .ToList();
        var results = await _veranstaltungsDbService.GetErgebnisseByTeilnehmerIdsAsync(personIds);
        var totalsByPerson = results
            .GroupBy(result => result.PersonId, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.Sum(result => result.Wert), StringComparer.Ordinal);
        var orderedStandings = competitionParticipants
            .Select(person => new
            {
                person.PersonID,
                person.IstAK,
                Total = totalsByPerson.GetValueOrDefault(person.PersonID, 0m)
            })
            .OrderBy(standing => standing.IstAK)
            .ThenByDescending(standing => standing.Total)
            .ThenBy(standing => standing.PersonID, StringComparer.Ordinal)
            .ToList();

        var rankings = new Dictionary<string, ParticipantRanking>(StringComparer.Ordinal);
        var previousTotal = decimal.MinValue;
        var previousPlace = 0;
        for (var index = 0; index < orderedStandings.Count; index++)
        {
            var standing = orderedStandings[index];
            if (standing.IstAK)
            {
                rankings[standing.PersonID] = new ParticipantRanking(standing.Total, "AK");
                continue;
            }

            var place = standing.Total == previousTotal ? previousPlace : index + 1;
            rankings[standing.PersonID] = new ParticipantRanking(standing.Total, place.ToString(CultureInfo.InvariantCulture));
            previousTotal = standing.Total;
            previousPlace = place;
        }

        return rankings;
    }

    private string CreatePageSvg(
        Teilnehmer person,
        UrkundenTemplate template,
        LoadedImage? backgroundImage,
        IReadOnlyDictionary<Guid, LoadedImage> fieldImages,
        IReadOnlyDictionary<string, string> veranstaltungsMetadaten,
        ParticipantRanking ranking)
    {
        var svg = new StringBuilder();
        svg.Append(CultureInfo.InvariantCulture,
            $"""<svg xmlns="http://www.w3.org/2000/svg" xmlns:xlink="http://www.w3.org/1999/xlink" width="{CanvasWidth}" height="{CanvasHeight}" viewBox="0 0 {CanvasWidth} {CanvasHeight}">""");

        if (backgroundImage is not null)
        {
            svg.Append(CultureInfo.InvariantCulture,
                $"""<image x="0" y="0" width="{CanvasWidth}" height="{CanvasHeight}" href="data:{backgroundImage.ContentType};base64,{backgroundImage.Base64}" preserveAspectRatio="none"/>""");
        }

        foreach (var field in template.Felder)
        {
            var x = Math.Clamp(field.X, 0, (int)CanvasWidth);
            var y = Math.Clamp(field.Y, 0, (int)CanvasHeight);
            var rotation = field.Rotation.ToString(CultureInfo.InvariantCulture);

            if (field.Typ == "Bildfeld")
            {
                if (fieldImages.TryGetValue(field.Id, out var image))
                {
                    var scale = Math.Max(0.1, field.Skalierung).ToString(CultureInfo.InvariantCulture);
                    svg.Append(CultureInfo.InvariantCulture,
                        $"""<image x="0" y="0" width="{image.Width}" height="{image.Height}" href="data:{image.ContentType};base64,{image.Base64}" xlink:href="data:{image.ContentType};base64,{image.Base64}" transform="translate({x} {y}) rotate({rotation}) scale({scale})"/>""");
                }

                continue;
            }

            var text = _textVariablenService.ErsetzeTextVariablen(
                field.Text,
                veranstaltungsMetadaten,
                person,
                ranking.Total,
                ranking.Place);
            var fontSize = Math.Max(1, field.TextGroesse);
            var font = SanitizeFont(field.Font);

            svg.Append(CultureInfo.InvariantCulture,
                $"""<text x="{x}" y="{y + fontSize}" font-family="{Escape(font)}" font-size="{fontSize}" fill="#111" transform="rotate({rotation} {x} {y})">""");

            var lines = text.Split('\n');
            for (var lineIndex = 0; lineIndex < lines.Length; lineIndex++)
            {
                var dy = lineIndex == 0 ? 0 : fontSize * 1.2;
                svg.Append(CultureInfo.InvariantCulture,
                    $"""<tspan x="{x}" dy="{dy.ToString(CultureInfo.InvariantCulture)}">{Escape(lines[lineIndex])}</tspan>""");
            }

            svg.Append("</text>");
        }

        svg.Append("</svg>");
        return svg.ToString();
    }

    private LoadedImage? LoadImage(string? imagePath)
    {
        if (string.IsNullOrWhiteSpace(imagePath))
        {
            return null;
        }

        var webRoot = Path.GetFullPath(_webHostEnvironment.WebRootPath);
        var relativePath = Uri.UnescapeDataString(imagePath.TrimStart('/').Replace('/', Path.DirectorySeparatorChar));
        var fullPath = Path.GetFullPath(Path.Combine(webRoot, relativePath));
        if (!fullPath.StartsWith(webRoot + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("Der Bildpfad der Urkundenvorlage ist ungültig.");
        }

        if (!File.Exists(fullPath))
        {
            throw new FileNotFoundException($"Das Bild der Urkundenvorlage wurde nicht gefunden: {imagePath}");
        }

        var contentType = Path.GetExtension(fullPath).ToLowerInvariant() switch
        {
            ".jpg" or ".jpeg" => "image/jpeg",
            ".png" => "image/png",
            ".gif" => "image/gif",
            ".webp" => "image/webp",
            _ => throw new InvalidOperationException($"Das Bildformat der Urkundenvorlage wird nicht unterstützt: {imagePath}")
        };

        var imageBytes = File.ReadAllBytes(fullPath);
        var (width, height) = GetImageDimensions(imageBytes, Path.GetExtension(fullPath));
        return new LoadedImage(contentType, Convert.ToBase64String(imageBytes), width, height);
    }

    private static (int Width, int Height) GetImageDimensions(byte[] imageBytes, string extension)
    {
        return extension.ToLowerInvariant() switch
        {
            ".png" when imageBytes.Length >= 24 =>
                (ReadBigEndianInt32(imageBytes, 16), ReadBigEndianInt32(imageBytes, 20)),
            ".gif" when imageBytes.Length >= 10 =>
                (BinaryPrimitives.ReadUInt16LittleEndian(imageBytes.AsSpan(6, 2)),
                    BinaryPrimitives.ReadUInt16LittleEndian(imageBytes.AsSpan(8, 2))),
            ".bmp" when imageBytes.Length >= 26 =>
                (Math.Abs(BinaryPrimitives.ReadInt32LittleEndian(imageBytes.AsSpan(18, 4))),
                    Math.Abs(BinaryPrimitives.ReadInt32LittleEndian(imageBytes.AsSpan(22, 4)))),
            ".jpg" or ".jpeg" => GetJpegDimensions(imageBytes),
            ".webp" => GetWebpDimensions(imageBytes),
            _ => throw new InvalidOperationException($"Die Abmessungen des Bildes mit der Endung '{extension}' konnten nicht ermittelt werden.")
        };
    }

    private static int ReadBigEndianInt32(byte[] bytes, int offset)
    {
        return BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(offset, sizeof(int)));
    }

    private static (int Width, int Height) GetJpegDimensions(byte[] bytes)
    {
        var offset = 2;
        while (offset + 3 < bytes.Length)
        {
            if (bytes[offset++] != 0xFF)
            {
                continue;
            }

            var marker = bytes[offset++];
            if (marker is 0xD8 or 0xD9 or 0x01 || marker is >= 0xD0 and <= 0xD7)
            {
                continue;
            }

            if (offset + 2 > bytes.Length)
            {
                break;
            }

            var segmentLength = BinaryPrimitives.ReadUInt16BigEndian(bytes.AsSpan(offset, 2));
            if (segmentLength < 2 || offset + segmentLength > bytes.Length)
            {
                break;
            }

            if (marker is >= 0xC0 and <= 0xC3 or >= 0xC5 and <= 0xC7 or >= 0xC9 and <= 0xCB or >= 0xCD and <= 0xCF)
            {
                if (segmentLength < 7)
                {
                    break;
                }

                var height = BinaryPrimitives.ReadUInt16BigEndian(bytes.AsSpan(offset + 3, 2));
                var width = BinaryPrimitives.ReadUInt16BigEndian(bytes.AsSpan(offset + 5, 2));
                return ValidateImageDimensions(width, height);
            }

            offset += segmentLength;
        }

        throw new InvalidOperationException("Die Abmessungen des JPEG-Bildes konnten nicht ermittelt werden.");
    }

    private static (int Width, int Height) GetWebpDimensions(byte[] bytes)
    {
        if (bytes.Length < 30)
        {
            throw new InvalidOperationException("Die WebP-Datei ist ungültig oder unvollständig.");
        }

        if (bytes.AsSpan(12, 4).SequenceEqual("VP8X"u8))
        {
            var width = 1 + ReadLittleEndianUInt24(bytes, 24);
            var height = 1 + ReadLittleEndianUInt24(bytes, 27);
            return ValidateImageDimensions(width, height);
        }

        if (bytes.AsSpan(12, 4).SequenceEqual("VP8L"u8) && bytes[20] == 0x2F)
        {
            var width = 1 + ((bytes[22] & 0x3F) << 8) + bytes[21];
            var height = 1 + ((bytes[22] & 0xC0) >> 6) + (bytes[23] << 2) + ((bytes[24] & 0x0F) << 10);
            return ValidateImageDimensions(width, height);
        }

        if (bytes.AsSpan(12, 4).SequenceEqual("VP8 "u8) &&
            bytes.AsSpan(23, 3).SequenceEqual(new byte[] { 0x9D, 0x01, 0x2A }))
        {
            var width = BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(26, 2)) & 0x3FFF;
            var height = BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(28, 2)) & 0x3FFF;
            return ValidateImageDimensions(width, height);
        }

        throw new InvalidOperationException("Die Abmessungen des WebP-Bildes konnten nicht ermittelt werden.");
    }

    private static int ReadLittleEndianUInt24(byte[] bytes, int offset)
    {
        return bytes[offset] | (bytes[offset + 1] << 8) | (bytes[offset + 2] << 16);
    }

    private static (int Width, int Height) ValidateImageDimensions(int width, int height)
    {
        if (width <= 0 || height <= 0)
        {
            throw new InvalidOperationException("Das Bildfeld enthält ungültige Bildabmessungen.");
        }

        return (width, height);
    }

    private static string SanitizeFont(string? font)
    {
        var safeFont = new string((font ?? string.Empty)
            .Where(character => char.IsLetterOrDigit(character) || char.IsWhiteSpace(character) || character is '-' or '_')
            .ToArray());
        return string.IsNullOrWhiteSpace(safeFont) ? "Arial" : safeFont;
    }

    private static string Escape(string value) => SecurityElement.Escape(value) ?? string.Empty;

    private sealed record ParticipantRanking(decimal Total, string Place);

    private sealed record LoadedImage(string ContentType, string Base64, int Width, int Height);

    public sealed record UrkundenPdfResult(string Url, int PageCount);
}
