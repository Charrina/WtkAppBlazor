namespace WtkApp.Models;

public class Disziplin
{
    public int Id { get; set; }
    public string? Name { get; set; }
    public string? Formel { get; set; }
    public string Format { get; set; } = "00.00";
    public string? Info { get; set; }
}