using System.Text;

namespace WtkApp.Services.TeilnehmerImport;

internal static class DelimitedTextParser
{
    public static List<string[]> Parse(string text, char delimiter)
    {
        var rows = new List<string[]>();
        var fields = new List<string>();
        var field = new StringBuilder();
        var insideQuotes = false;

        for (var index = 0; index < text.Length; index++)
        {
            var character = text[index];

            if (character == '"')
            {
                if (insideQuotes && index + 1 < text.Length && text[index + 1] == '"')
                {
                    field.Append('"');
                    index++;
                }
                else if (insideQuotes)
                {
                    insideQuotes = false;
                }
                else if (field.Length == 0)
                {
                    insideQuotes = true;
                }
                else
                {
                    field.Append(character);
                }

                continue;
            }

            if (!insideQuotes && character == delimiter)
            {
                fields.Add(field.ToString());
                field.Clear();
                continue;
            }

            if (!insideQuotes && character is '\r' or '\n')
            {
                AddRow(rows, fields, field);
                if (character == '\r' && index + 1 < text.Length && text[index + 1] == '\n')
                    index++;

                continue;
            }

            field.Append(character);
        }

        if (insideQuotes)
            throw new InvalidDataException("Die Datei enthält ein nicht geschlossenes Anführungszeichen.");

        if (field.Length > 0 || fields.Count > 0)
            AddRow(rows, fields, field);

        return rows;
    }

    public static char DetectDelimiter(string text)
    {
        var counts = new Dictionary<char, int>
        {
            [';'] = 0,
            [','] = 0,
            ['\t'] = 0
        };
        var insideQuotes = false;

        for (var index = 0; index < text.Length; index++)
        {
            var character = text[index];

            if (character == '"')
            {
                if (insideQuotes && index + 1 < text.Length && text[index + 1] == '"')
                    index++;
                else
                    insideQuotes = !insideQuotes;

                continue;
            }

            if (!insideQuotes && character is '\r' or '\n')
                break;

            if (!insideQuotes && counts.ContainsKey(character))
                counts[character]++;
        }

        return counts.OrderByDescending(pair => pair.Value).First().Key;
    }

    private static void AddRow(List<string[]> rows, List<string> fields, StringBuilder field)
    {
        fields.Add(field.ToString());
        if (fields.Count > 1 || !string.IsNullOrWhiteSpace(fields[0]))
            rows.Add(fields.ToArray());

        fields.Clear();
        field.Clear();
    }
}
