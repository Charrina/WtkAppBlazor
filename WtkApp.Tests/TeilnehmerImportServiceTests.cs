using Microsoft.AspNetCore.Components.Forms;
using Microsoft.Extensions.Logging.Abstractions;
using WtkApp.Services.TeilnehmerImport;

namespace WtkApp.Tests;

public sealed class TeilnehmerImportServiceTests
{
    [Fact]
    public async Task ParseFileAsync_ParsesBayernpokalWorkbook()
    {        
        var file = new TestBrowserFile(
            "Bayernpokal.xlsx",
            await File.ReadAllBytesAsync(Path.GetFullPath(Path.Combine(
                AppContext.BaseDirectory,
                "..", "..", "..", "..",
                "_files", "importtestfiles", "Bayernpokal.xlsx"))));
        var teilnehmerimportservice = new TeilnehmerImportService(
            NullLogger<TeilnehmerImportService>.Instance,
            [new XlsxTeilnehmerDateiParser()]);
        var teilnehmer = await teilnehmerimportservice.ParseFileAsync(file);
    }

    private sealed class TestBrowserFile(string name, byte[] content) : IBrowserFile
    {
        public string Name { get; } = name;
        public DateTimeOffset LastModified { get; } = DateTimeOffset.UtcNow;
        public long Size => content.Length;
        public string ContentType => "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

        public Stream OpenReadStream(long maxAllowedSize, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (content.Length > maxAllowedSize)
                throw new IOException("Die Testdatei überschreitet die maximal erlaubte Dateigröße.");

            return new MemoryStream(content, writable: false);
        }
    }
}
