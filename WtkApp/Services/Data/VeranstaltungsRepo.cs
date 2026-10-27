using Microsoft.EntityFrameworkCore;
using WtkApp.Models;

namespace WtkApp.Services.Data;

/// <summary>
/// Unit of Work über einen eigenen VeranstaltungsDbContext.
/// Geladene Entitäten werden getrackt; Änderungen werden nur durch SaveChangesAsync gespeichert.
/// </summary>
public sealed class VeranstaltungsRepo : IAsyncDisposable, IDisposable
{
    private readonly VeranstaltungsDbContext _context;

    internal VeranstaltungsRepo(VeranstaltungsDbContext context)
    {
        _context = context;
    }

    /// <summary>
    /// Lädt alle Teilnehmer mit Tracking
    /// </summary>
    public Task<List<Teilnehmer>> LoadTeilnehmerTracked()
    {
        return _context.Teilnehmer.ToListAsync();
    }

    public Task<int> SaveChangesAsync()
    {
        return _context.SaveChangesAsync();
    }

    public ValueTask DisposeAsync()
    {
        return _context.DisposeAsync();
    }

    public void Dispose()
    {
        _context.Dispose();
    }
}
