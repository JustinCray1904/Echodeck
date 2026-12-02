"""Draws the installer's wizard pictures (the tall one on the welcome and finish pages, the small one in the corner of the others)
from EchoDeck/Assets/logo.png, one size for each Windows scaling Inno Setup knows about. Needs Pillow (pip install pillow).

    python installer/make-wizard-images.py

Writes wizard-large-<w>x<h>.bmp and wizard-small-<w>x<h>.bmp next to this script. EchoDeck.iss lists them (WizardImageFile and
WizardSmallImageFile); Setup picks the one that fits the screen's scaling. Re-run it only when the logo or the look changes.
"""
from pathlib import Path

from PIL import Image, ImageDraw, ImageFilter, ImageFont

HERE = Path(__file__).resolve().parent
LOGO = HERE.parent / "EchoDeck" / "Assets" / "logo.png"
ACCENT = (91, 181, 255)   # Tempo's accent colour (AccentColor in App.xaml)

# the sizes Inno Setup recommends for 100 % ... 200 % scaling (WizardImageFile / WizardSmallImageFile)
LARGE = [(164, 314), (192, 386), (246, 459), (273, 556), (328, 604)]
SMALL = [(55, 55), (64, 68), (83, 80), (92, 97), (110, 106)]


def font(size: int, bold: bool) -> ImageFont.FreeTypeFont | ImageFont.ImageFont:
    names = ["segoeuib.ttf", "DejaVuSans-Bold.ttf"] if bold else ["segoeui.ttf", "DejaVuSans.ttf"]
    for name in names:
        try:
            return ImageFont.truetype(name, size)
        except OSError:
            continue
    return ImageFont.load_default()


def large(width: int, height: int) -> Image.Image:
    img = Image.new("RGB", (width, height))
    px = img.load()
    for y in range(height):
        t = y / (height - 1)
        row = (int(22 + (9 - 22) * t), int(30 + (11 - 30) * t), int(48 + (18 - 48) * t))
        for x in range(width):
            px[x, y] = row

    # a soft glow of the accent colour behind the logo
    glow = Image.new("RGBA", (width, height), (0, 0, 0, 0))
    size = int(width * 0.62)
    cx, cy = width // 2, int(height * 0.20) + size // 2
    ImageDraw.Draw(glow).ellipse([cx - size * 0.8, cy - size * 0.8, cx + size * 0.8, cy + size * 0.8], fill=ACCENT + (70,))
    glow = glow.filter(ImageFilter.GaussianBlur(width * 0.18))
    img = Image.alpha_composite(img.convert("RGBA"), glow)

    logo = Image.open(LOGO).convert("RGBA").resize((size, size), Image.LANCZOS)
    img.alpha_composite(logo, ((width - size) // 2, int(height * 0.20)))

    draw = ImageDraw.Draw(img)
    title_font = font(int(width * 0.17), True)
    tag_font = font(int(width * 0.075), False)
    y = int(height * 0.20) + size + int(height * 0.06)
    for text, fnt, colour in (("Tempo", title_font, (255, 255, 255)), ("Video & music player", tag_font, (160, 172, 196))):
        box = draw.textbbox((0, 0), text, font=fnt)
        draw.text(((width - (box[2] - box[0])) // 2 - box[0], y - box[1]), text, font=fnt, fill=colour)
        y += (box[3] - box[1]) + int(height * 0.025)

    bar = int(width * 0.30)
    draw.rounded_rectangle([(width - bar) // 2, height - int(height * 0.07), (width + bar) // 2, height - int(height * 0.07) + max(2, width // 60)],
                           radius=2, fill=ACCENT)
    return img.convert("RGB")


def small(width: int, height: int) -> Image.Image:
    img = Image.new("RGB", (width, height), (255, 255, 255))
    side = min(width, height)
    logo = Image.open(LOGO).convert("RGBA").resize((side, side), Image.LANCZOS)
    base = img.convert("RGBA")
    base.alpha_composite(logo, ((width - side) // 2, (height - side) // 2))
    return base.convert("RGB")


def main() -> None:
    for w, h in LARGE:
        large(w, h).save(HERE / f"wizard-large-{w}x{h}.bmp")
    for w, h in SMALL:
        small(w, h).save(HERE / f"wizard-small-{w}x{h}.bmp")
    print("wrote", len(LARGE) + len(SMALL), "pictures")


if __name__ == "__main__":
    main()
