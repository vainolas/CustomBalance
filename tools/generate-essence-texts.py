"""Ranked essence texts: what each rank of each ranked essence puts on an item, worded like the game's tooltip.

For every essence in ranked-affixes.json ("essences"), the item classes that share a modifier get one line per rank:
"Boots: 128% increased Movement Speed". The values are the rank's ranges from the essence's ranked series (the
"families" with "essence": true, one tier per rank); the words are the client's stat descriptions (client.db's
stat_descriptions, the server's copy), chosen and filled like the server's CraftItem.WordLines.

usage: generate-essence-texts.py <client.db> <ranked-affixes.json> mods/custombalance/Client/EssenceTexts.cs
Run it again after generate-ranked-essences.py.
"""
import json, re, sqlite3, sys

client_db, ranked_json, out_cs = sys.argv[1:4]
c = sqlite3.connect(f"file:{client_db}?mode=ro", uri=True)
cols = [r[1] for r in c.execute("pragma table_info(Mods)")]
mods = {m["Id"]: m for m in (dict(zip(cols, r)) for r in c.execute("select * from Mods"))}
stat_ids = {r: i for r, i in c.execute("select _row, Id from Stats")}

# Stat descriptions: "description", "\t<n> <stats>", "\t<variants>", then one line per variant.
descriptions = {}
for (block,) in c.execute("select block from stat_descriptions order by _row"):
    lines = block.replace("\r\n", "\n").split("\n")
    i = 0
    while i < len(lines):
        if lines[i].strip() != "description" and not lines[i].startswith("description "):
            i += 1
            continue
        head = lines[i + 1].split()
        count = int(head[0])
        stats = head[1:1 + count]
        n = int(lines[i + 2].strip())
        variants = []
        for line in lines[i + 3:i + 3 + n]:
            o, e = line.find('"'), line.rfind('"')
            if o < 0 or e <= o:
                continue
            conds = line[:o].split()[:count]
            conds += ["#"] * (count - len(conds))
            tail, handlers, k = line[e + 1:].split(), [], 0
            while k < len(tail):
                if tail[k] == "reminderstring":
                    k += 2
                    continue
                if k + 1 < len(tail) and re.fullmatch(r"-?\d+", tail[k + 1]):
                    handlers.append((tail[k], int(tail[k + 1])))
                    k += 2
                    continue
                k += 1
            text = re.sub(r"\[([^\]|]*)(?:\|([^\]]*))?\]", lambda m: m.group(2) if m.group(2) is not None else m.group(1), line[o + 1:e])
            variants.append((conds, text, handlers))
        d = (stats, variants)
        for s in stats:
            descriptions.setdefault(s, d)
        i += 3 + n

# Stats the game words differently from client.db (CraftItem.Unworded).
UNWORDED = {"%_of_your_and_your_minions_damage_cannot_be_reflected": "{0}% of Hit Damage from you and your Minions cannot be Reflected"}

def matches(conds, values):
    for cond, v in zip(conds, values):
        if cond == "#":
            continue
        if cond.startswith("!"):
            if re.fullmatch(r"-?\d+", cond[1:]) and v == int(cond[1:]):
                return False
            continue
        parts = cond.split("|")
        lo = -10**9 if parts[0] == "#" else int(parts[0])
        hi = lo if len(parts) == 1 else (10**9 if parts[1] == "#" else int(parts[1]))
        if v < lo or v > hi:
            return False
    return True

