using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;
using QuestPDF.Infrastructure;
using WtkApp.Components;
using WtkApp.Models;
using WtkApp.Services;

var builder = WebApplication.CreateBuilder(args);

const string AuthScheme = CookieAuthenticationDefaults.AuthenticationScheme;

// Add services to the container.
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();
builder.Services.AddCascadingAuthenticationState();

builder.Services
    .AddAuthentication(AuthScheme)
    .AddCookie(AuthScheme, options =>
    {
        options.LoginPath = "/benutzer/anmeldung";
        options.AccessDeniedPath = "/benutzer/anmeldung";
        options.SlidingExpiration = true;
    });
builder.Services.AddAuthorization();
builder.Services.AddHttpContextAccessor();

builder.Services.AddScoped<WtkApp.Models.Dto.WtkCreateState>();
builder.Services.AddSingleton<WtkApp.Services.FileService>();
builder.Services.AddSingleton<WtkApp.Services.UpdateCheckService>();
builder.Services.AddSingleton<WtkApp.Services.UpdateInstallService>();
builder.Services.AddHostedService(sp => sp.GetRequiredService<WtkApp.Services.UpdateCheckService>());
builder.Services.AddSingleton<WtkApp.Services.Data.VeranstaltungsDefinitionJsonStore>();
builder.Services.AddSingleton<WtkApp.Services.VeranstaltungsDbService>();
builder.Services.AddSingleton<WtkApp.Services.TextVariablenService>();
builder.Services.AddSingleton<WtkApp.Services.AutoRiegenEinteilung>();
builder.Services.AddSingleton<WtkApp.Services.ReachabilityService>();

var fileService = new FileService();
Directory.CreateDirectory(fileService.AppDataPath);
fileService.CopyDefaultFiles();
var dbPath = fileService.AppDbPath;
builder.Services.AddDbContext<WtkApp.Services.Data.AppDataDbContext>(options =>
    options.UseSqlite($"Data Source={dbPath}"),
    optionsLifetime: ServiceLifetime.Singleton);
builder.Services.AddDbContextFactory<WtkApp.Services.Data.AppDataDbContext>(options =>
    options.UseSqlite($"Data Source={dbPath}"));
builder.Services.AddScoped<WtkApp.Services.Data.AppDataRepo>();
builder.Services.AddScoped<WtkApp.Services.RiegenlaufService>();
builder.Services.AddScoped<WtkApp.Services.RiegenlaufPdfService>();
builder.Services.AddScoped<WtkApp.Services.UrkundenPdfService>();
builder.Services.AddScoped<WtkApp.Services.PrintPdfService>();
builder.Services.AddScoped<WtkApp.Services.TeilnehmerlistenService>();
builder.Services.AddScoped<WtkApp.Services.TeilnehmerImport.TeilnehmerImportService>();
builder.Services.AddScoped<WtkApp.Services.TeilnehmerImport.TeilnehmerParseService>();
builder.Services.AddScoped<WtkApp.Services.TeilnehmerImport.ITeilnehmerDateiParser, WtkApp.Services.TeilnehmerImport.XlsxTeilnehmerDateiParser>();
builder.Services.AddScoped<WtkApp.Services.TeilnehmerImport.ITeilnehmerDateiParser, WtkApp.Services.TeilnehmerImport.CsvTeilnehmerDateiParser>();
builder.Services.AddScoped<WtkApp.Services.TeilnehmerImport.ITeilnehmerDateiParser, WtkApp.Services.TeilnehmerImport.OdtTeilnehmerDateiParser>();
builder.Services.AddScoped<WtkApp.Services.TeilnehmerImport.ITeilnehmerDateiParser, WtkApp.Services.TeilnehmerImport.TxtTeilnehmerDateiParser>();
builder.Services.AddScoped<WtkApp.Services.TeilnehmerImport.ITeilnehmerDateiParser, WtkApp.Services.TeilnehmerImport.PdfTeilnehmerDateiParser>();
builder.Services.AddScoped<WtkApp.Services.QrCodeService>();

