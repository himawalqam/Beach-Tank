import re
import os

PREF = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "Assets", "Gameplay", "TacticalEnemies")
KEYS = [
    "maxHealth", "unlockChapter", "populationLimit", "spawnWeight", "isWater",
    "fullPressureChapter", "openingIntervalMultiplier", "openingWindupMultiplier",
    "roleIntervalMultipliers", "burstFromChapter", "burstCount", "fireRate",
    "attackWindup", "shotDamage", "moveSpeed", "health",
]

for name in ["Shooter", "Charge", "Healer", "Shield", "Artillery", "Explosive"]:
    path = os.path.join(PREF, name + ".prefab")
    if not os.path.exists(path):
        print("missing", path)
        continue
    lines = open(path, encoding="utf-8").read().splitlines()
    print("===== %s =====" % name)
    hits = []
    for i, ln in enumerate(lines):
        stripped = ln.strip()
        for k in KEYS:
            if stripped.startswith(k + ":") or ('propertyPath: ' + k) == stripped:
                # for propertyPath, grab value line too
                ctx = lines[max(0, i - 0): i + 6]
                hits.append((i, ln, ctx))
                break
    # de-dup by line index
    seen = set()
    for i, ln, ctx in hits:
        if i in seen:
            continue
        seen.add(i)
        tail = []
        for c in ctx[1:]:
            if re.match(r"^\s*(value| progressionStage| objectReference|---)", c) or ":" in c:
                tail.append(c.strip())
            if len(tail) > 4:
                break
        print("  %5d  %s   %s" % (i + 1, ln.strip(), " | ".join(tail[:4])))
