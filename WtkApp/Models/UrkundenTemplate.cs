namespace WtkApp.Models;

public class UrkundenTemplate
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public string Name { get; set; } = string.Empty;

    public List<UrkundenTemplateField> Felder { get; set; } = [];

    public DateTime LastModified { get; set; } = DateTime.UtcNow;
}

public class UrkundenTemplateField
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public string Name { get; set; } = string.Empty;

    public string Typ { get; set; } = "Textfeld";

    public int X { get; set; } = 100;

    public int Y { get; set; } = 100;

    public string Text { get; set; } = string.Empty;

    public int TextGroesse { get; set; } = 16;

    public string Font { get; set; } = "Arial";

    public string Pfad { get; set; } = string.Empty;

    public double Skalierung { get; set; } = 1.0;

    public double Rotation { get; set; } = 0.0;
}
