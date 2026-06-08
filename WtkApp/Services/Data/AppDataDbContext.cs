using Microsoft.EntityFrameworkCore;
using WtkApp.Models;

namespace WtkApp.Services.Data;

public class AppDataDbContext : DbContext
{
    public DbSet<Veranstaltung> Veranstaltungen { get; set; }
    public DbSet<Wettkampf> Wettkämpfe { get; set; }
    public DbSet<Verein> Vereine { get; set; }

    public AppDataDbContext(DbContextOptions<AppDataDbContext> options) : base(options) { }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Veranstaltung>()
            .HasKey(v => v.Id);

        modelBuilder.Entity<Wettkampf>()
            .HasKey(w => w.WettkampfID);

        modelBuilder.Entity<Verein>()
            .HasKey(v => v.VereinsID);
    }
}
