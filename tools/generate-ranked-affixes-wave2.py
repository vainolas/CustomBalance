"""Second wave of ranked affix series: the families the first generator (generate-ranked-affixes.py) left out,
plus Jun's unveiled families, with the Elevated (Maven) version found through InfluenceModUpgrades.

Adds, with 4 tiers per rank (5 ranks x 4 tiers = 20 mods a family):
  - influenced families (Shaper, Elder, Crusader, Redeemer, Hunter, Warlord), one per (ModType, influence);
  - single-tier families, influenced or not.
The existing families (28 hand-made + 143 generated) and their HASH16 values are left untouched: items already crafted
keep working.

Values: each stat of the base scaled by m(p) = 1.05 + 2.95 * p / 19, p = 0 (rank I T4) .. 19 (rank V T1). The base is the
family's Elevated (Maven) version when one exists with the same stats, else the stock top tier. Every tier is stronger
than the one before it.

usage: generate-ranked-affixes-wave2.py <client.db> <installed Mods.datc64> <first-wave ranked-affixes.json>
       <previous ranked-affixes.json> <stat_descriptions.txt> <out dir>
The first-wave file holds only the first generator's families; the previous file is the current ranked-affixes.json.
stat_descriptions.txt is the client's own Metadata/StatDescriptions/stat_descriptions.txt (UTF-16), read only.
Ids and HASH16 values of the previous wave-2 run are kept (items crafted on TEST stay readable); no previous id may disappear.
Outputs: ranked-affixes.json (existing + new families), gen-wave2.datpatch.json (new ModType/Mods appends), report-wave2.json.
"""
import json, random, sqlite3, struct, sys
from collections import defaultdict

client_db, installed_mods, existing_json, previous_json, stat_descriptions, out_dir = sys.argv[1:7]
SERIES = ["Transcendent", "Ascendant", "Exalted", "Mythic", "Eternal"]
RANK_ADJ = ["", "Ascended", "Exalted", "Mythic", "Eternal"]
TIER_ADJ = ["Resolute", "Tempered", "Hardened", "Invincible"]
TIERS = 4
WEIGHTS = [46, 30, 17, 8]  # the 8-tier split 25:21:17:13:10:7:5:3 merged in pairs
INFLUENCE = {0: "Shaper", 1: "Elder", 2: "Crusader", 3: "Redeemer", 4: "Hunter", 5: "Warlord", 6: ""}
STEPS = 5 * TIERS - 1

c = sqlite3.connect(f"file:{client_db}?mode=ro", uri=True)
cols = [r[1] for r in c.execute("pragma table_info(Mods)")]
mods = [dict(zip(cols, r)) for r in c.execute("select * from Mods")]
modtype_names = {r: n for r, n in c.execute("select _row, Name from ModType")}

existing = json.load(open(existing_json, encoding="utf-8"))
covered_members = {m for f in existing["families"] for m in f["members"]}

def spawnable(m):
    return any(v > 0 for v in json.loads(m["SpawnWeight_Values"] or "[]"))

def stat_keys(m):
    return tuple(m[f"StatsKey{i}"] for i in range(1, 9) if m.get(f"StatsKey{i}") is not None)

def stats_of(m):
    return [(m[f"Stat{i}Min"], m[f"Stat{i}Max"]) for i in range(1, len(stat_keys(m)) + 1)]

groups = defaultdict(list)
elevated = defaultdict(list)
by_row = {m["_row"]: m for m in mods}
for m in mods:
    if m["Domain"] not in (1, 28) or m["GenerationType"] not in (1, 2) or m["ModTypeKey"] is None:
        continue
    key = (m["ModTypeKey"], m["InfluenceTypes"], m["Domain"], m["GenerationType"])
    if "Maven" in (m["Id"] or ""):
        elevated[key].append(m)
    elif not m["IsEssenceOnlyModifier"] and spawnable(m):
        groups[key].append(m)
upgrade = dict(c.execute("select InfluenceMod, UpgradedMod from InfluenceModUpgrades"))

def maven_of(members):
    """The Elevated row an influenced family upgrades to (InfluenceModUpgrades chain), or None."""
    for m in sorted(members, key=lambda m: -m["Level"]):
        row, steps = m["_row"], 0
        while row in upgrade and upgrade[row] != row and steps < 8:
            row, steps = upgrade[row], steps + 1
        if steps and "Maven" in by_row[row]["Id"]:
            return by_row[row]
    return None

buf = open(installed_mods, "rb").read()
n = struct.unpack_from("<I", buf, 0)[0]
used_hashes = {struct.unpack_from("<H", buf, 4 + r * 654 + 8)[0] for r in range(n)} | {m["HASH16"] for m in mods}
first_ids = {t["id"] for f in existing["families"] for r in f["ranks"] for t in r}
previous = {t["id"]: t["hash"] for f in json.load(open(previous_json, encoding="utf-8"))["families"] for r in f["ranks"] for t in r
            if t["id"] not in first_ids}
