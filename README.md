# Custom Balance

Custom Balance is a mod for [LocalExile 0.9.1-beta](https://github.com/LocalExile/LocalExile/releases/tag/v0.9.1-beta)
that adds independent balance categories to Waypoint. What it does, its chat commands and its settings are in
[mods/custombalance/README.md](mods/custombalance/README.md).

This repository follows the layout of [LocalExile-Mods](https://github.com/LocalExile/LocalExile-Mods), so Waypoint can
browse it through [mods.json](mods.json) and the mod folder can be proposed there unchanged:

| Path | Holds |
|---|---|
| `mods/custombalance/` | the mod: `mod.json`, `settings.json`, `README.md`, the shared scripts, `ranked-affixes.json` |
| `mods/custombalance/Server/` | the server-only scripts, compiled by the Gateway when it loads the mod |
| `mods/custombalance/Client/` | the ClientExtender client half (`CustomBalance.Client.csproj`) |
| `mods/custombalance/client-assets/` | the client payload: the datpatch adding the ranked orbs' table rows |
| `tools/` | the generators of the ranked affix families; they read the game files from paths given to them |
| `scripts/` | the build, the API check against the supported LocalExile release, and the rule validator |

## Installation

Install **Custom Balance** from Waypoint, or extract a release ZIP into `Mods/Binaries/custombalance/` of a LocalExile
installation, then enable it in Waypoint. Install ClientExtender through Waypoint for the client-side features.
Restart the game after installing or updating the mod: ClientExtender adds the shop's icons to the game's sprite
list when the game starts.

## Build from source

With the .NET 10 SDK and the supported LocalExile release installed:

```powershell
./scripts/Build.ps1 -LocalExileRoot 'D:\Games\LocalExile'
./scripts/Validate.ps1
```

`Build.ps1` checks the server scripts against the release, builds the client half with the SDK DLL of the installed
ClientExtender (or `-ClientSdkPath`), and writes `dist/custombalance-<version>.zip` with its SHA-256 file: what goes into
`Mods/Binaries/custombalance/`. `Validate.ps1` checks the mod folder against the LocalExile-Mods rules and that
`mods.json` is up to date (`-Write` regenerates it).

See [CONTRIBUTING.md](CONTRIBUTING.md) for pull requests and [LICENSE](LICENSE) for licensing.
