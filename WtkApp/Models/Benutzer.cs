namespace WtkApp.Models;

public class Benutzer
{
    public int Id { get; set; }
    public required string Benutzername { get; set; }
    public required NutzerRolle Rolle { get; set; }
    public required Guid Key { get; set; }
    public string? Optionen { get; set; }
}
public enum NutzerRolle
{
    Admin,
    Kampfrichter,
    Leitung
}