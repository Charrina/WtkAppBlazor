using ClosedXML.Excel;

namespace WtkApp.Services.TeilnehmerImport;

public sealed class XlsxTeilnehmerDateiParser : ITeilnehmerDateiParser
{
    public string FileExtension => ".xlsx";

    public async Task<IReadOnlyList<string[]>> ParseAsync(
        Stream stream,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        using var workbookStream = new MemoryStream();
        await stream.CopyToAsync(workbookStream, cancellationToken);
        workbookStream.Position = 0;

        using var workbook = new XLWorkbook(workbookStream);
        var worksheet = workbook.Worksheets.FirstOrDefault();
        if (worksheet is null)
            return [];

        var usedRange = worksheet.RangeUsed();
        if (usedRange is null)
            return [];

        var rows = usedRange.Rows()
            .Select(row => row.Cells()
                .Select(cell => cell.GetFormattedString())
                .ToArray())
            .ToArray();

        return rows;
    }
}
