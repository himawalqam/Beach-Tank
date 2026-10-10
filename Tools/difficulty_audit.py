"""Offline simulation of the shipped tuning tables in Assets/Scripts.

Mirrors these read-only sources verbatim:
  Assets/Scripts/Enemy/BeachThreatPlan.cs        (Cost / Budget / Unlock / Create)
  Assets/Scripts/Gameplay/BeachStageCatalog.cs   (mission / rules / seconds / pressure)
  Assets/Scripts/Gameplay/BeachChapterCatalog.cs (HazardInterval / WaterPressure / BossTier)
Numbers extracted from prefabs: Assets/Gameplay/TacticalEnemies/*.prefab

This script does not modify the project; it only prints an audit appendix.
"""

import csv
import os

cost = {"Shooter": 1, "Charge": 2, "Healer": 3, "Shield": 2, "Artillery": 3, "Explosive": 2}
unlock = {"Shooter": 1, "Charge": 1, "Healer": 6, "Shield": 3, "Artillery": 11, "Explosive": 16}
HP = {"Shooter": 55, "Charge": 80, "Healer": 55, "Shield": 100, "Artillery": 65, "Explosive": 40}
CN = {"Shooter": "鱼人射手", "Charge": "冲锋蟹", "Healer": "治疗幽灵",
      "Shield": "装甲守卫", "Artillery": "炮兵蜂", "Explosive": "火药蝠"}

RULES = {
    1: ["None", "None", "Heat"], 2: ["Contested", "None", "Contested"],
    3: ["None", "None", "Heat"], 4: ["Chain", "Chain", "Chain"],
    5: ["OP", "OP", "OP"], 6: ["OP", "OP", "OP"], 7: ["Contested", "None", "Heat"],
    8: ["OP", "OP", "OP"], 9: ["None", "None", "None"], 10: ["Chain", "Contested", "None"],
    11: ["Rain|Contested", "Rain", "Rain"], 12: ["None", "Chain", "None"],
    13: ["None", "Heat|Contested", "Heat"], 14: ["Chain", "None", "None"],
    15: ["Rain|Heat", "Rain", "Rain"], 16: ["None", "Heat", "Heat"],
    17: ["Contested", "None", "Contested"], 18: ["Rain|Chain", "Rain", "Rain|Contested"],
    19: ["None", "None", "None"], 20: ["Heat|Contested", "Rain", "Heat"],
    21: ["Rain|Contested", "Rain|Chain", "Rain"], 22: ["Heat", "Heat|Rain", "Rain"],
    23: ["Chain|Rain", "Chain|Heat", "Rain"], 24: ["None", "Rain", "Rain"],
    25: ["OP", "OP", "OP"],
}
MISSION = {
    1: "Secure/Deliver/Survive", 2: "Secure/Defend/Secure", 3: "Recover/Deliver/Survive",
    4: "Demolish/Deliver/Eliminate", 5: "Operation", 6: "Operation",
    7: "Secure/Sprint/Defend", 8: "Operation", 9: "Escort/Deliver/Defend",
    10: "Demolish/Secure/Eliminate", 11: "Secure/Sprint/Survive", 12: "Recover/Demolish/Deliver",
    13: "Escort/Secure/Survive", 14: "Demolish/Defend/Sprint", 15: "Survive/Demolish/Eliminate",
    16: "Escort/Deliver/Sprint", 17: "Secure/Defend/Secure", 18: "Demolish/Deliver/Secure",
    19: "Deliver/Sprint/Recover", 20: "Secure/Survive/Eliminate", 21: "Secure/Demolish/Sprint",
    22: "Sprint/Survive/Defend", 23: "Demolish/Eliminate/Deliver", 24: "Escort/Defend/Eliminate",
    25: "Operation",
}
BOSS = {4: 1, 10: 1, 15: 2, 20: 2, 24: 3, 25: 3}
WATER = {1: 0, 2: 1, 3: 1, 4: 0, 5: 1, 6: 2, 7: 1, 8: 1, 9: 2, 10: 1, 11: 2, 12: 2,
         13: 2, 14: 1, 15: 2, 16: 2, 17: 2, 18: 2, 19: 2, 20: 2, 21: 2, 22: 2,
         23: 3, 24: 3, 25: 3}
