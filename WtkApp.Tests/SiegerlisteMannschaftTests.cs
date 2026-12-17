using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.FileProviders;
using WtkApp.Models;
using WtkApp.Services;
using WtkApp.Services.Data;

namespace WtkApp.Tests;

public sealed class SiegerlisteMannschaftTests : IDisposable
{
    private readonly string _tempDirectory;
    private readonly VeranstaltungsDbService _veranstaltungsDbService;
    private readonly VeranstaltungsService _veranstaltungsService;
    private readonly AppDataRepo _appDataRepo;
    private readonly AppDataDbContext _appDbContext;
    private readonly TeilnehmerlistenService _teilnehmerlistenService;
    private readonly TestWebHostEnvironment _env;

    public SiegerlisteMannschaftTests()
    {
        QuestPDF.Settings.License = QuestPDF.Infrastructure.LicenseType.Community;

        _tempDirectory = Path.Combine(Path.GetTempPath(), "WtkAppTests_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempDirectory);

        _env = new TestWebHostEnvironment(_tempDirectory);
        var fileService = new TestFileService(_tempDirectory);
        _veranstaltungsDbService = new VeranstaltungsDbService(fileService);

        var dbOptions = new DbContextOptionsBuilder<AppDataDbContext>()
            .UseSqlite($"Data Source={Path.Combine(_tempDirectory, "test_app.db")}")
            .Options;
        _appDbContext = new AppDataDbContext(dbOptions);
        _appDbContext.Database.EnsureCreated();

        var factory = new TestDbContextFactory(dbOptions);
        _veranstaltungsService = new VeranstaltungsService(factory, _veranstaltungsDbService);
        _appDataRepo = new AppDataRepo(_appDbContext, _veranstaltungsService, factory, _veranstaltungsDbService);
        _teilnehmerlistenService = new TeilnehmerlistenService(
            _veranstaltungsDbService,
            _env,
            _veranstaltungsService,
            _appDataRepo);
    }

    public void Dispose()
    {
        _veranstaltungsDbService.Dispose();
        _appDbContext.Dispose();
        try
        {
            if (Directory.Exists(_tempDirectory))
            {
                Directory.Delete(_tempDirectory, true);
            }
        }
        catch
        {
            // Ignore cleanup failures in temp dir
        }
    }

    [Fact]
    public async Task SiegerlisteMannschaft_GeneratesPdf_WithSeparateDisciplineBestScores()
    {
        // 1. Setup Definition and Clubs in AppData
        var definition = new VeranstaltungsDefinition
        {
            Id = 1,
            Name = "Test Cup"
        };
        _appDbContext.VeranstaltungsDefinitionen.Add(definition);

        var verein = new Verein
        {
            VereinsID = "V01",
            Vereinsnummer = "V01",
            Vereinskurzname = "TSV Test"
        };
        _appDbContext.Vereine.Add(verein);
        await _appDbContext.SaveChangesAsync();

        // 2. Setup Veranstaltung
        var veranstaltungsDbPath = await _veranstaltungsDbService.CreateVeranstaltungsDb(new Veranstaltung
        {
            Id = 1,
            Name = "Test Veranstaltung",
            Ort = "München",
            Datum = DateTime.Today,
            VeranstaltungsDefinitionId = 1
        }, new List<Teilnehmer>
        {
            new() { PersonID = "P1", Name = "Alpha", Vorname = "Anton", Wettkampfnummer = "101", Vereinsnummer = "V01", Teamnummer = 1 },
            new() { PersonID = "P2", Name = "Beta", Vorname = "Berta", Wettkampfnummer = "101", Vereinsnummer = "V01", Teamnummer = 1 },
            new() { PersonID = "P3", Name = "Gamma", Vorname = "Georg", Wettkampfnummer = "101", Vereinsnummer = "V01", Teamnummer = 1 }
        });

        var veranstaltung = new Veranstaltung
        {
            Id = 1,
            Name = "Test Veranstaltung",
            Ort = "München",
            Datum = DateTime.Today,
            VeranstaltungsDefinitionId = 1,
            VeranstaltungsDbPath = veranstaltungsDbPath
        };
        _appDbContext.Veranstaltungen.Add(veranstaltung);
        await _appDbContext.SaveChangesAsync();

        await _veranstaltungsService.LoadVeranstaltungAsync(1);

        // Add Wettkaempfe, Disziplinen, and Ergebnisse to the Veranstaltung Db Context
        await using (var vContext = new VeranstaltungsDbContext(veranstaltungsDbPath))
        {
            vContext.Wettkaempfe.Add(new Wettkampf
            {
                Id = 1,
                VeranstaltungsDefinitionId = 1,
                Wettkampfnummer = "101",
                Wettkampfname = "WK 101",
                TeamStärke = 2,
                TeamStärkeMax = 4,
                Disziplinen = [1, 2]
            });
            vContext.Disziplinen.AddRange(
                new Disziplin { Id = 1, Name = "Boden", Format = "00.00" },
                new Disziplin { Id = 2, Name = "Sprung", Format = "00.00" }
            );

            // Add scores:
            // P1: Boden = 10.00, Sprung = 20.00 -> Total = 30.00
            // P2: Boden = 20.00, Sprung = 10.00 -> Total = 30.00
            // P3: Boden = 5.00,  Sprung = 5.00  -> Total = 10.00
            //
            // Best 2 at Boden: P2 (20.00) + P1 (10.00) = 30.00
            // Best 2 at Sprung: P1 (20.00) + P2 (10.00) = 30.00
            // Team Total = 30.00 + 30.00 = 60.00
            vContext.Ergebnisse.AddRange(
                new Ergebnis { PersonId = "P1", Disziplin = "Boden", Wert = 10.00m },
                new Ergebnis { PersonId = "P1", Disziplin = "Sprung", Wert = 20.00m },
                new Ergebnis { PersonId = "P2", Disziplin = "Boden", Wert = 20.00m },
                new Ergebnis { PersonId = "P2", Disziplin = "Sprung", Wert = 10.00m },
                new Ergebnis { PersonId = "P3", Disziplin = "Boden", Wert = 5.00m },
                new Ergebnis { PersonId = "P3", Disziplin = "Sprung", Wert = 5.00m }
            );

            await vContext.SaveChangesAsync();
        }

        // Generate PDF
        var resultUrl = await _teilnehmerlistenService.SiegerlisteMannschaft(seitenUmbruch: false, mitTabelle: true);

        Assert.NotNull(resultUrl);
        Assert.StartsWith("/pdf/", resultUrl);

        var generatedFilePath = Path.Combine(_env.WebRootPath, "pdf", "Mannschafts-Siegerliste.pdf");
        Assert.True(File.Exists(generatedFilePath));
        Assert.True(new FileInfo(generatedFilePath).Length > 0);

        using (var pdfDoc = UglyToad.PdfPig.PdfDocument.Open(generatedFilePath))
        {
            var page = pdfDoc.GetPage(1);
            var text = page.Text;
            Assert.Contains("1. Platz: TSV Test – Mannschaft 1", text);
            Assert.Contains("Anton Alpha", text);
            Assert.Contains("Berta Beta", text);
            Assert.Contains("Georg Gamma", text);
            Assert.Contains("Mannschaft", text);
            Assert.Contains("60.00", text);
        }
    }

    [Fact]
    public async Task SiegerlisteMannschaft_RanksMultipleTeamsCorrectly()
    {
        // 1. Setup Definition and Clubs in AppData
        var definition = new VeranstaltungsDefinition
        {
            Id = 2,
            Name = "Multi Team Cup"
        };
        _appDbContext.VeranstaltungsDefinitionen.Add(definition);

        var verein1 = new Verein { VereinsID = "V01", Vereinsnummer = "V01", Vereinskurzname = "TSV Alpha" };
        var verein2 = new Verein { VereinsID = "V02", Vereinsnummer = "V02", Vereinskurzname = "TSV Beta" };
        _appDbContext.Vereine.AddRange(verein1, verein2);
        await _appDbContext.SaveChangesAsync();

        // 2. Setup Veranstaltung
        var veranstaltungsDbPath = await _veranstaltungsDbService.CreateVeranstaltungsDb(new Veranstaltung
        {
            Id = 2,
            Name = "Multi Team Veranstaltung",
            Ort = "Nürnberg",
            Datum = DateTime.Today,
            VeranstaltungsDefinitionId = 2
        }, new List<Teilnehmer>
        {
            // Team Alpha 1 (Teamstärke = 1)
            new() { PersonID = "PA1", Name = "Eins", Vorname = "Adam", Wettkampfnummer = "201", Vereinsnummer = "V01", Teamnummer = 1 },
            // Team Beta 1
            new() { PersonID = "PB1", Name = "Zwei", Vorname = "Bert", Wettkampfnummer = "201", Vereinsnummer = "V02", Teamnummer = 1 }
        });

        var veranstaltung = new Veranstaltung
        {
            Id = 2,
            Name = "Multi Team Veranstaltung",
            Ort = "Nürnberg",
            Datum = DateTime.Today,
            VeranstaltungsDefinitionId = 2,
            VeranstaltungsDbPath = veranstaltungsDbPath
        };
        _appDbContext.Veranstaltungen.Add(veranstaltung);
        await _appDbContext.SaveChangesAsync();

        await _veranstaltungsService.LoadVeranstaltungAsync(2);

        await using (var vContext = new VeranstaltungsDbContext(veranstaltungsDbPath))
        {
            vContext.Wettkaempfe.Add(new Wettkampf
            {
                Id = 2,
                VeranstaltungsDefinitionId = 2,
                Wettkampfnummer = "201",
                Wettkampfname = "WK 201",
                TeamStärke = 1,
                TeamStärkeMax = 2,
                Disziplinen = [1]
            });
            vContext.Disziplinen.Add(new Disziplin { Id = 1, Name = "Boden", Format = "00.00" });

            // PA1 (Alpha 1): Boden = 12.00
            // PB1 (Beta 1): Boden = 15.50
            vContext.Ergebnisse.AddRange(
                new Ergebnis { PersonId = "PA1", Disziplin = "Boden", Wert = 12.00m },
                new Ergebnis { PersonId = "PB1", Disziplin = "Boden", Wert = 15.50m }
            );
            await vContext.SaveChangesAsync();
        }

        var resultUrl = await _teilnehmerlistenService.SiegerlisteMannschaft(seitenUmbruch: false, mitTabelle: false);
        Assert.NotNull(resultUrl);

        var generatedFilePath = Path.Combine(_env.WebRootPath, "pdf", "Mannschafts-Siegerliste.pdf");
        Assert.True(File.Exists(generatedFilePath));

        using (var pdfDoc = UglyToad.PdfPig.PdfDocument.Open(generatedFilePath))
        {
            var page = pdfDoc.GetPage(1);
            var text = page.Text;
            // TSV Beta 1 should be 1. Platz, TSV Alpha 1 should be 2. Platz
            Assert.Contains("1. Platz: TSV Beta – Mannschaft 1", text);
            Assert.Contains("2. Platz: TSV Alpha – Mannschaft 1", text);
        }
    }

    [Fact]
    public async Task SiegerlisteMannschaft_HandlesTeamWithMoreMembersThanTeamStrength_AndGeneratesPdf()
    {
        var definition = new VeranstaltungsDefinition
        {
            Id = 3,
            Name = "Team Streichergebnis Cup"
        };
        _appDbContext.VeranstaltungsDefinitionen.Add(definition);

        var verein = new Verein { VereinsID = "V01", Vereinsnummer = "V01", Vereinskurzname = "TSV Turnen" };
        _appDbContext.Vereine.Add(verein);
        await _appDbContext.SaveChangesAsync();

        var veranstaltungsDbPath = await _veranstaltungsDbService.CreateVeranstaltungsDb(new Veranstaltung
        {
            Id = 3,
            Name = "Team Streichergebnis Veranstaltung",
            Ort = "Augsburg",
            Datum = DateTime.Today,
            VeranstaltungsDefinitionId = 3
        }, new List<Teilnehmer>
        {
            new() { PersonID = "P1", Name = "Eins", Vorname = "Anna", Wettkampfnummer = "301", Vereinsnummer = "V01", Teamnummer = 1 },
            new() { PersonID = "P2", Name = "Zwei", Vorname = "Bea", Wettkampfnummer = "301", Vereinsnummer = "V01", Teamnummer = 1 },
            new() { PersonID = "P3", Name = "Drei", Vorname = "Clara", Wettkampfnummer = "301", Vereinsnummer = "V01", Teamnummer = 1 },
            new() { PersonID = "P4", Name = "Vier", Vorname = "Dora", Wettkampfnummer = "301", Vereinsnummer = "V01", Teamnummer = 1 }
        });

        var veranstaltung = new Veranstaltung
        {
            Id = 3,
            Name = "Team Streichergebnis Veranstaltung",
            Ort = "Augsburg",
            Datum = DateTime.Today,
            VeranstaltungsDefinitionId = 3,
            VeranstaltungsDbPath = veranstaltungsDbPath
        };
        _appDbContext.Veranstaltungen.Add(veranstaltung);
        await _appDbContext.SaveChangesAsync();

        await _veranstaltungsService.LoadVeranstaltungAsync(3);

        await using (var vContext = new VeranstaltungsDbContext(veranstaltungsDbPath))
        {
            vContext.Wettkaempfe.Add(new Wettkampf
            {
                Id = 3,
                VeranstaltungsDefinitionId = 3,
                Wettkampfnummer = "301",
                Wettkampfname = "WK 301",
                TeamStärke = 2,
                TeamStärkeMax = 4,
                Disziplinen = [1, 2]
            });
            vContext.Disziplinen.AddRange(
                new Disziplin { Id = 1, Name = "Sprung", Format = "00.00" },
                new Disziplin { Id = 2, Name = "Barren", Format = "00.00" }
            );

            // Sprung best 2: P1 (15.00), P2 (14.00) -> 29.00 (P3: 13.00 and P4: 12.00 strikethrough)
            // Barren best 2: P4 (16.00), P3 (15.50) -> 31.50 (P1: 10.00 and P2: 11.00 strikethrough)
            // Total = 29.00 + 31.50 = 60.50
            vContext.Ergebnisse.AddRange(
                new Ergebnis { PersonId = "P1", Disziplin = "Sprung", Wert = 15.00m },
                new Ergebnis { PersonId = "P1", Disziplin = "Barren", Wert = 10.00m },
                new Ergebnis { PersonId = "P2", Disziplin = "Sprung", Wert = 14.00m },
                new Ergebnis { PersonId = "P2", Disziplin = "Barren", Wert = 11.00m },
                new Ergebnis { PersonId = "P3", Disziplin = "Sprung", Wert = 13.00m },
                new Ergebnis { PersonId = "P3", Disziplin = "Barren", Wert = 15.50m },
                new Ergebnis { PersonId = "P4", Disziplin = "Sprung", Wert = 12.00m },
                new Ergebnis { PersonId = "P4", Disziplin = "Barren", Wert = 16.00m }
            );
            await vContext.SaveChangesAsync();
        }

        var resultUrl = await _teilnehmerlistenService.SiegerlisteMannschaft(seitenUmbruch: false, mitTabelle: true);
        Assert.NotNull(resultUrl);

        var generatedFilePath = Path.Combine(_env.WebRootPath, "pdf", "Mannschafts-Siegerliste.pdf");
        Assert.True(File.Exists(generatedFilePath));

        using (var pdfDoc = UglyToad.PdfPig.PdfDocument.Open(generatedFilePath))
        {
            var page = pdfDoc.GetPage(1);
            var text = page.Text;
            Assert.Contains("1. Platz: TSV Turnen – Mannschaft 1", text);
            Assert.Contains("Anna Eins", text);
            Assert.Contains("Bea Zwei", text);
            Assert.Contains("Clara Drei", text);
            Assert.Contains("Dora Vier", text);
            Assert.Contains("60.50", text);
        }
    }

    private sealed class TestFileService : FileService
    {
        private readonly string _root;

        public TestFileService(string root)
        {
            _root = root;
        }

        public new string AppDataPath => _root;
        public new string StdVeranstalungsPath => Path.Combine(_root, "Veranstaltungen");
        public new string StdVeranstaltungsDefinitionenPath => Path.Combine(_root, "Veranstaltungsdefinitionen");
    }

    private sealed class TestDbContextFactory : IDbContextFactory<AppDataDbContext>
    {
        private readonly DbContextOptions<AppDataDbContext> _options;

        public TestDbContextFactory(DbContextOptions<AppDataDbContext> options)
        {
            _options = options;
        }

        public AppDataDbContext CreateDbContext() => new(_options);
        public Task<AppDataDbContext> CreateDbContextAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(new AppDataDbContext(_options));
    }

    private sealed class TestWebHostEnvironment : IWebHostEnvironment
    {
        public TestWebHostEnvironment(string root)
        {
            ContentRootPath = root;
            WebRootPath = Path.Combine(root, "wwwroot");
            Directory.CreateDirectory(WebRootPath);
        }

        public string EnvironmentName { get; set; } = "Development";
        public string ApplicationName { get; set; } = "WtkApp.Tests";
        public string WebRootPath { get; set; }
        public IFileProvider WebRootFileProvider { get; set; } = null!;
        public string ContentRootPath { get; set; }
        public IFileProvider ContentRootFileProvider { get; set; } = null!;
    }
}
