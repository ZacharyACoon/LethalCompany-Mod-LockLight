# Builds the BepInEx mod with docker-build-bepinex-mod.ps1, then installs it into the game:
#   <game>\BepInEx\plugins\mod_zacharyacoon_lock-light_v{version}_{sha256}.dll
# Needs Docker running. Close the game first.
# Other install folder: .\docker-build-bepinex-mod-and-install.ps1 -GameDir "D:\Games\Lethal Company"
param([string]$GameDir = 'C:\Program Files (x86)\Steam\steamapps\common\Lethal Company')
$ErrorActionPreference = 'Stop'

if (Get-Process 'Lethal Company' -ErrorAction SilentlyContinue) { throw 'Close Lethal Company first.' }
if (-not (Test-Path "$GameDir\BepInEx")) { throw "BepInEx not found in $GameDir" }

& "$PSScriptRoot\docker-build-bepinex-mod.ps1"
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

# Replace any earlier build of this mod (only its own DLLs: plugins holds other mods too).
$plugins = "$GameDir\BepInEx\plugins"
New-Item -ItemType Directory -Force $plugins | Out-Null
Remove-Item "$plugins\mod_zacharyacoon_lock-light_v*.dll" -Force -ErrorAction SilentlyContinue
Copy-Item "$PSScriptRoot\build\bepinex\mod_zacharyacoon_lock-light_v*.dll" $plugins
Get-ChildItem "$plugins\mod_zacharyacoon_lock-light_v*.dll" | ForEach-Object { "Installed $($_.FullName)" }
