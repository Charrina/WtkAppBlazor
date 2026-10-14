using System.Globalization;
using WtkApp.Models;

namespace WtkApp.Services;

public class TextVariablenService
{
    private readonly VeranstaltungsDbService _veranstaltungsDbService;

    public TextVariablenService(VeranstaltungsDbService veranstaltungsDbService)
    {
        _veranstaltungsDbService = veranstaltungsDbService;
    }

    private sealed record VeranstaltungsVariable(
        string Platzhalter,
        string MetadatenSchluessel,
        string Beschreibung,
        bool IstDatum = false);

    private sealed record TeilnehmerVariable(
        string Platzhalter,
        string Beschreibung,
        Func<Teilnehmer, decimal?, string?, string> Wert);

    private static readonly Teilnehmer MusterTeilnehmer = new()
    {
        Startnummer = 42,
        Name = "Musterfrau",
        Vorname = "Lina",
        Geburt = "2012",
        Geschlecht = "W",
        Vereinsnummer = "1001"
    };

    private const decimal MusterGesamtpunkte = 48.75m;
    private const int MusterPlatz = 3;

    private static readonly IReadOnlyList<VeranstaltungsVariable> VeranstaltungsVariablen =
    [
        new(
            "{wettkampfname}",
            "Name",
            "Wird durch den Namen der Veranstaltung aus den Metadaten der Veranstaltungsdatenbank ersetzt."),
        new(
            "{wettkampfort}",
            "Ort",
            "Wird durch den Veranstaltungsort aus den Metadaten der Veranstaltungsdatenbank ersetzt."),
        new(
            "{WettkampfDatum}",
            "Datum",
            "Wird durch das Veranstaltungsdatum ohne Uhrzeit im Format TT.MM.JJJJ ersetzt.",
            IstDatum: true)
    ];

    private static readonly IReadOnlyList<TeilnehmerVariable> TeilnehmerVariablen =
    [
        new(
            "{TeilnehmerVorname}",
            "Wird durch den Vornamen des Teilnehmers ersetzt.",
            (teilnehmer, _, _) => teilnehmer.Vorname),
        new(
            "{TeilnehmerNachname}",
            "Wird durch den Nachnamen des Teilnehmers ersetzt.",
            (teilnehmer, _, _) => teilnehmer.Name),
        new(
            "{TeilnehmerName}",
            "Wird durch Vor- und Nachnamen des Teilnehmers ersetzt.",
            (teilnehmer, _, _) => $"{teilnehmer.Vorname} {teilnehmer.Name}".Trim()),
        new(
            "{TeilnehmerGeburtsjahr}",
            "Wird durch den Jahrgang des Teilnehmers ersetzt.",
            (teilnehmer, _, _) => teilnehmer.GetJahrgang()),
        new(
            "{TeilnehmerGeschlecht}",
            "Wird durch das Geschlecht des Teilnehmers ersetzt.",
            (teilnehmer, _, _) => teilnehmer.Geschlecht),
        new(
            "{TeilnehmerStartnummer}",
            "Wird durch die Startnummer des Teilnehmers ersetzt.",
            (teilnehmer, _, _) => teilnehmer.Startnummer.ToString(CultureInfo.InvariantCulture)),
        new(
            "{TeilnehmerGesamtpunkte}",
            "Wird durch die Gesamtpunkte des Teilnehmers ersetzt.",
            (_, gesamtpunkte, _) => gesamtpunkte?.ToString("00.00", CultureInfo.InvariantCulture) ?? string.Empty),
        new(
            "{TeilnehmerPlatz}",
            "Wird durch die Platzierung des Teilnehmers ersetzt.",
            (_, _, platz) => platz ?? string.Empty)
    ];

    public IReadOnlyList<(string Platzhalter, string Beschreibung)> VerfügbareVeranstaltungsVariablen =>
        Array.AsReadOnly(VeranstaltungsVariablen
            .Select(variable => (variable.Platzhalter, variable.Beschreibung))
            .ToArray());

    public IReadOnlyList<(string Platzhalter, string Wert, string Beschreibung)> VerfügbareTeilnehmerVariablen =>
        Array.AsReadOnly(TeilnehmerVariablen
            .Select(variable => (
                variable.Platzhalter,
                variable.Wert(
                    MusterTeilnehmer,
                    MusterGesamtpunkte,
                    MusterPlatz.ToString(CultureInfo.InvariantCulture)),
                variable.Beschreibung))
            .ToArray());

    public string ErsetzeTeilnehmerVariablen(
        string text,
        Teilnehmer teilnehmer,
        decimal? gesamtpunkte = null,
        int? platz = null)
    {
        return ErsetzeTeilnehmerVariablen(
            text,
            teilnehmer,
            gesamtpunkte,
            platz?.ToString(CultureInfo.InvariantCulture));
    }

    private static string ErsetzeTeilnehmerVariablen(
        string text,
        Teilnehmer teilnehmer,
        decimal? gesamtpunkte,
        string? platz)
    {
        foreach (var variable in TeilnehmerVariablen)
        {
            text = text.Replace(
                variable.Platzhalter,
                variable.Wert(teilnehmer, gesamtpunkte, platz),
                StringComparison.OrdinalIgnoreCase);
        }

        text = text.Replace(
            "{TeilnehmerGesammtpunkte}",
            gesamtpunkte?.ToString("00.00", CultureInfo.InvariantCulture) ?? string.Empty,
            StringComparison.OrdinalIgnoreCase);
        return text;
    }

    public string ErsetzeVeranstaltungsVariablen(string text)
    {
        if (!_veranstaltungsDbService.IsVeranstaltungOpen)
        {
            return text;
        }

        return ErsetzeVeranstaltungsVariablen(
            text,
            _veranstaltungsDbService.LoadVeranstaltungMetadaten());
    }

    public string ErsetzeVeranstaltungsVariablen(
        string text,
        IReadOnlyDictionary<string, string> veranstaltungsMetadaten)
    {
        return ErsetzeTextVariablen(text, veranstaltungsMetadaten, MusterTeilnehmer, MusterGesamtpunkte, MusterPlatz);
    }

    public string ErsetzeTextVariablen(
        string text,
        IReadOnlyDictionary<string, string> veranstaltungsMetadaten,
        Teilnehmer teilnehmer,
        decimal? gesamtpunkte,
        int? platz = null)
    {
        return ErsetzeTextVariablen(
            text,
            veranstaltungsMetadaten,
            teilnehmer,
            gesamtpunkte,
            platz?.ToString(CultureInfo.InvariantCulture));
    }

    public string ErsetzeTextVariablen(
        string text,
        IReadOnlyDictionary<string, string> veranstaltungsMetadaten,
        Teilnehmer teilnehmer,
        decimal? gesamtpunkte,
        string? platz)
    {
        foreach (var variable in VeranstaltungsVariablen)
        {
            if (!veranstaltungsMetadaten.TryGetValue(variable.MetadatenSchluessel, out var value))
            {
                continue;
            }

            if (variable.IstDatum)
            {
                if (!DateTime.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var date))
                {
                    continue;
                }

                value = date.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture);
            }

            text = text.Replace(variable.Platzhalter, value, StringComparison.OrdinalIgnoreCase);
        }

        return ErsetzeTeilnehmerVariablen(text, teilnehmer, gesamtpunkte, platz);
    }
}
