"""Generate ranked affix series (5 ranks x 8 tiers) for every base item affix family not yet hand-made.

Inputs: client.db (stock Mods/ModType), CurrencyCrafting.cs (hand-made families to skip), the installed Mods.datc64
(HASH16 already in use). Outputs: ranked-affixes.json (server) and gen.datpatch.json (client Mods/ModType appends).

Family = the spawnable, non-essence, non-influenced Domain 1 prefix/suffix rows that share a ModType, as the client
groups tiers. Single-tier families are skipped (owner decision, December 18).
Values: each stat of the stock T1 scaled by m(p) = 1.05 + 2.95 * p / 39, p = 0 (rank I T8) .. 39 (rank V T1), never
weaker than the previous tier and starting above the stock T1.
"""
import json, random, re, sqlite3, struct, sys
from collections import defaultdict

client_db, currency_cs, installed_mods, out_dir = sys.argv[1:5]
SERIES = ["Transcendent", "Ascendant", "Exalted", "Mythic", "Eternal"]
RANK_ADJ = ["", "Ascended", "Exalted", "Mythic", "Eternal"]
TIER_ADJ = ["Resolute", "Rugged", "Tempered", "Stalwart", "Hardened", "Dauntless", "Unyielding", "Invincible"]
WEIGHTS = [25, 21, 17, 13, 10, 7, 5, 3]

c = sqlite3.connect(client_db)
cols = [r[1] for r in c.execute("pragma table_info(Mods)")]
mods = [dict(zip(cols, r)) for r in c.execute("select * from Mods")]
modtype_names = {r: n for r, n in c.execute("select _row, Name from ModType")}
by_id = {m["Id"]: m for m in mods}

hand_made_tops = re.findall(r'new\("\w+", "(\w+)",\s*\[', open(currency_cs, encoding="utf-8-sig").read())
assert len(hand_made_tops) == 28
skip_types = {by_id[t]["ModTypeKey"] for t in hand_made_tops}

def spawnable(m):
    return any(v > 0 for v in json.loads(m["SpawnWeight_Values"] or "[]"))

groups = defaultdict(list)
for m in mods:
    if m["Domain"] == 1 and m["GenerationType"] in (1, 2) and m["InfluenceTypes"] == 6 \
            and not m["IsEssenceOnlyModifier"] and spawnable(m) and m["ModTypeKey"] is not None:
        groups[m["ModTypeKey"]].append(m)

buf = open(installed_mods, "rb").read()
n = struct.unpack_from("<I", buf, 0)[0]
used_hashes = {struct.unpack_from("<H", buf, 4 + r * 654 + 8)[0] for r in range(n)}
used_hashes |= {m["HASH16"] for m in mods}
used_ids = {m["Id"] for m in mods}
rng = random.Random(20261218)
free_hashes = [h for h in range(1, 65535) if h not in used_hashes]
rng.shuffle(free_hashes)

def stats_of(m):
    out = []
    for i in range(1, 9):
        if m.get(f"StatsKey{i}") is None: break
        out.append((m[f"Stat{i}Min"], m[f"Stat{i}Max"]))
    return out

def scale(stock, p, prev):
    a, b = stock
    if a == 0 and b == 0: return (0, 0)
    m = 1.05 + 2.95 * p / 39
    sign = -1 if (a <= 0 and b <= 0) else 1
    lo, hi = sorted((abs(a), abs(b)))
    nlo, nhi = int(lo * m + 0.5), int(hi * m + 0.5)
    if p == 0: nlo = max(nlo, hi + 1)
    if prev is not None:
        plo, phi = sorted((abs(prev[0]), abs(prev[1])))
        nlo, nhi = max(nlo, plo), max(nhi, phi)
    nhi = max(nhi, nlo)
    if a < 0 < b:  # mixed sign: scale both ends as they are
        return (int(a * m - 0.5), int(b * m + 0.5))
    return (-nhi, -nlo) if sign < 0 else (nlo, nhi)

