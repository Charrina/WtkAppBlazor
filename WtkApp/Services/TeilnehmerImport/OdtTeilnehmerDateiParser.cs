using System.IO.Compression;
using System.Xml.Linq;

namespace WtkApp.Services.TeilnehmerImport;

public sealed class OdtTeilnehmerDateiParser : ITeilnehmerDateiParser
{
    private static readonly XNamespace TableNamespace = "urn:oasis:names:tc:opendocument:xmlns:table:1.0";
    private static readonly XNamespace TextNamespace = "urn:oasis:names:tc:opendocument:xmlns:text:1.0";

    public string FileExtension => ".odt";

    public Task<IReadOnlyList<string[]>> ParseAsync(Stream stream, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        using var archive = new ZipArchive(stream, ZipArchiveMode.Read, leaveOpen: true);
        var contentEntry = archive.GetEntry("content.xml")
            ?? throw new InvalidDataException("Die ODT-Datei enthält keine content.xml-Datei.");
        using var contentStream = contentEntry.Open();
        var document = XDocument.Load(contentStream);
        var rows = new List<string[]>();

        foreach (var table in document.Descendants(TableNamespace + "table"))
        {
            foreach (var row in table.Elements(TableNamespace + "table-row"))
            {
                cancellationToken.ThrowIfCancellationRequested();
                var cells = new List<string>();
                foreach (var cell in row.Elements()
                             .Where(element => element.Name == TableNamespace + "table-cell"
                                               || element.Name == TableNamespace + "covered-table-cell"))
                {
                    var value = string.Join(
                        Environment.NewLine,
                        cell.Descendants(TextNamespace + "p").Select(ReadText));
                    var repeat = ReadRepeatCount(cell, TableNamespace + "number-columns-repeated");
                    for (var count = 0; count < repeat; count++)
                        cells.Add(value);
                }

                if (cells.Count > 0)
                {
                    var repeat = ReadRepeatCount(row, TableNamespace + "number-rows-repeated");
                    for (var count = 0; count < repeat; count++)
                        rows.Add(cells.ToArray());
                }
            }
        }

        if (rows.Count == 0)
        {
            rows.AddRange(document.Descendants(TextNamespace + "p")
                .Select(paragraph => new[] { ReadText(paragraph) }));
        }

        return Task.FromResult<IReadOnlyList<string[]>>(rows);
    }

    private static int ReadRepeatCount(XElement element, XName attributeName)
    {
        return int.TryParse((string?)element.Attribute(attributeName), out var count) && count > 0
            ? count
            : 1;
    }

    private static string ReadText(XElement element)
    {
        return string.Concat(element.Nodes().Select(node => node switch
        {
            XText text => text.Value,
            XElement child when child.Name == TextNamespace + "s" =>
                new string(' ', ReadRepeatCount(child, TextNamespace + "c")),
            XElement child when child.Name == TextNamespace + "tab" => "\t",
            XElement child when child.Name == TextNamespace + "line-break" => Environment.NewLine,
            XElement child => ReadText(child),
            _ => string.Empty
        }));
    }
}
