"""Encode rendered UI frames; does not edit the source artwork."""
from pathlib import Path
from PIL import Image

folder = Path(__file__).parent
for name in ("normal", "fast"):
    paths = sorted((folder / "frames" / name).glob("*.png"))
    frames = [Image.open(path).convert("RGB") for path in paths]
    target = folder / f"supply-crate-{name}.gif"
    frames[0].save(target, save_all=True, append_images=frames[1:], duration=42, loop=0, optimize=True, disposal=2)
    for frame in frames:
        frame.close()
    print(f"{target.name}: {len(paths)} frames; {target.stat().st_size} bytes")
