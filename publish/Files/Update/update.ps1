# Update-Skript für WtkApp (Windows). Wird von UpdateInstallService aus dem entpackten Archiv
# der neuen Version gestartet. Parameter nicht umbenennen, nur optionale ergänzen.
param(
    [Parameter(Mandatory)][int]$AppPid,
    [Parameter(Mandatory)][string]$Quelle,
    [Parameter(Mandatory)][string]$Ziel,
    [Parameter(Mandatory)][string]$Exe,
    [switch]$Elevate,
    [string]$Log
)

$ErrorActionPreference = 'Stop'
if (-not $Log) { $Log = Join-Path ([System.IO.Path]::GetTempPath()) 'wtkapp-update.log' }
Start-Transcript -Path $Log -Append | Out-Null
$exePfad = Join-Path $Ziel $Exe
try {
    Wait-Process -Id $AppPid -Timeout 120 -ErrorAction SilentlyContinue
    Start-Sleep -Seconds 1
    $rcArgs = @($Quelle, $Ziel, '/E', '/R:5', '/W:2', '/NFL', '/NDL', '/NP') | ForEach-Object { '"' + $_ + '"' }
    $startArgs = @{ FilePath = 'robocopy.exe'; ArgumentList = $rcArgs; Wait = $true; PassThru = $true; WindowStyle = 'Hidden' }
    if ($Elevate) { $startArgs.Verb = 'RunAs' }
    $p = Start-Process @startArgs
    if ($p.ExitCode -ge 8) { throw "robocopy fehlgeschlagen (Exitcode $($p.ExitCode))" }
    Write-Output 'Update erfolgreich kopiert.'
}
catch {
    Write-Output "Update fehlgeschlagen: $_"
}
finally {
    Start-Process -FilePath $exePfad -WorkingDirectory $Ziel
    Stop-Transcript | Out-Null
}
