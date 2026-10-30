$ErrorActionPreference = "Stop"

$scriptDirectory = $PSScriptRoot
$repositoryRoot = Split-Path (Split-Path $scriptDirectory -Parent) -Parent
$projectPath = Join-Path $repositoryRoot "WtkApp\WtkApp.csproj"
$outputDirectory = Join-Path $scriptDirectory "output"
$runtime = "win-x64"

$dotnet = Get-Command dotnet -ErrorAction SilentlyContinue
if (-not $dotnet) {
    throw "The .NET 10 SDK is required."
}

$iscc = Get-Command iscc.exe -ErrorAction SilentlyContinue
if ($iscc) {
    $isccPath = $iscc.Source
}
else {
    $isccPath = @(
        "${env:ProgramFiles(x86)}\Inno Setup 7\ISCC.exe",
        "$env:ProgramFiles\Inno Setup 7\ISCC.exe",
        "$env:LOCALAPPDATA\Programs\Inno Setup 7\ISCC.exe"
    ) | Where-Object { $_ -and (Test-Path -LiteralPath $_) } | Select-Object -First 1
}
if (-not $isccPath) {
    throw "Inno Setup 7 (ISCC.exe) is required. Install it from https://jrsoftware.org/isinfo.php or e.g. 'winget install JRSoftware.InnoSetup'."
}

$versionOutput = & dotnet msbuild $projectPath -nologo -getProperty:Version `
    -property:Configuration=Release -property:RuntimeIdentifier=$runtime -property:SelfContained=true
if ($LASTEXITCODE -ne 0) {
    throw "Could not read the project version from '$projectPath' (exit code $LASTEXITCODE)."
}
$version = ($versionOutput -join "`n").Trim()
if ($version -notmatch '^[0-9][0-9A-Za-z.+\-]*$') {
    throw "Invalid project Version in '$projectPath': $version"
}

$workDirectory = Join-Path ([System.IO.Path]::GetTempPath()) ("wtkapp-publish-" + [guid]::NewGuid())
$publishDirectory = Join-Path $workDirectory "publish"

New-Item -ItemType Directory -Path $workDirectory, $outputDirectory -Force | Out-Null

try {
    & dotnet publish $projectPath `
        --configuration Release `
        --runtime $runtime `
        --self-contained true `
        --output $publishDirectory
    if ($LASTEXITCODE -ne 0) {
        throw "dotnet publish failed with exit code $LASTEXITCODE."
    }

    # ZIP
    $zipPath = Join-Path $outputDirectory "WtkApp_$version.zip"
    if (Test-Path -LiteralPath $zipPath) {
        Remove-Item -LiteralPath $zipPath -Force
    }
    Compress-Archive -Path (Join-Path $publishDirectory "*") -DestinationPath $zipPath -CompressionLevel Optimal

    # Inno Setup
    $setupBaseName = "WtkSetup_$version"
    $issPath = Join-Path $scriptDirectory "WtkSetup.iss"

    & $isccPath "/Q" "/DMyAppVersion=$version" "/DPublishDir=$publishDirectory" "/DOutputDir=$outputDirectory" "/DOutputBaseName=$setupBaseName" $issPath
    if ($LASTEXITCODE -ne 0) {
        throw "Inno Setup compilation failed with exit code $LASTEXITCODE."
    }
    $setupPath = Join-Path $outputDirectory "$setupBaseName.exe"

    # SHA256-Hashdateien (sha256sum-Format)
    foreach ($file in @($setupPath, $zipPath)) {
        $hash = (Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash.ToLowerInvariant()
        [System.IO.File]::WriteAllText("$file.sha256", "$hash  $([System.IO.Path]::GetFileName($file))`n")
    }

    Write-Output "Created:"
    Write-Output "  $setupPath"
    Write-Output "  $zipPath"
}
finally {
    if (Test-Path -LiteralPath $workDirectory) {
        Remove-Item -LiteralPath $workDirectory -Recurse -Force
    }
}
