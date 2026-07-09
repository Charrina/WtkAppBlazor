using Microsoft.EntityFrameworkCore;
using WtkApp.Models;
using WtkApp.Models.Dto;

namespace WtkApp.Services.Data;

/// <summary>
/// DbContext für eine einzelne Veranstaltung.
/// Speichert Veranstaltungsmetadaten als Key-Value-Paare und Teilnehmer.
/// </summary>
public class VeranstaltungsDbContext : DbContext
{
    public DbSet<VeranstaltungsMetadatum> Metadaten { get; set; }
    public DbSet<Teilnehmer> Teilnehmer { get; set; }
    public DbSet<Ergebnis> Ergebnisse { get; set; }
    public DbSet<Benutzer> Benutzer { get; set; }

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
        modelBuilder.Entity<VeranstaltungsMetadatum>()
            .HasKey(m => m.Id);

        modelBuilder.Entity<VeranstaltungsMetadatum>()
            .HasIndex(m => m.Name)
            .IsUnique();

        modelBuilder.Entity<VeranstaltungsMetadatum>()
            .Property(m => m.Name)
            .IsRequired()
            .HasMaxLength(256);

        modelBuilder.Entity<VeranstaltungsMetadatum>()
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
    }

    public void Initialize()
    {
        // Erstellt die Datenbank und Tabellen falls nicht vorhanden
        Database.EnsureCreated();

        // Für bestehende DB-Dateien ohne Migration: Benutzer-Schema sicherstellen.
        Database.ExecuteSqlRaw(@"
CREATE TABLE IF NOT EXISTS Benutzer (
    Id INTEGER NOT NULL CONSTRAINT PK_Benutzer PRIMARY KEY AUTOINCREMENT,
    Benutzername TEXT NOT NULL,
    Rolle INTEGER NOT NULL,
    Key TEXT NOT NULL,
    Optionen TEXT NULL
);");

        Database.ExecuteSqlRaw(@"
CREATE UNIQUE INDEX IF NOT EXISTS IX_Benutzer_Benutzername
ON Benutzer (Benutzername);");
    }
}
