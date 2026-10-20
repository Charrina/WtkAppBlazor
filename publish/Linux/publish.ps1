$ErrorActionPreference = "Stop"

$scriptDirectory = $PSScriptRoot
$repositoryRoot = Split-Path (Split-Path $scriptDirectory -Parent) -Parent
$outputDirectory = Join-Path $scriptDirectory "output"
$version = if ($env:WTKAPP_VERSION) { $env:WTKAPP_VERSION } else { "1.0.0" }

function Write-LinuxTextFile {
    param(
        [string]$Path,
        [string]$Content
    )

    $normalizedContent = $Content.Replace("`r`n", "`n").Replace("`r", "")
    if (-not $normalizedContent.EndsWith("`n")) {
        $normalizedContent += "`n"
    }
    [System.IO.File]::WriteAllText($Path, $normalizedContent, [System.Text.Encoding]::ASCII)
}

if ($version -notmatch '^[0-9][0-9A-Za-z.+:~\-]*$') {
    throw "Invalid WTKAPP_VERSION: $version"
}

$dotnet = Get-Command dotnet -ErrorAction SilentlyContinue
if (-not $dotnet) {
    throw "The .NET 10 SDK is required."
}

$workDirectory = Join-Path ([System.IO.Path]::GetTempPath()) ("wtkapp-publish-" + [guid]::NewGuid())
$publishDirectory = Join-Path $workDirectory "publish"
$packageRoot = Join-Path $workDirectory "package"
$archiveDirectory = Join-Path $workDirectory "archive"
$packageVersionDirectory = Join-Path $archiveDirectory "WtkApp-$version-linux-x64"

New-Item -ItemType Directory -Path $workDirectory, $outputDirectory -Force | Out-Null

