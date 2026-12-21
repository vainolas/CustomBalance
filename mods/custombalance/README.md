# Custom Balance

Custom Balance adds independent balance categories to [LocalExile](https://github.com/LocalExile/LocalExile): gem and
scarab changes, map chisel scaling, map and monster loot, encounter rewards, Pantheon-touched monsters, ranked crafting
currencies (I–V), ranked Harvest crafts, a shop for the ranked orbs, ground currency stacking, Legendary implicits, and
two test tools (Craft Item and `/pob` build import). Each category is a switch in Waypoint's settings.

## Installation

Install **Custom Balance** from Waypoint (**Mods → Browse**, or from this folder on disk) and enable it. Install
ClientExtender through Waypoint for the client-side features: tooltips, the ranked crafting panels, the Legendary Implicits
bench panel, the Craft Item window and the client table rows of the ranked orbs. The server effects work without it.

If you already use standalone versions of these changes, disable the overlapping Breach, Anarchy, Risk, special chisel,
tooltip and loot weight mods before enabling their Custom Balance counterparts.

## Compatibility

- LocalExile **0.9.1-beta** (`compatibleClientVersions` in `mod.json`).
- ClientExtender **1.8.0** or newer below 2.0 on client **3.29.3d**, for the client half.
- Depends on LocalExile's `Game`, `Atlas` and `Breach` modules. Runs in every league.

## Commands

| Command | Category | Does |
|---|---|---|
| `/rh` | Ranked Harvest Crafts | opens the Ranked Harvest panel; `/rh augment\|reforge\|remove <type> <I-V>` crafts from the chat |
| `/cbshop` | Custom Balance Shop | opens the shop panel |
| `/chisel <count\|max> [avarice\|procurement\|scarabs\|divination]` | Map Chisel Changes | puts that many Maven's Chisels on every map in the inventory (up to 200 per map), paid from the inventory, then the stash |
| `/cbcraft` | Craft Item (test tool) | opens Craft Item while Faustus's Currency Exchange is open |
| `/importitem`, `/createitem` | Craft Item (test tool) | creates the item copied in game or in Path of Building |
| `/pob <link>`, `/pob confirm` | /pob build import (test tool) | describes, then applies, a Path of Building build |

## Settings

Every setting is a switch (`settings.json`); Waypoint draws them under **Mods → Custom Balance → Settings** and keeps the
values you change in `data/mods/custombalance.json`. A change reloads the mod; map-opening changes apply to new maps.

| Setting | Category | Default |
|---|---|---|
| `gems` | Gem Changes | off |
| `scarabs` | Scarab Changes | on |
| `mapChisels` | Map Chisel Changes | on |
| `affixLoot` | Map and Monster Affix Loot | off |
| `mapLoot` | Map Loot Progression | off |
| `encounterRewards` | Encounter Rewards | off |
| `pantheonTouched` | Pantheon-Touched Monsters | off |
| `advancedCrafting` | Currency Crafting | off |
| `legendaryCrafting` | Legendary Crafting | off |
| `rankedHarvest` | Ranked Harvest Crafts | on |
| `rankedShop` | Custom Balance Shop | on |
| `groundStacking` | Ground Currency Stacking | on |
| `lootCleanup` | Loot Cleanup | on |
| `junkUniqueBases` | Loot Cleanup: unique bases it removes (advanced) | a NeverSink strict filter's hidden bases |
| `junkCurrencies` | Loot Cleanup: currencies it removes (advanced) | 24 cheap currencies |
| `junkScarabs` | Loot Cleanup: scarabs it removes (advanced) | 97 low-tier scarabs and embers |
| `junkDivinationCards` | Loot Cleanup: divination cards it removes (advanced) | 289 low-tier cards |
| `craftItem` | Craft Item (test tool) | on |
| `pobImport` | /pob build import (test tool) | on |

Open **Mods → Custom Balance → Settings** in Waypoint to choose which categories apply, then select **Save**. Map-opening changes apply to new maps. Return to this **Overview** tab for the details below.

To play with Pantheon-touched as your only custom mechanic, enable **Pantheon-Touched Monsters** and turn off the other categories.

## Gem Changes

- Restores the Mercenaries-era activation interval and per-energy hit and ailment damage scaling for **Penance Brand of Dissipation**.
- The profile applies at every gem level. It does not change gem quality.
- With ClientExtender, the gem tooltip shows the 0.75-second activation interval and 30% more hit and ailment damage per additional energy, with or without Alt. These values come from the mod's client data, so the tooltip shows them even when this category is off.

## Scarab Changes

- **Breach Scarab of Instability** adds ten Unstable Breaches. A map can generate more Breaches from other sources. ClientExtender updates the English tooltip for this scarab.
- **Anarchy Scarab** adds extra Rogue Exiles.
- **Scarab of Risk** rolls more map modifiers. These count as scarab effects and use the special chisel scaling when **Map Chisel Changes** is enabled.
- With **Map Loot Progression** enabled as well, additional scarab rules affect Strongboxes, Tormented Spirits, Abyss monsters, Divination Scarab of Plenty, Legion splinters and emblems, and Wildwood Wisps. The combination also adjusts drops from Glittering, Titanic, Blight Invigoration, Sulphite Fumes, and wisp-empowered monsters.

## Map Chisel Changes

- The special chisels for currency, rarity, and scarabs add their respective reward bonuses and 2.5% increased pack size each (+500% at 200 chisels). Applications stack on the same map.
- A map takes at most **200 special chisels** (Avarice, Procurement, Scarabs and Divination), all kinds together. Every chisel-scaled affix grows from its rolled value to its cap over those 200 chisels, so each chisel makes the map harder and every map is equally hard at the same count. A chisel past 200 is refused and not consumed. With ClientExtender installed, the map tooltip shows `Chisels: N / 200`.
- `/chisel 100 avarice` puts 100 Chisels of Avarice on every map in the inventory at once; `/chisel max scarabs` fills them up to 200. Same rules as a click: corrupted and mirrored maps are skipped, each map stops at 200, and the chisels come from the inventory, then the stash, all or nothing.
- Each special chisel adds its reward (Avarice: More Currency, Procurement: item rarity, Scarabs: more scarabs, Divination: more divination cards) at a rate that falls slowly with the map's total chisel count: 41.4% − 0.0976% × total per chisel. Every kind shows the same percentage: on a map as hard as a typical six-affix T16, 50 chisels give about +1,800%, 100 about +3,200% and 200 about +4,400%. The bonus shown is the one applied: chisels multiply what the map already drops, so they pay most on juiced maps (Risk, Wisps, Breaches...) and on hard affixes.
- The map's own affixes decide how much of that reward it earns. Their danger, scaled by the chisels, is compared with a typical six-affix chaos-rolled T16 at the same count, then squared: more affixes earn more, and at the same count hard affixes earn much more than dodged ones. A four-affix map earns about a third, six affixes dodging the hardest about three quarters, the hardest T16 rolls about twice the reward, and T16.5 affixes up to twice. Scarabs such as Risk and Wisps keep paying on their own without chisels.
- Each application strengthens eligible monster modifiers up to their individual limits. Monster attack and cast speed stop at +150% and extra maximum charges at +10, since more lags or freezes the game; what the caps take comes back as more monster damage (the lost speed exactly; for maximum charges a more damage growing with every chisel up to +400% at 200), so the map stays as hard. With **Scarab Changes** enabled, eligible modifiers added by Risk follow the same scaling.
- A Scarab Chisel can add extra scarab rolls when the scarab bonus exceeds one guaranteed roll.
- With ClientExtender installed, recognized affix lines on identified maps show their chisel-scaled values directly. Atlas and scarab effects are applied when the map opens.

## Map and Monster Affix Loot

- Monster affixes grant item quantity and rarity bonuses based on their individual weights. On supported stock LocalExile 0.9.1-beta, the mod offsets the generic rare affix-count bonus before applying its weighted affix rewards. Gold has its own correction for the native caps and rarity curve.
- Every map modifier and every modifier added by Risk increases map monster loot: each point of difficulty (an average affix scores about 1.4, scored at its stock values) adds +60% item quantity (no rarity: rarity comes from the map's own affixes, the character and Procurement chisels). A typical six-affix T16 drops about six times as much, with two Risk scarabs about fourteen times.
- When **Encounter Rewards** is enabled, map difficulty also contributes to supported encounter rewards.

## Map Guide: When Chisels Pay

Chisels are an endgame tool: they multiply what a map already drops, so they pay only on maps your build can clear with Risk scarabs or T16.5 affixes. Estimates per map with a Scarab of Wisps, from test maps (one chisel valued at 1.85 Divine Orbs, net of its cost):

| Map | No chisel | 10 chisels | 50 chisels | 100 chisels | 200 chisels |
|---|---|---|---|---|---|
| T16, no Risk | ~0.6 Div | loss | loss | loss | loss |
| T16 + 1 Risk | ~1.7 Div | loss | loss | loss | loss |
| T16 + 2 Risk, easy affixes | ~4 Div | loss | loss | loss | loss |
| T16 + 2 Risk, average affixes | ~4 Div | ≈ even | +8 Div | +39 Div | +82 Div |
| T16.5 + 1 Risk | ~3 Div | +8 Div | +64 Div | +167 Div | +339 Div |
| T16.5 + 2 Risk | ~5 Div | +26 Div | +169 Div | +401 Div | +811 Div |

- **Progression:** start with T16 + 1 Risk + Wisps without chisels, add the second Risk when the build holds, then chisel T16 with 2 Risk and hard affixes, or any T16.5 with at least one Risk.
- **One kind per map:** every kind shows the same percentage and shares the 200-chisel limit, so mixing kinds splits the bonus. Avarice (More Currency) is the money chisel; Scarabs and Divination pay in scarabs and cards; Procurement (rarity) is for uniques, but rarity gives less and less above about +12,000% in total.
- **Hard affixes pay twice:** each affix scores difficulty points. Every point adds +60% item quantity to monster drops, and the chisel reward grows with the square of the map's points compared with a typical six-affix T16 (up to twice the reward). An affix worth 0.1 point fills a slot for almost nothing.

### Affix points

Points of each affix at its usual values (the chisels raise them further). On T16, the hardest affixes:

| Points | Affix |
|---|---|
| 2.8–3.5 | Rare Monsters have Elemental / Physical Thorns |
| 2.9 | Buffs on Players expire faster |
| 2.3–2.7 | Players are Cursed with Temporal Chains, Vulnerability or Elemental Weakness |
| 2.6 | Monsters have increased Critical Strike Chance |
| 2.5 | Players have less Recovery Rate of Life and Energy Shield |
| 2.3 | Monsters have increased Area of Effect; Players have reduced maximum Resistances |
| 2.1–2.2 | Monsters Suppress Spell Damage; Non-Curse Auras affect less; Monsters Avoid Elemental Ailments; Hinder; Life as extra Energy Shield |
| 1.7–2.0 | Avoid Poison, Impale and Bleeding; less Cooldown Recovery; Blind on Hit; less Curse effect on Monsters; Enfeeble; skills Chain; fewer Flask Charges; less Block; Impale; additional Projectiles |

The weakest T16 affixes, worth avoiding when you roll a map for chisels: "Area is inhabited by …", "Area has patches of … Ground", many Totems, increased monster variety (0.1 each), Hexproof, cannot inflict Exposure, always Ignites, two Unique Bosses, Possessed bosses, cannot be Stunned, Physical Damage Reduction, Poison on Hit, steal charges (0.45–0.7), more Monster Life (0.4) and increased Monster Damage (0.85).

On T16.5, the hardest: Thorns (6.2), Labyrinth Hazards (5.4), curses (5.3), Meteor on flask use (4.1), critical strikes (4.0), Chain from terrain (3.9), Elder novas (3.8), Volatile Cores (3.5), Buffs expire faster (3.4), additional Projectiles and Area of Effect (3.2). The weakest: more Monster Life (0.5), Possessed bosses (0.7), Fracture on death (0.8) and increased Monster Damage (1.0).

### Stash search for bulk rolling

Paste into the stash search (case does not matter). Each pattern fits within the 250-character limit and was checked against every T16 and T16.5 affix text as the game shows it, and against map names.

Highlight maps with at least one hard affix (T16 and T16.5):

```
"thorn|on p|poral|vul|wea|ke c|mul|ss r|sed a|o al|o s|non|ail|hin|um l|edi|coo|bli|rses|time|k c|ced c|rs f|aby|tar|lid|vola|eez|fier|f a|deb|tou|asp"
```

Highlight T16 maps with none of the weak affixes (reroll the others):

```
"!inhab|has p|ote|rie|r li|d monster d|tun|uct|poss|two|alw|hex|xpo|s po|stea|base val"
```

Both at once (a space between the two quoted patterns means "and"):

```
"!inhab|has p|ote|rie|r li|d monster d|tun|uct|poss|two|alw|hex|xpo|s po|stea|base val" "thorn|on p|poral|vul|wea|ke c|mul|sed a|o al"
```

Remove from the first pattern any affix your build cannot run (for example `thorn`, `poral` or `o al`). On T16.5 the weak-affix pattern also hides the poison affix, which is worth 2.3 points there: drop `s po` for T16.5.

## Map Loot Progression

- No artificial loot multipliers: map monster drops come only from the quantity and rarity of map and monster modifiers (with Map Affix Difficulty when that setting is on). Currency, card and scarab weights are the game's own.
- Enables the additional scarab rules listed under **Scarab Changes** when both categories are on.

## Encounter Rewards

- Supported chests and encounters can grant extra currency or equipment. Compatible rewards such as Essences, Oils, Expedition artifacts, and splinters can drop in larger stacks. Eligible rewards can also upgrade to a higher tier.
- Eligible rewards can benefit from Eldritch altar duplication. When **Map and Monster Affix Loot** is on, map difficulty also affects the extra rewards.

## Pantheon-Touched Monsters

- Allows Pantheon-touched rares to appear earlier in the campaign. In maps they come only from the game's own rare monster modifiers: the Scarab of Divinity no longer adds any.
- Campaign kills can convert eligible equipment into currency and grant a minimum Chaos Orb reward based on monster level.
- In maps, eligible drops convert into Chaos and Divine Orbs. The reward responds to quantity, rarity, and More Currency. Protected uniques, quest items, and gold are kept.
- This category works independently of scarab, gem, and general loot changes.

## Currency Crafting

- Adds five ranks (I–V) each of Chaos, Alteration, Augmentation, Regal, Exalted, and Alchemy Orbs. Custom orbs stack like their stock templates.
- Each orb keeps its stock action (Chaos rerolls a rare, Augmentation adds a modifier to a magic item, and so on). Only the affix pool changes: rank I rolls **Transcendent** modifiers, rank II **Ascendant**, rank III **Exalted**, rank IV **Mythic**, and rank V **Eternal**. A rank never rolls another rank's modifiers or stock modifiers.
- Every spawnable explicit prefix and suffix of equipment has a ranked family: the base families, single-tier families, Shaper, Elder and Conqueror families, and Jun's unveiled modifiers. Jewels and flasks are not covered.
- The multi-tier base families have eight tiers per rank, T8 to T1, with T1 the rarest. The other families have four tiers per rank, each one stronger than the one before. Values start above the stock top tier and grow with rank and tier. A stat whose stock value is at most 5 gains 1 per rank instead; a stat that is only on or off (such as Culling Strike) keeps its value.
- An influenced family rolls only on an item with that influence; an item with two influences rolls both influences' families.
- When a modifier has an Elevated (Maven) version that only raises its numbers, its ranked family starts from the Elevated values. When the Elevated version adds or changes a line, it has its own ranked series: ranked orbs roll it on an item with the influence, four times rarer than the family's normal series.
- Jun's unveiled ranked families are never rolled by the ranked orbs or the Ranked Harvest crafts, only by the Veiled orbs below.
- **Veiled Chaos Orb I–V** and **Veiled Exalted Orb I–V** roll ranked Jun modifiers, already unveiled. They need a rare item of item level 84 or higher whose base can have veiled modifiers. The Veiled Chaos Orb rerolls the item with the rank's modifiers and one guaranteed ranked Jun modifier of that rank. The Veiled Exalted Orb removes a random modifier, then adds a ranked Jun modifier; it is refused on an item that already has one. They never roll the Elevated series. Their rank icons are drawn from the stock Veiled orb art, and they drop like the other ranked orbs.
- A family is offered only when the item level reaches the stock top tier's required level, capped at 85 (so life, % armour, evasion and energy shield roll from item level 85). If the item offers no family, the orb is refused and not consumed. Ranked orbs also refuse items below item level 84; the chat says why and the orb is not consumed.
- Ranked chance to Freeze, Shock, or Ignite can pass 100%; the tooltip shows the rolled percentage instead of "Always Freeze".
- Each rank has its own icon: the stock orb with a halo and the Roman rank numeral in the rank colour (I white, II blue, III yellow, IV orange, V red). The client add-on draws these icons at load from the game's own orb art, so the mod ships no game art.
- Ranked orbs drop in the world at any level, in every currency roll. Rank I is 15 times rarer than a Divine Orb, rank II 25 times, rank III 40 times, rank IV 60 times and rank V 100 times.

Both crafting categories need the client table rows of `client-assets/patches/advanced-crafting.datpatch.json`. ClientExtender merges this patch when Waypoint installs the mod; no manual table step is needed. The generated families and their rows come from the generators in the Custom Balance repository's `tools/` folder, which read the game files from paths given on their command line.

## Ranked Harvest Crafts

Requires **Currency Crafting**. On by default.

- A **Ranked Harvest** button appears beside the Horticrafting Station window while it is open and disappears as soon as the window closes. It opens a panel for the item in the station with three pages:
  - **Augment** adds one rank I–V modifier of the chosen type (Fire, Cold, Lightning, Physical, Life, Defence, Chaos, Attack, Caster, Speed, Critical). It only adds: if the item has no room for that type, the craft is refused with a message and nothing is consumed. Magic or rare items.
  - **Reforge** rerolls a rare item with at least one modifier of the chosen type, using rank I–V modifiers (15 types, as the Harvest reforges).
  - **Remove** removes a random modifier of the chosen type from a magic or rare item for **2 Hinekora's Locks**. Fractured and metacraft-locked modifiers are kept.
- Augment costs the stock Harvest lifeforce (and Sacred Lifeforce) times **2, 3, 4, 6 or 10** for ranks I to V. Reforge costs **22,500, 33,750, 45,000, 67,500 or 112,500** lifeforce of the craft's colour for any type (75% of the Fire augment), plus the stock Rancour cost times the same multiplier. Ranked crafts need item level 84, like the ranked orbs, and roll the same rank series with the same tier weights.
- Types the item cannot have are dimmed, and the panel says why (wrong item type, no room, nothing to remove, item level or rarity, not enough lifeforce or locks). Corrupted, mirrored and unique items are refused.
- `/rh` in the chat opens the panel; `/rh augment|reforge|remove <type> <I-V>` crafts from the chat.

## Custom Balance Shop

- Needs **Currency Crafting**. A **Custom Balance Shop** button appears under Faustus's Currency Exchange window while it is open. `/cbshop` in the chat opens the panel too.
- The panel sells every ranked orb (I–V) with unlimited stock: **15, 25, 40, 60 or 100 Divine Orbs** for ranks I to V, in quantities of 1, 5, 10 or 25.
- Payment comes from the inventory, then the stash. If the Divine Orbs are missing or the orbs do not fit in the inventory, the purchase is refused and nothing is spent.

## Ground Currency Stacking

- Stackable drops (orbs, ranked orbs, shards, splinters, divination cards and the like) are held back while you keep killing. Once nothing new drops for 1.5 seconds (at the latest 5 seconds after the first, or when you leave the area), they drop in one go, merged into full stacks at the spots where they fell: a pack gives one pile per currency instead of hundreds of labels at once. Uniques and other items drop at once, as before.
- A pile that drops within 5 metres of an identical stack already on the ground joins that stack, up to its max stack size.
- Only identical items merge: never a ranked orb with its base orb, or two different currencies. Stacks held for another party member and items a player dropped are left alone.
- Loot is unchanged: the same orbs drop, in fewer piles. Loot filter rules on stack size see the merged stack.

## Loot Cleanup

- Only in a map with at least **+1,000% More Currency** (about 25 Chisels of Avarice on a typical T16), or a map whose difficulty multiplies monster item quantity by 8 or more (at least one Risk scarab, or very deadly affixes; needs Map and Monster Affix Loot). Below that, loot is unchanged.
- Drops nobody picks up are never created, so neither the server nor the loot filter handles thousands of labels after every pack:
  - normal, magic and rare weapons, armour, jewellery and flasks, except influenced, fractured, synthesised and six-linked items;
  - skill and support gems without quality, except corrupted, Vaal, Awakened and exceptional (Enlighten, Empower, Enhance) gems;
  - non-unique jewels (Abyss and Cluster jewels are kept) and non-unique tinctures;
  - uniques whose base is in **Junk unique bases** (advanced setting; by default the bases a NeverSink strict filter hides), except corrupted and Foulborn ones;
  - currencies in **Loot Cleanup: currencies it removes** (advanced setting): by default the cheap ones a player needs thousands of to be worth anything, namely Scrolls of Wisdom, Portal Scrolls, Orbs of Transmutation, Augmentation, Chance, Regal, Alchemy, Fusing, Scouring, Regret, Binding, Horizons and Unmaking, Jeweller's, Chromatic, Blessed, Vaal, Instilling and Enkindling Orbs, Blacksmith's Whetstones, Armourer's Scraps, Glassblower's Baubles, Cartographer's Chisels and Rogue's Markers.
  - scarabs in **Loot Cleanup: scarabs it removes** (advanced setting): by default the 3.29 tiers a NeverSink strict filter hides (below tier 2), except Breach Scarab of Instability;
  - divination cards in **Loot Cleanup: divination cards it removes** (advanced setting): by default the 3.29 tiers a NeverSink strict filter hides (t4c, t5c, t4 and t5), plus Birth of the Three and Blessing of God.
- Chaos, Alteration, Gemcutter's, Exalted, Divine, Fracturing and other valuable currencies still drop. Ranked orbs (I–V) are separate item types and always drop, as do valuable scarabs and divination cards, maps, quality and special gems, Abyss and Cluster jewels.

## Craft Item (test tool)

- A free testing tool that bypasses loot. Needs **Currency Crafting** and **Custom Balance Shop**: a **Craft Item** button appears beside the shop button under Faustus's Currency Exchange. `/cbcraft` opens it too while the exchange is open.
- Pick a base, its item level (68 to 100, 86 by default), up to two influences, magic or rare, then up to three prefixes and three suffixes from the base's real pool: a stock tier, or a ranked series I–V. Only affixes the base can have are offered.
- The stock list also offers the affixes no natural roll gives, each marked with its source: Elevated, Essence, Fossil, Unveiled (Jun) and crafting bench modifiers. The ranked lists include the Elevated and unveiled ranked series the base can have.
- Any unique can be picked instead. The item goes into the inventory.
- **Import** reads an item copied in game (Ctrl+C) or from Path of Building and creates it with its exact rolls. `/importitem` (or `/createitem`) does the same from the chat.
- Turn this category off on a server where players should not create items.

## /pob build import (test tool)

- `/pob <pobb.in or poe.ninja link>` (or `/pob` alone with a Path of Building code or link copied) reads a build and describes what it will import: class, level, bandit, ascendancy and bloodline, passives and masteries, tattoos, the gear of the active item set with its exact rolls, the skill gems in their sockets, and the jewels on the tree (Timeless, abyss, cluster, Forbidden Flame and Flesh, Impossible Escape).
- `/pob confirm` applies it: the character disconnects and comes back with the build at the next login, in the new class if the build has another one. The gear it replaces goes into the inventory, and the server keeps a backup of the old build.
- The server downloads the build from pobb.in, poe.ninja or pastebin. A pasted export code needs no download.
- Turn this category off on a server where players should not change their characters this way.

## Legendary Crafting

- Adds a **Legendary Implicits** button beside the crafting bench. It opens a panel listing the effects compatible with the rare or unique item in the bench slot (item level 84 or higher; corrupted, mirrored and split items are accepted). A lower-level item is refused with "Item level too low".
- Pick an effect, preview it (including the legendary implicit it would replace), and apply it for **400 Divine Orbs**, paid from your inventory and personal stash. An item carries one legendary implicit at a time; other implicits are kept.
- Each effect is a stock stat, with no custom combat mechanic:
  - Shields: **Vital Guard** or **Aegis Renewal** (recover 10% of maximum Life or Energy Shield when you block), or **Lucky Guard** (Chance to Block is Lucky, as on Svalin).
  - Rings: **Sovereign Presence** (50% increased effect of Non-Curse Auras and 24% increased Mana Reservation Efficiency).
  - Bows: **Endless Quiver** (+5 projectiles), **Windborne Haste** (25% increased Action Speed) or **Blighted Might** (gain 50% of Physical Damage as Extra Chaos Damage).
  - One- and two-handed melee weapons and Warstaves: **Rampaging Reach** (20% increased Area of Effect per enemy killed recently, up to 300%), **Windborne Haste** or **Spirit Strikes** (non-Vaal strike skills target 3 additional nearby enemies).
  - Wands, Staves, Sceptres and Rune Daggers: **Cataclysm** (enemies you kill have a 35% chance to explode for a quarter of their Life as Chaos damage), **Windborne Haste** or **Echoing Arcana** (spells repeat an additional time).
- Effects on two dual-wielded weapons stack. Energy Shield recovered on block still respects keystones such as Ghost Dance.

See [Legendary Implicit Catalog](docs/legendary-implicits.md) for details.


## License

GNU General Public License v2: see [LICENSE](LICENSE).
