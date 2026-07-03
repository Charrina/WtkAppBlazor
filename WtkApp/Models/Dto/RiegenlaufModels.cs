namespace WtkApp.Models.Dto;

public class RiegenlaufState
{
    public int Teilnehmeranzahl { get; set; }
    public int Riegenanzahl { get; set; }
    public int AnzahlGeraeteKreise { get; set; } = 1;
    public string PageInfo { get; set; } = string.Empty;
    public List<string> VerwendeteRiegennummern { get; set; } = [];
    public List<string> VerwendeteDisziplinen { get; set; } = [];
    public List<GeraeteKreis> GeraeteKreise { get; set; } = [];
    public int SelectedKreisIndex { get; set; }
}

public class GeraeteKreis
{
    public string Name { get; set; } = string.Empty;
    public bool IsSelected { get; set; }
    public List<string> Disziplinen { get; set; } = [];
    public List<RiegenlaufZeile> MatrixZeilen { get; set; } = [];
}

public class RiegenlaufZeile
{
    public string Durchgang { get; set; } = string.Empty;
    public List<RiegenlaufZelle> RiegenZellen { get; set; } = [];
}

public class RiegenlaufZelle
{
    public List<RiegenNummerItem> RiegenNummern { get; set; } = [];
}

public class RiegenNummerItem
{
    public string Nummer { get; set; } = string.Empty;
    public bool IsSelected { get; set; }
}

public class RiegenlaufEintrag
{
    public int GeraeteKreis { get; set; }
    public int Durchgang { get; set; }
    public string Disziplin { get; set; } = string.Empty;
    public int DisziplinIndex { get; set; }
    public string RiegenNummern { get; set; } = string.Empty;
}
