"""Give ranked affixes that grant a gem one fixed gem level per tier, inside the game's level tables.

"Grants Level 22 Hatred" or "Socketed Gems are Supported by Level 20 Faster Attacks": the rank series multiplied
every value, levels too, so rank V showed "Grants Level 78-88 Hatred", above the 40 levels of the gem tables, while the
server granted the stock level. A family's level stat is the stock top's stat named for a level (it holds "level" or
"supported_by" and does not start with "local_display_trigger_") whose fixed value equals the level of every row the
affix grants. CurrencyCrafting.GrantLevelStat applies the same rule on the server, which then grants the level the
item shows. With T the stock level and M the highest level every granted effect has (owner, January 2: levels climb
tier by tier up to the real maximum, reached at rank V T1), the tiers in order (rank I T4 .. rank V T1) aim at
T + (M - T) * f, where f = (r - 1 + j / n) / 5 for the j-th of rank r's n tiers counted from the weakest (1 .. n).
Each takes the level the tables hold nearest its target (the lower one on a tie), above T and never below the tier
before: from level 20, rank I is 21-24, rank II 25-28 and rank V 37-40. The client rows get that level and its
GrantedEffectsPerLevel rows.

usage: fix-ranked-levels.py <client.db> <ranked-affixes.json> <advanced-crafting.datpatch.json>
Rewrites both files in place with their formatting kept. Running it again changes nothing.
"""
import json, sqlite3, sys
from collections import defaultdict

client_db, ranked_path, datpatch_path = sys.argv[1:4]
db = sqlite3.connect(f"file:{client_db}?mode=ro", uri=True)
db.row_factory = sqlite3.Row
stat_ids = {r["_row"]: r["Id"] for r in db.execute("select _row, Id from Stats")}
mods = {r["Id"]: r for r in db.execute("select * from Mods")}
effect_ids = {r["_row"]: r["Id"] for r in db.execute("select _row, Id from GrantedEffects")}
effect_sets = {r["_row"]: r["StatSet1"] for r in db.execute("select _row, StatSet1 from GrantedEffects")}
set_levels = defaultdict(set)
for r in db.execute("select StatSet, GemLevel from GrantedEffectStatSetsPerLevel"):
    set_levels[r["StatSet"]].add(r["GemLevel"])
per_level = {}  # GrantedEffectsPerLevel row -> (effect, level)
row_of = {}  # (effect, level) -> its first GrantedEffectsPerLevel row, as the server picks it
for r in db.execute("select _row, GrantedEffect, Level from GrantedEffectsPerLevel order by _row"):
    per_level[r["_row"]] = (r["GrantedEffect"], r["Level"])
    row_of.setdefault((r["GrantedEffect"], r["Level"]), r["_row"])


def keys(value):
    if value is None or value == "":
        return []
    return json.loads(value) if isinstance(value, str) else [value]


def is_level_name(name):
    return ("level" in name or "supported_by" in name) and not name.startswith("local_display_trigger_")


def usable(effect, level):
    """The effect has this level in GrantedEffectsPerLevel and in its stat set."""
    stat_set = effect_sets.get(effect)
    return (effect, level) in row_of and (stat_set in (None, "") or level in set_levels[stat_set])


def stats_of(row):
    """(name, min, max) of the leading stat keys, as the server reads them."""
    out = []
    for n in range(1, 9):
        key = row[f"StatsKey{n}"]
        if key is None or key == "" or key < 0:
            break
        out.append((stat_ids[key], row[f"Stat{n}Min"], row[f"Stat{n}Max"]))
    return out


def tier_levels(stock, choices, sizes):
    """Each tier's level, per rank (sizes: the tier count of each rank): the available level above the stock level
    nearest the tier's target (the lower one on a tie), never below the tier before. Envy has only levels 1, 15
    and 25, so every tier gets 25."""
    top = max(choices)
    above = [level for level in choices if level > stock] or [stock]
    levels, last = [], min(above)
    for rank, size in enumerate(sizes):
        row = []
        for j in range(1, size + 1):
            target = stock + (top - stock) * (rank + j / size) / 5
            level = min(above, key=lambda level: (abs(level - target), level))
            last = max(last, level)
            row.append(last)
        levels.append(row)
    return levels


ranked_raw = open(ranked_path, "rb").read()
ranked = json.loads(ranked_raw.decode("utf-8"))
datpatch_raw = open(datpatch_path, "rb").read()
datpatch = json.loads(datpatch_raw.decode("utf-8"))
# Each check below stops the run rather than write a level the tables lack.
assert json.dumps(ranked).encode("utf-8") == ranked_raw, "ranked-affixes.json formatting changed: update the writer"
assert (json.dumps(datpatch, indent=2) + "\n").encode("utf-8") == datpatch_raw, "datpatch formatting changed"

targets = {}  # ranked Mods Id -> (stat column, level, [GrantedEffectsPerLevel rows])
for family in ranked["families"]:
    top_row = mods.get(family["stockTop"])
    if top_row is None:
        continue
    grants = [per_level[k] for k in keys(top_row["GrantedEffectsPerLevelKeys"]) if k in per_level]
    if not grants or len({level for _, level in grants}) != 1:
        continue
    stock = grants[0][1]
    found = [i for i, (name, lo, hi) in enumerate(stats_of(top_row)) if lo == hi == stock and is_level_name(name)]
    if len(found) != 1:
        continue
    stat = found[0]
    choices = {level for (effect, level) in row_of if effect == grants[0][0]}
    choices = [level for level in choices if level >= stock and all(usable(effect, level) for effect, _ in grants)]
    levels = tier_levels(stock, choices, [len(tiers) for tiers in family["ranks"]])
    for rank, tiers in enumerate(family["ranks"]):
        for tier, level in zip(tiers, levels[rank]):
            assert stat < len(tier["ranges"]), f"{tier['id']}: no range for the level stat"
            tier["ranges"][stat] = [level, level]
            rows = [row_of[(effect, level)] for effect, _ in grants]
            assert all(usable(effect, level) for effect, _ in grants), tier["id"]
            targets[tier["id"]] = (stat + 1, level, rows)
    kept = {tier["id"]: targets[tier["id"]] for tiers in family["ranks"] for tier in tiers}
    for old, current in family.get("retired", []):
        targets[old] = kept[current]
    names = "/".join(effect_ids[effect] for effect, _ in grants)
    print(f"{family['stockTop']}: {names} stock {stock}, max {max(choices)}, tiers {levels}")

patched = set()
for row in datpatch["tables"]["Mods"]["append"]:
    fields = row["fields"]
    if fields.get("Id") not in targets:
        continue
    column, level, rows = targets[fields["Id"]]
    fields[f"Stat{column}Min"] = level
    fields[f"Stat{column}Max"] = level
    fields["GrantedEffectsPerLevelKeys"] = rows
    patched.add(fields["Id"])
missing = sorted(set(targets) - patched)
assert not missing, f"no datpatch row for {missing[:5]}"

open(ranked_path, "wb").write(json.dumps(ranked).encode("utf-8"))
open(datpatch_path, "wb").write((json.dumps(datpatch, indent=2) + "\n").encode("utf-8"))
print(f"{len(targets)} ranked Mods rows hold a fixed gem level")
