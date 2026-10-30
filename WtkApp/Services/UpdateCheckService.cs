using System.Net.Http.Json;
using System.Reflection;
using System.Text.RegularExpressions;

namespace WtkApp.Services;

/// <summary>
/// Prüft beim Start, ob auf Codeberg eine neuere Version veröffentlicht wurde.
/// </summary>
public partial class UpdateCheckService(ILogger<UpdateCheckService> logger) : BackgroundService
{
	private const string ApiBase = "https://codeberg.org/api/v1/repos/Charrina/WtkBlazorApp/contents/publish/";
	public const string DownloadBase = "https://codeberg.org/Charrina/WtkBlazorApp/src/branch/main/publish/";
	public const string RawBase = "https://codeberg.org/Charrina/WtkBlazorApp/raw/branch/main/publish/";

	public bool NeuereVersionVerfuegbar { get; private set; }
	public Version? NeuesteVersion { get; private set; }
	public string DownloadUrl => DownloadBase + PlatformFolder + "/output";

	/// <summary>Dateiname des Archivs (zip/tar.gz) der neuesten Version für das automatische Update.</summary>
	public string? ArchivName { get; private set; }
	public string? ArchivUrl => ArchivName is null ? null : RawBase + PlatformFolder + "/output/" + Uri.EscapeDataString(ArchivName);
	public string? HashUrl => ArchivUrl is null ? null : ArchivUrl + ".sha256";

	private static string ArchivSuffix => OperatingSystem.IsWindows() ? ".zip" : "_linux-x64.tar.gz";

	private static string PlatformFolder => OperatingSystem.IsWindows() ? "Windows" : "Linux";

	[GeneratedRegex(@"_(\d+\.\d+\.\d+(?:\.\d+)?)", RegexOptions.IgnoreCase)]
	private static partial Regex VersionRegex();

	private sealed record ContentEntry(string Name, string Type);

	protected override async Task ExecuteAsync(CancellationToken stoppingToken)
	{
		try
		{
			using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
			http.DefaultRequestHeaders.UserAgent.ParseAdd("WtkApp-UpdateCheck");
			var entries = await http.GetFromJsonAsync<List<ContentEntry>>(
				ApiBase + PlatformFolder + "/output?ref=main", stoppingToken) ?? [];

			Version? latest = null;
			Version? latestArchiv = null;
			string? archivName = null;
			foreach (var e in entries.Where(e => e.Type == "file"))
			{
				var m = VersionRegex().Match(e.Name);
				if (!m.Success || !Version.TryParse(m.Groups[1].Value, out var v)) continue;
				if (latest is null || v > latest)
					latest = v;
				if (e.Name.StartsWith("WtkApp_", StringComparison.OrdinalIgnoreCase)
					&& e.Name.EndsWith(ArchivSuffix, StringComparison.OrdinalIgnoreCase)
					&& (latestArchiv is null || v > latestArchiv))
				{
					latestArchiv = v;
					archivName = e.Name;
				}
			}
			ArchivName = latestArchiv is not null && latestArchiv == latest ? archivName : null;

			var current = Normalize(typeof(Program).Assembly.GetName().Version);
			NeuesteVersion = latest;
			NeuereVersionVerfuegbar = latest is not null && current is not null && Normalize(latest) > current;
			logger.LogInformation("Update-Check: aktuell {Current}, neueste {Latest}", current, latest);
		}
		catch (Exception ex) when (ex is not OperationCanceledException)
		{
			logger.LogWarning(ex, "Update-Check fehlgeschlagen");
		}
	}

	private static Version? Normalize(Version? v) =>
		v is null ? null : new Version(v.Major, v.Minor, Math.Max(v.Build, 0), Math.Max(v.Revision, 0));
}