DIVIDE = {
    "double": lambda v: v * 2, "negate": lambda v: -v, "negate_and_double": lambda v: -2 * v,
    "locations_to_metres": lambda v: v / 10, "divide_by_two_0dp": lambda v: v / 2, "divide_by_three": lambda v: v / 3,
    "divide_by_five": lambda v: v / 5, "divide_by_six": lambda v: v / 6, "divide_by_twelve": lambda v: v / 12,
    "divide_by_fifteen_0dp": lambda v: v / 15, "divide_by_twenty_then_double_0dp": lambda v: (v // 20) * 2,
    "times_twenty": lambda v: v * 20, "times_one_point_five": lambda v: v * 1.5, "plus_two_hundred": lambda v: v + 200,
    "multiplicative_damage_modifier": lambda v: v + 100, "30%_of_value": lambda v: v * 0.3, "60%_of_value": lambda v: v * 0.6,
    "divide_by_one_thousand": lambda v: v / 1000,
}

def handle(handlers, index, v):
    for name, stat in handlers:
        if stat - 1 != index:
            continue
        if name in DIVIDE:
            v = DIVIDE[name](v)
        elif name.startswith("divide_by_one_hundred"):
            v = v / 100
        elif name.startswith("divide_by_ten"):
            v = v / 10
        elif name.startswith("per_minute_to_per_second"):
            v = v / 60
        elif name.startswith("milliseconds_to_seconds"):
            v = v / 1000
    return v

def show(v, plus):
    s = f"{v:.2f}".rstrip("0").rstrip(".") if isinstance(v, float) else str(v)
    if s == "-0":
        s = "0"
    return ("+" if plus and v > 0 else "") + s

def fill(text, handlers, mins, maxes):
    state = {"next": 0}
    def value(m):
        index = int(m.group(1)) if m.group(1) else state["next"]
        state["next"] = index + 1
        if index >= len(mins):
            return "#"
        lo, hi = handle(handlers, index, mins[index]), handle(handlers, index, maxes[index])
        if lo > hi:
            lo, hi = hi, lo
        plus = "+" in (m.group(2) or "")
        return show(hi, plus) if lo == hi else f"({show(lo, plus)}-{show(hi, False).lstrip('+')})"
    return re.sub(r"\{(\d*)(:[^}]*)?\}", value, text).replace("\\n", "\n")

def words(mod_id, ranges):
    m = mods[mod_id]
    keys = [stat_ids[m[f"StatsKey{i}"]] for i in range(1, 9) if m.get(f"StatsKey{i}") is not None]
    out, used = [], set()
    for i, stat in enumerate(keys):
        if i in used:
            continue
        lo, hi = ranges[i]
        if stat in UNWORDED:
            used.add(i)
            out.append(UNWORDED[stat].format(hi if lo == hi else f"({lo}-{hi})"))
            continue
        d = descriptions.get(stat)
        if d is None:
            continue
        stats, variants = d
        idx = [keys.index(s) if s in keys else -1 for s in stats]
        used |= {x for x in idx if x >= 0}
        mins = [ranges[x][0] if x >= 0 else 0 for x in idx]
        maxes = [ranges[x][1] if x >= 0 else 0 for x in idx]
        # No variant for a stat at 0 ("0% chance to Avoid being Chilled" beside Suffering's Freeze): the game shows no line.
        fallback = variants[0] if variants and any(maxes) else None
        variant = next((v for v in variants if matches(v[0], maxes)), fallback)
        if variant is None:
            continue
        out += [l.strip() for l in fill(variant[1], variant[2], mins, maxes).split("\n") if l.strip()]
    return out

WEAPONS = {"Bow", "Wand", "Staff", "Warstaff", "Two Hand Sword", "Two Hand Axe", "Two Hand Mace", "Claw", "Dagger",
           "Rune Dagger", "One Hand Sword", "Thrusting One Hand Sword", "One Hand Axe", "One Hand Mace", "Sceptre"}
RANGED = {"Bow", "Wand"}
TWO_HANDED = {"Bow", "Staff", "Warstaff", "Two Hand Sword", "Two Hand Axe", "Two Hand Mace"}

GROUPS = [  # largest first: the first one the classes hold names them, then the other classes
    ("Weapon", WEAPONS), ("Melee Weapon", WEAPONS - RANGED), ("One Handed Weapon", WEAPONS - TWO_HANDED),
    ("One Handed Melee Weapon", WEAPONS - TWO_HANDED - RANGED), ("Two Handed Weapon", TWO_HANDED),
    ("Two Handed Melee Weapon", TWO_HANDED - RANGED), ("Ranged Weapon", RANGED),
]

def label(classes):
    s = set(classes)
    for name, group in GROUPS:
        if group <= s:
            return ", ".join([name] + [c for c in classes if c not in group])
    return ", ".join(classes)

ranked = json.load(open(ranked_json, encoding="utf-8"))
series = {f["stockTop"]: f for f in ranked["families"] if f.get("essence")}
entries, missing = [], []
for e in ranked["essences"]:
    groups = {}
    for cls, mod in e["slots"].items():
        groups.setdefault(mod, []).append(cls)
    per_rank = []
    for rank in range(5):
        texts = {}  # one line per wording: classes whose modifiers read the same share it (the ranked orbs' values)
        for mod, classes in groups.items():
            ranges = [tuple(r) for r in series[mod]["ranks"][rank][0]["ranges"]]
            worded = words(mod, ranges)
            if not worded:
                missing.append(f"{e['key']} {mod} rank {rank + 1}")
                continue
            texts.setdefault("; ".join(worded), []).extend(classes)
        order = list(e["slots"])
        per_rank.append([f"{label(sorted(classes, key=order.index))}: {text}" for text, classes in texts.items()])
    entries.append((e["key"], per_rank))

def cs(s):
    return '"' + s.replace("\\", "\\\\").replace('"', '\\"') + '"'

out = ["// Generated by tools/generate-essence-texts.py from ranked-affixes.json and client.db's stat descriptions: do not edit.",
       "",
       "/// <summary>What each rank of each ranked essence puts on an item, worded like the game's tooltip: per essence key,",
       "/// per rank (I..V), one line per group of item classes sharing a modifier (\"Boots: 128% increased Movement Speed\").</summary>",
       "internal static class EssenceTexts",
       "{",
       "    internal static readonly System.Collections.Generic.Dictionary<string, string[][]> Lines = new()",
       "    {"]
for key, per_rank in entries:
    out.append(f"        [{cs(key)}] =")
    out.append("        [")
    for lines in per_rank:
        out.append("            [" + ", ".join(cs(l) for l in lines) + "],")
    out.append("        ],")
out += ["    };", "}", ""]
open(out_cs, "w", encoding="utf-8", newline="\n").write("\n".join(out))
print(f"{len(entries)} essences written to {out_cs}; unworded: {missing or 'none'}")
