namespace WtkApp.Models;

public class VeranstaltungsDefinition
{
    public int Id { get; set; }
    /// <summary>
    /// z.B. "Gerätturnen"
    /// </summary>
    public string Name { get; set; } = string.Empty;
    
    /// <summary>
    /// Alternative Namen, die in den Daten vorkommen können,
    ///  z.B. "Gerätturnen", "Geraeteturnen", "Geraetturnen", "Geräteturnen", etc.
    /// </summary>
    public List<string> KnownNames { get; set; } = [];

    public List<Wettkampf> Wettkaempfe { get; set; } = [];
}
