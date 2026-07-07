namespace WtkApp.Models;

public class Ergebnis
{
    public int Id { get; set; }
    public string PersonId { get; set; } = string.Empty;
    public string Disziplin { get; set; } = string.Empty;
    public string Wert { get; set; } = string.Empty;
}