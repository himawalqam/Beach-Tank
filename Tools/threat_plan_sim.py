kinds = ["Shooter", "Charge", "Healer", "Shield", "Artillery", "Explosive"]
cost = {"Shooter": 1, "Charge": 2, "Healer": 3, "Shield": 2, "Artillery": 3, "Explosive": 2}
unlock = {"Shooter": 1, "Charge": 1, "Healer": 6, "Shield": 3, "Artillery": 11, "Explosive": 16}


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
    res = []
    rem = budget(c, w)
    while rem > 0 and len(res) < 8:
        kind = allowed[(len(allowed) - 1 + len(res)) % len(allowed)]
        if cost[kind] > rem:
            kind = "Shooter"
        res.append(kind)
        rem -= cost[kind]
    return res


print("%3s %2s %6s %8s  %-46s %s" % ("ch", "w", "budget", "planCost", "composition", "sequence"))
seen = {}
for c in range(1, 26):
    for w in range(1, 4):
        p = create(c, w)
        pc = sum(cost[x] for x in p)
        cnt = {}
        for x in p:
            cnt[x] = cnt.get(x, 0) + 1
        s = ",".join("%sx%d" % (k, v) for k, v in cnt.items())
        seq = ",".join(p)
        print("%3d %2d %6d %8d  %-46s %s" % (c, w, budget(c, w), pc, s, seq))
        seen.setdefault(seq, []).append("%d/%d" % (c, w))

print("\n=== duplicate sequences across the 25 chapters ===")
for seq, where in seen.items():
    if len(where) > 1:
        print("x%d  %-70s %s" % (len(where), seq, " | ".join(where)))
