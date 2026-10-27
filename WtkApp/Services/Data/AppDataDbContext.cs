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
    public DbSet<Verein> Vereine { get; set; }
    public DbSet<VeranstaltungsDefinition> VeranstaltungsDefinitionen { get; set; }
    public DbSet<UrkundenTemplate> UrkundenTemplates { get; set; }
    public DbSet<MetaData> Metadaten { get; set; }

    public AppDataDbContext(DbContextOptions<AppDataDbContext> options) : base(options) { }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Veranstaltung>()
            .HasKey(v => v.Id);

        modelBuilder.Entity<Verein>()
            .HasKey(v => v.VereinsID);

        var knownNamesConverter = new ValueConverter<List<string>, string>(
            v => JsonSerializer.Serialize(v ?? new List<string>(), (JsonSerializerOptions?)null),
            v => JsonSerializer.Deserialize<List<string>>(v, (JsonSerializerOptions?)null) ?? new List<string>());

        var knownNamesComparer = new ValueComparer<List<string>>(
            (a, b) => (a ?? new List<string>()).SequenceEqual(b ?? new List<string>()),
            c => c == null ? 0 : c.Aggregate(0, (hash, value) => HashCode.Combine(hash, value.GetHashCode())),
            c => c == null ? new List<string>() : c.ToList());


        modelBuilder.Entity<VeranstaltungsDefinition>()
            .HasKey(v => v.Id);

        modelBuilder.Entity<VeranstaltungsDefinition>()
            .Property(v => v.KnownNames)
            .HasConversion(knownNamesConverter)
            .Metadata.SetValueComparer(knownNamesComparer);

        modelBuilder.Entity<VeranstaltungsDefinition>()
            .Ignore(v => v.Wettkaempfe);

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
    }

    public void Initialize()
    {
        Database.EnsureCreated();

    }
}
