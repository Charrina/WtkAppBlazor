using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using System.Text.Json;
using WtkApp.Models;
using WtkApp.Models.Dto;

namespace WtkApp.Services.Data;

public class AppDataDbContext : DbContext
{
    public DbSet<Veranstaltung> Veranstaltungen { get; set; }
    public DbSet<Wettkampf> Wettkaempfe { get; set; }
    public DbSet<Verein> Vereine { get; set; }
    public DbSet<VeranstaltungsDefinition> VeranstaltungsDefinitionen { get; set; }
    public DbSet<Disziplin> Disziplinen { get; set; }
    public DbSet<UrkundenTemplate> UrkundenTemplates { get; set; }
    public DbSet<MetaData> Metadaten { get; set; }

    public AppDataDbContext(DbContextOptions<AppDataDbContext> options) : base(options) { }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Veranstaltung>()
            .HasKey(v => v.Id);

        modelBuilder.Entity<Wettkampf>()
            .HasKey(w => w.Id);

        modelBuilder.Entity<Verein>()
            .HasKey(v => v.VereinsID);

        var knownNamesConverter = new ValueConverter<List<string>, string>(
            v => JsonSerializer.Serialize(v ?? new List<string>(), (JsonSerializerOptions?)null),
            v => JsonSerializer.Deserialize<List<string>>(v, (JsonSerializerOptions?)null) ?? new List<string>());

        var knownNamesComparer = new ValueComparer<List<string>>(
            (a, b) => (a ?? new List<string>()).SequenceEqual(b ?? new List<string>()),
            c => c == null ? 0 : c.Aggregate(0, (hash, value) => HashCode.Combine(hash, value.GetHashCode())),
            c => c == null ? new List<string>() : c.ToList());

        var disziplinenConverter = new ValueConverter<List<int>, string>(
            v => JsonSerializer.Serialize(v ?? new List<int>(), (JsonSerializerOptions?)null),
            v => JsonSerializer.Deserialize<List<int>>(v, (JsonSerializerOptions?)null) ?? new List<int>());

        var disziplinenComparer = new ValueComparer<List<int>>(
            (a, b) => (a ?? new List<int>()).SequenceEqual(b ?? new List<int>()),
            c => c == null ? 0 : c.Aggregate(0, (hash, value) => HashCode.Combine(hash, value.GetHashCode())),
            c => c == null ? new List<int>() : c.ToList());

        modelBuilder.Entity<VeranstaltungsDefinition>()
            .HasKey(v => v.Id);

        modelBuilder.Entity<VeranstaltungsDefinition>()
            .Property(v => v.KnownNames)
            .HasConversion(knownNamesConverter)
            .Metadata.SetValueComparer(knownNamesComparer);

        modelBuilder.Entity<VeranstaltungsDefinition>()
            .HasMany(v => v.Wettkaempfe)
            .WithOne()
            .HasForeignKey(w => w.VeranstaltungsDefinitionId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<VeranstaltungsDefinition>()
            .Navigation(v => v.Wettkaempfe)
            .AutoInclude();

        modelBuilder.Entity<Disziplin>()
            .HasKey(d => d.Id);

        modelBuilder.Entity<UrkundenTemplate>()
            .HasKey(t => t.Id);

        modelBuilder.Entity<MetaData>()
            .ToTable("Metadaten")
            .HasKey(m => m.Id);

        modelBuilder.Entity<MetaData>()
            .HasIndex(m => m.Name)
            .IsUnique();

        modelBuilder.Entity<MetaData>()
            .Property(m => m.Name)
            .IsRequired()
            .HasMaxLength(256);

        modelBuilder.Entity<MetaData>()
            .Property(m => m.Wert)
            .IsRequired()
            .HasMaxLength(2000);

        modelBuilder.Entity<UrkundenTemplate>()
            .Property(t => t.Felder)
            .HasConversion(
                v => JsonSerializer.Serialize(v ?? new List<UrkundenTemplateField>(), (JsonSerializerOptions?)null),
                v => JsonSerializer.Deserialize<List<UrkundenTemplateField>>(v, (JsonSerializerOptions?)null) ?? new List<UrkundenTemplateField>())
            .Metadata.SetValueComparer(new ValueComparer<List<UrkundenTemplateField>>(
                (a, b) => (a ?? new List<UrkundenTemplateField>()).SequenceEqual(b ?? new List<UrkundenTemplateField>()),
                c => c == null ? 0 : c.Aggregate(0, (hash, value) => HashCode.Combine(hash, value.GetHashCode())),
                c => c == null ? new List<UrkundenTemplateField>() : c.ToList()));

        modelBuilder.Entity<Wettkampf>()
            .HasKey(w => w.Id);

        modelBuilder.Entity<Wettkampf>()
            .Property(w => w.Disziplinen)
            .HasConversion(disziplinenConverter)
            .Metadata.SetValueComparer(disziplinenComparer);

        var alterConverter = new ValueConverter<Alter?, string>(
            v => v == null ? "" : v.GetString(),
            v => new Alter(v ?? ""));

        modelBuilder.Entity<Wettkampf>()
            .Property(w => w.Altersklasse)
            .HasConversion(alterConverter);
    }

    public void Initialize()
    {
        Database.EnsureCreated();

        // Ensure the metadata table exists in app databases created before this entity was added.
        Database.ExecuteSqlRaw(@"
CREATE TABLE IF NOT EXISTS Metadaten (
    Id INTEGER NOT NULL CONSTRAINT PK_Metadaten PRIMARY KEY AUTOINCREMENT,
    Name TEXT NOT NULL,
    Wert TEXT NOT NULL
);");

        Database.ExecuteSqlRaw(@"
CREATE UNIQUE INDEX IF NOT EXISTS IX_Metadaten_Name
ON Metadaten (Name);");
    }
}
