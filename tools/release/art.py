"""Turn the key picture from the StoreArt.KeyArt test into the welcome screen, the wordmark and the Play Store banner.
Usage: python3 tools/release/art.py <folder with keyart.png>   (needs Pillow)
"""
import sys
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont, ImageFilter

root = Path(__file__).resolve().parents[2]
key = Image.open(Path(sys.argv[1]) / "keyart.png").convert("RGB")
head = str(root / "game/Assets/Resources/Fonts/Head.ttf")
GOLD = (255, 196, 64)

# the welcome screen and launch background: the picture itself
key.save(root / "game/Assets/Icons/welcome.jpg", quality=88)   # the launch screen's background, imported as a sprite
# The game's own welcome screen decodes its copy itself (menus' pictures are made for the way each device paints them): smaller, and plain bytes.
key.resize((1600, round(1600 * key.height / key.width)), Image.LANCZOS).save(root / "game/Assets/Resources/Welcome.bytes", format="JPEG", quality=86)

# the name, for the launch screen after the engine's own logo
font = ImageFont.truetype(head, 300)
box = font.getbbox("PUGNORA"); w, h = box[2] - box[0] + 80, box[3] - box[1] + 80
mark = Image.new("RGBA", (w, h), (0, 0, 0, 0))
shade = Image.new("RGBA", (w, h), (0, 0, 0, 0))
ImageDraw.Draw(shade).text((40 - box[0] + 6, 40 - box[1] + 10), "PUGNORA", font=font, fill=(0, 0, 0, 170))
mark.alpha_composite(shade.filter(ImageFilter.GaussianBlur(8)))
ImageDraw.Draw(mark).text((40 - box[0], 40 - box[1]), "PUGNORA", font=font, fill=GOLD + (255,))
(root / "game/Assets/Icons").mkdir(exist_ok=True)
mark.save(root / "game/Assets/Icons/wordmark.png")

# Play's feature graphic, 1024 x 500, no blood, no small print
W, H = 1024, 500
scale = max(W / key.width, H / key.height) * 1.12
art = key.resize((int(key.width * scale), int(key.height * scale)), Image.LANCZOS)
x = (art.width - W) // 2; y = int((art.height - H) * 0.12)
banner = art.crop((x, y, x + W, y + H)).convert("RGBA")
veil = Image.new("RGBA", (W, H), (0, 0, 0, 0)); d = ImageDraw.Draw(veil)
for i in range(230): d.line([(0, H - 1 - i), (W, H - 1 - i)], fill=(4, 6, 16, int(245 * (1 - i / 230) ** 1.1)))   # the name sits on the apron, clear of the faces
banner.alpha_composite(veil)
small = mark.resize((int(mark.width * 112 / mark.height), 112), Image.LANCZOS)
banner.alpha_composite(small, ((W - small.width) // 2, H - 168))
tag = ImageFont.truetype(head, 28); text = "3D BOXING  •  CAREER  •  TITLES"
tw = tag.getbbox(text)[2]
ImageDraw.Draw(banner).text(((W - tw) // 2 + 2, H - 50), text, font=tag, fill=(0, 0, 0, 200))
ImageDraw.Draw(banner).text(((W - tw) // 2, H - 52), text, font=tag, fill=(255, 255, 255, 255))
(root / "store").mkdir(exist_ok=True)
banner.convert("RGB").save(root / "store/feature_1024x500.png")
print("welcome, wordmark and banner written")