try {
    & dotnet publish (Join-Path $repositoryRoot "WtkApp\WtkApp.csproj") `
        --configuration Release `
        --runtime linux-x64 `
        --self-contained true `
        --output $publishDirectory
    if ($LASTEXITCODE -ne 0) {
        throw "dotnet publish failed with exit code $LASTEXITCODE."
    }

    $debControlDirectory = Join-Path $packageRoot "DEBIAN"
    $appDirectory = Join-Path $packageRoot "opt\wtkapp"
    $binDirectory = Join-Path $packageRoot "usr\bin"
    $desktopDirectory = Join-Path $packageRoot "usr\share\applications"
    New-Item -ItemType Directory -Path $debControlDirectory, $appDirectory, $binDirectory, $desktopDirectory, $packageVersionDirectory | Out-Null
    Copy-Item -Path (Join-Path $publishDirectory "*") -Destination $appDirectory -Recurse -Force
    Copy-Item -Path (Join-Path $publishDirectory "*") -Destination $packageVersionDirectory -Recurse -Force

    $control = @"
Package: wtkapp
Version: $version
Section: web
Priority: optional
Architecture: amd64
Depends: libcap2-bin, xdg-utils
Maintainer: WtkApp
Description: Wettkampfverwaltung als lokale Webanwendung
 Eine lokal gestartete Webanwendung fuer Wettkampfveranstaltungen.
"@
    Write-LinuxTextFile (Join-Path $debControlDirectory "control") $control

    $postInstall = @'
#!/bin/sh
set -e
setcap cap_net_bind_service=+ep /opt/wtkapp/WtkApp
'@
    Write-LinuxTextFile (Join-Path $debControlDirectory "postinst") $postInstall

    $launcher = @'
#!/bin/sh
set -eu

app=/opt/wtkapp/WtkApp
url=http://localhost/
log_dir="${XDG_STATE_HOME:-$HOME/.local/state}/wtkapp"

if timeout 1 bash -c '</dev/tcp/127.0.0.1/80' 2>/dev/null; then
    xdg-open "$url" >/dev/null 2>&1 &
    exit 0
fi

mkdir -p "$log_dir"
nohup "$app" >>"$log_dir/wtkapp.log" 2>&1 </dev/null &
app_pid=$!

attempt=0
until timeout 1 bash -c '</dev/tcp/127.0.0.1/80' 2>/dev/null; do
    if ! kill -0 "$app_pid" 2>/dev/null; then
        echo "WtkApp konnte nicht gestartet werden. Log: $log_dir/wtkapp.log" >&2
        tail -n 40 "$log_dir/wtkapp.log" >&2 || true
        exit 1
    fi
    attempt=$((attempt + 1))
    if [ "$attempt" -ge 30 ]; then
        echo "WtkApp lauscht nach 30 Sekunden noch nicht auf Port 80. Log: $log_dir/wtkapp.log" >&2
        exit 1
    fi
    sleep 1
done

xdg-open "$url" >/dev/null 2>&1 &
'@
    Write-LinuxTextFile (Join-Path $binDirectory "wtkapp") $launcher

    $desktopEntry = @'
[Desktop Entry]
Type=Application
Name=WtkApp
Comment=Wettkampfverwaltung starten
Exec=/usr/bin/wtkapp
Icon=applications-internet
Terminal=false
Categories=Office;
'@
    Write-LinuxTextFile (Join-Path $desktopDirectory "wtkapp.desktop") $desktopEntry

    $installReadme = @'
WtkApp fuer Linux x64

Starten:
  ./WtkApp

Die App lauscht auf allen Netzwerkschnittstellen an TCP-Port 80.
Der Start als normaler Benutzer benoetigt die Linux-Dateiberechtigung
cap_net_bind_service. Unterstuetzt das Dateisystem keine Dateicapabilities,
ist stattdessen eine gezielte Systemkonfiguration erforderlich.

Nach dem Start:
  Browser auf demselben Rechner: http://localhost
  Andere Rechner: http://<IP-Adresse-des-Linux-Rechners>

Die Firewall des Linux-Rechners muss TCP-Port 80 freigeben.
'@
    Write-LinuxTextFile (Join-Path $packageVersionDirectory "README-Linux.txt") $installReadme

    $debPath = Join-Path $outputDirectory "wtkapp_${version}_amd64.deb"
    $archivePath = Join-Path $outputDirectory "WtkApp_${version}_linux-x64.tar.gz"

    $isWindows = [System.Runtime.InteropServices.RuntimeInformation]::IsOSPlatform([System.Runtime.InteropServices.OSPlatform]::Windows)
    if ($isWindows) {
        $wsl = Get-Command wsl.exe -ErrorAction SilentlyContinue
        if (-not $wsl) {
            throw "WSL with a Linux distribution is required to create the .deb and .tar.gz packages from Windows."
        }

        $linuxWorkDirectory = (& wsl.exe --exec wslpath -a $workDirectory | Select-Object -Last 1).Trim()
        if ($LASTEXITCODE -ne 0 -or -not $linuxWorkDirectory) {
            throw "Could not translate the temporary directory to a WSL path."
        }
        $linuxOutputDirectory = (& wsl.exe --exec wslpath -a $outputDirectory | Select-Object -Last 1).Trim()
        if ($LASTEXITCODE -ne 0 -or -not $linuxOutputDirectory) {
            throw "Could not translate the output directory to a WSL path."
        }
        $linuxDebPath = "$linuxOutputDirectory/" + [System.IO.Path]::GetFileName($debPath)
        $linuxArchivePath = "$linuxOutputDirectory/" + [System.IO.Path]::GetFileName($archivePath)
        $linuxWorkQuoted = "'" + $linuxWorkDirectory.Replace("'", "'\''") + "'"
        $linuxDebPathQuoted = "'" + $linuxDebPath.Replace("'", "'\''") + "'"
        $linuxArchivePathQuoted = "'" + $linuxArchivePath.Replace("'", "'\''") + "'"

        $linuxCommand = @"
set -euo pipefail
command -v dpkg-deb >/dev/null
command -v tar >/dev/null
work=$linuxWorkQuoted
tmp=`$(mktemp -d)
trap 'rm -rf "`$tmp"' EXIT
mkdir -p "`$tmp/package" "`$tmp/archive"
cp -a "`$work/package/." "`$tmp/package/"
cp -a "`$work/archive/." "`$tmp/archive/"
find "`$tmp/package" -type d -exec chmod 755 {} +
find "`$tmp/package" -type f -exec chmod 644 {} +
find "`$tmp/archive" -type d -exec chmod 755 {} +
find "`$tmp/archive" -type f -exec chmod 644 {} +
chmod 755 "`$tmp/package/DEBIAN/postinst" "`$tmp/package/usr/bin/wtkapp" "`$tmp/package/opt/wtkapp/WtkApp" "`$tmp/archive/WtkApp-$version-linux-x64/WtkApp"
dpkg-deb --build --root-owner-group "`$tmp/package" $linuxDebPathQuoted
tar -czf $linuxArchivePathQuoted -C "`$tmp/archive" "WtkApp-$version-linux-x64"
"@
        $linuxCommand = $linuxCommand -replace "`r", ""
        & wsl.exe --exec bash -lc $linuxCommand
        if ($LASTEXITCODE -ne 0) {
            throw "WSL package creation failed with exit code $LASTEXITCODE."
        }
    }
    else {
        foreach ($tool in @("dpkg-deb", "tar", "chmod")) {
            if (-not (Get-Command $tool -ErrorAction SilentlyContinue)) {
                throw "$tool is required to create the Linux packages."
            }
        }
        & find $packageRoot -type d -exec chmod 755 {} +
        if ($LASTEXITCODE -ne 0) {
            throw "Could not set package directory permissions."
        }
        & find $packageRoot -type f -exec chmod 644 {} +
        if ($LASTEXITCODE -ne 0) {
            throw "Could not set package file permissions."
        }
        & find $packageVersionDirectory -type d -exec chmod 755 {} +
        if ($LASTEXITCODE -ne 0) {
            throw "Could not set archive directory permissions."
        }
        & find $packageVersionDirectory -type f -exec chmod 644 {} +
        if ($LASTEXITCODE -ne 0) {
            throw "Could not set archive file permissions."
        }
        & chmod 755 (Join-Path $debControlDirectory "postinst") (Join-Path $binDirectory "wtkapp") (Join-Path $appDirectory "WtkApp") (Join-Path $packageVersionDirectory "WtkApp")
        if ($LASTEXITCODE -ne 0) {
            throw "chmod failed with exit code $LASTEXITCODE."
        }
        & dpkg-deb --build --root-owner-group $packageRoot $debPath
        if ($LASTEXITCODE -ne 0) {
            throw "dpkg-deb failed with exit code $LASTEXITCODE."
        }
        & tar -czf $archivePath -C $archiveDirectory "WtkApp-$version-linux-x64"
        if ($LASTEXITCODE -ne 0) {
            throw "tar failed with exit code $LASTEXITCODE."
        }
    }

    Write-Output "Created:"
    Write-Output "  $debPath"
    Write-Output "  $archivePath"
}
finally {
    if (Test-Path -LiteralPath $workDirectory) {
        Remove-Item -LiteralPath $workDirectory -Recurse -Force
    }
}
