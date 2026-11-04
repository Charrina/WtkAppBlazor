using Microsoft.AspNetCore.Components.Forms;
using WtkApp.Models;

namespace WtkApp.Services.TeilnehmerImport;

public sealed class TeilnehmerImportService(
    ILogger<TeilnehmerImportService> logger,
    IEnumerable<ITeilnehmerDateiParser> parser)
{
    private const long MaxFileSize = 50 * 1024 * 1024;
    private readonly IReadOnlyDictionary<string, ITeilnehmerDateiParser> _parserByExtension =
        parser.ToDictionary(x => x.FileExtension, StringComparer.OrdinalIgnoreCase);

    public void LogFileMetadata(IBrowserFile file)
    {
        ArgumentNullException.ThrowIfNull(file);

        logger.LogInformation(
            "Teilnehmerimport: Datei {FileName}, Größe {FileSize} Bytes, Inhaltstyp {ContentType}, zuletzt geändert {LastModified}",
            file.Name,
            file.Size,
            file.ContentType,
            file.LastModified);
    }

    public async Task<IReadOnlyList<Teilnehmer>> ParseFileAsync(
        IBrowserFile file,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(file);
        LogFileMetadata(file);

        var extension = Path.GetExtension(file.Name);
        if (!_parserByExtension.TryGetValue(extension, out var fileParser))
        {
            throw new NotSupportedException(
                $"Das Dateiformat '{extension}' wird nicht unterstützt. Erlaubt sind: {string.Join(", ", _parserByExtension.Keys)}.");
        }

        await using var stream = file.OpenReadStream(MaxFileSize, cancellationToken);
        var rawTable = await fileParser.ParseAsync(stream, cancellationToken);
        var validTeilnehmer = new TeilnehmerParseService().Parse(rawTable);
        return validTeilnehmer;
    }
}
