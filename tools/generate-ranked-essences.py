"""Ranked essences I-V: one ranked series for each modifier an essence guarantees.

Essences: Horror, Delirium, Hysteria, Insanity, Desolation and every Deafening essence (Zeal first, whose belt modifier,
trap and mine throwing speed, is essence-only; the other nineteen since January 2, owner: "toutes les essences les plus
évoluées"). New essences go at the end of ESSENCES, so the rows already written keep their place in the datpatch. Every
modifier an essence guarantees (one per item class) gets its own series: one tier per rank, built from the essence's
modifier (the best tier, owner rule: "on met que les meilleurs tiers"). A series whose usual Id is already a ranked
affix's (a Deafening essence modifier that is also the top of a ranked family) is named ..._Essence<Series>1.

Values, per rank r (1..5), with the wave-2 rules:
  - a flag stat (single-stat description without a number) keeps its stock value;
  - a stat whose base is at most 5, and the count stats in PLUS_RANK, gain +r (I = base + 1 .. V = base + 5);
  - any other stat is scaled by m = 1.05 + 2.95 * (4r - 1) / 19 (the wave-2 rank top: x1.52, x2.14, x2.76, x3.38, x4.00),
    each rank strictly above the one before;
  - CAPS bound a few stats so no rank makes a defence total or a chance exceed 100 %.

usage: generate-ranked-essences.py <client.db> <installed Mods.datc64> <ranked-affixes.json> <advanced-crafting.datpatch.json>
       <stat_descriptions.txt> <out dir>
Outputs: ranked-affixes.json (existing families + the essence families + an "essences" table),
gen-essences.datpatch.json (ModType and Mods appends) and report-essences.json.
A previous run's ids and HASH16 values in ranked-affixes.json are kept.
"""
import json, random, re, sqlite3, struct, sys

