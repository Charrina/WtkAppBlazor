using Microsoft.EntityFrameworkCore;
using WtkApp.Models;
using WtkApp.Services.Data;

namespace WtkApp.Services;

public class VeranstaltungsService
{
    private readonly object _sync = new();
    private Veranstaltung? _currentVeranstaltung;
    private int? _currentVeranstaltungId;

    private readonly IDbContextFactory<AppDataDbContext> _dbContextFactory;

    public VeranstaltungsService(IDbContextFactory<AppDataDbContext> dbContextFactory)
    {
        _dbContextFactory = dbContextFactory;
    }

    public Veranstaltung? CurrentVeranstaltung
    {
        get
        {
            lock (_sync)
            {
                return _currentVeranstaltung;
            }
        }
    }

    public async Task LoadVeranstaltungAsync(int id)
    {
        await using var dbContext = await _dbContextFactory.CreateDbContextAsync();

        var loaded = await dbContext.Veranstaltungen
            .AsNoTracking()
            .FirstOrDefaultAsync(v => v.Id == id);

        lock (_sync)
        {
            _currentVeranstaltung = loaded;
            _currentVeranstaltungId = loaded?.Id;
        }
    }

    public void Clear()
    {
        lock (_sync)
        {
            _currentVeranstaltung = null;
            _currentVeranstaltungId = null;
        }
    }
}