used_hashes |= set(previous.values())
for f in existing["families"]:
    for rank in f["ranks"]:
        used_hashes |= {t["hash"] for t in rank}
used_ids = {m["Id"] for m in mods} | {t["id"] for f in existing["families"] for r in f["ranks"] for t in r}
rng = random.Random(20261219)
free_hashes = [h for h in range(1, 65535) if h not in used_hashes]
rng.shuffle(free_hashes)

# Flag stats: a single-stat description whose English text shows no number ("Culling Strike")
# keeps its stock value at every rank and tier.
import re
stat_ids = {r: i for r, i in c.execute("select _row, Id from Stats")}
_desc = open(stat_descriptions, "rb").read().decode("utf-16le")
FLAG_STATS = set()
for block in re.finditer(r"description[^\n]*\n\t1 (\S+)\r?\n\t(\d+)\r?\n((?:\t\t[^\n]*\n)+)", _desc):
    lines = block.group(3).splitlines()[:int(block.group(2))]
    if lines and all("{" not in l for l in lines):
        FLAG_STATS.add(block.group(1))

SMALL = 5  # a stat whose base is at most 5 gains +1 per rank (I = base + 1 .. V = base + 5)

def small(stat):
    return 0 < max(abs(stat[0]), abs(stat[1])) <= SMALL

def plus_rank(stat, rank):
    a, b = stat
    if a <= 0 and b <= 0 and (a, b) != (0, 0):
        return (a - rank, b - rank)
    return (a + rank, b + rank)

def scale(base, p, prev):
    a, b = base
    if a == 0 and b == 0:
        return (0, 0)
    m = 1.05 + 2.95 * p / STEPS
    negative = a <= 0 and b <= 0
    if a < 0 < b:  # mixed sign: scale both ends as they are
        return (int(a * m - 0.5), int(b * m + 0.5))
    lo, hi = sorted((abs(a), abs(b)))
    nlo, nhi = int(lo * m + 0.5), int(hi * m + 0.5)
    if p == 0:
        nlo = max(nlo, hi + 1)
    if prev is not None:
        plo, phi = sorted((abs(prev[0]), abs(prev[1])))
        nlo = max(nlo, plo + 1)
        nhi = max(nhi, phi + 1)
    nhi = max(nhi, nlo)
    return (-nhi, -nlo) if negative else (nlo, nhi)

def name_of(base, rank, tier_index):
    adj = TIER_ADJ[tier_index]
    lead = f"{RANK_ADJ[rank - 1]} " if rank > 1 else ""
    if base.startswith("of the "):
        return f"of the {lead}{adj} {base[7:]} - {SERIES[rank - 1]}"
    if base.startswith("of "):
        return f"of {lead}{adj} {base[3:]} - {SERIES[rank - 1]}"
    return f"{lead}{adj} {base} - {SERIES[rank - 1]}"

families, mod_appends, type_appends = [], [], []
skipped = defaultdict(list)
elevated_based = 0
elevated_values = 0
maven_of_cache = {}

def emit(top, template, base, members, mt, influence, domain, kind, split_side):
    elevated_series = kind == "Elevated"
    base_name = top["Name"] or modtype_names[mt]
    tag = INFLUENCE[influence] + ("Jun" if domain == 28 else "") + split_side
    ranks, prev = [], [None] * len(base)
    flags = [stat_ids.get(k) in FLAG_STATS and base[i] == (1, 1) for i, k in enumerate(stat_keys(template))]
    nonzero = [st for k, st in enumerate(base) if st != (0, 0) and not flags[k]]
    all_small = bool(nonzero) and all(small(st) for st in nonzero)
    tiers_here = 1 if all_small or not nonzero else TIERS
    stem = f"CustomBalance{top['Id']}_" if elevated_series or maven_of_cache.get(top["Id"]) is None else f"CustomBalance{top['Id']}_Base"
    if f"{stem}{SERIES[0]}4" in previous:
        tiers_here = TIERS  # keep every id a previous run gave out
    for rank in range(1, 6):
        type_key = f"cb_mt2_{top['Id']}_{rank}" if stem.endswith("_") else f"cb_mt2b_{top['Id']}_{rank}"
        type_appends.append({"key": type_key, "cloneFromRow": mt,
                             "fields": {"Name": f"CustomBalance{modtype_names[mt]}{tag}{'' if stem.endswith('_') else 'Base'}{SERIES[rank - 1]}"}})
        tiers = []
        for i in range(tiers_here):
            p = (rank - 1) * TIERS + (i if tiers_here == TIERS else TIERS - 1)
            ranges = [s if flags[k] else plus_rank(s, rank) if small(s) else scale(s, p, prev[k]) for k, s in enumerate(base)]
            prev = ranges
            mod_id = f"{stem}{SERIES[rank - 1]}{tiers_here - i}"
            assert mod_id not in used_ids or mod_id in previous, mod_id
            used_ids.add(mod_id)
            h = previous[mod_id] if mod_id in previous else free_hashes.pop()
            name = name_of(base_name, rank, i if tiers_here == TIERS else TIERS - 1)
            fields = {"Id": mod_id, "Name": name, "HASH16": h, "Level": top["Level"], "SpawnWeight_TagsKeys": [], "SpawnWeight_Values": [],
                      "ModTypeKey": f"$ref:ModType:{type_key}"}
            for k, (lo, hi) in enumerate(ranges):
                fields[f"Stat{k + 1}Min"], fields[f"Stat{k + 1}Max"] = lo, hi
            mod_appends.append({"key": f"cb2_{mod_id}", "cloneFromId": template["Id"], "fields": fields})
            tiers.append({"id": mod_id, "hash": h, "name": name, "ranges": ranges})
        ranks.append(tiers)
    families.append({"stockTop": template["Id"], "level": top["Level"], "influence": INFLUENCE[influence] or None, "unveiled": domain == 28, "elevated": elevated_series,
                     "members": sorted(m["Id"] for m in members), "weights": WEIGHTS if tiers_here == TIERS else [1], "ranks": ranks})