client_db, installed_mods, ranked_json, datpatch_json, stat_descriptions, out_dir = sys.argv[1:7]
SERIES = ["Transcendent", "Ascendant", "Exalted", "Mythic", "Eternal"]
RANK_ADJ = ["", "Ascended", "Exalted", "Mythic", "Eternal"]
ESSENCES = [  # key, stock item id, icon (Art/2DItems/Currency/<icon>.dds)
    ("EssenceOfHorror", "Metadata/Items/Currency/CurrencyEssenceHorror1", "Essence/Horror1"),
    ("EssenceOfDelirium", "Metadata/Items/Currency/CurrencyEssenceDelirium1", "Essence/Madness1"),
    ("EssenceOfHysteria", "Metadata/Items/Currency/CurrencyEssenceHysteria1", "Essence/Terror1"),
    ("EssenceOfInsanity", "Metadata/Items/Currency/CurrencyEssenceInsanity1", "Essence/Insanity1"),
    ("EssenceOfDesolation", "Metadata/Items/Currency/CurrencyEssenceFaridun1", "Essence/EssenceofDesolation"),
    ("EssenceOfZeal", "Metadata/Items/Currency/CurrencyEssenceZeal4", "Essence/Zeal7"),
    # The other Deafening essences (January 2), in the game's Essence stash tab order.
    ("EssenceOfGreed", "Metadata/Items/Currency/CurrencyEssenceGreed7", "Essence/Greed7"),
    ("EssenceOfContempt", "Metadata/Items/Currency/CurrencyEssenceContempt7", "Essence/Contempt7"),
    ("EssenceOfHatred", "Metadata/Items/Currency/CurrencyEssenceHatred7", "Essence/Hatred7"),
    ("EssenceOfWoe", "Metadata/Items/Currency/CurrencyEssenceWoe7", "Essence/Woe7"),
    ("EssenceOfFear", "Metadata/Items/Currency/CurrencyEssenceFear6", "Essence/Fear7"),
    ("EssenceOfAnger", "Metadata/Items/Currency/CurrencyEssenceAnger6", "Essence/Anger7"),
    ("EssenceOfTorment", "Metadata/Items/Currency/CurrencyEssenceTorment6", "Essence/Torment7"),
    ("EssenceOfSorrow", "Metadata/Items/Currency/CurrencyEssenceSorrow6", "Essence/Sorrow7"),
    ("EssenceOfRage", "Metadata/Items/Currency/CurrencyEssenceRage5", "Essence/Rage7"),
    ("EssenceOfSuffering", "Metadata/Items/Currency/CurrencyEssenceSuffering5", "Essence/Suffering7"),
    ("EssenceOfWrath", "Metadata/Items/Currency/CurrencyEssenceWrath5", "Essence/Wrath7"),
    ("EssenceOfDoubt", "Metadata/Items/Currency/CurrencyEssenceDoubt5", "Essence/Doubt7"),
    ("EssenceOfLoathing", "Metadata/Items/Currency/CurrencyEssenceLoathing4", "Essence/Loathing7"),
    ("EssenceOfAnguish", "Metadata/Items/Currency/CurrencyEssenceAnguish4", "Essence/Anguish7"),
    ("EssenceOfSpite", "Metadata/Items/Currency/CurrencyEssenceSpite4", "Essence/Spite7"),
    ("EssenceOfScorn", "Metadata/Items/Currency/CurrencyEssenceScorn3", "Essence/Scorn7"),
    ("EssenceOfEnvy", "Metadata/Items/Currency/CurrencyEssenceEnvy3", "Essence/Envy7"),
    ("EssenceOfMisery", "Metadata/Items/Currency/CurrencyEssenceMisery3", "Essence/Misery7"),
    ("EssenceOfDread", "Metadata/Items/Currency/CurrencyEssenceDread3", "Essence/Dread7"),
]
# Item class -> Essences column, as the server's EssenceCrafting reads them.
COLUMNS = {
    "Helmet": "Helmet_ModsKey", "Body Armour": "BodyArmour_ModsKey", "Boots": "Boots_ModsKey", "Gloves": "Gloves_ModsKey",
    "Bow": "Bow_ModsKey", "Wand": "Wand_ModsKey", "Staff": "Staff_ModsKey", "Warstaff": "Staff_ModsKey",
    "Two Hand Sword": "TwoHandSword_ModsKey", "Two Hand Axe": "TwoHandAxe_ModsKey", "Two Hand Mace": "TwoHandMace_ModsKey",
    "Claw": "Claw_ModsKey", "Dagger": "Dagger_ModsKey", "Rune Dagger": "Dagger_ModsKey", "One Hand Sword": "OneHandSword_ModsKey",
    "Thrusting One Hand Sword": "OneHandThrustingSword_ModsKey", "One Hand Axe": "OneHandAxe_ModsKey",
    "One Hand Mace": "OneHandMace_ModsKey", "Sceptre": "Sceptre_ModsKey", "Belt": "Belt_ModsKey", "Amulet": "Amulet_ModsKey",
    "Ring": "Ring_ModsKey", "Shield": "Shield_ModsKey", "Quiver": "Display_Quiver_ModsKey",
}
# Counts that gain +1 a rank whatever their base (gem levels, spirits, pierce).
PLUS_RANK = {
    "local_socketed_gem_level_+_if_only_socketed_gem", "local_socketed_aura_gem_level_+",
    "base_number_of_essence_spirits_allowed", "projectile_base_number_of_targets_to_pierce",
}
# Counts that stay at their stock value (one support of each kind).
KEEP = {"local_right_ring_slot_shockwave_support_added_cooldown_count", "local_left_ring_slot_support_anticipation_rapid_fire_count"}
# Modifiers whose ranked copy would do nothing: LocalExile summons an item's minions only for the stock modifier Id
# (LocalExile issue #2895), so Insanity's weapon modifier (Spectral Spirits) gets no slot and the ranked essence is
# refused on weapons. Its series is still written, so the rows after it keep their place in the datpatch.
NO_SLOT = {"SpiritMinionEssence1"}
# Largest magnitude a stat may reach.
CAPS = {
    "%_of_your_and_your_minions_damage_cannot_be_reflected": 100,
    "chance_to_crush_on_hit_%": 100,
    "power_charge_on_block_%_chance": 100,
    "power_frenzy_or_endurance_charge_on_kill_%": 100,
    "recover_10%_of_maximum_mana_on_skill_use_%": 100,
    "gain_alchemists_genius_on_flask_use_%": 100,
    "local_display_fire_burst_on_hit_%": 100,
    "chaos_damage_taken_over_time_+%": 75,
    "self_critical_strike_multiplier_-%_per_endurance_charge": 25,
    "essence_buff_elemental_damage_taken_+%": 15,
    "essence_display_elemental_damage_taken_while_not_moving_+%": 15,
    # Deafening essences (January 2): chances to avoid.
    "base_avoid_shock_%": 100,
    "base_avoid_freeze_%": 100,
    "base_avoid_ignite_%": 100,
    "avoid_all_elemental_status_%": 100,
    "base_avoid_stun_%": 100,
}
STEPS = 19

