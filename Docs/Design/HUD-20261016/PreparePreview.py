from pathlib import Path
import base64

fragment = Path(r"C:\Users\Test\.codex\visualizations\2026\10\15\01a13d72-8983-7fb3-bad0-1eaed7ea049c\coast-hud-five-designs.html")
background = Path(r"E:\PrivateFile\UnityProject\Beach Tank\Docs\Design\HUD-20261016\Gameplay-Background.jpg")
source = fragment.read_text(encoding="utf-8")
source = source.replace("__COAST_BACKGROUND__", "data:image/jpeg;base64," + base64.b64encode(background.read_bytes()).decode())
source = source.replace("${icon('boxes')}补充弹药</span><span class=\"count\">备用弹药 +120</span>", "${icon('boxes')}弹药</span><span class=\"count\">+120 发</span>")
fragment.write_text(source, encoding="utf-8")
assert "__COAST_BACKGROUND__" not in source
assert fragment.stat().st_size < 1000000
assert source.count('data-variant="') == 5
print("Five variants prepared,", fragment.stat().st_size, "bytes")