# A (ModType, influence) group holding prefixes and suffixes is split by side (every affix that can be elevated gets a
# ranked series); its suffix series take "Suffix" in their ModType name.
sides = defaultdict(set)
for (mt_, inf_, dom_, gen_) in groups:
    sides[(mt_, inf_, dom_)].add(gen_)
for key, members in sorted(groups.items()):
    mt, influence, domain, generation = key
    split_side = "Suffix" if generation == 2 and len(sides[(mt, influence, domain)]) > 1 else ""
    if domain == 1 and influence == 6 and len(members) > 1:
        continue  # the first wave (or a hand-made family) covers these
    if any(m["Id"] in covered_members for m in members):
        skipped["already covered"].append(members[0]["Id"]); continue
    if len({m["GenerationType"] for m in members}) > 1:
        skipped["mixed prefix/suffix"].append(members[0]["Id"]); continue
    top = max(members, key=lambda m: (m["Level"], m["_row"]))
    stock = stats_of(top)
    if not stock:
        skipped["no stats"].append(top["Id"]); continue
    maven = maven_of(members) if influence != 6 else None
    if maven is not None and maven["GenerationType"] != generation:
        maven = None
    maven_of_cache[top["Id"]] = maven if maven is not None and stat_keys(maven) != stat_keys(top) else None
    # The normal series. When the Elevated row only raises the numbers (same stats), the series is based on the Elevated
    # values (no separate series: it would cost 2,215 HASH16).
    base = stock
    if maven is not None and stat_keys(maven) == stat_keys(top):
        base = [(max(s[0], e[0]) if s[0] >= 0 else min(s[0], e[0]), max(s[1], e[1]) if s[1] >= 0 else min(s[1], e[1]))
                for s, e in zip(stock, stats_of(maven))]
        elevated_values += 1
    emit(top, top, base, members, mt, influence, domain, "", split_side)
    if maven is not None and stat_keys(maven) != stat_keys(top):
        # Craft Item also offers the Elevated series when the Elevated version adds or changes a line (Culling Strike
        # gains its Area of Effect line). These ids were the wave-2 ids of the family: they keep their HASH16.
        emit(top, maven, stats_of(maven), members, mt, influence, domain, "Elevated", split_side)
        elevated_based += 1

made = {t["id"] for f in families for r in f["ranks"] for t in r}
assert set(previous) <= made, sorted(set(previous) - made)[:10]
json.dump({"families": existing["families"] + families}, open(f"{out_dir}/ranked-affixes.json", "w", encoding="utf-8"),
          separators=(",", ":"))
json.dump({"schemaVersion": 1, "modId": "custombalance",
           "tables": {"ModType": {"append": type_appends}, "Mods": {"append": mod_appends}}},
          open(f"{out_dir}/gen-wave2.datpatch.json", "w", encoding="utf-8", newline="\n"), indent=2, ensure_ascii=False)
report = {"newFamilies": len(families), "mods": len(mod_appends), "modTypes": len(type_appends),
          "elevatedBased": elevated_based, "elevatedValues": elevated_values, "freeHashesLeft": len(free_hashes),
          "byInfluence": {t or "none": sum(1 for f in families if (f["influence"] or "") == t) for t in INFLUENCE.values()},
          "unveiled": sum(1 for f in families if f["unveiled"]),
          "singleTier": sum(1 for f in families if len(f["members"]) == 1),
          "skipped": {k: len(v) for k, v in skipped.items()}, "skippedIds": skipped,
          "flagStats": len(FLAG_STATS), "flagFamilies": sum(1 for f in families if f.get("_flag")),
          "plusRankFamilies": sum(1 for f in families if len(f["ranks"][0]) == 1),
          "samples": [(f["stockTop"], f["influence"], f["ranks"][0][0]["ranges"], f["ranks"][0][-1]["ranges"], f["ranks"][4][-1]["ranges"]) for f in families]}
json.dump(report, open(f"{out_dir}/report-wave2.json", "w", encoding="utf-8"), indent=1, ensure_ascii=False)
print({k: v for k, v in report.items() if k not in ("samples", "skippedIds")})
