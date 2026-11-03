using Microsoft.AspNetCore.Components.Forms;

namespace WtkApp.Services;

public sealed class TeilnehmerImportService(ILogger<TeilnehmerImportService> logger)
{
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
}
