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
- **Scarab of Risk** rolls 5 more map modifiers, and two fit in the map device (10 modifiers), so a first scarab makes the map a little harder before the full set. These count as scarab effects and use the special chisel scaling when **Map Chisel Changes** is enabled.
- **Scarab of Wisps** empowers monsters with 6,000 Wildwood Wisps instead of 2,000, and only one fits in the map device (the game allows two). With ClientExtender installed, the Breach Instability, Risk and Wisps tooltips show the mod's values.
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
- **Hard affixes pay twice:** they add item quantity and raise the chisel reward (see **Affix points** below).

### Affix points

Every map affix has a **weight**: how much harder its kind of effect makes the map. An affix's **points** are its weight plus a part that grows with its values (a larger number counts more, with diminishing returns). Points decide two things:

- **Item quantity:** each point of the map's affixes and of those added by Risk adds +60% item quantity to monster drops.
- **Chisel reward:** it grows with the square of the points of the map's own affixes, compared with a typical six-affix T16 (about 8.3 points), up to twice the reward. Risk's affixes do not count here, since they stay hidden until you enter the map.

The tables give each affix's points at its usual highest values. A lower roll scores a little less; chisels raise the values and so the points. Use them to decide which affixes to keep when you roll maps: an affix worth 0.1 point takes a slot for almost nothing.

T16 affixes:

