# Custom Balance

Custom Balance is an unofficial mod for [LocalExile 0.8.0-beta](https://github.com/LocalExile/LocalExile/releases/tag/v0.8.0-beta). It adds independent balance categories to Waypoint. The server effects work with the supported LocalExile client. The English Breach scarab tooltip update uses [ClientExtender 1.7.2](https://github.com/LocalExile/LocalExile-ClientExtender/releases/tag/1.7.2) on client 3.29.3d.

### Installation

1. Close LocalExile and its game client.
2. Download a Custom Balance release ZIP, or build it from source using the command below.
3. Extract the ZIP into the LocalExile installation so its `Mods` and `Client` folders line up with the existing folders. The package contains only the mod's files and its license.
4. Open Waypoint and enable **Custom Balance** under **Mods**. Install ClientExtender through Waypoint if you want the updated scarab tooltip.

If you already use standalone versions of these changes, disable the overlapping Breach, Anarchy, Risk, special chisel, tooltip, and loot weight mods before enabling their Custom Balance counterparts. Waypoint keeps your selected categories in the LocalExile settings folder.

### Build from source

With the .NET 10 SDK and the supported LocalExile release installed:

```powershell
./scripts/Build.ps1 -LocalExileRoot 'D:\Games\LocalExile'
```

The script uses the SDK DLL from the installed ClientExtender by default. You can also pass `-ClientSdkPath` pointing to the SDK DLL from the official ClientExtender archive. The ZIP and its SHA-256 file are written under `dist`.

See [CONTRIBUTING.md](CONTRIBUTING.md) for pull requests and [LICENSE](LICENSE) for licensing.

Open **Mods â†’ Custom Balance â†’ Settings** in Waypoint to choose which categories apply, then select **Save**. Map-opening changes apply to new maps. Return to this **Overview** tab for the details below.

To play with Pantheon-touched as your only custom mechanic, enable **Pantheon-Touched Monsters** and turn off the other categories.

## Gem Changes

- Restores the Mercenaries-era activation interval and per-energy hit and ailment damage scaling for **Penance Brand of Dissipation**. Both tooltip views show the configured 0.75-second activation interval and 30% more hit and ailment damage per additional energy.
- The profile applies at every gem level. It does not change gem quality.

## Scarab Changes

- **Breach Scarab of Instability** adds ten Unstable Breaches. A map can generate more Breaches from other sources. ClientExtender updates the English tooltip for this scarab.
- **Anarchy Scarab** adds extra Rogue Exiles.
- **Scarab of Risk** rolls more map modifiers. These count as scarab effects and use the special chisel scaling when **Map Chisel Changes** is enabled.
- With **Map Loot Progression** enabled as well, additional scarab rules affect Strongboxes, Tormented Spirits, Abyss monsters, Divination Scarab of Plenty, Legion splinters and emblems, and Wildwood Wisps. The combination also adjusts drops from Glittering, Titanic, Blight Invigoration, Sulphite Fumes, and wisp-empowered monsters.

## Map Chisel Changes

- The special chisels for currency, rarity, and scarabs add their respective reward bonuses and pack size. Applications stack on the same map.
- Each application strengthens eligible monster modifiers up to their individual limits. With **Scarab Changes** enabled, eligible modifiers added by Risk follow the same scaling.
- A Scarab Chisel can add extra scarab rolls when the scarab bonus exceeds one guaranteed roll.

Map tooltips show how much Currency, Scarab, and item rarity bonus comes from chisels. A Gateway with the optional `ItemDisplayMods` event also shows the chisel-scaled values on eligible combat modifiers. Atlas and scarab effects apply when the map opens.

## Map and Monster Affix Loot

- Monster affixes grant item quantity and rarity bonuses. Monsters with multiple affixes combine those bonuses.
- Dangerous map modifiers and modifiers added by Risk increase map monster loot further.
- When **Encounter Rewards** is enabled, map difficulty also contributes to supported encounter rewards.

## Map Loot Progression

- Map monster loot increases with map tier and the number of explicit map modifiers. More Currency reduces the additional tier bonus.
- Currency, divination cards, and scarabs have separate adjustments. Rare currency weights are reduced more in easier maps and approach their reference weights as difficulty rises.
- Enables the additional scarab rules listed under **Scarab Changes** when both categories are on.

## Item Drop Overrides

- Suppresses regular map drops from monster kills.
- Filters these currencies from monster loot: Blacksmith's Whetstone, Chromatic Orb, Jeweller's Orb, Orb of Fusing, Orb of Scouring, Regal Orb, and Vaal Orb.

## Encounter Rewards

- Supported chests and encounters can grant extra currency or equipment. Compatible rewards such as Essences, Oils, Expedition artifacts, and splinters can drop in larger stacks. Eligible rewards can also upgrade to a higher tier.
- Opened Unstable Breach chests and successful stabilizations can grant additional loot.
- Eligible rewards can benefit from Eldritch altar duplication. When **Map and Monster Affix Loot** is on, map difficulty also affects the extra rewards.

## Pantheon-Touched Monsters

- Allows Pantheon-touched rares to appear earlier in the campaign and occasionally adds one to a map.
- Campaign kills can convert eligible equipment into currency and grant a minimum Chaos Orb reward based on monster level.
- In maps, eligible drops convert into Chaos and Divine Orbs. The reward responds to quantity, rarity, and More Currency. Protected uniques, quest items, and gold are kept.
- This category works independently of scarab, gem, and general loot changes.

## Currency Crafting

Adds five ranks each of Chaos, Alteration, Augmentation, Regal, Exalted, and Alchemy Orbs. Custom orbs stack to 100. Chaos Orb ranks I–V roll Transcendent, Ascendant, Exalted, Mythic, and Eternal modifiers respectively for supported affix families. Each series has eight tiers, with T1 the rarest.

Both crafting categories require the client tables from the included `Client/Mods/CustomBalance/patches/advanced-crafting.datpatch.json`. Merge the patch with ClientExtender 1.7.2's `nativemods merge --stock <clean-client-tables> --out <merged-output> <patch-file>`. Use 3.29.3d source tables and install the generated tables under `Client/Mods/CustomBalance/files/Data`. Clients with localized table overrides also need matching localized tables. Keep generated tables local.

## Legendary Crafting

The Orb of Legendary Imprinting stacks to 100 and applies Everlasting Spark to eligible rare gear. The equipped implicit grants Spark and its variants 10 additional seconds of projectile duration. ClientExtender displays the effect as a single red line. The setting requires a Gateway and game module that implement the skill effect duration hook. The stock LocalExile 0.8.0-beta build skips legendary registration and logs the missing hook.

See [Legendary Implicit Catalog](docs/legendary-implicits.md) for the effects awaiting gameplay implementation.
