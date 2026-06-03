namespace WtkApp.Models;

public class Veranstaltung
{
    public string Name { get; set; } = string.Empty;
    public string Ort { get; set; } = string.Empty;
    public DateTime Datum { get; set; } = DateTime.Today;
    public string Veranstaltungstyp { get; set; } = string.Empty;
}
