"""Turn the boxer render from the StoreArt test into the launcher and store icons.
Usage: python3 icons.py <folder with icon_raw.png>   (needs Pillow)
Writes game/Assets/Icons/{icon_1024,adaptive_fg,adaptive_bg}.png, game/Assets/Resources/Icon.bytes and store/icon_512.png.
"""
import sys
from pathlib import Path
from PIL import Image, ImageDraw, ImageFilter

root = Path(__file__).resolve().parents[2]
raw = Image.open(Path(sys.argv[1]) / "icon_raw.png").convert("RGBA")
N = 1024


def backdrop(n):
    """Dark hall with the blue corner glowing on the left and the red on the right."""
    bg = Image.new("RGB", (n, n), (4, 6, 16))
    glow = Image.new("RGB", (n, n), (0, 0, 0))
    d = ImageDraw.Draw(glow)
    d.ellipse((-0.28 * n, 0.12 * n, 0.50 * n, 0.98 * n), fill=(20, 78, 235))
    d.ellipse((0.50 * n, 0.12 * n, 1.28 * n, 0.98 * n), fill=(214, 30, 26))
    d.ellipse((0.30 * n, 0.02 * n, 0.70 * n, 0.50 * n), fill=(120, 86, 20))   # a warm light over the ring
    glow = glow.filter(ImageFilter.GaussianBlur(n * 0.11))
    bg = Image.blend(bg, glow, 0.0)
    bg = Image.composite(glow, bg, Image.new("L", (n, n), 205))
    # darken the corners so the face carries the picture
    shade = Image.new("L", (n, n), 0)
    ImageDraw.Draw(shade).ellipse((-0.12 * n, -0.12 * n, 1.12 * n, 1.12 * n), fill=255)
    shade = shade.filter(ImageFilter.GaussianBlur(n * 0.12))
    return Image.composite(bg, Image.new("RGB", (n, n), (2, 3, 8)), shade)


def boxer(n, scale, lift):
    """The render, scaled about the bottom centre so the shoulders run off the lower edge."""
    size = int(n * scale)
    fig = raw.resize((size, size), Image.LANCZOS)
    layer = Image.new("RGBA", (n, n), (0, 0, 0, 0))
    layer.paste(fig, ((n - size) // 2, n - size - int(n * lift)), fig)
    return layer


icon = backdrop(N).convert("RGBA")
icon.alpha_composite(boxer(N, 0.93, -0.035))
icon = icon.convert("RGB")
out = root / "game/Assets/Icons"; out.mkdir(parents=True, exist_ok=True)
icon.save(out / "icon_1024.png")
(root / "store").mkdir(exist_ok=True)
icon.resize((512, 512), Image.LANCZOS).save(root / "store/icon_512.png")

# The same picture as the badge in the corner of the game's own home screen: small, round-cornered with a gold edge, and plain
# bytes, because the game decodes its menu pictures itself (they are made for the way each device paints them).
B = 128
badge = icon.resize((B, B), Image.LANCZOS).convert("RGBA")
edge = Image.new("RGBA", (B * 4, B * 4), (0, 0, 0, 0))
ImageDraw.Draw(edge).rounded_rectangle((5, 5, B * 4 - 6, B * 4 - 6), radius=B - 5, outline=(255, 196, 64, 255), width=11)
badge.alpha_composite(edge.resize((B, B), Image.LANCZOS))
cut = Image.new("L", (B * 4, B * 4), 0)
ImageDraw.Draw(cut).rounded_rectangle((0, 0, B * 4 - 1, B * 4 - 1), radius=B, fill=255)
badge.putalpha(cut.resize((B, B), Image.LANCZOS))
badge.save(root / "game/Assets/Resources/Icon.bytes", format="PNG")

# Android adaptive icon: launchers crop to the middle two thirds, so the head and gloves sit inside it.
A = 432
backdrop(A).save(out / "adaptive_bg.png")
boxer(A, 0.70, 0.085).save(out / "adaptive_fg.png")
print("icons written to", out)
