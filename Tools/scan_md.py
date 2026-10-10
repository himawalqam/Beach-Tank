import re
import io

WHITE = {
    "Beach", "Unity", "PlayMode", "Development", "Build", "MCP", "NavMesh", "NPC", "ID",
    "UI", "CSV", "Boss", "Region", "TBD", "OK", "and", "or", "team", "Tier", "vs",
    "PlayStation", "PC", "URL", "JSON", "Git", "git", "revert", "HashSet", "Sum", "Cost",
    "Length", "Debug", "Log", "Development", "Build",
}
p = r"E:\PrivateFile\UnityProject\Beach Tank\Docs\Design\DifficultyAndVarietyAudit-20261010.md"
s = io.open(p, encoding="utf-8").read()
for i, line in enumerate(s.splitlines(), 1):
    stripped = re.sub(r"`[^`]*`", "", line)
    for m in re.finditer(r"[A-Za-z][A-Za-z'-]{2,}", stripped):
        w = m.group(0)
        if w in WHITE:
            continue
        print(i, "|", w, "|", line[:200])
        break
