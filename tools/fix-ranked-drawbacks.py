"""Keep the stock value of a drawback stat in a ranked family.

The rank series multiplied every value, drawbacks too: the Veiled "(15-18)% increased effect of Flasks" with "33% reduced
Flask Charges gained" became "132% reduced Flask Charges gained" at rank V, so flasks gained no charges at all. Each stat
listed in DRAWBACKS keeps its stock range in every tier, in ranked-affixes.json and in the client Mods rows. Stats that
are negative but good (less damage taken, a lower mana cost, less effect of Shock on you) are not drawbacks and stay
scaled.

usage: fix-ranked-drawbacks.py <client.db> <ranked-affixes.json> <advanced-crafting.datpatch.json>
Rewrites both files in place with their formatting kept. Running it again changes nothing.
"""
import json, sqlite3, sys

# Stock top of the family -> the stat that is a drawback.
DRAWBACKS = {"JunMasterVeiledFlaskEffectAndFlaskChargesGained": "charges_gained_+%"}

client_db, ranked_path, datpatch_path = sys.argv[1:4]
db = sqlite3.connect(f"file:{client_db}?mode=ro", uri=True)
db.row_factory = sqlite3.Row
stat_ids = {r["_row"]: r["Id"] for r in db.execute("select _row, Id from Stats")}
mods = {r["Id"]: r for r in db.execute("select * from Mods")}


def stats_of(row):
    """(name, min, max) of the leading stat keys, as the server reads them."""
    out = []
    for n in range(1, 9):
        key = row[f"StatsKey{n}"]
        if key is None or key == "" or key < 0:
            break
        out.append((stat_ids[key], row[f"Stat{n}Min"], row[f"Stat{n}Max"]))
    return out


ranked_raw = open(ranked_path, "rb").read()
ranked = json.loads(ranked_raw.decode("utf-8"))
datpatch_raw = open(datpatch_path, "rb").read()
datpatch = json.loads(datpatch_raw.decode("utf-8"))
assert json.dumps(ranked).encode("utf-8") == ranked_raw, "ranked-affixes.json formatting changed: update the writer"
assert (json.dumps(datpatch, indent=2) + "\n").encode("utf-8") == datpatch_raw, "datpatch formatting changed"

targets = {}  # ranked Mods Id -> (stat column, stock min, stock max)
for family in ranked["families"]:
    name = DRAWBACKS.get(family["stockTop"])
    if name is None:
        continue
    found = [(i, lo, hi) for i, (stat, lo, hi) in enumerate(stats_of(mods[family["stockTop"]])) if stat == name]
    assert len(found) == 1, f"{family['stockTop']}: no single {name}"
    stat, lo, hi = found[0]
    for tiers in family["ranks"]:
        for tier in tiers:
            assert stat < len(tier["ranges"]), f"{tier['id']}: no range for {name}"
            tier["ranges"][stat] = [lo, hi]
            targets[tier["id"]] = (stat + 1, lo, hi)
    kept = {tier["id"]: targets[tier["id"]] for tiers in family["ranks"] for tier in tiers}
    for old, current in family.get("retired", []):
        targets[old] = kept[current]
    print(f"{family['stockTop']}: {name} stays {lo} to {hi}")
assert len(DRAWBACKS) == sum(f["stockTop"] in DRAWBACKS for f in ranked["families"]), "a listed family is missing"

patched = set()
for row in datpatch["tables"]["Mods"]["append"]:
    fields = row["fields"]
    if fields.get("Id") not in targets:
        continue
    column, lo, hi = targets[fields["Id"]]
    fields[f"Stat{column}Min"] = lo
    fields[f"Stat{column}Max"] = hi
    patched.add(fields["Id"])
missing = sorted(set(targets) - patched)
assert not missing, f"no datpatch row for {missing[:5]}"

open(ranked_path, "wb").write(json.dumps(ranked).encode("utf-8"))
open(datpatch_path, "wb").write((json.dumps(datpatch, indent=2) + "\n").encode("utf-8"))
print(f"{len(targets)} ranked Mods rows keep a stock drawback")
