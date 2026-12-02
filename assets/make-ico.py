from io import BytesIO
from pathlib import Path
from struct import pack

from PIL import Image, ImageDraw, ImageFont

ASSETS = Path(__file__).resolve().parent
BASE = ASSETS / "lucky-icon.png"


def load_font(px):
    for path in [
        r"C:\Windows\Fonts\consolab.ttf",
        r"C:\Windows\Fonts\CascadiaCode.ttf",
        r"C:\Windows\Fonts\CascadiaMono.ttf",
        r"C:\Windows\Fonts\consola.ttf",
    ]:
        try:
            return ImageFont.truetype(path, px)
        except Exception:
            pass
    return ImageFont.load_default()


def rounded_mask(size, radius):
    m = Image.new("L", (size, size), 0)
    ImageDraw.Draw(m).rounded_rectangle([0, 0, size - 1, size - 1], radius=radius, fill=255)
    return m


def gradient_square(size, radius_ratio=0.22):
    top = (9, 19, 36)
    bottom = (20, 54, 96)
    grad = Image.new("RGBA", (size, size))
    gd = ImageDraw.Draw(grad)
    for y in range(size):
        t = y / (size - 1)
        c = tuple(int(top[i] + (bottom[i] - top[i]) * t) for i in range(3))
        gd.line([(0, y), (size, y)], fill=(c[0], c[1], c[2], 255))
    out = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    out.paste(grad, (0, 0), rounded_mask(size, int(size * radius_ratio)))
    return out


def simple_icon(px, text):
    """小尺寸专用：只保留深色底 + 大号青色提示符，保证 16px 可读。"""
    S = 8
    w = px * S
    img = gradient_square(w, 0.22)
    d = ImageDraw.Draw(img)

    font_px = int(w * (0.64 if text == ">" else 0.50))
    font = load_font(font_px)
    bbox = d.textbbox((0, 0), text, font=font)
    tw, th = bbox[2] - bbox[0], bbox[3] - bbox[1]
    tx = (w - tw) / 2 - bbox[0]
    ty = (w - th) / 2 - bbox[1] - int(w * 0.01)
    d.text((tx, ty), text, font=font, fill=(92, 224, 255, 255))

    return img.resize((px, px), Image.LANCZOS)


def png_bytes(img):
    bio = BytesIO()
    img.save(bio, format="PNG")
    return bio.getvalue()


base = Image.open(BASE).convert("RGBA")

frames = [
    (16, simple_icon(16, ">")),
    (20, simple_icon(20, ">_")),
    (24, simple_icon(24, ">_")),
    (32, simple_icon(32, ">_")),
]
for px in (40, 48, 64, 128, 256):
    frames.append((px, base.resize((px, px), Image.LANCZOS)))

frames.sort(key=lambda x: x[0])
count = len(frames)
header = pack("<HHH", 0, 1, count)
offset = 6 + 16 * count
entries = b""
data = b""
for px, img in frames:
    blob = png_bytes(img)
    dim = 0 if px >= 256 else px
    entries += pack("<BBBBHHII", dim, dim, 0, 0, 1, 32, len(blob), offset)
    data += blob
    offset += len(blob)

with open(ASSETS / "lucky.ico", "wb") as f:
    f.write(header + entries + data)

print("wrote", count, "frames")
