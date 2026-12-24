"""Store screenshots from raw simulator captures: each picture under a headline, for the App Store and for Play.
Usage: python3 tools/release/shots.py <folder of raw captures>   (needs Pillow)

A raw capture is a full-screen picture from the iPhone 17 Pro Max simulator, named as in SHOTS below:
    xcrun simctl io <udid> screenshot <folder>/fight.png
Writes store/screens/appstore/NN-name.jpg (2622 x 1206: the medium iPhone size is the one App Store Connect requires, and it scales
them for the others) and store/screens/play/NN-name.jpg (1920 x 1080).
No blood in any of them: pick frames without cuts.
"""
import sys
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont, ImageFilter

root = Path(__file__).resolve().parents[2]
HEAD = str(root / "game/Assets/Resources/Fonts/Head.ttf")
GOLD, WHITE = (255, 196, 64), (255, 255, 255)

# file name, the headline's white words, its gold words; in the order the stores show them. Play takes eight: the first eight.
SHOTS = [
    ("fight", "READ THE PUNCH.", "LAND YOURS."),
    ("eyes", "OR FIGHT IT", "THROUGH YOUR OWN EYES"),
    ("down", "PUT THEM", "ON THE CANVAS"),
    ("victory", "WIN IT.", "SEE HOW YOU WON."),
    ("replay", "YOUR BEST PUNCHES", "IN SLOW MOTION"),
    ("select", "EVERY BOXER", "BUILT DIFFERENTLY"),
    ("career", "FROM THE AMATEURS", "TO A WORLD TITLE"),
    ("corner", "A CORNER", "THAT TALKS YOU THROUGH IT"),
    ("rewards", "SOMETHING NEW", "EVERY DAY"),
]


def compose(raw, white, gold, W, H):
    """The capture, whole, under its headline, on a backdrop taken from the capture itself."""
    raw = raw.convert("RGB")
    page = Image.blend(Image.new("RGB", (W, H), (6, 9, 20)), raw.resize((W, H)).filter(ImageFilter.GaussianBlur(W // 40)), 0.4).convert("RGBA")
    band, foot, side = round(H * 0.16), round(H * 0.036), round(W * 0.03)
    h = min(H - band - foot, round((W - 2 * side) * raw.height / raw.width)); w = round(h * raw.width / raw.height)
    x, y = (W - w) // 2, band + (H - band - foot - h) // 2
    r = round(h * 0.04)

    shade = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    ImageDraw.Draw(shade).rounded_rectangle((x, y + h // 60, x + w, y + h + h // 60), r, fill=(0, 0, 0, 200))
    page.alpha_composite(shade.filter(ImageFilter.GaussianBlur(h // 28)))
    mask = Image.new("L", (w, h), 0); ImageDraw.Draw(mask).rounded_rectangle((0, 0, w - 1, h - 1), r, fill=255)
    page.paste(raw.resize((w, h), Image.LANCZOS), (x, y), mask)
    edge = Image.new("RGBA", (W, H), (0, 0, 0, 0))   # on its own layer: drawing straight onto the page would not blend
    ImageDraw.Draw(edge).rounded_rectangle((x, y, x + w - 1, y + h - 1), r, outline=(255, 255, 255, 46), width=max(2, h // 400))
    page.alpha_composite(edge)

    size = round(H * 0.082); gap = None
    while True:   # the headline in one line, shrunk until it fits
        font = ImageFont.truetype(HEAD, size); gap = font.getlength(" ")
        a, b = font.getlength(white), font.getlength(gold)
        if a + gap + b <= W - 2 * side or size < 30: break
        size -= 2
    box = font.getbbox(white + " " + gold); tx, ty = (W - (a + gap + b)) / 2, (band - (box[3] - box[1])) / 2 - box[1] + H * 0.008
    glow = Image.new("RGBA", (W, H), (0, 0, 0, 0)); d = ImageDraw.Draw(glow)
    d.text((tx + size * 0.04, ty + size * 0.07), white, font=font, fill=(0, 0, 0, 190)); d.text((tx + a + gap + size * 0.04, ty + size * 0.07), gold, font=font, fill=(0, 0, 0, 190))
    page.alpha_composite(glow.filter(ImageFilter.GaussianBlur(size // 12)))
    d = ImageDraw.Draw(page); d.text((tx, ty), white, font=font, fill=WHITE); d.text((tx + a + gap, ty), gold, font=font, fill=GOLD)
    return page.convert("RGB")   # no transparency: the App Store refuses it


if __name__ == "__main__":
    src = Path(sys.argv[1]); n = 0
    for store, size in (("appstore", (2622, 1206)), ("play", (1920, 1080))):
        out = root / "store/screens" / store; out.mkdir(parents=True, exist_ok=True)
        for old in out.glob("*.jpg"): old.unlink()
    for name, white, gold in SHOTS:
        f = src / (name + ".png")
        if not f.exists(): print("missing", f.name); continue
        raw = Image.open(f); n += 1
        assert raw.width > raw.height * 2, f"{f.name}: expected a landscape phone capture, got {raw.size}"
        for store, size in (("appstore", (2622, 1206)), ("play", (1920, 1080))):
            compose(raw, white, gold, *size).save(root / "store/screens" / store / f"{n:02d}-{name}.jpg", quality=90, optimize=True)
    print(n, "pictures for each store")
