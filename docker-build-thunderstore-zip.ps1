# Packages the BepInEx mod for thunderstore.io into
#   build\thunderstore.io\lethalcompany_zacharyacoon_locklight_v{version}_{first 16 hex of the DLL's sha256}.zip
# containing manifest.json (version filled in), icon.png, README.md and plugins\<mod dll>.
# Builds the DLL with docker-build-bepinex-mod.ps1 if build\bepinex doesn't have this version yet (always for -dev).
# The version comes from git tags like the builds do. Thunderstore needs a plain X.Y.Z, so a -dev
# version is packaged without the suffix (1.2.4-dev -> 1.2.4).
# Paths use / so it also runs with pwsh on Linux (the release workflow).
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem

# Same rules as Directory.Build.targets: v1.2.3 -> 1.2.3, later commits or uncommitted changes -> 1.2.4-dev,
# no tags -> 0.0.1-dev.
$ErrorActionPreference = 'Continue'  # git writes to stderr when there are no tags
$describe = git -C $PSScriptRoot describe --tags --long --match "v[0-9]*" 2>$null
$dirty = [bool](git -C $PSScriptRoot status --porcelain)
$ErrorActionPreference = 'Stop'
if ($describe -match '^v(\d+)\.(\d+)\.(\d+)-(\d+)-g[0-9a-f]+$') {
    $version = if ($Matches[4] -eq '0' -and -not $dirty) { "$($Matches[1]).$($Matches[2]).$($Matches[3])" }
               else { "$($Matches[1]).$($Matches[2]).$([int]$Matches[3] + 1)-dev" }
} else { $version = '0.0.1-dev' }
$number = $version -replace '-.*$', ''

# Build the DLL if this version isn't in build yet. A -dev DLL is always rebuilt: its name doesn't change
# with each edit, so the one in build could be stale.
$dllPattern = "$PSScriptRoot/build/bepinex/mod_zacharyacoon_lock-light_v${version}_*.dll"
if ($version -like '*-dev' -or -not (Test-Path $dllPattern)) {
    & "$PSScriptRoot/docker-build-bepinex-mod.ps1"
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
}
$dll = Get-ChildItem $dllPattern | Select-Object -First 1
if (-not $dll) { throw "No DLL for version $version in build\bepinex." }

# Stage: template + README + plugins\<dll>, with the version in manifest.json.
$stage = Join-Path ([IO.Path]::GetTempPath()) "LockLight-thunderstore"
Remove-Item $stage -Recurse -Force -ErrorAction SilentlyContinue
Copy-Item "$PSScriptRoot/src/thunderstore.io-mod_template" $stage -Recurse
Copy-Item "$PSScriptRoot/README.md" $stage
New-Item -ItemType Directory "$stage/plugins" | Out-Null
Copy-Item $dll.FullName "$stage/plugins"

$manifestPath = "$stage/manifest.json"
$manifest = Get-Content $manifestPath -Raw | ConvertFrom-Json
$manifest.version_number = $number

# Depend on the latest BepInExPack and VanillaCompatible. If Thunderstore can't be reached (or doesn't have
# the package yet), the template's version is kept.
$manifest.dependencies = @($manifest.dependencies | ForEach-Object {
    $dep = $_
    if ($dep -match '^(BepInEx)-(BepInExPack)-[\d.]+$' -or $dep -match '^(ZacharyACoon)-(VanillaCompatible)-[\d.]+$') {
        try {
            $latest = (Invoke-RestMethod "https://thunderstore.io/api/v1/package-metrics/$($Matches[1])/$($Matches[2])/" -TimeoutSec 15).latest_version
            if ($latest) { $dep = "$($Matches[1])-$($Matches[2])-$latest" }
        } catch { Write-Warning "Couldn't get the latest $($Matches[2]) version ($($_.Exception.Message)); using $dep." }
    }
    $dep
})
"Dependencies: $($manifest.dependencies -join ', ')"
$utf8 = New-Object Text.UTF8Encoding $false  # Thunderstore rejects a BOM
[IO.File]::WriteAllText($manifestPath, ($manifest | ConvertTo-Json -Depth 5), $utf8)

# Zip with forward-slash paths (Compress-Archive on Windows PowerShell writes backslashes).
New-Item -ItemType Directory -Force "$PSScriptRoot/build/thunderstore.io" | Out-Null
$hash = (Get-FileHash $dll.FullName -Algorithm SHA256).Hash.ToLowerInvariant().Substring(0, 16)  # start of the hash in the DLL name
$zipPath = "$PSScriptRoot/build/thunderstore.io/lethalcompany_zacharyacoon_locklight_v${number}_$hash.zip"
Remove-Item $zipPath -Force -ErrorAction SilentlyContinue
$zip = [IO.Compression.ZipFile]::Open($zipPath, 'Create')
try {
    Get-ChildItem $stage -Recurse -File | ForEach-Object {
        $entry = $_.FullName.Substring($stage.Length + 1).Replace('\', '/')
        [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip, $_.FullName, $entry) | Out-Null
    }
} finally { $zip.Dispose() }
Remove-Item $stage -Recurse -Force
"Created $zipPath"