HAZARD = {5: 9, 8: 12, 11: 11, 13: 13, 15: 8, 16: 14, 18: 12, 19: 10, 21: 10,
          22: 7, 23: 9, 24: 10, 25: 8}


def budget(c, w):
    if c == 1:
        return [3, 6, 8][w - 1]
    return 8 + ((c - 1) // 5) * 2 + (w - 1) * 2


def create(c, w):
    allowed = ["Shooter"]
    if c > 1 or w > 1:
        allowed.append("Charge")
    for k in ["Healer", "Shield", "Artillery", "Explosive"]:
        if c >= unlock[k]:
            allowed.append(k)
    res, rem = [], budget(c, w)
    while rem > 0 and len(res) < 8:
        kind = allowed[(len(allowed) - 1 + len(res)) % len(allowed)]
        if cost[kind] > rem:
            kind = "Shooter"
        res.append(kind)
        rem -= cost[kind]
    return res


def fire_multiplier(c):
    """EnemyAI.EffectiveFireInterval with fullPressureChapter = 10 (prefab value)."""
    p = min(1.0, max(0.0, (c - 1) / 9.0))
    return 1.6 + (1.0 - 1.6) * p


rows = []
for c in range(1, 26):
    m = MISSION[c].split("/")
    for w in range(1, 4):
        plan = create(c, w)
        rows.append({
            "chapter": c, "wave": w, "budget": budget(c, w),
            "plan_cost": sum(cost[k] for k in plan),
            "unused_budget": budget(c, w) - sum(cost[k] for k in plan),
            "squad_size": len(plan),
            "seq": ",".join(plan),
            "kinds": len(set(plan)),
            "total_hp": sum(HP[k] for k in plan),
            "fire_mult": round(fire_multiplier(c), 3),
            "rules": RULES[c][w - 1], "mission": m[min(w - 1, len(m) - 1)],
            "boss": BOSS.get(c, 0) if w == 3 else 0,
            "water": WATER[c], "hazard": HAZARD.get(c, 0),
        })

out = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "Docs", "Design",
                   "DifficultyAudit-appendix-20261010.csv")
out = os.path.normpath(out)
with open(out, "w", newline="", encoding="utf-8-sig") as f:
    writer = csv.DictWriter(f, fieldnames=list(rows[0].keys()))
    writer.writeheader()
    writer.writerows(rows)

seqs = {}
for r in rows:
    seqs.setdefault(r["seq"], []).append("%d/%d" % (r["chapter"], r["wave"]))
print("CSV ->", out)

print("\n总阶段数 %d，不同敌人序列数 = %d" % (len(rows), len(seqs)))
for lo, hi, label in [(1, 5, "前期 1-5"), (6, 10, "前中 6-10"), (11, 15, "中期 11-15"),
                      (16, 20, "中后 16-20"), (21, 25, "后期 21-25")]:
    sub = [r for r in rows if lo <= r["chapter"] <= hi]
    print("  %-10s 阶段 %2d 个，不同序列 %d 种，不同原型数 %s"
          % (label, len(sub), len(set(r["seq"] for r in sub)),
             sorted(set(len(set(r["seq"].split(","))) for r in sub))))

print("\n浪费的威胁预算（budget 未转成实际敌人）：")
wasted = [r for r in rows if r["unused_budget"] > 0 and not r["mission"] == "Operation"]
for r in wasted:
    print("  c%02d/%d  budget=%2d 实际=%2d 浪费=%d" % (r["chapter"], r["wave"], r["budget"],
                                                    r["plan_cost"], r["unused_budget"]))

print("\n完全没有环境规则的后期章节：")
for c in range(11, 26):
    if set(RULES[c]) == {"None"} or set(RULES[c]) == {"OP"}:
        print("  c%02d rules=%s 无 Boss=%s" % (c, RULES[c], BOSS.get(c, 0) == 0))

print("\n敌人火力（相对第 1 章的倍数，fullPressureChapter=10 时封顶）：")
for c in [1, 3, 5, 8, 10, 12, 16, 20, 25]:
    print("  c%02d  fireRate x%.3f" % (c, fire_multiplier(c)))
