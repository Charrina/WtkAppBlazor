using UglyToad.PdfPig;
using UglyToad.PdfPig.Content;

namespace WtkApp.Services.TeilnehmerImport;

public sealed class PdfTeilnehmerDateiParser : ITeilnehmerDateiParser
{
    private const double RowTolerance = 3;
    private const double ColumnGap = 18;

    public string FileExtension => ".pdf";

    public Task<IReadOnlyList<string[]>> ParseAsync(Stream stream, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        using var document = PdfDocument.Open(stream);
        var rows = new List<string[]>();

        foreach (var page in document.GetPages())
        {
            cancellationToken.ThrowIfCancellationRequested();
            var lines = new List<(double Bottom, List<Word> Words)>();

            foreach (var word in page.GetWords().OrderByDescending(word => word.BoundingBox.Bottom))
            {
                var lineIndex = lines.FindIndex(line => Math.Abs(line.Bottom - word.BoundingBox.Bottom) <= RowTolerance);
                if (lineIndex < 0)
                {
                    lines.Add((word.BoundingBox.Bottom, [word]));
                }
                else
                {
                    lines[lineIndex].Words.Add(word);
                }
            }

            foreach (var line in lines.OrderByDescending(line => line.Bottom))
            {
                var cells = new List<string>();
                var cell = new System.Text.StringBuilder();
                var previousRight = double.NaN;

                foreach (var word in line.Words.OrderBy(word => word.BoundingBox.Left))
                {
                    if (!double.IsNaN(previousRight)
                        && word.BoundingBox.Left - previousRight > ColumnGap
                        && cell.Length > 0)
                    {
                        cells.Add(cell.ToString());
                        cell.Clear();
                    }
                    else if (cell.Length > 0)
                    {
                        cell.Append(' ');
                    }

                    cell.Append(word.Text);
                    previousRight = word.BoundingBox.Right;
                }

                if (cell.Length > 0)
                {
                    cells.Add(cell.ToString());
                    rows.Add(cells.ToArray());
                }
            }
        }

        if (rows.Count == 0)
            throw new InvalidDataException("Das PDF enthält keinen extrahierbaren Text.");

        return Task.FromResult<IReadOnlyList<string[]>>(rows);
    }
}
