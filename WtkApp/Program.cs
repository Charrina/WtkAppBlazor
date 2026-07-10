using Microsoft.EntityFrameworkCore;
using WtkApp.Components;
using WtkApp.Services;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

builder.Services.AddScoped<WtkApp.Models.Dto.WtkCreateState>();
builder.Services.AddSingleton<WtkApp.Services.FileService>();
builder.Services.AddSingleton<WtkApp.Services.VeranstaltungsDbService>();
builder.Services.AddSingleton<WtkApp.Services.AutoRiegenEinteilung>();
builder.Services.AddSingleton<WtkApp.Services.ReachabilityService>();

var fileService = new FileService();
Directory.CreateDirectory(fileService.AppDataPath);
var dbPath = fileService.AppDbPath;
builder.Services.AddDbContext<WtkApp.Services.Data.AppDataDbContext>(options =>
    options.UseSqlite($"Data Source={dbPath}"),
    optionsLifetime: ServiceLifetime.Singleton);
builder.Services.AddDbContextFactory<WtkApp.Services.Data.AppDataDbContext>(options =>
    options.UseSqlite($"Data Source={dbPath}"));
builder.Services.AddScoped<WtkApp.Services.Data.AppDataRepo>();
builder.Services.AddScoped<WtkApp.Services.RiegenlaufService>();
builder.Services.AddScoped<WtkApp.Services.RiegenlaufPdfService>();
builder.Services.AddScoped<WtkApp.Services.TeilnehmerlistenService>();
builder.Services.AddScoped<WtkApp.Services.QrCodeService>();

builder.Services.AddSingleton<WtkApp.Services.VeranstaltungsService>();

var app = builder.Build();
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

app.UseAntiforgery();

app.MapStaticAssets();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();
