using WtkApp.Models;
using WtkApp.Services.Data;

namespace WtkApp.Services.TeilnehmerImport;

public sealed class TeilnehmerParseService
{
    public IReadOnlyList<Teilnehmer> Parse(IReadOnlyList<string[]> rawTable)
    {
        ArgumentNullException.ThrowIfNull(rawTable);

        if (rawTable.Count == 0)
            return [];

        var headers = rawTable[0]
            .Select(header => header.Trim())
            .ToArray();

        var personIdColumn = FindColumn(headers, "PersonID");
        if (personIdColumn < 0)
            throw new InvalidDataException("Die Tabelle enthält keine Spalte 'PersonID'.");

        var wettkampfnummerColumn = FindColumn(headers, "Wettkampfnummer");
        var wettkampfnameColumn = FindColumn(headers, "Wettkampfname");
        var nameColumn = FindColumn(headers, "Name");
        var vornameColumn = FindColumn(headers, "Vorname");
        var geburtColumn = FindColumn(headers, "Geburt");
        var geschlechtColumn = FindColumn(headers, "Geschlecht");
        var vereinsnummerColumn = FindColumn(headers, "Vereinsnummer");
        var teilnehmer = new List<Teilnehmer>();

        foreach (var row in rawTable.Skip(1))
        {
            var personId = GetCell(row, personIdColumn);
            if (string.IsNullOrWhiteSpace(personId))
                continue;

            var wettkampfnummer = GetCell(row, wettkampfnummerColumn);
            var wettkampfname = GetCell(row, wettkampfnameColumn);
            var geschlecht = GetCell(row, geschlechtColumn);

            teilnehmer.Add(new Teilnehmer
            {
                Startnummer = teilnehmer.Count + 1,
                Wettkampfnummer = wettkampfnummer,
                PersonID = personId,
                Name = GetCell(row, nameColumn),
                Vorname = GetCell(row, vornameColumn),
                Geburt = GetCell(row, geburtColumn),
                Geschlecht = string.IsNullOrWhiteSpace(geschlecht)
                    ? AppDataRepo.GetGeschlecht(wettkampfname, wettkampfnummer)
                    : geschlecht,
                Vereinsnummer = GetCell(row, vereinsnummerColumn)
            });
        }

        return teilnehmer;
    }

    private static int FindColumn(IReadOnlyList<string> headers, string columnName)
    {
        for (var index = 0; index < headers.Count; index++)
        {
            if (string.Equals(headers[index], columnName, StringComparison.OrdinalIgnoreCase))
                return index;
        }

        return -1;
    }

    private static string GetCell(IReadOnlyList<string> row, int columnIndex)
    {
        return columnIndex >= 0 && columnIndex < row.Count
            ? row[columnIndex].Trim()
            : string.Empty;
    }
}
