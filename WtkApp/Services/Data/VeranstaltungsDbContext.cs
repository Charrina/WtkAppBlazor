using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using System.Text.Json;
using WtkApp.Models;

namespace WtkApp.Services.Data;

/// <summary>
/// DbContext für eine einzelne Veranstaltung.
/// Speichert Veranstaltungsmetadaten als Key-Value-Paare und Teilnehmer.
/// </summary>
public class VeranstaltungsDbContext : DbContext
{
    public DbSet<MetaData> Metadaten { get; set; }
    public DbSet<Teilnehmer> Teilnehmer { get; set; }
    public DbSet<Ergebnis> Ergebnisse { get; set; }
    public DbSet<Benutzer> Benutzer { get; set; }
    public DbSet<Wettkampf> Wettkaempfe { get; set; }
    public DbSet<Disziplin> Disziplinen { get; set; }

    private readonly string _dbPath;

    public VeranstaltungsDbContext(string dbPath)
    {
        _dbPath = dbPath;
    }

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    {
        if (!optionsBuilder.IsConfigured)
        {
            optionsBuilder.UseSqlite($"Data Source={_dbPath}");
        }
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // Metadaten-Tabelle: Speichert Veranstaltungsdaten als Key-Value-Paare
        modelBuilder.Entity<MetaData>()
            .HasKey(m => m.Id);

        modelBuilder.Entity<MetaData>()
            .ToTable("Metadaten");

        modelBuilder.Entity<MetaData>()
            .HasIndex(m => m.Name)
            .IsUnique();

        modelBuilder.Entity<MetaData>()
            .Property(m => m.Name)
            .IsRequired()
            .HasMaxLength(256);

        modelBuilder.Entity<MetaData>()
            .Property(m => m.Wert)
            .HasMaxLength(2000);

        // Teilnehmer-Tabelle
        modelBuilder.Entity<Teilnehmer>()
            .HasKey(t => t.PersonID);

        modelBuilder.Entity<Teilnehmer>()
            .Property(t => t.Startnummer)
            .IsRequired()
            .HasDefaultValue(0);

        modelBuilder.Entity<Teilnehmer>()
            .Property(t => t.Riege)
            .IsRequired()
            .HasDefaultValue(0);

        modelBuilder.Entity<Teilnehmer>()
            .Property(t => t.Teamnummer)
            .IsRequired()
            .HasDefaultValue(0);

        modelBuilder.Entity<Teilnehmer>()
            .Property(t => t.Wettkampfnummer)
            .IsRequired()
            .HasMaxLength(50);

        modelBuilder.Entity<Teilnehmer>()
            .Property(t => t.PersonID)
            .IsRequired()
            .HasMaxLength(50);

        modelBuilder.Entity<Teilnehmer>()
            .Property(t => t.Name)
            .IsRequired()
            .HasMaxLength(100);

        modelBuilder.Entity<Teilnehmer>()
            .Property(t => t.Vorname)
            .IsRequired()
            .HasMaxLength(100);

        modelBuilder.Entity<Teilnehmer>()
            .Property(t => t.Geburt)
            .HasMaxLength(50);

        modelBuilder.Entity<Teilnehmer>()
            .Property(t => t.Geschlecht)
            .HasMaxLength(20);

        modelBuilder.Entity<Teilnehmer>()
            .Property(t => t.Vereinsnummer)
            .HasMaxLength(50);

        modelBuilder.Entity<Teilnehmer>()
            .Property(t => t.IstAK)
            .HasDefaultValue(false);

        modelBuilder.Entity<Teilnehmer>()
            .Property(t => t.Fehlt)
            .HasDefaultValue(false);

        // Ergebnisse-Tabelle
        modelBuilder.Entity<Ergebnis>()
            .HasKey(e => e.Id);

        modelBuilder.Entity<Ergebnis>()
            .Property(e => e.PersonId)
            .IsRequired()
            .HasMaxLength(50);

        modelBuilder.Entity<Ergebnis>()
            .Property(e => e.Disziplin)
            .IsRequired()
            .HasMaxLength(100);

        modelBuilder.Entity<Ergebnis>()
            .Property(e => e.Wert)
            .HasColumnType("REAL");

        modelBuilder.Entity<Ergebnis>()
            .HasIndex(e => new { e.PersonId, e.Disziplin })
            .IsUnique();

        // Benutzer-Tabelle
        modelBuilder.Entity<Benutzer>()
            .HasKey(b => b.Id);

        modelBuilder.Entity<Benutzer>()
            .Property(b => b.Benutzername)
            .IsRequired()
            .HasMaxLength(100);

        modelBuilder.Entity<Benutzer>()
            .Property(b => b.Rolle)
            .IsRequired();

        modelBuilder.Entity<Benutzer>()
            .Property(b => b.Key)
            .IsRequired();

        modelBuilder.Entity<Benutzer>()
            .Property(b => b.Optionen)
            .HasMaxLength(2000);

        modelBuilder.Entity<Benutzer>()
            .HasIndex(b => b.Benutzername)
            .IsUnique();

        // Wettkaempfe-Tabelle
        var disziplinenConverter = new ValueConverter<List<int>, string>(
            v => JsonSerializer.Serialize(v ?? new List<int>(), (JsonSerializerOptions?)null),
            v => JsonSerializer.Deserialize<List<int>>(v, (JsonSerializerOptions?)null) ?? new List<int>());

        var disziplinenComparer = new ValueComparer<List<int>>(
            (a, b) => (a ?? new List<int>()).SequenceEqual(b ?? new List<int>()),
            c => c == null ? 0 : c.Aggregate(0, (hash, value) => HashCode.Combine(hash, value.GetHashCode())),
            c => c == null ? new List<int>() : c.ToList());

        var alterConverter = new ValueConverter<Alter?, string>(
            v => v == null ? "" : v.GetString(),
            v => new Alter(v ?? ""));

        modelBuilder.Entity<Wettkampf>()
            .HasKey(w => w.Id);

        modelBuilder.Entity<Wettkampf>()
            .Property(w => w.Disziplinen)
            .HasConversion(disziplinenConverter)
            .Metadata.SetValueComparer(disziplinenComparer);

        modelBuilder.Entity<Wettkampf>()
            .Property(w => w.Altersklasse)
            .HasConversion(alterConverter);

        // Disziplinen-Tabelle
        modelBuilder.Entity<Disziplin>()
            .HasKey(d => d.Id);
    }