| Points | Affix |
|---|---|
| 3.48 | Rare Monsters have Elemental Thorns reflecting X Elemental Damage |
| 3.19 | Monsters have X% increased Critical Strike Chance / X% to Monster Critical Strike Multiplier |
| 2.94 | Buffs on Players expire X% faster |
| 2.84 | Players have X% to all maximum Resistances |
| 2.77 | Rare Monsters have Physical Thorns reflecting X Physical Damage |
| 2.67 | Players are Cursed with Temporal Chains |
| 2.61 | Monsters have X% increased Critical Strike Chance |
| 2.46 | Players have X% less Recovery Rate of Life and Energy Shield |
| 2.43 | Monsters have X% chance to Avoid Elemental Ailments |
| 2.33 | Monsters have X% increased Area of Effect |
| 2.32 | Players are Cursed with Elemental Weakness |
| 2.32 | Players are Cursed with Vulnerability |
| 2.24 | Monsters have X% chance to Suppress Spell Damage |
| 2.24 | Players have X% reduced effect of Non-Curse Auras from Skills |
| 2.20 | Monsters Hinder on Hit with Spells |
| 2.10 | Monsters gain X% of Maximum Life as Extra Maximum Energy Shield |
| 2.00 | X% increased Monster Movement Speed / X% increased Monster Attack Speed / X% increased Monster Cast Speed |
| 1.97 | Monsters fire X additional Projectiles |
| 1.95 | Monsters have a X% chance to avoid Poison, Impale, and Bleeding |
| 1.94 | Players have X% less Cooldown Recovery Rate |
| 1.94 | Monsters Blind on Hit |
| 1.92 | X% less effect of Curses on Monsters |
| 1.86 | Players are Cursed with Enfeeble |
| 1.82 | Unique Boss has X% increased Life / Unique Boss has X% increased Area of Effect |
| 1.80 | Monsters' skills Chain X additional times |
| 1.80 | Players gain X% reduced Flask Charges |
| 1.76 | Unique Boss deals X% increased Damage / Unique Boss has X% increased Attack and Cast Speed |
| 1.76 | Players have X% reduced Chance to Block |
| 1.71 | Monsters' Attacks have X% chance to Impale on Hit |
| 1.68 | X% increased Monster Movement Speed / X% increased Monster Attack Speed |
| 1.63 | Monsters take X% reduced Extra Damage from Critical Strikes |
| 1.63 | Monsters have a X% chance to Ignite, Freeze and Shock on Hit |
| 1.56 | Players have X% to amount of Suppressed Spell Damage Prevented |
| 1.42 | Monsters gain a Frenzy Charge on Hit |
| 1.42 | Monsters gain a Power Charge on Hit |
| 1.41 | Monsters deal X% extra Physical Damage as Fire |
| 1.41 | Monsters deal X% extra Physical Damage as Cold |
| 1.41 | Monsters deal X% extra Physical Damage as Lightning |
| 1.36 | X% of Monster Damage is Converted to Fire / Monsters deal X% extra Physical Damage as Fire |
| 1.36 | X% of Monster Damage is Converted to Cold / Monsters deal X% extra Physical Damage as Cold |
| 1.36 | X% of Monster Damage is Converted to Lightning / Monsters deal X% extra Physical Damage as Lightning |
| 1.35 | Players have X% less Area of Effect |
| 1.35 | Players have X% less Accuracy Rating |
| 1.29 | +X% Monster Chaos Resistance / +X% Monster Elemental Resistances |
| 1.27 | Monsters gain X% of their Physical Damage as Extra Chaos Damage |
| 1.22 | X% increased Monster Movement Speed |
| 1.19 | Unique Boss deals X% increased Damage |
| 1.16 | Monsters Maim on Hit with Attacks |
| 1.15 | Rare Monsters have a Nemesis modifier / X% increased number of Rare Monsters |
| 1.15 | Players have no Life or Mana Regeneration |
| 1.15 | Players cannot Regenerate Life, Mana or Energy Shield |
| 1.15 | Monsters cannot be Leeched from |
| 1.06 | X% increased number of Rare Monsters |
| 1.03 | Monsters gain an Endurance Charge on Hit |
| 0.94 | +X% Monster Chaos Resistance |
| 0.92 | X% increased Monster Damage |
| 0.80 | Rare Monsters have a Nemesis modifier |
| 0.79 | Unique Boss has X% increased Life |
| 0.79 | Monsters cannot be Stunned / X% more Monster Life |
| 0.70 | +X% Monster Physical Damage Reduction |
| 0.70 | Monsters cannot be Stunned |
| 0.70 | Monsters Poison on Hit |
| 0.70 | Unique Bosses are Possessed |
| 0.70 | Monsters steal Power, Frenzy and Endurance charges on Hit |
| 0.60 | Area contains two Unique Bosses |
| 0.55 | Monsters' Action Speed cannot be modified to below Base Value / Monsters' Movement Speed cannot be modified to below Base Value / Monsters cannot be Taunted |
| 0.55 | Monsters' Action Speed cannot be modified to below Base Value / Monsters' Movement Speed cannot be modified to below Base Value |
| 0.50 | All Monster Damage from Hits always Ignites |
| 0.45 | Players cannot inflict Exposure |
| 0.45 | Monsters are Hexproof |
| 0.38 | X% more Monster Life |

0.10 point each: "Area is inhabited by …" (any monster type or Rogue Exiles), "Area has patches of … Ground" (any), many Totems, increased monster variety, increased Magic Monsters, Bloodline modifiers, single-element Monster Resistances, Monsters gain charges every 20 seconds, Players have Blood Magic or Point Blank, Players are Cursed with Punishment, monsters from Beyond, Monsters Fracture, and Quantity modifiers also apply to Rarity.

T16.5 affixes (a T16.5 map can also roll the T16 affixes above):