builder.Services.AddSingleton<WtkApp.Services.VeranstaltungsService>();

QuestPDF.Settings.License = LicenseType.Community;

var app = builder.Build();
using (var scope = app.Services.CreateScope())
{
    var appDataDbContext = scope.ServiceProvider.GetRequiredService<WtkApp.Services.Data.AppDataDbContext>();
    appDataDbContext.Initialize();
}

app.Urls.Clear();
app.Urls.Add("http://*:80");


// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
//app.UseHttpsRedirection();

app.UseAuthentication();
app.Use(async (context, next) =>
{
    Guid parsedKey = Guid.Empty;
    var hasKey = context.Request.Query.TryGetValue("key", out var keyValues)
                 && Guid.TryParse(keyValues.FirstOrDefault(), out parsedKey);

    if (IsLocalhostRequest(context.Request))
    {
        if (context.User.Identity?.IsAuthenticated != true || !context.User.IsInRole(NutzerRolle.Admin.ToString()))
        {
            await SignInAsync(context, "localhost", NutzerRolle.Admin.ToString());
        }
    }
    else if (context.Request.Path.Equals("/benutzer/anmeldung", StringComparison.OrdinalIgnoreCase) && hasKey)
    {
        var dbService = context.RequestServices.GetRequiredService<VeranstaltungsDbService>();

        if (dbService.IsVeranstaltungOpen)
        {
            var benutzer = dbService.LoadBenutzer().FirstOrDefault(x => x.Key == parsedKey);
            if (benutzer is not null)
            {
                var currentName = context.User.Identity?.Name;
                var currentRole = context.User.Claims.FirstOrDefault(c => c.Type == ClaimTypes.Role)?.Value;
                var targetRole = benutzer.Rolle.ToString();

                if (context.User.Identity?.IsAuthenticated != true
                    || !string.Equals(currentName, benutzer.Benutzername, StringComparison.Ordinal)
                    || !string.Equals(currentRole, targetRole, StringComparison.Ordinal))
                {
                    await SignInAsync(context, benutzer.Benutzername, targetRole, benutzer.Id);
                }
            }
        }
    }
    else if (context.User.Identity?.IsAuthenticated != true && hasKey)
    {
        var dbService = context.RequestServices.GetRequiredService<VeranstaltungsDbService>();

        if (dbService.IsVeranstaltungOpen)
        {
            var benutzer = dbService.LoadBenutzer().FirstOrDefault(x => x.Key == parsedKey);
            if (benutzer is not null)
            {
                await SignInAsync(context, benutzer.Benutzername, benutzer.Rolle.ToString(), benutzer.Id);
            }
        }
    }

    await next();
});
app.UseAntiforgery();
app.UseAuthorization();

app.UseStaticFiles();
app.MapStaticAssets();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();

static bool IsLocalhostRequest(HttpRequest request)
{
    if (request.Host.Host.Equals("localhost", StringComparison.OrdinalIgnoreCase))
    {
        return true;
    }

    if (request.Host.Host.Equals("127.0.0.1", StringComparison.OrdinalIgnoreCase))
    {
        return true;
    }

    return request.Host.Host.Equals("::1", StringComparison.OrdinalIgnoreCase);
}

static async Task SignInAsync(HttpContext context, string username, string role, int? benutzerId = null)
{
    var claims = new List<Claim>
    {
        new(ClaimTypes.Name, username),
        new(ClaimTypes.Role, role)
    };

    if (benutzerId.HasValue)
        claims.Add(new Claim(ClaimTypes.NameIdentifier, benutzerId.Value.ToString()));

    var identity = new ClaimsIdentity(claims, AuthScheme);
    var principal = new ClaimsPrincipal(identity);

    await context.SignInAsync(AuthScheme, principal);
    context.User = principal;
}