def name_of(base, rank, tier_index):
    adj = TIER_ADJ[tier_index]
    lead = f"{RANK_ADJ[rank - 1]} " if rank > 1 else ""
    if base.startswith("of the "):
        return f"of the {lead}{adj} {base[7:]} - {SERIES[rank - 1]}"
    if base.startswith("of "):
        return f"of {lead}{adj} {base[3:]} - {SERIES[rank - 1]}"
    return f"{lead}{adj} {base} - {SERIES[rank - 1]}"

families, mod_appends, type_appends, skipped = [], [], [], defaultdict(list)
for mt, members in sorted(groups.items()):
    if mt in skip_types: continue
    if len(members) < 2: skipped["single tier"].append(members[0]["Id"]); continue
    if len({m["GenerationType"] for m in members}) > 1: skipped["mixed prefix/suffix"].append(members[0]["Id"]); continue
    top = max(members, key=lambda m: (m["Level"], m["_row"]))
    stock = stats_of(top)
    if not stock: skipped["no stats"].append(top["Id"]); continue
    base_name = top["Name"] or modtype_names[mt]
    ranks = []
    prev = [None] * len(stock)
    for rank in range(1, 6):
        type_key = f"cb_mt_{top['Id']}_{rank}"
        type_appends.append({"key": type_key, "cloneFromRow": mt,
                             "fields": {"Name": f"CustomBalance{modtype_names[mt]}{SERIES[rank - 1]}"}})
        tiers = []
        for i in range(8):
            p = (rank - 1) * 8 + i
            ranges = [scale(s, p, prev[k]) for k, s in enumerate(stock)]
            # Recoup has no server cap: keep two rings under 100% (owner, December 18): 20-22% (I T8) to 38-40% (V T1).
            if top["Id"] == "DamageTakenGainedAsLife4_":
                low = round(20 + 18 * p / 39)
                ranges = [(low, low + 2)]
            prev = ranges
            mod_id = f"CustomBalance{top['Id']}_{SERIES[rank - 1]}{8 - i}"
            assert mod_id not in used_ids
            used_ids.add(mod_id)
            h = free_hashes.pop()
            name = name_of(base_name, rank, i)
            fields = {"Id": mod_id, "Name": name, "HASH16": h, "SpawnWeight_TagsKeys": [], "SpawnWeight_Values": [],
                      "ModTypeKey": f"$ref:ModType:{type_key}"}
            for k, (lo, hi) in enumerate(ranges):
                fields[f"Stat{k + 1}Min"], fields[f"Stat{k + 1}Max"] = lo, hi
            mod_appends.append({"key": f"cb_{mod_id}", "cloneFromId": top["Id"], "fields": fields})
            tiers.append({"id": mod_id, "hash": h, "name": name, "ranges": ranges})
        ranks.append(tiers)
    families.append({"stockTop": top["Id"], "level": top["Level"], "members": sorted(m["Id"] for m in members),
                     "weights": WEIGHTS, "ranks": ranks})

json.dump({"families": families}, open(f"{out_dir}/ranked-affixes.json", "w", encoding="utf-8"), separators=(",", ":"))
json.dump({"schemaVersion": 1, "modId": "CustomBalance",
           "tables": {"ModType": {"append": type_appends}, "Mods": {"append": mod_appends}}},
          open(f"{out_dir}/gen.datpatch.json", "w", encoding="utf-8", newline="\n"), indent=2, ensure_ascii=False)
report = {"families": len(families), "mods": len(mod_appends), "modTypes": len(type_appends),
          "skipped": {k: len(v) for k, v in skipped.items()}, "skippedIds": skipped,
          "samples": [(f["stockTop"], f["ranks"][0][0]["name"], f["ranks"][0][0]["ranges"], f["ranks"][4][7]["name"],
                       f["ranks"][4][7]["ranges"]) for f in families]}
json.dump(report, open(f"{out_dir}/report.json", "w", encoding="utf-8"), indent=1, ensure_ascii=False)
print({k: v for k, v in report.items() if k not in ("samples", "skippedIds")})
