using System.Diagnostics;
using System.Formats.Tar;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;

namespace WtkApp.Services;

/// <summary>
/// Lädt das Archiv der neuesten Version herunter, prüft den SHA256-Hash, entpackt es und
/// übergibt an ein Update-Skript. Das Skript wartet auf das Ende der App, kopiert die neuen
/// Dateien ins Programmverzeichnis (bei Bedarf mit erhöhten Rechten) und startet die App neu.
/// Der Ablauf ist für Windows und Linux identisch, nur das Skript ist plattformspezifisch.
/// </summary>
public class UpdateInstallService(
	UpdateCheckService updateCheck,
	IHostApplicationLifetime lifetime,
	ILogger<UpdateInstallService> logger)
{
	private int _laeuft;

	public bool LaeuftGerade => _laeuft == 1;
	public double Fortschritt { get; private set; }
	public string? Status { get; private set; }
	public event Action? Changed;

	public bool UpdateMoeglich => updateCheck.NeuereVersionVerfuegbar && updateCheck.ArchivUrl is not null;

	public async Task DownloadUndInstallierenAsync(CancellationToken ct = default)
	{
		if (!UpdateMoeglich)
			throw new InvalidOperationException("Kein installierbares Update verfügbar.");
		if (Interlocked.Exchange(ref _laeuft, 1) == 1)
			return;

		var arbeitsDir = Path.Combine(Path.GetTempPath(), "wtkapp-update-" + Guid.NewGuid().ToString("N"));
		try
		{
			Directory.CreateDirectory(arbeitsDir);
			using var http = new HttpClient { Timeout = TimeSpan.FromMinutes(10) };
			http.DefaultRequestHeaders.UserAgent.ParseAdd("WtkApp-Updater");

			SetStatus("Lade Prüfsumme…", 0);
			var hashText = await http.GetStringAsync(updateCheck.HashUrl, ct);
			var erwarteterHash = hashText.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).FirstOrDefault()
				?? throw new InvalidOperationException("Hash-Datei ist leer.");

			var archivPfad = Path.Combine(arbeitsDir, updateCheck.ArchivName!);
			await DownloadAsync(http, updateCheck.ArchivUrl!, archivPfad, ct);

			SetStatus("Prüfe Download…", 1);
			await using (var fs = File.OpenRead(archivPfad))
			{
				var hash = Convert.ToHexString(await SHA256.HashDataAsync(fs, ct));
				if (!hash.Equals(erwarteterHash, StringComparison.OrdinalIgnoreCase))
					throw new InvalidOperationException("SHA256-Prüfsumme stimmt nicht überein. Update abgebrochen.");
			}

			SetStatus("Entpacke…", 1);
			var entpacktDir = Path.Combine(arbeitsDir, "neu");
			Directory.CreateDirectory(entpacktDir);
			if (archivPfad.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
			{
				ZipFile.ExtractToDirectory(archivPfad, entpacktDir);
			}
			else
			{
				await using var fs = File.OpenRead(archivPfad);
				await using var gz = new GZipStream(fs, CompressionMode.Decompress);
				await TarFile.ExtractToDirectoryAsync(gz, entpacktDir, overwriteFiles: true, ct);
			}

			var exeName = Path.GetFileName(Environment.ProcessPath) ?? (OperatingSystem.IsWindows() ? "WtkApp.exe" : "WtkApp");
			var quellDir = FindeAppVerzeichnis(entpacktDir, exeName)
				?? throw new InvalidOperationException($"'{exeName}' wurde im Archiv nicht gefunden.");

			var zielDir = Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory);
			// Bevorzugt das Skript der neuen Version, damit Fixes am Updater sofort greifen.
			var skriptName = OperatingSystem.IsWindows() ? "update.ps1" : "update.sh";
			var skript = new[] { quellDir, zielDir }
				.Select(d => Path.Combine(d, "Files", "Update", skriptName))
				.FirstOrDefault(File.Exists)
				?? throw new InvalidOperationException($"Update-Skript '{skriptName}' wurde nicht gefunden.");
			// Skript aus dem Arbeitsordner starten, damit es beim Kopieren nicht selbst gesperrt ist.
			var skriptKopie = Path.Combine(arbeitsDir, skriptName);
			File.Copy(skript, skriptKopie, true);
			skript = skriptKopie;

			SetStatus("Starte Installation, die App wird neu gestartet…", 1);
			logger.LogInformation("Starte Update-Skript {Skript} ({Quelle} -> {Ziel})", skript, quellDir, zielDir);
			StarteSkript(skript, quellDir, zielDir, exeName, !IstSchreibbar(zielDir), Path.Combine(arbeitsDir, "update.log"));

			// Kurz warten, damit die Statusmeldung noch beim Browser ankommt.
			await Task.Delay(1000, CancellationToken.None);
			lifetime.StopApplication();
		}
		catch (Exception ex)
		{
			logger.LogError(ex, "Update fehlgeschlagen");
			try { Directory.Delete(arbeitsDir, true); } catch { /* ignorieren */ }
			Interlocked.Exchange(ref _laeuft, 0);
			SetStatus(null, 0);
			throw;
		}
	}

	private async Task DownloadAsync(HttpClient http, string url, string ziel, CancellationToken ct)
	{
		using var resp = await http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct);
		resp.EnsureSuccessStatusCode();
		var total = resp.Content.Headers.ContentLength ?? -1;
		await using var src = await resp.Content.ReadAsStreamAsync(ct);
		await using var dst = File.Create(ziel);
		var buffer = new byte[81920];
		long gelesen = 0;
		var letzteMeldung = -1;
		int n;
		while ((n = await src.ReadAsync(buffer, ct)) > 0)
		{
			await dst.WriteAsync(buffer.AsMemory(0, n), ct);
			gelesen += n;
			if (total <= 0) continue;
			var prozent = (int)(gelesen * 100 / total);
			if (prozent == letzteMeldung) continue;
			letzteMeldung = prozent;
			SetStatus("Lade Update…", prozent / 100d);
		}
	}

	private static string? FindeAppVerzeichnis(string root, string exeName)
	{
		if (File.Exists(Path.Combine(root, exeName))) return root;
		return Directory.EnumerateFiles(root, exeName, SearchOption.AllDirectories)
			.Select(Path.GetDirectoryName)
			.OrderBy(d => d!.Length)
			.FirstOrDefault();
	}

	private static bool IstSchreibbar(string dir)
	{
		try
		{
			var probe = Path.Combine(dir, ".wtkapp-update-probe");
			File.WriteAllText(probe, "");
			File.Delete(probe);
			return true;
		}
		catch
		{
			return false;
		}
	}

	private static void StarteSkript(string skript, string quelle, string ziel, string exeName, bool elevate, string log)
	{
		ProcessStartInfo psi;
		if (OperatingSystem.IsWindows())
		{
			psi = new ProcessStartInfo("powershell.exe") { UseShellExecute = false, CreateNoWindow = true };
			foreach (var a in new[] { "-NoProfile", "-ExecutionPolicy", "Bypass", "-WindowStyle", "Hidden", "-File", skript,
				"-AppPid", Environment.ProcessId.ToString(), "-Quelle", quelle, "-Ziel", ziel, "-Exe", exeName, "-Log", log })
				psi.ArgumentList.Add(a);
			if (elevate) psi.ArgumentList.Add("-Elevate");
		}
		else
		{
			// setsid löst das Skript von der App, damit es deren Beenden überlebt.
			var setsid = File.Exists("/usr/bin/setsid");
			psi = new ProcessStartInfo(setsid ? "/usr/bin/setsid" : "/bin/sh") { UseShellExecute = false };
			if (setsid) psi.ArgumentList.Add("/bin/sh");
			foreach (var a in new[] { skript, Environment.ProcessId.ToString(), quelle, ziel, exeName, elevate ? "1" : "0", log })
				psi.ArgumentList.Add(a);
		}
		Process.Start(psi);
	}

	private void SetStatus(string? status, double fortschritt)
	{
		Status = status;
		Fortschritt = fortschritt;
		Changed?.Invoke();
	}
}