| Points | Affix |
|---|---|
| 6.19 | Rare Monsters have Physical Thorns reflecting X Physical Damage / Rare Monsters have Elemental Thorns reflecting X Elemental Damage |
| 5.40 | Area contains Labyrinth Hazards |
| 5.31 | Players are Cursed with Vulnerability / Players are Cursed with Temporal Chains / Players are Cursed with Elemental Weakness |
| 4.14 | Players are targeted by a Meteor when they use a Flask |
| 4.00 | X% to Monster Critical Strike Multiplier / Monsters have X% increased Critical Strike Chance |
| 3.90 | Monsters' skills Chain X additional times / Monsters' Projectiles can Chain when colliding with Terrain |
| 3.75 | <<MapUberModElderNovas ['map_monster_elder_nova_on_death_%_chance', 'map_pack_size_+%', 'map_item_drop_quantity_+%', 'map_item_drop_rarity_+%']>> |
| 3.49 | Rare Monsters have Volatile Cores |
| 3.36 | Buffs on Players expire X% faster |
| 3.18 | Monsters fire X additional Projectiles / Monsters have X% increased Area of Effect |
| 2.84 | Players have X% to all maximum Resistances |
| 2.84 | Monsters Ignite, Freeze and Shock on Hit |
| 2.71 | Monsters have X% chance to Suppress Spell Damage |
| 2.57 | Rare Monsters each have X additional Modifier / X% increased number of Rare Monsters |
| 2.55 | Monsters gain X% of Maximum Life as Extra Maximum Energy Shield |
| 2.48 | Monsters gain X% of their Physical Damage as Extra Damage of a random Element |
| 2.46 | Debuffs on Monsters expire X% faster |
| 2.40 | Rare monsters in area are Shaper-Touched |
| 2.38 | Players have X% reduced Maximum total Life, Mana and Energy Shield Recovery per second from Leech |
| 2.34 | Monsters inflict X Grasping Vines on Hit |
| 2.27 | Monsters Poison on Hit / Monsters have X% increased Poison Duration / All Damage from Monsters' Hits can Poison |
| 2.25 | Players are assaulted by Bloodstained Sawblades |
| 2.22 | Players have X% less effect of Flasks applied to them |
| 2.19 | Monsters have X to Maximum Endurance Charges / Monsters gain an Endurance Charge when hit |
| 2.15 | X% increased Monster Cast Speed / X% increased Monster Attack Speed / X% increased Monster Movement Speed |
| 1.90 | +X% Monster Physical Damage Reduction / +X% Monster Elemental Resistances / +X% Monster Chaos Resistance |
| 1.89 | Players have X% less Defences |
| 1.79 | Monsters gain a Frenzy Charge on Hit / Monsters have X to Maximum Frenzy Charges |
| 1.77 | Monsters gain X% of their Physical Damage as Extra Chaos Damage |
| 1.74 | Unique Monsters have a random Shrine Buff |
| 1.70 | The Maven interferes with Players |
| 1.66 | Monsters take X% reduced Extra Damage from Critical Strikes |
| 1.65 | Monsters gain a Power Charge on Hit / Monsters have X to Maximum Power Charges |
| 1.65 | Area contains Drowning Orbs |
| 1.55 | Area contains Runes of the Searing Exarch |
| 1.50 | Map Boss is accompanied by a Synthesis Boss |
| 1.41 | Monsters have X% Chance to Block Attack Damage |
| 1.40 | Players have X% less Area of Effect |
| 1.31 | Monster Damage Penetrates X% Elemental Resistances |
| 1.30 | Rare monsters in area Temporarily Revive on death |
| 1.25 | Auras from Player Skills which affect Allies also affect Enemies |
| 1.10 | Area contains patches of moving Marked Ground, inflicting random Marks |
| 1.05 | Monsters cannot be Stunned / Monsters' Action Speed cannot be modified to below Base Value / Monsters' Movement Speed cannot be modified to below Base Value |
| 0.97 | X% increased Monster Damage |
| 0.80 | X% chance for Rare Monsters to Fracture on death |
| 0.70 | Unique Bosses are Possessed |
| 0.49 | X% more Monster Life |

Any affix not listed scores 0.10 point.

## Map Loot Progression

- No artificial loot multipliers: map monster drops come only from the quantity and rarity of map and monster modifiers (with Map Affix Difficulty when that setting is on). Currency, card and scarab weights are the game's own.
- Enables the additional scarab rules listed under **Scarab Changes** when both categories are on.

