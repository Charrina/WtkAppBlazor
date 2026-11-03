using System.Text;

namespace WtkApp.Services.TeilnehmerImport;

public sealed class TxtTeilnehmerDateiParser : ITeilnehmerDateiParser
{
    public string FileExtension => ".txt";

    public async Task<IReadOnlyList<string[]>> ParseAsync(Stream stream, CancellationToken cancellationToken = default)
    {
        using var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true, leaveOpen: true);
        var text = await reader.ReadToEndAsync(cancellationToken);
        var delimiter = DelimitedTextParser.DetectDelimiter(text);
        return DelimitedTextParser.Parse(text, delimiter);
    }
}
