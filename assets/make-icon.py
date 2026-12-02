from pathlib import Path

from PIL import Image, ImageDraw, ImageFont, ImageFilter

ASSETS = Path(__file__).resolve().parent

# 4x supersampling for clean edges
S = 4
W = 1024
w = W * S


def lerp(a, b, t):
    return tuple(int(a[i] + (b[i] - a[i]) * t) for i in range(3))


def rounded_mask(size, radius):
    m = Image.new("L", (size, size), 0)
    d = ImageDraw.Draw(m)
    d.rounded_rectangle([0, 0, size - 1, size - 1], radius=radius, fill=255)
    return m


# ---- background: dark navy squircle with vertical gradient ----
grad = Image.new("RGBA", (w, w))
gd = ImageDraw.Draw(grad)
top = (9, 19, 36)
bottom = (20, 54, 96)
for y in range(w):
    c = lerp(top, bottom, y / (w - 1))
    gd.line([(0, y), (w, y)], fill=(c[0], c[1], c[2], 255))

bg = Image.new("RGBA", (w, w), (0, 0, 0, 0))
bg.paste(grad, (0, 0), rounded_mask(w, 230 * S))

d = ImageDraw.Draw(bg)

# subtle inner highlight
d.rounded_rectangle(
    [7 * S, 7 * S, w - 7 * S, w - 7 * S],
    radius=224 * S,
    outline=(255, 255, 255, 28),
    width=2 * S,
)

# ---- screenshot selection corner brackets ----
inset = 176 * S
length = 168 * S
thick = 36 * S
color = (245, 249, 255, 255)

for x, y, sx, sy in [
    (inset, inset, 1, 1),
    (w - inset, inset, -1, 1),
    (inset, w - inset, 1, -1),
    (w - inset, w - inset, -1, -1),
]:
    end_x = x + sx * length
    end_y = y + sy * length
    d.line([(x, end_y), (x, y), (end_x, y)], fill=color, width=thick, joint="curve")
    # rounded caps at the two free ends
    for cx, cy in [(x, end_y), (end_x, y)]:
        d.ellipse([cx - thick // 2, cy - thick // 2,
                   cx + thick // 2, cy + thick // 2], fill=color)

# ---- terminal prompt >_ (slightly left of center) ----
font = None
for path in [
    r"C:\Windows\Fonts\CascadiaCode.ttf",
    r"C:\Windows\Fonts\CascadiaMono.ttf",
    r"C:\Windows\Fonts\consolab.ttf",
    r"C:\Windows\Fonts\consola.ttf",
]:
    try:
        font = ImageFont.truetype(path, 258 * S)
        break
    except Exception:
        pass

if font is None:
    font = ImageFont.load_default()

text = ">_"
bbox = d.textbbox((0, 0), text, font=font)
tw = bbox[2] - bbox[0]
th = bbox[3] - bbox[1]
tx = 498 * S - tw / 2 - bbox[0]
ty = 500 * S - th / 2 - bbox[1] - 8 * S

# soft glow behind the prompt
glow = Image.new("RGBA", (w, w), (0, 0, 0, 0))
gdr = ImageDraw.Draw(glow)
gdr.text((tx, ty), text, font=font, fill=(50, 200, 255, 90))
glow = glow.filter(ImageFilter.GaussianBlur(12 * S))
bg.alpha_composite(glow)

d = ImageDraw.Draw(bg)
d.text((tx, ty), text, font=font, fill=(92, 224, 255, 255))

# ---- small file/path badge, lower right (clear of the prompt) ----
bx, by = 690 * S, 662 * S
bw, bh = 108 * S, 134 * S
badge = Image.new("RGBA", (bw, bh), (0, 0, 0, 0))
bd = ImageDraw.Draw(badge)
bd.rounded_rectangle([0, 0, bw - 1, bh - 1], radius=18 * S, fill=(34, 211, 238, 255))
# folded corner
fold = 34 * S
bd.polygon([(bw - fold, 0), (bw - 1, 0), (bw - 1, fold)], fill=(8, 47, 73, 255))
# file lines
for i, yy in enumerate([46, 72, 98]):
    line_w = bw - 30 * S if i < 2 else bw - 52 * S
    bd.rounded_rectangle([15 * S, yy * S, 15 * S + line_w, yy * S + 8 * S],
                         radius=4 * S, fill=(8, 47, 73, 215))
# short path arrow, inside the badge's lower-right
bd.line([(bw * 0.58, bh * 0.78), (bw * 0.92, bh * 0.92)],
        fill=(255, 255, 255, 255), width=9 * S)
bd.polygon([(bw * 0.92, bh * 0.92),
            (bw * 0.92 - 20 * S, bh * 0.92),
            (bw * 0.92, bh * 0.92 - 20 * S)], fill=(255, 255, 255, 255))
bg.alpha_composite(badge, (bx, by))

# ---- downscale ----
icon = bg.resize((W, W), Image.LANCZOS)
icon.save(ASSETS / "lucky-icon.png")
print("saved assets/lucky-icon.png")