c = sqlite3.connect(f"file:{client_db}?mode=ro", uri=True)
cols = [r[1] for r in c.execute("pragma table_info(Mods)")]
mods = [dict(zip(cols, r)) for r in c.execute("select * from Mods")]
by_row = {m["_row"]: m for m in mods}
by_id = {m["Id"]: m for m in mods}
stat_ids = {r: i for r, i in c.execute("select _row, Id from Stats")}
modtype_names = {r: n for r, n in c.execute("select _row, Name from ModType")}
bit_rows = {i: r for r, i in c.execute("select _row, Id from BaseItemTypes")}
bit_names = {i: n for i, n in c.execute("select Id, Name from BaseItemTypes")}
ecols = [r[1] for r in c.execute("pragma table_info(Essences)")]
essence_rows = {d["BaseItemTypesKey"]: d for d in (dict(zip(ecols, r)) for r in c.execute("select * from Essences"))}

ranked = json.load(open(ranked_json, encoding="utf-8"))
ranked["families"] = [f for f in ranked["families"] if not f.get("essence")]  # rebuilt below, ids kept
previous = {}
for f in json.load(open(ranked_json, encoding="utf-8"))["families"]:
    if f.get("essence"):
        for rank in f["ranks"]:
            for t in rank:
                previous[t["id"]] = t["hash"]

buf = open(installed_mods, "rb").read()
n = struct.unpack_from("<I", buf, 0)[0]
used = {struct.unpack_from("<H", buf, 4 + r * 654 + 8)[0] for r in range(n)} | {m["HASH16"] for m in mods}
for f in ranked["families"]:
    for rank in f["ranks"]:
        used |= {t["hash"] for t in rank}
patch = json.load(open(datpatch_json, encoding="utf-8"))
for table in patch["tables"].values():
    for row in table.get("append", []):
        if "HASH16" in row.get("fields", {}):
            used.add(row["fields"]["HASH16"])
used |= set(previous.values())
# Ids and ModType names that ranked affixes (not a previous run's essence rows) already use, retired tier Ids included.
taken_ids = {t["id"] for f in ranked["families"] for rank in f["ranks"] for t in rank}
taken_ids |= {old for f in ranked["families"] for old, _ in f.get("retired", [])}
taken_ids |= {r["fields"].get("Id") for r in patch["tables"]["Mods"]["append"] if not r["key"].startswith("cb3_")}
taken_types = {r["fields"].get("Name") for r in patch["tables"]["ModType"]["append"] if not r["key"].startswith("cb_mt3_")}
rng = random.Random(20270102)
free = [h for h in range(1, 65535) if h not in used]
rng.shuffle(free)

desc = open(stat_descriptions, "rb").read().decode("utf-16le")
FLAG_STATS = set()
for block in re.finditer(r"description[^\n]*\n\t1 (\S+)\r?\n\t(\d+)\r?\n((?:\t\t[^\n]*\n)+)", desc):
    lines = block.group(3).splitlines()[:int(block.group(2))]
    if lines and all("{" not in l for l in lines):
        FLAG_STATS.add(block.group(1))

def stat_keys(m):
    return [stat_ids[m[f"StatsKey{i}"]] for i in range(1, 9) if m.get(f"StatsKey{i}") is not None]

def capped(stat, lo, hi):
    cap = CAPS.get(stat)
    return (min(lo, cap), min(hi, cap)) if cap is not None else (lo, hi)

def value(stat, base, rank, prev):
    a, b = base
    if (a, b) == (0, 0) or stat in KEEP or (stat in FLAG_STATS and base == (1, 1)):
        return base
    negative = a <= 0 and b <= 0
    lo, hi = sorted((abs(a), abs(b)))
    if stat in PLUS_RANK or hi <= 5:
        nlo, nhi = lo + rank, hi + rank
    else:
        m = 1.05 + 2.95 * (4 * rank - 1) / STEPS
        nlo, nhi = int(lo * m + 0.5), int(hi * m + 0.5)
        if prev is not None:
            plo, phi = sorted((abs(prev[0]), abs(prev[1])))
            nlo, nhi = max(nlo, plo + 1), max(nhi, phi + 1)
        nhi = max(nhi, nlo)
    nlo, nhi = capped(stat, nlo, nhi)
    return (-nhi, -nlo) if negative else (nlo, nhi)