- The old **increased Quantity of Items found** suffix (of Collecting 4–8%, of Gathering 9–12%, of Hoarding 13–16%, of Amassment 17–20%) rolls again wherever the Item Rarity suffix rolls, tier for tier and as often: tiers 1–2 on rings, amulets, helmets, gloves and boots, tiers 3–4 on rings, amulets and helmets. A new **Item Quantity prefix** (Collector's 6–9%, Gatherer's 10–14%, Hoarder's 15–18%, Amasser's 19–22%) is the quantity twin of the Item Rarity prefix: it rolls where that prefix rolls, at the same levels and weights, and can sit on an item with the rarity prefix and the quantity suffix. Both get ranked series I–V (prefix: 23% at rank I T4 up to 76–88% at rank V T1). Ranked orbs add its series I–V (21% at rank I T4 up to 68–80% at rank V T1).
- Seven uniques get back the item quantity line they had before the game removed quantity from gear: Thief's Torment (10–16%), Perandus Blazon (6–8%), Sadima's Touch (5–10%) and Goldwyrm (6–10%) in place of the rarity line that replaced it, The Pariah (15% per white socket, in place of rarity per white socket), and Greed's Embrace (10–15%) and Ventor's Gamble (−10% to 10%) on top of their rarity line. Items already found keep their lines; new drops get the restored unique.

## Encounter Rewards

- Supported chests and encounters can grant extra currency or equipment. Compatible rewards such as Essences, Oils, Expedition artifacts, and splinters can drop in larger stacks. Eligible rewards can also upgrade to a higher tier.
- The character's Item Quantity adds extra rewards and larger stacks; its Item Rarity raises the chance to upgrade a reward to a higher tier, as in the old game (rarity makes drops better, quantity makes more of them).
- Eligible rewards can benefit from Eldritch altar duplication. When **Map and Monster Affix Loot** is on, map difficulty also affects the extra rewards.

## Pantheon-Touched Monsters

- Allows Pantheon-touched rares to appear earlier in the campaign. In maps they come only from the game's own rare monster modifiers: the Scarab of Divinity no longer adds any.
- Campaign kills can convert eligible equipment into currency and grant a minimum Chaos Orb reward based on monster level.
- In maps, eligible drops convert into Chaos and Divine Orbs. The reward responds to the map's and the player's Item Quantity and to More Currency. Item Rarity only improves the rarity of what drops; it does not grow the reward. Protected uniques, quest items, and gold are kept.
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
- Junk divination cards go earlier, from a lightly juiced map: any Divination chisel or divination card scarab, at least +100% More Currency, or a difficulty of ×3 (about any rare T16). They are the cards in **Loot Cleanup: divination cards it removes** (advanced setting): by default the 3.29 tiers a NeverSink strict filter hides (t4c, t5c, t4 and t5), plus Birth of the Three and Blessing of God.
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
  - Belts: **Headhunter's Trophy** (when you kill a Rare monster, you gain its modifiers for 60 seconds), **Mageblood's Elixirs** (the leftmost 4 magic utility flasks always apply and cannot be used), or **Bisco's Fortune** (Rampage, 1% increased Rarity per 15 Rampage kills, 5% increased Quantity). They can go on any rare or unique belt, Headhunter and Mageblood included.
  - Bows: **Endless Quiver** (+5 projectiles), **Windborne Haste** (25% increased Action Speed) or **Blighted Might** (gain 50% of Physical Damage as Extra Chaos Damage).
  - One- and two-handed melee weapons and Warstaves: **Rampaging Reach** (20% increased Area of Effect per enemy killed recently, up to 300%), **Windborne Haste** or **Spirit Strikes** (non-Vaal strike skills target 3 additional nearby enemies).
  - Wands, Staves, Sceptres and Rune Daggers: **Cataclysm** (enemies you kill have a 35% chance to explode for a quarter of their Life as Chaos damage), **Windborne Haste** or **Echoing Arcana** (spells repeat an additional time).
- Effects on two dual-wielded weapons stack. Energy Shield recovered on block still respects keystones such as Ghost Dance.

See [Legendary Implicit Catalog](docs/legendary-implicits.md) for details.


## License

GNU General Public License v2: see [LICENSE](LICENSE).