    public void Initialize()
    {
        // Erstellt die Datenbank und Tabellen falls nicht vorhanden
        Database.EnsureCreated();

        var connection = Database.GetDbConnection();
        var closeConnection = connection.State != System.Data.ConnectionState.Open;
        if (closeConnection)
        {
            connection.Open();
        }

        try
        {
            using var command = connection.CreateCommand();
            command.CommandText = "PRAGMA table_info('Teilnehmer');";
            using var reader = command.ExecuteReader();
            var hasTeamnummer = false;
            while (reader.Read())
            {
                if (string.Equals(reader.GetString(1), "Teamnummer", StringComparison.OrdinalIgnoreCase))
                {
                    hasTeamnummer = true;
                    break;
                }
            }

            reader.Close();
            if (!hasTeamnummer)
            {
                command.CommandText = "ALTER TABLE Teilnehmer ADD COLUMN Teamnummer INTEGER NOT NULL DEFAULT 0;";
                command.ExecuteNonQuery();
            }

            command.CommandText = "PRAGMA table_info('Wettkaempfe');";
            using var wettkampfReader = command.ExecuteReader();
            var hasTeamStaerke = false;
            var hasTeamStaerkeMax = false;
            while (wettkampfReader.Read())
            {
                if (string.Equals(wettkampfReader.GetString(1), "TeamStärke", StringComparison.Ordinal))
                    hasTeamStaerke = true;
                if (string.Equals(wettkampfReader.GetString(1), "TeamStärkeMax", StringComparison.Ordinal))
                    hasTeamStaerkeMax = true;
            }

            wettkampfReader.Close();
            if (!hasTeamStaerke)
            {
                command.CommandText = "ALTER TABLE Wettkaempfe ADD COLUMN TeamStärke INTEGER NOT NULL DEFAULT 0;";
                command.ExecuteNonQuery();
            }
            if (!hasTeamStaerkeMax)
            {
                command.CommandText = "ALTER TABLE Wettkaempfe ADD COLUMN TeamStärkeMax INTEGER NOT NULL DEFAULT 0;";
                command.ExecuteNonQuery();
            }
        }
        finally
        {
            if (closeConnection)
            {
                connection.Close();
            }
        }
    }
}