def name_of(base, rank):
    lead = f"{RANK_ADJ[rank - 1]} " if rank > 1 else ""
    if base.startswith("of the "):
        return f"of the {lead}{base[7:]} - {SERIES[rank - 1]}"
    if base.startswith("of "):
        return f"of {lead}{base[3:]} - {SERIES[rank - 1]}"
    return f"{lead}{base} - {SERIES[rank - 1]}"

families, mod_appends, type_appends, essences, report = [], [], [], [], []
done = set()
for key, stock, icon in ESSENCES:
    e = essence_rows[bit_rows[stock]]
    slots = {}
    for cls, col in COLUMNS.items():
        if e.get(col) is None:
            continue
        top = by_row[e[col]]
        if top["Id"] not in NO_SLOT:
            slots[cls] = top["Id"]
        if top["Id"] in done:
            continue
        done.add(top["Id"])
        keys = stat_keys(top)
        base = [(top[f"Stat{i}Min"], top[f"Stat{i}Max"]) for i in range(1, len(keys) + 1)]
        mt = top["ModTypeKey"]
        ranks, prev = [], [None] * len(base)
        for rank in range(1, 6):
            type_key = f"cb_mt3_{top['Id']}_{rank}"
            type_name = f"CustomBalance{top['Id']}{SERIES[rank - 1]}"  # unique: two essence mods can share a ModType
            assert type_name not in taken_types, type_name
            type_appends.append({"key": type_key, "cloneFromRow": mt, "fields": {"Name": type_name}})
            ranges = [value(k, s, rank, prev[i]) for i, (k, s) in enumerate(zip(keys, base))]
            prev = ranges
            mod_id = f"CustomBalance{top['Id']}_{SERIES[rank - 1]}1"
            if mod_id in taken_ids:
                mod_id = f"CustomBalance{top['Id']}_Essence{SERIES[rank - 1]}1"
            assert mod_id not in by_id and mod_id not in taken_ids, mod_id
            h = previous.get(mod_id) or free.pop()
            name = name_of(top["Name"] or bit_names[stock], rank)
            fields = {"Id": mod_id, "Name": name, "HASH16": h, "Level": top["Level"], "SpawnWeight_TagsKeys": [],
                      "SpawnWeight_Values": [], "ModTypeKey": f"$ref:ModType:{type_key}"}
            for i, (lo, hi) in enumerate(ranges):
                fields[f"Stat{i + 1}Min"], fields[f"Stat{i + 1}Max"] = lo, hi
            mod_appends.append({"key": f"cb3_{mod_id}", "cloneFromId": top["Id"], "fields": fields})
            ranks.append([{"id": mod_id, "hash": h, "name": name, "ranges": [list(r) for r in ranges]}])
        families.append({"stockTop": top["Id"], "level": top["Level"], "influence": None, "unveiled": False, "elevated": False,
                         "essence": True, "members": [top["Id"]], "weights": [1], "ranks": ranks})
        report.append({"essence": key, "mod": top["Id"], "stats": keys, "base": base,
                       "ranks": [r[0]["ranges"] for r in ranks]})
    essences.append({"key": key, "stockId": stock, "name": bit_names[stock], "icon": icon, "slots": slots})

ranked["families"] += families
ranked["essences"] = essences
json.dump(ranked, open(f"{out_dir}/ranked-affixes.json", "w", encoding="utf-8"))
json.dump({"tables": {"ModType": {"append": type_appends}, "Mods": {"append": mod_appends}}},
          open(f"{out_dir}/gen-essences.datpatch.json", "w", encoding="utf-8"), ensure_ascii=False, indent=2)
json.dump(report, open(f"{out_dir}/report-essences.json", "w", encoding="utf-8"), ensure_ascii=False, indent=1)
print(f"{len(families)} essence families, {len(mod_appends)} mods, {len(type_appends)} mod types, {len(free)} free HASH16 left")
