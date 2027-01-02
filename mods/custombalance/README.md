# Custom Balance

Custom Balance adds independent balance categories to [LocalExile](https://github.com/LocalExile/LocalExile): gem and
scarab changes, map chisel scaling, map and monster loot, encounter rewards, Pantheon-touched monsters, ranked crafting
currencies (I–V), ranked Harvest crafts, a shop for the ranked orbs, ground currency stacking, Faustus at Allflame mid-league prices, Legendary implicits, and
two test tools (Craft Item and `/pob` build import). Each category is a switch in Waypoint's settings.

## Installation

Install **Custom Balance** from Waypoint (**Mods → Browse**, or from this folder on disk) and enable it. Install
ClientExtender through Waypoint for the client-side features: tooltips, the ranked crafting panels, the Legendary Implicits
bench panel, the Craft Item window and the client table rows of the ranked orbs. The server effects work without it.

Every Custom Balance window can be moved: drag it by its title. It stays on screen and opens where you left it next time. Double-click the title to put it back in its usual place.

If you already use standalone versions of these changes, disable the overlapping Breach, Anarchy, Risk, special chisel,
tooltip and loot weight mods before enabling their Custom Balance counterparts.

## Compatibility

- LocalExile **0.9.1-beta** (`compatibleClientVersions` in `mod.json`).
- ClientExtender **1.8.0** or newer below 2.0 on client **3.29.3d**, for the client half.
- Depends on LocalExile's `Game`, `Atlas`, `Breach` and `Cosmetics` modules. Runs in every league.

## Commands

| Command | Category | Does |
|---|---|---|
| `/rh` | Ranked Harvest Crafts | opens the Ranked Harvest panel; `/rh augment\|reforge\|remove <type> <I-V>` crafts from the chat |
| `/cbshop` | Custom Balance Shop | opens the shop panel |
| `/cleanup [<category>\|all on\|off]` | Loot Cleanup | opens the Loot Cleanup panel (or lists the categories in the chat); `/cleanup <category> on\|off` picks the drops never created for this character |
| `/chisel <count\|max> [avarice\|procurement\|scarabs\|divination\|proliferation]` | Map Chisel Changes | puts that many Maven's Chisels on every map in the inventory (up to 200 per map), paid from the inventory, then the stash |
| `/cbcraft` | Craft Item (test tool) | opens Craft Item while Faustus's Currency Exchange is open |
| `/importitem`, `/createitem` | Craft Item (test tool) | creates the item copied in game or in Path of Building |
| `/pob <link>`, `/pob confirm` | /pob build import (test tool) | describes, then applies, a Path of Building build |
| `/petpickup [on\|off]` | Pet Pickup | shows, or turns on or off for this character, the pet fetching currency |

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
| `lootCleanup` | Loot Cleanup: the `/cleanup` command and panel (each character picks what to remove; off until then) | on |
| `junkUniqueBases` | Loot Cleanup: unique bases it removes (advanced) | a NeverSink strict filter's hidden bases |
| `junkCurrencies` | Loot Cleanup: currencies it removes (advanced) | 24 cheap currencies |
| `junkScarabs` | Loot Cleanup: scarabs it removes (advanced) | 97 low-tier scarabs and embers |
| `junkDivinationCards` | Loot Cleanup: divination cards it removes (advanced) | 289 low-tier cards |
| `craftItem` | Craft Item (test tool) | on |
| `pobImport` | /pob build import (test tool) | on |
| `allflameEconomy` | Allflame Mid-League Economy | on |
| `portalsOnDeath` | Map Portals Close Only on Death | on |
| `ringAuraCorruptions` | Aura Effect Corruptions on Rings | on |
| `restoredFlaskSuffixes` | Restored Utility Flask Suffixes | on |
| `synthesisOrbs` | Synthesis Orbs | on |
| `synthesisedDrops` | Synthesised Drops | on |
| `petPickup` | Pet Pickup | on |
| `bigStacks` | Big Stacks | on |

To play with Pantheon-touched as your only custom mechanic, enable **Pantheon-Touched Monsters** and turn off the other categories.

## Gem Changes

- Restores the Mercenaries-era activation interval and per-energy hit and ailment damage scaling for **Penance Brand of Dissipation**.
- The profile applies at every gem level. It does not change gem quality.
- With ClientExtender, the gem tooltip shows the 0.75-second activation interval and 30% more hit and ailment damage per additional energy, with or without Alt. These values come from the mod's client data, so the tooltip shows them even when this category is off.

## Scarab Changes

- **Breach Scarab of Instability** adds ten Unstable Breaches. A map can generate more Breaches from other sources. Breach monsters drop 38% fewer items and the map 38% fewer Wombgifts, so an alch-and-go Breach map pays about as much per hour as the other mechanics. ClientExtender updates the English tooltip for this scarab.
- **Breach monsters take a juiced map's bonuses more slowly:** they bring hundreds of monsters, so on a chiselled 2 Risk map they multiplied far more loot than any other mechanic. Each Breach monster gets the square root of the map's More Currency, More Scarabs and More Divination Cards, and of the difficulty quantity above a typical six-affix T16. An alch-and-go Breach map pays as before, and the map's own monsters keep every bonus.
- **Legion Scarab** adds ten Legion encounters and **Essence Scarab** ten Imprisoned Monsters, like the Breach Scarab of Instability; two of each fit in the map device (the game allows five). A small map may have room for fewer. With ClientExtender installed, their tooltips show the mod's values.
- **Anarchy Scarab** adds extra Rogue Exiles.
- **Ambush Scarab of Potency** also makes strongbox monsters Enraged, with 500% increased item quantity and 25% increased attack speed (the old Sextant modifier), and gives strongboxes 30% increased item quantity. The device takes one.
- **Combined scarabs** do several things at once and are rarer for it: the **Harvest Scarab of Cornucopia** is a whole Harvest in one slot (the Sacred Grove, high tier crops and doubled Lifeforce; already among the rarest scarabs), and the **Beyond Scarab of Resurgence** opens Beyond itself, without a Beyond Scarab (0.1 times its weight). The **Abyss Scarab of Descending**, which always opens the Abyssal Depths, drops at 0.15 times its weight. Abyss Scarab of Crystals drops at 0.2 times its weight, Bestiary Scarabs of the Herd and of Duplicating at 0.15. The plain **Harvest Scarab**'s grove always grows high tier crops. ClientExtender adds these effects to their tooltips; the item names are the game's, so loot filters still find them.
- **Scarab of Risk** rolls 5 more map modifiers, and two fit in the map device (10 modifiers), so a first scarab makes the map a little harder before the full set. These count as scarab effects and use the special chisel scaling when **Map Chisel Changes** is enabled.
- **Scarab of Wisps** empowers monsters with 6,000 Wildwood Wisps instead of 2,000, and only one fits in the map device (the game allows two). With ClientExtender installed, the Breach Instability, Risk and Wisps tooltips show the mod's values.
- With **Map Loot Progression** enabled as well, additional scarab rules affect Strongboxes, Tormented Spirits, Abyss monsters, Divination Scarab of Plenty, Legion splinters and emblems, and Wildwood Wisps. The combination also adjusts drops from Glittering, Titanic, Blight Invigoration, Sulphite Fumes, and wisp-empowered monsters.

## Map Chisel Changes

- **Maven's Chisels only work on Tier 16.5 maps** (Originator Influenced Tier 16 maps, whatever their modifiers) **and Nightmare Maps**: they are an endgame system, and the big profits belong to the hardest maps. A chisel used on another map is refused; a map that already holds chisels opens without them (the chat says so). A T16 earns from its quantity, scarabs and Atlas.
- The special chisels for currency, rarity, and scarabs add their respective reward bonuses and 2.5% increased pack size each (+500% at 200 chisels). Applications stack on the same map.
- A map takes at most **200 special chisels** (Avarice, Procurement, Scarabs, Divination and Proliferation), all kinds together. Every chisel-scaled affix grows from its rolled value to its cap over those 200 chisels, so each chisel makes the map harder and every map is equally hard at the same count. A chisel past 200 is refused and not consumed. With ClientExtender installed, the map tooltip shows `Chisels: N / 200`, then each kind's count with its bonus from the map's own affixes, such as `Avarice: 50 (+420% More Currency)`.
- `/chisel 100 avarice` puts 100 Chisels of Avarice on every map in the inventory at once; `/chisel max scarabs` fills them up to 200. Same rules as a click: corrupted and mirrored maps are skipped, each map stops at 200, and the chisels come from the inventory, then the stash, all or nothing.
- Each special chisel adds its reward (Avarice: More Currency, Procurement: item rarity, Scarabs: more scarabs, Divination: more divination cards, Proliferation: league mechanic rewards) at a rate that falls slowly with the map's total chisel count: 26% − 0.06% × total per chisel, times a factor per kind set so that every kind returns about the same per Divine Orb spent at Allflame mid-league prices: Avarice ×0.11, Divination ×0.3, Scarabs ×0.022 (each kill's scarabs grow with the whole bonus and scarabs are worth about 30 chaos), Procurement ×1. On a map as hard as a typical six-affix T16, 100 Chisels of Avarice give about +220% More Currency and 200 about +310%. The tooltip shows the chisels' bonus; when the device opens, the chat gives the whole bonus the map has, with its own More Currency affix and the Atlas. Chisels multiply what the map already drops, so they pay most on juiced maps (Risk, Wisps, Breaches...) and on hard affixes.
- **Maven's Chisel of Proliferation is the league mechanic chisel**: instead of its pack size quality, its bonus goes to the map's focused league mechanics' own rewards (Harvest Lifeforce, Legion splinters and emblems, essences, Beyond tainted currency). A mechanic's focus is its scarabs in the Map Device (one point each) and the Atlas passives that change it (one point per four of their stats); its points raise that mechanic's rewards, the later ones more (×1.38 at 2 points, ×2.62 at 6, ×3.48 at the 8 point cap). The chisels' bonus is shared between the focused mechanics by their points (2 Harvest scarabs and 1 Essence scarab give Harvest two thirds of it), and grows by half for each focused mechanic past the first: one mechanic gives the most of its own rewards, several give more in total. A map without a focused mechanic gets nothing from them. With ClientExtender installed, its tooltip reads "enhancing League Mechanic rewards" instead of Pack Size. So that each mechanic scarab pays about like the ten breaches of a Breach Scarab of Instability at mid-league prices, Essence monsters drop ×6 essences (only on a map with an Essence scarab or Essence Atlas passive: an essence found elsewhere keeps its stock count; the corrupted-only Essences of Horror, Hysteria, Insanity and Delirium skip that ×6), Harvest ×3.5 Lifeforce and Beyond demons ×2.2 tainted currency (Volatile Vaal Orbs, about six Divine Orbs each, at a tenth of that). With the Beyond Scarab the faction boss always comes at the sixth demon pack (8% a portal before), and Volatile Vaal Orbs drop half as often; its cheaper tainted currencies (Chaos, Fusing, Chromatic, Jeweller's, Mythic, Armourer's, Blacksmith's) drop three times as many. One dropped stack of Tainted Divine Teardrops holds at most 3 and one of Tainted Exalted Orbs at most 5, however juiced the map. Legion monsters drop 0.45 times their splinters and emblems (its chests and hoards are unchanged): the Legion Scarab's ten monoliths break out about two thousand monsters, whose many rares already pay in ordinary loot. Past the first Legion Scarab, more Legion scarabs pay less of these: a second Legion Scarab halves them, the Scarab of Officers keeps 0.8 and the Scarab of Eternal Conflict (every member breaks out again, each time with more rewards) 0.1. Legion Atlas passives lower them too, by 0.43 per focus point (about 0.1 with the whole cluster): its passives already add splinters, members and generals, and the whole cluster made Legion pay five times its alch-and-go value against twice for the other mechanics. Mechanics whose rewards do not come from kills (Ritual, Breach Hiveblood, Expedition, Delirium, Ultimatum rounds) are not covered.
- The map's affixes decide how much of that reward it earns: the key's own, the modifiers Risk scarabs add when the map opens, and five reference affixes for each Scarab of Wisps. Their danger, scaled by the chisels, is compared with a typical six-affix chaos-rolled T16 at the same count, then squared: more affixes earn more, and at the same count hard affixes earn much more than dodged ones. A four-affix map earns about a third, six affixes dodging the hardest about three quarters, the hardest T16 rolls about twice the reward, and T16.5 affixes up to twice. So an easy T16.5 does not pay its chisels back: at Allflame mid-league prices, 100 Chisels of Avarice (about 29 Divine Orbs) return about 4 Divine Orbs on a T16.5 without Risk, about pay themselves back with one Risk scarab, and pay well with two Risk scarabs or Risk and Wisps. Scarabs such as Risk and Wisps also keep paying on their own without chisels.
- **Why the tooltip and the chat can show different bonuses:** the tooltip counts only the key's own affixes; the chat at opening also counts Risk's modifiers and Wisps. The difficulty factor stops at twice the reward, so a map already that hard gains nothing more there. More difficulty still pays: every point of difficulty adds item quantity to all monster loot (see Map and Monster Affix Loot), and that quantity has no limit. More chisels also still raise the bonus, since the limit applies to the difficulty factor, not to the chisel count.
- Each application strengthens eligible monster modifiers up to their individual limits. Monster attack and cast speed stop at +150% and extra maximum charges at +10, since more lags or freezes the game; what the caps take comes back as more monster damage (the lost speed exactly; for maximum charges a more damage growing with every chisel up to +400% at 200), so the map stays as hard. With **Scarab Changes** enabled, eligible modifiers added by Risk follow the same scaling.
- A Scarab Chisel can add extra scarab rolls when the scarab bonus exceeds one guaranteed roll.
- With an **Ambush Scarab** (and **Scarab Changes** enabled), the chisels choose the strongboxes: Divination chisels favour Diviner's boxes, Avarice chisels Arcanist's boxes, Scarab chisels Operative's boxes (the scarab box), Procurement chisels Jeweller's and Ornate boxes. Half the 200 chisels of one kind make about three quarters of the boxes that kind, 200 about 90%; several kinds share by their counts. Proliferation is the box chisel: each adds 0.25 boxes, every other chisel 0.02, up to 20 more boxes (50 Avarice and 50 Proliferation: 14 more; 100 and 100: 20; 200 Avarice: 4), so mixing pays more than one kind alone. Every rare or unique map strongbox drops twice its stackable rewards (magic boxes get 35% of the gains below, normal boxes none; a corrupted box counts as its rarity), while magic boxes keep only half their stackable rewards and normal boxes a quarter (a lone Divine Orb stays with that chance), so only rare boxes really pay, and a guardian item quantity bonus (Ambush Scarab of Potency) shrinks by the chisels' pack size, since their larger packs already bring more guardians. Likewise weighted by rarity, Arcanist's boxes' currency stacks grow by the map's whole More Currency bonus Diviner's boxes' cards by three tenths of its divination card bonus (cards are worth more than an average currency unit), and Operative's boxes' scarabs by a tenth of its More Scarabs bonus (a scarab is worth far more than an average currency unit) (at most 20 full stacks a drop), while their other stackables (a Diviner's currency, an Arcanist's cards) keep their stock count: Avarice never grows cards, Divination never grows currency. Not with Strongbox Scarab of Containment.
- With ClientExtender installed, recognized affix lines on identified maps show their chisel-scaled values directly. Atlas and scarab effects are applied when the map opens.

## Map and Monster Affix Loot

- Monster affixes grant item quantity and rarity bonuses based on their individual weights. On supported stock LocalExile 0.9.1-beta, the mod offsets the generic rare affix-count bonus before applying its weighted affix rewards. Gold has its own correction for the native caps and rarity curve.
- Every map modifier and every modifier added by Risk increases map monster loot: each point of difficulty (an average affix scores about 1.4, scored at its stock values) adds +25% item quantity (no rarity: rarity comes from the map's own affixes, the character and Procurement chisels). A typical six-affix T16 drops about 3.1 times as much, with two Risk scarabs about 6.5 times: difficulty raises the profit, and the chisels make a juiced map pay.
- The map's difficulty also scales the league rewards a monster drops, which the game never scales by quantity, but more slowly (the square root of the quantity factor, at most ×3: about ×3 with two Risk scarabs): Harvest Lifeforce, Legion splinters, Breach Wombgifts, Beyond tainted currency, essences, the Trialmaster's catalysts, scarabs and Stacked Decks from scarab packs. Harvest Lifeforce takes the difficulty past a typical T16 faster (its share above that to the power 0.75 more), so a juiced Harvest keeps up with the other mechanics. Single rare items (the Sacred Blossom, uniques) stay single, and ordinary currency a mechanic adds (the Eldritch altars' orbs) is left as it is. Rewards that do not come from a kill (Ritual tribute, Breach Hiveblood, Expedition artifacts, Delirium splinters, league chests) are not scaled yet.
- When **Encounter Rewards** is enabled, map difficulty also contributes to supported encounter rewards.

## Map Guide: When Chisels Pay

Chisels are an endgame tool: they multiply what a map already drops, so they pay only on maps that already drop a lot. Estimates from December 21 test maps (Divine Orbs at Allflame mid-league prices; a Chisel of Avarice costs about 0.29): 100 Chisels of Avarice return about 1.3 times their cost on a T16 with two Risk scarabs and Wisps (about +37 Divine Orbs for 29) and about 3 times on a T16.5 with two Risk; on a T16 with one Risk or with few scarabs they lose money. Each extra chisel still pays up to 200, a little less each time.

- **Progression:** start with T16 + 1 Risk + Wisps without chisels, add the second Risk when the build holds, then chisel T16 with 2 Risk and hard affixes, or any T16.5 with at least one Risk.
- **One kind per map:** the kinds share the 200-chisel limit, so mixing kinds splits the bonus. Avarice (More Currency) is the money chisel; Scarabs and Divination pay in scarabs and cards; Procurement (rarity) is for uniques, but rarity gives less and less above about +12,000% in total.
- **Hard affixes pay twice:** they add item quantity and raise the chisel reward (see **Affix points** below).

### Affix points

Every map affix has a **weight** (how much harder its kind of effect makes the map); its **points** are that weight plus a part that grows, with diminishing returns, with its values. Points decide two things:

- **Item quantity:** each point of the map's affixes and of those Risk adds gives +25% item quantity to monster drops.
- **Chisel reward:** it grows with the square of the points of the map's own affixes against a typical six-affix T16 (about 8.3 points), up to twice the reward. Risk's affixes do not count here: they stay hidden until you enter the map.

Points at each affix's usual highest values (a lower roll scores a little less; chisels raise the values and the points). A T16.5 map can also roll the T16 affixes. An affix worth 0.10 takes a slot for almost nothing.

| Points | T16 affixes | T16.5 affixes |
|---|---|---|
| 4 and more | | Physical and Elemental Thorns on rares 6.19 · Labyrinth Hazards 5.40 · cursed with Vulnerability, Temporal Chains and Elemental Weakness 5.31 · Meteor when using a Flask 4.14 · critical strike chance and multiplier 4.00 |
| 3 to 4 | Elemental Thorns on rares 3.48 · critical strike chance and multiplier 3.19 | chain and chain off terrain 3.90 · Elder novas on death 3.75 · Volatile Cores on rares 3.49 · buffs on players expire faster 3.36 · additional projectiles and area 3.18 |
| 2.5 to 3 | buffs on players expire faster 2.94 · −maximum resistances 2.84 · Physical Thorns on rares 2.77 · Temporal Chains 2.67 · critical strike chance 2.61 | −maximum resistances 2.84 · always Ignite, Freeze and Shock 2.84 · monsters suppress spells 2.71 · extra modifier on rares and more rares 2.57 · life as extra Energy Shield 2.55 |
| 2 to 2.5 | less Life and ES recovery 2.46 · avoid elemental ailments 2.43 · monster area 2.33 · Elemental Weakness 2.32 · Vulnerability 2.32 · monsters suppress spells 2.24 · reduced non-curse auras 2.24 · Hinder on spell hit 2.20 · life as extra Energy Shield 2.10 · movement, attack and cast speed 2.00 | extra damage of a random element 2.48 · debuffs on monsters expire faster 2.46 · Shaper-touched rares 2.40 · reduced leech 2.38 · Grasping Vines 2.34 · poison on hit, duration and all hits poison 2.27 · Bloodstained Sawblades 2.25 · less flask effect 2.22 · endurance charges 2.19 · cast, attack and movement speed 2.15 |
| 1.75 to 2 | additional projectiles 1.97 · avoid Poison, Impale and Bleeding 1.95 · less cooldown recovery 1.94 · Blind on hit 1.94 · less curse effect on monsters 1.92 · Enfeeble 1.86 · boss life and area 1.82 · chain 1.80 · reduced flask charges 1.80 · boss damage and speed 1.76 · reduced block 1.76 | physical damage reduction and all resistances 1.90 · less defences 1.89 · frenzy charges 1.79 · extra chaos damage 1.77 |
| 1.5 to 1.75 | Impale 1.71 · movement and attack speed 1.68 · reduced extra damage from crits 1.63 · Ignite, Freeze and Shock chance 1.63 · suppressed damage prevented 1.56 | shrine buff on uniques 1.74 · the Maven interferes 1.70 · reduced extra damage from crits 1.66 · power charges 1.65 · Drowning Orbs 1.65 · Runes of the Searing Exarch 1.55 · Synthesis boss 1.50 |
| 1.25 to 1.5 | frenzy or power charge on hit 1.42 each · extra fire, cold or lightning 1.41 each · converted to and extra fire, cold or lightning 1.36 each · less area 1.35 · less accuracy 1.35 · chaos and elemental resistances 1.29 · extra chaos damage 1.27 | block attacks 1.41 · less area 1.40 · penetrate elemental resistances 1.31 · rares revive 1.30 · auras also affect enemies 1.25 |
| 1 to 1.25 | movement speed 1.22 · boss damage 1.19 · Maim 1.16 · Nemesis and more rares 1.15 · no regeneration 1.15 · cannot regenerate 1.15 · cannot be leeched from 1.15 · more rares 1.06 · endurance charge on hit 1.03 | Marked Ground 1.10 · cannot be stunned and action speed floor 1.05 |
| under 1 | chaos resistance 0.94 · monster damage 0.92 · Nemesis 0.80 · boss life 0.79 · cannot be stunned and more life 0.79 · physical damage reduction 0.70 · cannot be stunned 0.70 · Poison on hit 0.70 · possessed bosses 0.70 · steal charges 0.70 · two unique bosses 0.60 · action speed floor 0.55 · always Ignites 0.50 · no Exposure 0.45 · Hexproof 0.45 · more monster life 0.38 | monster damage 0.97 · rares Fracture 0.80 · possessed bosses 0.70 · more monster life 0.49 |
| 0.10 | "Area is inhabited by …", "patches of … Ground", Totems, monster variety, more Magic monsters, Bloodlines, single-element resistance, charges every 20 seconds, Blood Magic, Point Blank, Punishment, monsters from Beyond, Monsters Fracture, Quantity also applies to Rarity | any affix not listed |

## Map Loot Progression

- No artificial loot multipliers: map monster drops come only from the quantity and rarity of map and monster modifiers (with Map Affix Difficulty when that setting is on). Currency, card and scarab weights are the game's own.
- Enables the additional scarab rules listed under **Scarab Changes** when both categories are on.
- Valdo's Puzzle Box and the Voidborn Reliquary Key drop 10 times less often than the server's own weight (about 1 box per 900 plain T16 maps, 1 key per 2,000), still scaled by item quantity: juiced maps find more, and any map can still drop one.
- Trarthan Scarab of Surprising Alliances and Harvest Scarab of Doubling have a 5 times lower weight among scarabs (a juiced T16 dropped 22-42 and 33-39 of them). Scarab chisels, which add scarabs, still find many more of them.
- A map's own divination cards (or the scried map's) weigh 20 times less in its card pick without card investment: a juiced Dunes dropped 52 The Fortunate, and an Apothecary came every 3-4 Cage maps. The map's divination card bonus (Divination chisels, quality, scarabs, Atlas) raises their weight back, toward a fifth of the server's own at +200% and two fifths at most, so card chisels pay back about 1.1-1.6 times their price on a good card map at 25-100 chisels. Which cards can drop is unchanged, and global cards keep their weight. Energy Sword and Reflection of the Heart are 3 times rarer on top. The Hive of Knowledge, which the server dropped in every map, drops only in Maze, Vaal Pyramid and Vaal Temple maps, as their area card. Strongbox and other chest cards keep their weights, but a Hive of Knowledge from a chest outside those maps becomes another card of the same chest.
- The divination cards Treasures of the Vaal, Luck of the Vaal, The Devastator and Blessing of God never drop, from monsters or from chests and strongboxes: they are not in the real game (never added, or drop disabled), but the server's drop data gave them a weight (Treasures of the Vaal: 5-9 per juiced map).
- The old **increased Quantity of Items found** suffix (of Collecting 4–8%, of Gathering 9–12%, of Hoarding 13–16%, of Amassment 17–20%) rolls again wherever the Item Rarity suffix rolls, tier for tier and as often: tiers 1–2 on rings, amulets, helmets, gloves and boots, tiers 3–4 on rings, amulets and helmets. A new **Item Quantity prefix** (Collector's 6–9%, Gatherer's 10–14%, Hoarder's 15–18%, Amasser's 19–22%) is the quantity twin of the Item Rarity prefix: it rolls where that prefix rolls, at the same levels and weights, and can sit on an item with the rarity prefix and the quantity suffix. Both get ranked series I–V (prefix: 23% at rank I T4 up to 76–88% at rank V T1). Ranked orbs add its series I–V (21% at rank I T4 up to 68–80% at rank V T1).
- Seven uniques get back the item quantity line they had before the game removed quantity from gear: Thief's Torment (10–16%), Perandus Blazon (6–8%), Sadima's Touch (5–10%) and Goldwyrm (6–10%) in place of the rarity line that replaced it, The Pariah (15% per white socket, in place of rarity per white socket), and Greed's Embrace (10–15%) and Ventor's Gamble (−10% to 10%) on top of their rarity line. Items already found keep their lines; new drops get the restored unique.

## Encounter Rewards

- **Delirious maps are as hard as in the real game** (temporary, until LocalExile does it itself): with Delirium Orbs in the Map Device, the map's own monsters take less damage like monsters in a Delirium mirror's fog (at 100% delirious: normal and magic 96% less, rare 90%, unique 80%) and deal up to 30% more damage. The server already makes their drops much larger on delirious maps (about two and a half times with five orbs on a juiced map), so the mod lowers their item quantity by up to 25% at 100%: five orbs pay about 1.5 times a plain map, as much an hour once the fog's extra time is counted.
- Supported chests and encounters can grant extra currency or equipment. Compatible rewards such as Essences, Oils, Expedition artifacts, and splinters can drop in larger stacks. Eligible rewards can also upgrade to a higher tier.
- Eligible rewards can benefit from Eldritch altar duplication. When **Map and Monster Affix Loot** is on, map difficulty also affects the extra rewards.
- League encounters that do not pay in kills are brought near a Breach Scarab of Instability's ten breaches (about 180 chaos at Allflame mid-league prices): Ritual altars give +2000% tribute, a favour page twice the offers and three more rerolls, each banked Ultimatum reward is duplicated; its currency, catalyst, card, fragment, Breach, Legion, essence, Delirium, fossil and oil rewards come four times as often (gear, gems, maps, uniques and Inscribed Ultimatums keep their chance), and Blight chests drop 24 times their stackable rewards (oils, currency, cards, essences, shards; scarabs 10 times; on a map harder than a typical six-affix T16, that much more again as the map's difficulty quantity grows past it), and three gear chests (armour, weapons, trinkets, gems, maps, generic) in five drop the loot of a currency, oil, card, essence, scarab, fossil, fragment or Breach chest instead. Blight's Harbinger lanes pick their shards by the Harbinger weights, so a Mirror Shard is as rare there as from a Harbinger.
- The mod's loot adjustments (these league encounter bonuses, the scarabs' extra effects, Breach's Wombgift scaling and the chisels' strongbox steering) work without showing in the map's modifier list: it lists the map's own affixes, Risk's modifiers and the chisels' effects.
- **Ambush Scarab:** more of its boxes are rare, with more items. About a quarter of its boxes are Arcanist's, Cartographer's, Diviner's or Operative's (one in twenty before); the Atlas passives and the chisels with an Ambush Scarab add more. The scarab duplicates nothing: the Atlas passives Backup Cache, Vault of Mysteries and Concealed Logistics still do. Nothing changes with the Ambush Scarab of Containment.
- **Abyss Scarab:** 2 more Abysses in the map (one scarab: 3, two: 5, then 2 more per scarab, plus the Atlas passives' chances), every arm spawns magic monsters, each Abyss's wave has 4 more rares, and the map never leads to the Abyssal Depths. Abyss monsters drop 8 times the items, with the same amount of gear; on a map harder than a typical T16 they take the extra difficulty and the map's More Currency, Scarabs and Cards more slowly, as Breach monsters do, and drop 30% fewer items with a Scarab of Wisps.
- **Bestiary Scarab:** every beast of the mission is red, plus 2 (white maps), 3 (yellow) or 5 (red maps) more red beasts, so a valuable craft beast turns up more often. The Menagerie keeps 1,000 beasts and forgets the oldest first: use or itemise the good ones.
- **Incursion Scarab:** every room's monsters are magic and its packs 15% larger.

## Pantheon-Touched Monsters

- Allows Pantheon-touched rares to appear earlier in the campaign. In maps they come only from the game's own rare monster modifiers: the Scarab of Divinity no longer adds any.
- Campaign kills can convert eligible equipment into currency and grant a minimum Chaos Orb reward based on monster level.
- In maps, eligible drops convert into Chaos and Divine Orbs. The reward responds to the map's and the player's Item Quantity and to More Currency. Item Rarity only improves the rarity of what drops; it does not grow the reward. Protected uniques, quest items, and gold are kept.
- This category works independently of scarab, gem, and general loot changes.

## Currency Crafting

- Adds five ranks (I–V) each of Chaos, Alteration, Augmentation, Regal, Exalted, and Alchemy Orbs. Custom orbs stack like their stock templates.
- Each orb keeps its stock action (Chaos rerolls a rare, Augmentation adds a modifier to a magic item, and so on). Only the affix pool changes: rank I rolls **Transcendent** modifiers, rank II **Ascendant**, rank III **Exalted**, rank IV **Mythic**, and rank V **Eternal**. A rank never rolls another rank's modifiers or stock modifiers.
- Every spawnable explicit prefix and suffix of equipment has a ranked family: the base families, single-tier families, Shaper, Elder and Conqueror families, and Jun's unveiled modifiers. Jewels and flasks are not covered.
- Every family has four tiers per rank, T4 to T1, each one stronger than the one before, with T1 the rarest (weights 46, 30, 17, 8). The first families had eight tiers until December 29: an old tier on an item now loads as the kept tier just above it (T8 and T7 become T4, T6 and T5 T3, T4 and T3 T2, T2 and T1 T1), with its values unchanged. Values start above the stock top tier and grow with rank and tier. A stat whose stock value is at most 5 gains 1 per rank instead; a stat that is only on or off (such as Culling Strike) keeps its value.
- An influenced family rolls only on an item with that influence; an item with two influences rolls both influences' families.
- When a modifier has an Elevated (Maven) version that only raises its numbers, its ranked family starts from the Elevated values. When the Elevated version adds or changes a line, it has its own ranked series: ranked orbs roll it on an item with the influence, four times rarer than the family's normal series.
- Jun's unveiled ranked families are never rolled by the ranked orbs or the Ranked Harvest crafts, only by the Veiled orbs below. Jun's "Trigger Level 10 Summon Spectral Wolf on Kill" has no ranked version on offer (no orb, no Craft Item page): LocalExile summons the wolf only for the stock modifier, so a ranked copy would do nothing. Craft Item's Veiled page still offers the stock one.
- **Veiled Chaos Orb I–V** and **Veiled Exalted Orb I–V** roll ranked Jun modifiers, already unveiled. They need a rare item of item level 84 or higher whose base can have veiled modifiers. The Veiled Chaos Orb rerolls the item with the rank's modifiers and one guaranteed ranked Jun modifier of that rank. The Veiled Exalted Orb removes a random modifier, then adds a ranked Jun modifier; it is refused on an item that already has one. They never roll the Elevated series. A drawback keeps its stock value: the flask modifier's "33% reduced Flask Charges gained" stays 33% at every rank, only its increased effect of Flasks grows. Their rank icons are drawn from the stock Veiled orb art, and they drop like the other ranked orbs.
- A family is offered only when the item level reaches the stock top tier's required level, capped at 85 (so life, % armour, evasion and energy shield roll from item level 85). If the item offers no family, the orb is refused and not consumed. Ranked orbs also refuse items below item level 84; the chat says why and the orb is not consumed.
- Ranked chance to Freeze, Shock, or Ignite can pass 100%; the tooltip shows the rolled percentage instead of "Always Freeze".
- Socketed-gem modifiers that work through a support (the Shaper, Elder and Delve socketed bonuses, reduced reservation, the essences' socketed bonuses) give the socketed skill their ranked value, not the stock one. Ranked "Grants Level X" and "Supported by Level X" modifiers hold one gem level per tier, rising tier by tier from above the stock level up to the highest level the game has for that gem (40 for most gems, 25 for Envy, 10 for Convocation), reached at rank V T1, and grant that level. From a stock level of 20, rank I holds levels 21-24 (T4 to T1), rank II 25-28, rank III 29-32, rank IV 33-36 and rank V 37-40.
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
- With **Synthesis Orbs** on, it also sells the ranked synthesis orbs: Orb of Synthesis I–V **20, 35, 55, 80, 130** and Orb of Recollection I–V **12, 22, 35, 50, 80** Divine Orbs.
- It also sells **ranked essences** I–V of Horror, Delirium, Hysteria, Insanity, Desolation and every Deafening essence (Greed, Contempt, Hatred, Woe, Fear, Anger, Torment, Sorrow, Rage, Suffering, Wrath, Doubt, Loathing, Zeal, Anguish, Spite, Scorn, Envy, Misery and Dread; **18, 30, 48, 72, 120** Divine Orbs, a ranked Chaos Orb of the same rank plus a fifth for the guaranteed modifier). One reforges a normal or rare item of item level 84 or more as a rare with random modifiers of its rank, one of them that essence's modifier at that rank. When the ranked orbs roll the same modifier on that item type, the essence gives what the best orb roll of that rank gives (a Greed V body armour gets +775 to 789 maximum Life, like the best rank V Life an orb can roll). Other essence modifiers start at about 1.5 times their best stock value at rank I and reach 4 times it at rank V, up to the game's caps; gem levels and similar small counts gain one per rank. The ranked Insanity essence has no weapon modifier and is refused on weapons: LocalExile summons the Spectral Spirits only for the stock modifier, so a ranked copy would do nothing. With ClientExtender installed, a ranked essence's tooltip lists the modifier its rank puts on each item type, with its values. Ranked essences never drop: the shop is their only source. The shop's Essences tab shows eight of them a page, in the game's Essence stash tab order.
- Shop prices **equal the farm value**: an orb drops about once per *price* Divine Orbs found (Chaos Orb V: once per 100 Divine Orbs, sold at 100), so farming it or buying it costs the same.
- Payment comes from the inventory, then the stash. If the Divine Orbs are missing or the orbs do not fit in the inventory, the purchase is refused and nothing is spent.

## Ground Currency Stacking

- Stackable drops (orbs, ranked orbs, shards, splinters, divination cards and the like) are held back while you keep killing. Once nothing new drops for 1.5 seconds (at the latest 5 seconds after the first, or when you leave the area), they drop together (a few dozen piles per frame), merged into full stacks at the spots where they fell: a pack gives one pile per currency instead of hundreds of labels at once. Uniques and other items drop at once, as before.
- A pile that drops within 5 metres of an identical stack already on the ground joins that stack, up to its max stack size.
- Only identical items merge: never a ranked orb with its base orb, or two different currencies. Stacks held for another party member and items a player dropped are left alone.
- Loot is unchanged: the same orbs drop, in fewer piles. Loot filter rules on stack size see the merged stack.

## Big Stacks

- One cell holds up to 65,535 of a stackable item, the most the game allows: in the inventory, in normal stash tabs and in the special tabs (currency, fragment, essence, delve, blight, delirium, ultimatum and divination). Before, the currency tab stopped at 10,000 and the other special tabs at 5,000.
- Divination cards keep their set size in the inventory, because the card trade window only takes one full set. Shards and fragments that turn into an orb or a scroll when their stack is full keep their size. Items that do not stack stay single.
- In a special tab, Ctrl + click moves a whole cell, up to 65,535, into the inventory. A plain click or a split picks up one normal stack, as in the game.
- Ground piles, chisel strongbox and encounter rewards are split into stacks of this size, so a big reward is one pile, not dozens.
- The game's own drop sizes do not change: a currency that drops as a full stack (Atlas passives, Breach fruit) is still a normal full stack.
- Replaces the Bigger Stacks mod: turn it off.

## Map Portals Close Only on Death

Entering and leaving a map through its portals costs nothing; only a death in the map closes a portal. Leave with a full inventory and come back as often as you like: a party that never dies keeps all six portals. Timed portal expiry is off on these maps. This uses the game's own "portals expire on death instead" map rule, given to every map opened from a Map Device.

## Aura Effect Corruptions on Rings

A Vaal Orb on a ring can roll "<Aura> has (20–30)% increased Aura Effect" as its corrupted implicit, for Wrath, Anger, Hatred, Determination, Discipline, Grace, Malevolence, Zealotry, Pride and Purity of Elements: the amulet corruptions, at the amulet's weight (1000 each, item level 45+). Older versions of the game had Determination, Discipline and Grace aura-effect corruptions on rings; rings already roll the Mana Reservation Efficiency corruption of the same ten auras. Amulets are unchanged.

## Restored Utility Flask Suffixes

Utility flasks (Granite, Jade, Quicksilver, Silver, ...) can roll four suffixes again that older versions of the game had, with their old values and item levels, through Orbs of Alteration and any other way a magic flask gets a suffix:

- (9–17)% increased Attack Speed during Effect (of the Falcon, Eagle, Dove; item level 12, 62, 82)
- (9–17)% increased Cast Speed during Effect (of the Albatross, Hummingbird, Horsefly; item level 12, 62, 82)
- (15–45)% increased Accuracy Rating during Effect (of the Monkey, Raccoon, Crow; item level 12, 42, 72)
- (11–29)% reduced Mana Cost of Skills during Effect (of the Pupil, Initiate, Mage, Arcanist, Sorcerer; item level 12 to 80)

Each tier has weight 600, like the critical strike chance suffix. A flask still has one suffix: these share the other utility suffixes' group. Life and mana flasks are unchanged.

## Synthesis Orbs

Rare currencies change the synthesis implicits of an item that is **already Synthesised**. Any other item refuses them and nothing is spent.

- **Orb of Synthesis** (worth about 8 Divine Orbs): rolls the number of synthesis implicits again, 1, 2 or 3 at 70%, 25% and 5%, then rolls that many implicits.
- **Orb of Recollection** (worth about 5 Divine Orbs): replaces **one** synthesis implicit, picked at random, with a new one (mod and values). The others stay as they are, so you can refine an item one implicit at a time.
- **Orb of Imprinting** (worth about 4 Divine Orbs): makes an **Imprint** of a Synthesised item (any rarity but unique; not corrupted, mirrored or fractured). The Imprint goes into your inventory and its tooltip shows the saved item. Applying it to that item, and only that one, puts the item back as it was when imprinted: rarity, modifiers, name, influences and the ranks of its synthesis implicits. Each Imprint is used once; an item can have several. The usual loop: imprint, roll an Orb of Recollection, restore with the Imprint if the roll is worse, imprint again once it is better.

The implicits come from the item class's synthesis pool, at or below the item level, with no two from the same family or with the same stat. This client no longer ships the class pools, so `synthesis-implicits.json` lists them for the 25 classes that have one (from poedb's item class pages). Explicit mods and Legendary Implicits stay. The item must be identified, not corrupted and not mirrored.

### Ranked synthesis orbs

**Orb of Synthesis I–V** and **Orb of Recollection I–V** do the same as the plain orbs, then multiply the values of the new synthesis implicits:

| Rank | Values | Orb of Synthesis (farm value) | Orb of Recollection (farm value) |
|---|---|---|---|
| I | ×1.5 | 20 Divine Orbs | 12 Divine Orbs |
| II | ×2 | 35 | 22 |
| III | ×2.5 | 55 | 35 |
| IV | ×3 | 80 | 50 |
| V | ×4 | 130 | 80 |

The farm value sets the drop rate (one orb per that many Divine Orbs found); the Custom Balance Shop sells them at the same price.

Like the ranked orbs, they need an item of item level 84 or more (Cortex drops are 85). They keep the stock synthesis mods, so the values sit above the mod's usual range. A stat that is a fixed 1 (a flag, or +1 to a count) is not multiplied, and neither is the level of a granted skill ("Grants Level 10 Anger"). A mana multiplier moves away from 100% instead: at rank V, "Socketed Skill Gems get a 96% Mana Multiplier" becomes 84%, not 384%. The item remembers the rank of each synthesis implicit: a **Blessed Orb** rolls their values again in the stock range and multiplies each by its own rank, so blessing toward the stock maximum gives the best ranked value. An implicit rolled by a plain Orb of Synthesis or Recollection has no rank. Holding **Alt** over the item shows the multiplied range of each ranked implicit (for example 45(40-45)% instead of the stock 45(16-18)%), so you can tell a low roll from a high one. The ranked orbs are also sold in the Custom Balance Shop.

All the orbs drop anywhere, as rare as their farm value says (world weight 0.85 / value, Divine Orb = 0.85), like the ranked orbs. Their names and icons come from the client table rows in `client-assets/patches/advanced-crafting.datpatch.json`. The ranked ones show the plain orb's art with the rank numeral, drawn by the client DLL.

## Pet Pickup

The pet a character wears (a cosmetic pet from the Microtransactions panel) fetches what a loot filter would show of the currency lying near its owner, one stack at a time, and puts it in the owner's inventory:

- gold;
- stackable currency (orbs, shards, oils, essences and the like) and scarabs, but not the cheap ones in Loot Cleanup's `junkCurrencies` and `junkScarabs` lists (what a NeverSink strict filter hides).

The pet goes up to 45 cells from its owner and runs twice as fast as its owner while the feature is on. It leaves alone items a player dropped, quest items, and drops another player cannot see. A stack it cannot take (no room in the inventory, out of reach) is tried again 3 seconds later. Gold next to the owner is still picked up by the owner's own gold pickup.

It is on for every character that wears a pet. `/petpickup off` turns it off for that character and `/petpickup on` turns it back on; the choice is saved in `data/custombalance/pet-pickup.json`. Do not run it with another pet-loot mod.

## Synthesised Drops

Synthesised items drop again, in the Synthesis memories (the four Distant Memory maps) and in Cortex. Part of the equipment monsters drop there comes out Synthesised: its base implicits are replaced by 1, 2 or 3 synthesis implicits (70%, 25%, 5%) from its class's pool. Normal, magic and rare items can be Synthesised, uniques never. The rest of the loot stays as it is.

- The map boss: every equipment drop, plus 2 more items.
- A rare monster: 30% of its equipment drops. Other monsters: 6%.
- Item level: at most 84 in the memories. In Cortex, synthesised drops are item level 85, the only place they are.

## Allflame Mid-League Economy

- Faustus's Currency Exchange trades at Allflame (3.29) mid-league prices, frozen: poe.ninja's exchange medians from August 14 to September 4 (`allflame-prices.json`, by item name). The mod's balance is priced on the same values, so loot and what it buys stay in step. Items Allflame's exchange did not list (mostly rare divination cards) keep the live league's price, converted at its Divine Orb rate.
- Stock is unlimited: every order at the market's ratio fills at once, for any quantity. An order asking more than the market gives never fills (the prices never move), and a waiting order fills at most at the price itself, so buying and selling inside the spread earns nothing.
- Live Economy publishes its own prices every hour: turn it off (`/mod_disable liveeconomy`) to use these. While it is on, this category does nothing and says so in the server log.

## Loot Cleanup

- When you reach the endgame, if drops make the game lag or freeze, type `/cleanup` and pick the categories to remove: removed items are never created, instead of lying on the ground.
- Off for every character: nothing is removed until you turn a category on. Choices are per character, apply at once, work wherever the drops fall (not only in maps) and are saved on the server in `data/custombalance/loot-cleanup.json`, so they survive restarts.
- `/cleanup` opens a panel with one ON/OFF toggle per category (client add-on). Without the add-on it lists the categories and their state in the chat; `/cleanup <category> on|off` or `/cleanup all on|off` changes them (categories by id, or by number 1–9 in this order: normal, magic, rare, uniques, gems, jewels, currencies, scarabs, cards).
- Categories:
  - `normal`, `magic`, `rare`: weapons, armour, jewellery and flasks of that rarity, except influenced, fractured, synthesised and six-linked items;
  - `uniques`: uniques whose base is in **Junk unique bases** (advanced setting; by default the bases a NeverSink strict filter hides), except corrupted and Foulborn ones;
  - `gems`: skill and support gems without quality, except corrupted, Vaal, Awakened and exceptional (Enlighten, Empower, Enhance) gems;
  - `jewels`: non-unique jewels and tinctures (Abyss and Cluster jewels are kept);
  - `currencies`: the currencies in **Loot Cleanup: currencies it removes** (advanced setting): by default the cheap ones a player needs thousands of to be worth anything, namely Scrolls of Wisdom, Portal Scrolls, Orbs of Transmutation, Augmentation, Chance, Regal, Alchemy, Fusing, Scouring, Regret, Binding, Horizons and Unmaking, Jeweller's, Chromatic, Blessed, Vaal, Instilling and Enkindling Orbs, Blacksmith's Whetstones, Armourer's Scraps, Glassblower's Baubles, Cartographer's Chisels and Rogue's Markers;
  - `scarabs`: the scarabs in **Loot Cleanup: scarabs it removes** (advanced setting): by default the 3.29 tiers a NeverSink strict filter hides (below tier 2), except Breach Scarab of Instability;
  - `cards`: the cards in **Loot Cleanup: divination cards it removes** (advanced setting): by default the 3.29 tiers a NeverSink strict filter hides (t4c, t5c, t4 and t5), plus Birth of the Three and Blessing of God.
- Items a player drops are never removed. Chaos, Alteration, Gemcutter's, Exalted, Divine, Fracturing and other valuable currencies still drop. Ranked orbs (I–V) are separate item types and always drop, as do valuable scarabs and divination cards, maps, quality and special gems, Abyss and Cluster jewels.
- When the player leaves an area where Loot Cleanup removed drops, the server log gets one line counting them by category.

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
  - Helmets: **Endless Bond** (100% less Cost of Link Skills: links cost no mana while they last, even on maps where nothing regenerates).
  - Bows: **Endless Quiver** (+5 projectiles), **Windborne Haste** (25% increased Action Speed) or **Blighted Might** (gain 50% of Physical Damage as Extra Chaos Damage).
  - One- and two-handed melee weapons and Warstaves: **Rampaging Reach** (20% increased Area of Effect per enemy killed recently, up to 300%), **Windborne Haste** or **Spirit Strikes** (non-Vaal strike skills target 3 additional nearby enemies).
  - Wands, Staves, Sceptres and Rune Daggers: **Cataclysm** (enemies you kill have a 35% chance to explode for a quarter of their Life as Chaos damage), **Windborne Haste** or **Echoing Arcana** (spells repeat an additional time).
- Effects on two dual-wielded weapons stack. Energy Shield recovered on block still respects keystones such as Ghost Dance.

See [Legendary Implicit Catalog](docs/legendary-implicits.md) for details.

## License

GNU General Public License v2: see [LICENSE](LICENSE).
