# Builds the BepInEx mod in Docker into build\bepinex:
#   build\bepinex\mod_zacharyacoon_lock-light_v{version}_{sha256}.dll
# Needs Docker running. No game files needed.
$ErrorActionPreference = 'Stop'

$out = "$PSScriptRoot/build/bepinex"
Remove-Item $out -Recurse -Force -ErrorAction SilentlyContinue
# -dev version when there are uncommitted changes (checked here: inside Docker the copied files can look changed).
$dirty = if (git -C $PSScriptRoot status --porcelain) { 'true' } else { 'false' }
docker build --build-arg GIT_DIRTY=$dirty --target bepinex-mod --output "type=local,dest=$out" $PSScriptRoot
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
