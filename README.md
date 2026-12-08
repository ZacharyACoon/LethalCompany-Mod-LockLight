# Lethal Company - Lock Light Mod

## Authors

* Zachary A. Coon
* Anthropic Claude

## Description

Only the host can move the ship's light switch. Prevents trolling.

## Screenshots
<img src="./image.png" alt="Hidden Light Switch Example" width="50%">

## Features

* Only the host can move or store the light switch: if anyone else moves or stores it, it is automatically reverted.
* Only does anything when you host. When you join someone else's lobby, it doesn't touch the light switch at all.
* Marked vanilla-compatible: with the Vanilla Compatible mod, lobbies stay labeled unmodded when every loaded mod is vanilla-compatible.

## Dependencies

Just needs docker or .net sdk 11 installed.

## Build Instructions

The mod version comes from git tags: a commit tagged `v1.2.3` builds as 1.2.3, later commits as 1.2.4-dev. It's used in the DLL file name and the BepInEx plugin version. Pushing a `v1.2.3` tag to GitHub publishes a release with the DLL and Thunderstore zip.

* **BepInEx**

  Run the build-bepinex .ps1 script, make sure the dll is copied into the correct Lethal Company game directory, usually like: `C:\Program Files (x86)\Steam\steamapps\common\Lethal Company\BepInEx\plugins\mod_zacharyacoon_lock-light_v{version}_{sha256}.dll`.

* **Thunderstore**

  Run `docker-build-thunderstore-zip.ps1`; the zip goes to `build\thunderstore.io\`.
