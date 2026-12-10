"""
Snake3310 asset generator.

Draws every sprite, icon and sound effect the game uses from one palette,
so the whole game shares a single "Neon Night" look. Re-run after changing
the palette or shapes:

    python Tools/generate_assets.py

Output goes to Assets/Art and Assets/Audio. Unity imports them with the
settings in Assets/Editor/ArtImportSettings.cs.
"""

import math
import os
import struct
import wave

import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
ART = os.path.join(ROOT, "Assets", "Art")
AUDIO = os.path.join(ROOT, "Assets", "Audio")

SS = 4  # supersampling factor for smooth edges

# ---------------------------------------------------------------- palette
WHITE = (255, 255, 255)
INK = (16, 20, 38)
MINT = (75, 227, 172)
YELLOW = (255, 209, 102)
GOLD = (255, 190, 60)
CORAL = (255, 99, 99)
PINK = (255, 107, 154)
CYAN = (76, 201, 240)
PURPLE = (155, 93, 229)
ORANGE = (255, 159, 67)
LEAF = (88, 204, 96)
BROWN = (120, 72, 40)

FONT_PATHS = [
    "C:/Windows/Fonts/arialbd.ttf",
    "/System/Library/Fonts/Supplemental/Arial Bold.ttf",
    "/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf",
]


def font(size):
    for p in FONT_PATHS:
        if os.path.exists(p):
            return ImageFont.truetype(p, size)
    return ImageFont.load_default()


# ---------------------------------------------------------------- helpers

class Canvas:
    """A supersampled RGBA canvas. Coordinates are in final pixels."""

    def __init__(self, w, h=None):
        h = h or w
        self.w, self.h = w, h
        self.img = Image.new("RGBA", (w * SS, h * SS), (0, 0, 0, 0))
        self.d = ImageDraw.Draw(self.img)

    @staticmethod
    def s(v):
        return v * SS

    def box(self, x0, y0, x1, y1):
        return [x0 * SS, y0 * SS, x1 * SS, y1 * SS]

    def circle(self, cx, cy, r, fill):
        self.d.ellipse(self.box(cx - r, cy - r, cx + r, cy + r), fill=fill)

    def ring(self, cx, cy, r, width, fill):
        self.d.ellipse(self.box(cx - r, cy - r, cx + r, cy + r), outline=fill, width=int(width * SS))

    def rrect(self, x0, y0, x1, y1, r, fill):
        self.d.rounded_rectangle(self.box(x0, y0, x1, y1), radius=r * SS, fill=fill)

    def poly(self, pts, fill):
        self.d.polygon([(x * SS, y * SS) for x, y in pts], fill=fill)

    def line(self, pts, width, fill, round_caps=True):
        p = [(x * SS, y * SS) for x, y in pts]
        self.d.line(p, fill=fill, width=int(width * SS), joint="curve")
        if round_caps:
            for x, y in (pts[0], pts[-1]):
                self.circle(x, y, width / 2, fill)

    def arc(self, cx, cy, r, a0, a1, width, fill):
        self.d.arc(self.box(cx - r, cy - r, cx + r, cy + r), a0, a1, fill=fill, width=int(width * SS))

    def text(self, cx, cy, txt, size, fill):
        f = font(size * SS)
        self.d.text((cx * SS, cy * SS), txt, font=f, fill=fill, anchor="mm")

    def paste(self, other, x=0, y=0):
        self.img.alpha_composite(other.img, (x * SS, y * SS))

    def final(self):
        return self.img.resize((self.w, self.h), Image.LANCZOS)

    def save(self, rel):
        path = os.path.join(ART, rel)
        os.makedirs(os.path.dirname(path), exist_ok=True)
        self.final().save(path)
        print("  ", rel)


def save_img(img, rel):
    path = os.path.join(ART, rel)
    os.makedirs(os.path.dirname(path), exist_ok=True)
    img.save(path)
    print("  ", rel)


def shade(img, light=(0.35, 0.3), strength=0.45, rim=0.35):
    """Fake 3D lighting on an RGBA shape: brighter toward `light`
    (in 0..1 coords), darker toward the rim of the alpha mask."""
    a = np.asarray(img).astype(np.float32) / 255.0
    h, w = a.shape[:2]
    alpha = a[..., 3]
    ys, xs = np.mgrid[0:h, 0:w]
    lx, ly = light[0] * w, light[1] * h
    d = np.sqrt((xs - lx) ** 2 + (ys - ly) ** 2) / (0.9 * max(w, h))
    light_term = 1.0 + strength * (0.5 - np.clip(d, 0, 1))

    # rim darkening from a blurred alpha
    blurred = np.asarray(Image.fromarray((alpha * 255).astype(np.uint8))
                         .filter(ImageFilter.GaussianBlur(w * 0.05))).astype(np.float32) / 255.0
    rim_term = 1.0 - rim * (1.0 - blurred)

    rgb = a[..., :3] * (light_term * rim_term)[..., None]
    out = np.dstack([np.clip(rgb, 0, 1), alpha])
    return Image.fromarray((out * 255).astype(np.uint8))


def highlight(c, cx, cy, rx, ry, alpha=150):
    layer = Image.new("RGBA", c.img.size, (0, 0, 0, 0))
    d = ImageDraw.Draw(layer)
    d.ellipse(c.box(cx - rx, cy - ry, cx + rx, cy + ry), fill=(255, 255, 255, alpha))
    layer = layer.filter(ImageFilter.GaussianBlur(SS * 2))
    c.img.alpha_composite(layer)


def lighten(col, t):
    return tuple(int(v + (255 - v) * t) for v in col[:3])


def darken(col, t):
    return tuple(int(v * (1 - t)) for v in col[:3])


# ---------------------------------------------------------------- board / ui shapes

def rounded_rect_sprite(size, radius, rel):
    c = Canvas(size)
    c.rrect(0, 0, size, size, radius, WHITE)
    c.save(rel)


def shadow_sprite(size, radius, blur, rel):
    pad = blur * 2
    img = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    d.rounded_rectangle([pad, pad, size - pad, size - pad], radius=radius, fill=(0, 0, 0, 255))
    img = img.filter(ImageFilter.GaussianBlur(blur))
    save_img(img, rel)


def circle_sprite(size, rel):
    c = Canvas(size)
    c.circle(size / 2, size / 2, size / 2, WHITE)
    c.save(rel)


def glow_sprite(size, rel):
    ys, xs = np.mgrid[0:size, 0:size]
    r = np.sqrt((xs - size / 2 + 0.5) ** 2 + (ys - size / 2 + 0.5) ** 2) / (size / 2)
    a = np.clip(1 - r, 0, 1) ** 2.2
    img = np.zeros((size, size, 4), np.uint8)
    img[..., :3] = 255
    img[..., 3] = (a * 255).astype(np.uint8)
    save_img(Image.fromarray(img), rel)


def ring_sprite(size, width, rel):
    c = Canvas(size)
    c.ring(size / 2, size / 2, size / 2 - width / 2 - 1, width, WHITE)
    c.save(rel)


# ---------------------------------------------------------------- snake

def snake_head():
    S = 128
    c = Canvas(S)
    # Rounded, slightly pointed toward +x (sprite faces right).
    c.rrect(10, 14, 112, 114, 46, WHITE)
    c.circle(84, 64, 40, WHITE)
    img = shade(c.final(), light=(0.45, 0.25), strength=0.25, rim=0.3)
    # Nostrils
    c2 = Canvas(S)
    c2.img = img.resize((S * SS, S * SS), Image.LANCZOS)
    c2.d = ImageDraw.Draw(c2.img)
    c2.circle(112, 56, 3, (0, 0, 0, 70))
    c2.circle(112, 72, 3, (0, 0, 0, 70))
    c2.save("Snake/snake_head.png")


def snake_eyes():
    S = 128
    c = Canvas(S)
    for cy in (40, 88):
        c.circle(76, cy, 17, WHITE)
        c.circle(82, cy, 10, INK)
        c.circle(86, cy - 4, 4, WHITE)
    c.save("Snake/snake_eyes.png")


def snake_eyes_dead():
    S = 128
    c = Canvas(S)
    for cy in (40, 88):
        c.circle(76, cy, 17, WHITE)
        c.line([(68, cy - 8), (84, cy + 8)], 5, INK)
        c.line([(68, cy + 8), (84, cy - 8)], 5, INK)
    c.save("Snake/snake_eyes_dead.png")


def body_texture(pattern):
    """Grayscale texture for the LineRenderer body. u (x) runs along the
    snake, v (y) across it. Brightness multiplies the skin colour."""
    W, H = 128, 64
    ys, xs = np.mgrid[0:H, 0:W].astype(np.float32)
    v = (ys + 0.5) / H  # 0..1 across
    # Tube shading: darker at the edges, a soft highlight above centre.
    tube = 0.72 + 0.28 * np.sin(np.pi * v) ** 0.6
    hl = np.exp(-((v - 0.32) ** 2) / 0.006) * 0.12
    val = tube + hl

    if pattern == "stripes":
        band = (np.mod(xs, 64) < 22)
        val = np.where(band, val * 0.72, val)
    elif pattern == "dots":
        cx = np.mod(xs, 64) - 32
        cy = ys - H / 2
        dot = np.sqrt(cx ** 2 + cy ** 2) < 13
        val = np.where(dot, val * 0.7, val)
    elif pattern == "scales":
        u = np.mod(xs, 32)
        w = np.mod(ys + np.where(np.mod(xs, 64) < 32, 0, 16), 32)
        r = np.sqrt((u - 16) ** 2 + (w - 32) ** 2)
        edge = (np.abs(r - 18) < 2.2)
        val = np.where(edge, val * 0.8, val)

    val = np.clip(val, 0, 1)
    img = np.zeros((H, W, 4), np.uint8)
    img[..., 0] = img[..., 1] = img[..., 2] = (val * 255).astype(np.uint8)
    img[..., 3] = 255
    save_img(Image.fromarray(img), f"Snake/body_{pattern}.png")


# ---------------------------------------------------------------- food

def apple(color, rel, sparkle=False):
    S = 128
    c = Canvas(S)
    # Two overlapping lobes make the classic apple silhouette.
    c.circle(50, 72, 38, color)
    c.circle(78, 72, 38, color)
    c.circle(64, 82, 36, color)
    body = shade(c.final(), light=(0.32, 0.35), strength=0.55, rim=0.45)

    c = Canvas(S)
    c.img = body.resize((S * SS, S * SS), Image.LANCZOS)
    c.d = ImageDraw.Draw(c.img)
    # notch shadow
    c.circle(64, 38, 8, darken(color, 0.35) + (255,))
    # stem + leaf
    c.line([(64, 40), (68, 18)], 7, BROWN)
    leaf = [(70, 26), (86, 12), (104, 14), (92, 30), (74, 32)]
    c.poly(leaf, LEAF)
    c.line([(72, 30), (96, 18)], 2, darken(LEAF, 0.3))
    highlight(c, 46, 60, 9, 14, 170)
    if sparkle:
        star(c, 104, 92, 12, WHITE)
        star(c, 24, 44, 8, WHITE)
        star(c, 98, 52, 6, WHITE)
    c.save(rel)


def star(c, cx, cy, r, fill, points=4, inner=0.28):
    pts = []
    for i in range(points * 2):
        ang = math.pi / points * i - math.pi / 2
        rr = r if i % 2 == 0 else r * inner
        pts.append((cx + math.cos(ang) * rr, cy + math.sin(ang) * rr))
    c.poly(pts, fill)


def berries():
    S = 128
    c = Canvas(S)
    col = PURPLE
    spots = [(46, 58, 24), (82, 58, 24), (64, 88, 26), (36, 90, 18), (92, 90, 18)]
    for x, y, r in spots:
        c.circle(x, y, r, col)
    body = shade(c.final(), light=(0.35, 0.3), strength=0.5, rim=0.5)
    c = Canvas(S)
    c.img = body.resize((S * SS, S * SS), Image.LANCZOS)
    c.d = ImageDraw.Draw(c.img)
    # per-berry highlights + separation
    for x, y, r in spots:
        c.ring(x, y, r - 1, 2, darken(col, 0.35) + (160,))
        highlight(c, x - r * 0.35, y - r * 0.4, r * 0.25, r * 0.3, 150)
    c.poly([(60, 36), (48, 16), (66, 24), (80, 12), (74, 34)], LEAF)
    c.save("Food/food_berries.png")


def cherry():
    S = 128
    c = Canvas(S)
    c.line([(40, 84), (62, 22), (92, 86)], 5, darken(LEAF, 0.2), round_caps=False)
    c.poly([(62, 24), (84, 10), (100, 18), (80, 30)], LEAF)
    for x in (40, 90):
        c.circle(x, 88, 24, CORAL)
    body = shade(c.final(), light=(0.3, 0.55), strength=0.5, rim=0.4)
    c = Canvas(S)
    c.img = body.resize((S * SS, S * SS), Image.LANCZOS)
    c.d = ImageDraw.Draw(c.img)
    for x in (40, 90):
        highlight(c, x - 8, 80, 5, 7, 170)
    c.save("Food/food_cherry.png")


# ---------------------------------------------------------------- power-up badges

def badge(color, draw_icon, rel):
    S = 128
    c = Canvas(S)
    c.circle(64, 64, 60, darken(color, 0.25))
    c.circle(64, 64, 54, color)
    body = shade(c.final(), light=(0.35, 0.28), strength=0.45, rim=0.2)
    c = Canvas(S)
    c.img = body.resize((S * SS, S * SS), Image.LANCZOS)
    c.d = ImageDraw.Draw(c.img)
    draw_icon(c, 64, 64, 1.0, WHITE)
    c.ring(64, 64, 57, 3, (255, 255, 255, 120))
    c.save(rel)


# Icon drawers: (canvas, cx, cy, scale, colour); designed in a 128 box.

def ic_ghost(c, cx, cy, k, col):
    w, top, bot = 30 * k, cy - 34 * k, cy + 32 * k
    c.circle(cx, top + w, w, col)
    c.poly([(cx - w, top + w), (cx + w, top + w), (cx + w, bot),
            (cx + w * 0.5, bot - 10 * k), (cx, bot), (cx - w * 0.5, bot - 10 * k), (cx - w, bot)], col)
    ink = darken(INK, 0) + (255,)
    c.circle(cx - 11 * k, cy - 6 * k, 6 * k, ink)
    c.circle(cx + 11 * k, cy - 6 * k, 6 * k, ink)


def ic_clock(c, cx, cy, k, col):
    c.ring(cx, cy, 30 * k, 8 * k, col)
    c.line([(cx, cy), (cx, cy - 18 * k)], 7 * k, col)
    c.line([(cx, cy), (cx + 14 * k, cy + 6 * k)], 7 * k, col)
    c.circle(cx, cy - 40 * k, 6 * k, col)


def ic_magnet(c, cx, cy, k, col):
    r, wd = 24 * k, 14 * k
    c.arc(cx, cy + 2 * k, r, 0, 180, wd, col)
    for sx in (-1, 1):
        x = cx + sx * r - (wd / 2 if sx > 0 else -wd / 2)
        c.d.rectangle(c.box(x - wd / 2, cy - 28 * k, x + wd / 2, cy + 3 * k), fill=col)
        c.d.rectangle(c.box(x - wd / 2, cy - 34 * k, x + wd / 2, cy - 22 * k), fill=darken(INK, 0))
        c.d.rectangle(c.box(x - wd / 2 + 2 * k, cy - 32 * k, x + wd / 2 - 2 * k, cy - 24 * k), fill=(220, 230, 255))


def ic_x2(c, cx, cy, k, col):
    c.text(cx, cy + 2 * k, "x2", int(54 * k), col)


def ic_play(c, cx, cy, k, col):
    c.d.polygon([((cx - 18 * k) * SS, (cy - 30 * k) * SS), ((cx + 30 * k) * SS, cy * SS),
                 ((cx - 18 * k) * SS, (cy + 30 * k) * SS)], fill=col)
    # soften corners
    for x, y in ((cx - 18 * k, cy - 30 * k), (cx + 30 * k, cy), (cx - 18 * k, cy + 30 * k)):
        pass


def ic_pause(c, cx, cy, k, col):
    c.rrect(cx - 26 * k, cy - 30 * k, cx - 8 * k, cy + 30 * k, 5 * k, col)
    c.rrect(cx + 8 * k, cy - 30 * k, cx + 26 * k, cy + 30 * k, 5 * k, col)


def ic_home(c, cx, cy, k, col):
    c.poly([(cx, cy - 34 * k), (cx + 36 * k, cy - 2 * k), (cx - 36 * k, cy - 2 * k)], col)
    c.rrect(cx - 26 * k, cy - 8 * k, cx + 26 * k, cy + 32 * k, 4 * k, col)
    c.rrect(cx - 8 * k, cy + 8 * k, cx + 8 * k, cy + 33 * k, 3 * k, (0, 0, 0, 0))
    c.d.rectangle(c.box(cx - 8 * k, cy + 8 * k, cx + 8 * k, cy + 33 * k), fill=(0, 0, 0, 0))


def ic_restart(c, cx, cy, k, col):
    c.arc(cx, cy, 28 * k, 60, 360, 10 * k, col)
    ax, ay = cx + 28 * k, cy - 2 * k
    c.poly([(ax - 15 * k, ay - 4 * k), (ax + 15 * k, ay - 4 * k), (ax, ay + 14 * k)], col)


def ic_gear(c, cx, cy, k, col):
    for i in range(8):
        ang = i * math.pi / 4
        x, y = cx + math.cos(ang) * 30 * k, cy + math.sin(ang) * 30 * k
        c.circle(x, y, 9 * k, col)
    c.circle(cx, cy, 30 * k, col)
    c.d.ellipse(c.box(cx - 12 * k, cy - 12 * k, cx + 12 * k, cy + 12 * k), fill=(0, 0, 0, 0))


def ic_speaker(c, cx, cy, k, col):
    c.rrect(cx - 34 * k, cy - 12 * k, cx - 18 * k, cy + 12 * k, 3 * k, col)
    c.poly([(cx - 22 * k, cy - 12 * k), (cx + 2 * k, cy - 30 * k), (cx + 2 * k, cy + 30 * k), (cx - 22 * k, cy + 12 * k)], col)


def ic_sound_on(c, cx, cy, k, col):
    ic_speaker(c, cx - 6 * k, cy, k, col)
    c.arc(cx + 2 * k, cy, 16 * k, -45, 45, 6 * k, col)
    c.arc(cx + 2 * k, cy, 30 * k, -45, 45, 6 * k, col)


def ic_sound_off(c, cx, cy, k, col):
    ic_speaker(c, cx - 8 * k, cy, k, col)
    c.line([(cx + 12 * k, cy - 14 * k), (cx + 36 * k, cy + 14 * k)], 7 * k, col)
    c.line([(cx + 12 * k, cy + 14 * k), (cx + 36 * k, cy - 14 * k)], 7 * k, col)


def ic_music(c, cx, cy, k, col):
    c.circle(cx - 18 * k, cy + 22 * k, 12 * k, col)
    c.circle(cx + 20 * k, cy + 14 * k, 12 * k, col)
    c.d.rectangle(c.box(cx - 10 * k, cy - 30 * k, cx - 3 * k, cy + 22 * k), fill=col)
    c.d.rectangle(c.box(cx + 28 * k, cy - 38 * k, cx + 35 * k, cy + 14 * k), fill=col)
    c.poly([(cx - 10 * k, cy - 30 * k), (cx + 35 * k, cy - 38 * k), (cx + 35 * k, cy - 26 * k), (cx - 10 * k, cy - 18 * k)], col)


def ic_vibrate(c, cx, cy, k, col):
    c.rrect(cx - 15 * k, cy - 30 * k, cx + 15 * k, cy + 30 * k, 6 * k, col)
    c.rrect(cx - 9 * k, cy - 22 * k, cx + 9 * k, cy + 18 * k, 2 * k, (0, 0, 0, 0))
    c.d.rounded_rectangle(c.box(cx - 9 * k, cy - 22 * k, cx + 9 * k, cy + 18 * k), radius=2 * k * SS, fill=(0, 0, 0, 0))
    for sx in (-1, 1):
        x = cx + sx * 26 * k
        c.line([(x, cy - 14 * k), (x + sx * 6 * k, cy - 7 * k), (x, cy), (x + sx * 6 * k, cy + 7 * k), (x, cy + 14 * k)], 4 * k, col)


def ic_back(c, cx, cy, k, col):
    c.line([(cx + 28 * k, cy), (cx - 22 * k, cy)], 10 * k, col)
    c.line([(cx - 2 * k, cy - 22 * k), (cx - 24 * k, cy), (cx - 2 * k, cy + 22 * k)], 10 * k, col)


def ic_close(c, cx, cy, k, col):
    c.line([(cx - 22 * k, cy - 22 * k), (cx + 22 * k, cy + 22 * k)], 10 * k, col)
    c.line([(cx - 22 * k, cy + 22 * k), (cx + 22 * k, cy - 22 * k)], 10 * k, col)


def ic_arrow(c, cx, cy, k, col):  # points up
    c.poly([(cx, cy - 30 * k), (cx + 30 * k, cy + 8 * k), (cx + 12 * k, cy + 8 * k),
            (cx + 12 * k, cy + 30 * k), (cx - 12 * k, cy + 30 * k), (cx - 12 * k, cy + 8 * k), (cx - 30 * k, cy + 8 * k)], col)


def ic_chevron(c, cx, cy, k, col):  # points right
    c.line([(cx - 10 * k, cy - 24 * k), (cx + 14 * k, cy), (cx - 10 * k, cy + 24 * k)], 11 * k, col)


def ic_trophy(c, cx, cy, k, col):
    c.d.chord(c.box(cx - 24 * k, cy - 50 * k, cx + 24 * k, cy + 10 * k), 0, 180, fill=col)
    c.d.rectangle(c.box(cx - 24 * k, cy - 32 * k, cx + 24 * k, cy - 20 * k), fill=col)
    c.arc(cx - 24 * k, cy - 18 * k, 10 * k, 90, 270, 5 * k, col)
    c.arc(cx + 24 * k, cy - 18 * k, 10 * k, -90, 90, 5 * k, col)
    c.d.rectangle(c.box(cx - 5 * k, cy + 8 * k, cx + 5 * k, cy + 20 * k), fill=col)
    c.rrect(cx - 20 * k, cy + 20 * k, cx + 20 * k, cy + 30 * k, 3 * k, col)


def ic_lock(c, cx, cy, k, col):
    c.ring(cx, cy - 12 * k, 19 * k, 9 * k, col)
    c.rrect(cx - 27 * k, cy - 4 * k, cx + 27 * k, cy + 32 * k, 7 * k, col)
    c.circle(cx, cy + 11 * k, 6 * k, (0, 0, 0, 0))


def ic_check(c, cx, cy, k, col):
    c.line([(cx - 26 * k, cy + 2 * k), (cx - 6 * k, cy + 22 * k), (cx + 28 * k, cy - 20 * k)], 11 * k, col)


def ic_help(c, cx, cy, k, col):
    c.text(cx, cy, "?", int(80 * k), col)


def ic_palette(c, cx, cy, k, col):  # skins: a paint palette
    c.d.ellipse(c.box(cx - 36 * k, cy - 30 * k, cx + 36 * k, cy + 30 * k), fill=col)
    hole = (0, 0, 0, 0)
    c.d.ellipse(c.box(cx + 4 * k, cy + 6 * k, cx + 22 * k, cy + 24 * k), fill=hole)
    for x, y in ((-18, -10), (0, -18), (18, -10), (-20, 10)):
        c.d.ellipse(c.box(cx + (x - 7) * k, cy + (y - 7) * k, cx + (x + 7) * k, cy + (y + 7) * k), fill=hole)


def ic_power(c, cx, cy, k, col):
    c.arc(cx, cy + 3 * k, 27 * k, -60, 240, 9 * k, col)
    c.line([(cx, cy - 32 * k), (cx, cy - 2 * k)], 9 * k, col)


def ic_star(c, cx, cy, k, col):
    star(c, cx, cy + 2 * k, 34 * k, col, points=5, inner=0.48)


def ic_gift(c, cx, cy, k, col):  # daily reward: a wrapped present
    hole = (0, 0, 0, 0)
    c.rrect(cx - 30 * k, cy - 8 * k, cx + 30 * k, cy + 32 * k, 5 * k, col)   # box
    c.rrect(cx - 35 * k, cy - 22 * k, cx + 35 * k, cy - 6 * k, 4 * k, col)   # lid
    c.d.rectangle(c.box(cx - 35 * k, cy - 8 * k, cx + 35 * k, cy - 3 * k), fill=hole)  # gap under lid
    c.d.rectangle(c.box(cx - 4 * k, cy - 22 * k, cx + 4 * k, cy + 32 * k), fill=hole)  # ribbon gap
    for sx in (-1, 1):  # bow loops
        c.d.ellipse(c.box(cx + sx * 6 * k - 13 * k, cy - 40 * k, cx + sx * 6 * k + 13 * k, cy - 24 * k),
                    outline=col, width=int(6 * k * SS))


def ic_swipe(c, cx, cy, k, col):  # hand-free swipe hint: arrows left/right
    c.line([(cx - 30 * k, cy), (cx + 30 * k, cy)], 8 * k, col)
    c.line([(cx - 14 * k, cy - 16 * k), (cx - 32 * k, cy), (cx - 14 * k, cy + 16 * k)], 8 * k, col)
    c.line([(cx + 14 * k, cy - 16 * k), (cx + 32 * k, cy), (cx + 14 * k, cy + 16 * k)], 8 * k, col)


def ic_dpad(c, cx, cy, k, col):
    c.rrect(cx - 11 * k, cy - 34 * k, cx + 11 * k, cy + 34 * k, 4 * k, col)
    c.rrect(cx - 34 * k, cy - 11 * k, cx + 34 * k, cy + 11 * k, 4 * k, col)


def ic_maze(c, cx, cy, k, col):  # levels: a little maze
    w = 8 * k
    c.rrect(cx - 36 * k, cy - 36 * k, cx + 36 * k, cy + 36 * k, 9 * k, col)
    c.rrect(cx - 36 * k + w, cy - 36 * k + w, cx + 36 * k - w, cy + 36 * k - w, 4 * k, (0, 0, 0, 0))
    c.d.rectangle(c.box(cx - 36 * k, cy - 10 * k, cx - 36 * k + w, cy + 10 * k), fill=(0, 0, 0, 0))  # way in
    c.line([(cx - 14 * k, cy - 26 * k), (cx - 14 * k, cy + 10 * k)], w, col, round_caps=False)
    c.line([(cx - 14 * k, cy + 10 * k), (cx + 10 * k, cy + 10 * k)], w, col, round_caps=False)
    c.line([(cx + 12 * k, cy - 28 * k), (cx + 12 * k, cy - 8 * k)], w, col, round_caps=False)
    c.line([(cx - 4 * k, cy + 28 * k), (cx - 4 * k, cy + 18 * k)], w, col, round_caps=False)


def ic_board(c, cx, cy, k, col):  # board themes: a checkerboard tile
    c.rrect(cx - 34 * k, cy - 34 * k, cx + 34 * k, cy + 34 * k, 10 * k, col)
    hole = (0, 0, 0, 0)
    q = 34 * k / 2
    for ix in range(4):
        for iy in range(4):
            if (ix + iy) % 2 == 1:
                x0, y0 = cx - 34 * k + ix * q, cy - 34 * k + iy * q
                c.d.rectangle(c.box(x0, y0, x0 + q, y0 + q), fill=hole)


def wall_block(rel, size=64):
    """A bevelled block for maze walls; white, tinted by the board theme."""
    c = Canvas(size)
    k = size / 64
    c.rrect(2 * k, 3 * k, 62 * k, 63 * k, 12 * k, (0, 0, 0, 90))          # drop shadow
    c.rrect(2 * k, 1 * k, 62 * k, 61 * k, 12 * k, (190, 190, 190, 255))   # side
    c.rrect(2 * k, 1 * k, 62 * k, 55 * k, 12 * k, WHITE)                  # top face
    c.rrect(9 * k, 7 * k, 55 * k, 16 * k, 5 * k, (255, 255, 255, 255))
    body = c.final()
    # A soft inner highlight band near the top.
    hi = Canvas(size)
    hi.rrect(10 * k, 6 * k, 54 * k, 14 * k, 4 * k, (255, 255, 255, 120))
    body.alpha_composite(hi.final())
    save_img(body, rel)


def icon(draw, rel, size=128):
    c = Canvas(size)
    k = size / 128
    draw(c, size / 2, size / 2, k, WHITE)
    c.save(rel)


def coin(rel, size=128):
    c = Canvas(size)
    k = size / 128
    c.circle(64 * k, 64 * k, 58 * k, darken(GOLD, 0.25))
    c.circle(64 * k, 60 * k, 56 * k, GOLD)
    body = shade(c.final(), light=(0.35, 0.3), strength=0.4, rim=0.15)
    c = Canvas(size)
    c.img = body.resize((size * SS, size * SS), Image.LANCZOS)
    c.d = ImageDraw.Draw(c.img)
    c.ring(64 * k, 60 * k, 42 * k, 5 * k, lighten(GOLD, 0.35))
    star(c, 64 * k, 61 * k, 24 * k, lighten(GOLD, 0.6), points=5, inner=0.48)
    c.save(rel)


# ---------------------------------------------------------------- logo

def logo():
    W, H = 1024, 360
    c = Canvas(W, H)
    # Wavy snake under the word
    pts = [(80 + i * 8.2, 290 + math.sin(i * 0.11) * 26) for i in range(110)]
    for i in range(len(pts) - 1):
        t = i / (len(pts) - 1)
        col = tuple(int(MINT[j] + (CYAN[j] - MINT[j]) * t) for j in range(3))
        c.line([pts[i], pts[i + 1]], 34 - 14 * t, col)
    hx, hy = pts[0]
    c.circle(hx - 6, hy, 26, MINT)
    c.circle(hx - 14, hy - 10, 8, WHITE)
    c.circle(hx - 16, hy - 10, 4, INK)
    c.circle(hx - 14, hy + 10, 8, WHITE)
    c.circle(hx - 16, hy + 10, 4, INK)
    # Wordmark "NOODLE NIGHT" with a drop shadow, "SNAKE GAME" tagline under it
    c.text(W / 2 + 5, 96, "NOODLE NIGHT", 118, (0, 0, 0, 120))
    c.text(W / 2, 90, "NOODLE NIGHT", 118, WHITE)
    c.text(W / 2 + 3, 196, "SNAKE  GAME", 64, (0, 0, 0, 110))
    c.text(W / 2, 193, "SNAKE  GAME", 64, MINT)
    c.save("UI/logo.png")


# ---------------------------------------------------------------- audio

RATE = 44100


def write_wav(rel, samples):
    path = os.path.join(AUDIO, rel)
    os.makedirs(os.path.dirname(path), exist_ok=True)
    samples = np.clip(samples, -1, 1)
    data = (samples * 32767).astype("<i2").tobytes()
    with wave.open(path, "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(RATE)
        w.writeframes(data)
    print("  ", rel)


def env(n, attack=0.005, release=0.6):
    t = np.linspace(0, 1, n, endpoint=False)
    a = np.clip(t / max(attack, 1e-4), 0, 1)
    r = np.clip((1 - t) / max(release, 1e-4), 0, 1)
    return a * r


def osc(freq, dur, kind="square", duty=0.5):
    n = int(RATE * dur)
    if np.isscalar(freq):
        freq = np.full(n, float(freq))
    phase = np.cumsum(freq / RATE)
    frac = np.mod(phase, 1.0)
    if kind == "square":
        return np.where(frac < duty, 1.0, -1.0)
    if kind == "tri":
        return 4 * np.abs(frac - 0.5) - 1
    if kind == "saw":
        return 2 * frac - 1
    return np.sin(2 * np.pi * phase)


def tone(freq, dur, kind="square", vol=0.3, release=0.7, attack=0.004):
    s = osc(freq, dur, kind)
    return s * env(len(s), attack / dur, release) * vol


def seq(*parts):
    return np.concatenate(parts)


def sweep(f0, f1, dur, kind="square", vol=0.3, release=0.6):
    n = int(RATE * dur)
    f = np.geomspace(f0, f1, n)
    return osc(f, dur, kind) * env(n, 0.01, release) * vol


def note(n):  # MIDI to Hz
    return 440.0 * 2 ** ((n - 69) / 12)


def make_audio():
    write_wav("sfx_eat.wav", sweep(520, 980, 0.09, "square", 0.22, 0.8))
    write_wav("sfx_bonus.wav", seq(*[tone(note(n), 0.06, "square", 0.2, 0.9) for n in (72, 76, 79, 84)],
                                  tone(note(88), 0.16, "square", 0.2, 0.95)))
    pu = sweep(260, 1300, 0.35, "square", 0.18, 0.5)
    pu *= 1 + 0.4 * np.sin(np.linspace(0, 40 * np.pi, len(pu)))
    write_wav("sfx_powerup.wav", pu * 0.7)
    write_wav("sfx_powerdown.wav", sweep(900, 300, 0.22, "tri", 0.3, 0.7))
    die = sweep(420, 60, 0.7, "saw", 0.28, 0.85)
    noise = np.random.default_rng(3).uniform(-1, 1, len(die)) * env(len(die), 0.001, 0.4) * 0.12
    write_wav("sfx_die.wav", die + noise)
    write_wav("sfx_click.wav", tone(1400, 0.035, "tri", 0.35, 0.9, 0.001))
    write_wav("sfx_tick.wav", tone(660, 0.09, "square", 0.18, 0.8))
    write_wav("sfx_go.wav", tone(990, 0.25, "square", 0.2, 0.85))
    write_wav("sfx_coin.wav", seq(tone(note(83), 0.07, "square", 0.18, 0.6), tone(note(88), 0.22, "square", 0.18, 0.9)))
    write_wav("sfx_newbest.wav", seq(*[tone(note(n), d, "square", 0.18, 0.85) for n, d in
                                      ((67, 0.1), (72, 0.1), (76, 0.1), (79, 0.14), (76, 0.08), (79, 0.3))]))
    write_wav("sfx_error.wav", seq(tone(220, 0.08, "square", 0.2, 0.5), tone(180, 0.14, "square", 0.2, 0.8)))
    make_music()


def make_music():
    """A gentle 16-bar chiptune loop (Am - F - C - G) at 112 BPM."""
    bpm = 112
    beat = 60 / bpm
    step = beat / 2  # eighth notes
    chords = [(57, 60, 64), (53, 57, 60), (48, 52, 55), (55, 59, 62)]  # Am F C G
    total_steps = 16 * 8
    n_total = int(RATE * step * total_steps)
    out = np.zeros(n_total)

    def put(start_step, samples):
        i = int(start_step * step * RATE)
        j = min(n_total, i + len(samples))
        out[i:j] += samples[: j - i]

    arp_order = [0, 1, 2, 1, 0, 2, 1, 2]
    melody = [76, None, 74, 72, None, 72, 74, 76,  77, None, 76, 74, None, 72, 74, None,
              72, None, 71, 72, 74, None, 76, None,  74, None, 72, 71, None, 67, 71, None]
    for bar in range(16):
        ch = chords[bar % 4]
        # bass: root on beats 1 and 3, fifth on the and-of-4
        put(bar * 8 + 0, tone(note(ch[0] - 12), step * 1.8, "tri", 0.32, 0.5))
        put(bar * 8 + 4, tone(note(ch[0] - 12), step * 1.6, "tri", 0.3, 0.5))
        put(bar * 8 + 7, tone(note(ch[2] - 12), step * 0.9, "tri", 0.26, 0.6))
        # arpeggio
        for i in range(8):
            n = ch[arp_order[i]] + 12
            put(bar * 8 + i, tone(note(n), step * 0.9, "square", 0.05, 0.85))
        # melody on bars 4..15
        if bar >= 4:
            for i in range(8):
                m = melody[((bar - 4) % 4) * 8 + i]
                if m is not None:
                    put(bar * 8 + i, tone(note(m), step * 1.4, "square", 0.075, 0.6))
        # soft hat
        for i in range(8):
            hat = np.random.default_rng(bar * 8 + i).uniform(-1, 1, int(RATE * 0.02))
            put(bar * 8 + i, hat * env(len(hat), 0.01, 0.9) * (0.05 if i % 2 else 0.03))

    out = np.tanh(out * 1.2) * 0.8
    write_wav("music_loop.wav", out)


# ---------------------------------------------------------------- app icon

def _icon_background(S):
    """Night board: deep blue gradient, faint checker tiles, soft centre glow."""
    ys, xs = np.mgrid[0:S, 0:S].astype(np.float32) / S
    top, bottom = np.array([34, 44, 84], np.float32), np.array(INK, np.float32)
    col = top[None, None, :] * (1 - ys[..., None]) + bottom[None, None, :] * ys[..., None]
    tiles = (np.floor(xs * 9) + np.floor(ys * 9)) % 2 == 0
    col = np.where(tiles[..., None], col * 1.10, col)
    glow = np.exp(-((xs - 0.5) ** 2 + (ys - 0.5) ** 2) / 0.09)[..., None]
    col = col + glow * np.array([30, 60, 70], np.float32) * 0.55
    img = np.zeros((S, S, 4), np.uint8)
    img[..., :3] = np.clip(col, 0, 255).astype(np.uint8)
    img[..., 3] = 255
    return Image.fromarray(img)


def _icon_foreground(S):
    """The snake and an apple, kept inside the adaptive-icon safe zone
    (the middle 66 of 108 dp). Coordinates below are in dp (0..108)."""
    k = S / 108.0
    c = Canvas(S)

    # Body path: a cubic Bezier S-curve from the tail (lower left) to the
    # head (centre right), ending pointed toward the apple (upper right).
    p0, p1, p2, p3 = (24, 72), (54, 84), (28, 40), (57, 45)

    def path(t):
        u = 1 - t
        x = u ** 3 * p0[0] + 3 * u * u * t * p1[0] + 3 * u * t * t * p2[0] + t ** 3 * p3[0]
        y = u ** 3 * p0[1] + 3 * u * u * t * p1[1] + 3 * u * t * t * p2[1] + t ** 3 * p3[1]
        return x, y

    n = 300
    pts = [path(i / (n - 1)) for i in range(n)]
    radius = [(4.2 + 3.0 * (i / (n - 1))) for i in range(n)]  # tail thinner than the neck
    outline = darken(CYAN, 0.55) + (255,)
    for (x, y), r in zip(pts, radius):
        c.circle(x * k, y * k, (r + 1.3) * k, outline)
    for i, ((x, y), r) in enumerate(zip(pts, radius)):
        t = i / (n - 1)
        col = tuple(int(CYAN[j] + (MINT[j] - CYAN[j]) * t) for j in range(3)) + (255,)
        c.circle(x * k, y * k, r * k, col)

    # Head, facing along the end of the path.
    hx, hy = pts[-1]
    px, py = pts[-12]
    ang = math.atan2(hy - py, hx - px)
    fx, fy = math.cos(ang), math.sin(ang)   # forward
    sx, sy = -fy, fx                        # side
    hx, hy = hx + fx * 3, hy + fy * 3
    c.circle(hx * k, hy * k, 10.3 * k, outline)
    c.circle(hx * k, hy * k, 9.0 * k, MINT + (255,))
    body = shade(c.final(), light=(0.4, 0.25), strength=0.35, rim=0.2)

    c = Canvas(S)
    c.img = body.resize((S * SS, S * SS), Image.LANCZOS)
    c.d = ImageDraw.Draw(c.img)
    for side in (-1, 1):
        ex = hx + fx * 3.2 + sx * 4.2 * side
        ey = hy + fy * 3.2 + sy * 4.2 * side
        c.circle(ex * k, ey * k, 3.2 * k, WHITE)
        c.circle((ex + fx * 1.0) * k, (ey + fy * 1.0) * k, 1.9 * k, INK)
        c.circle((ex + fx * 1.4 - 0.5) * k, (ey + fy * 1.4 - 0.6) * k, 0.65 * k, WHITE)

    # Apple a short way ahead of the head, with a little glow.
    ax, ay = hx + fx * 17, hy + fy * 17
    glow = Canvas(S)
    for i in range(12, 0, -1):
        glow.circle(ax * k, ay * k, (6 + i * 0.9) * k, CORAL + (int(10 + 4 * (12 - i)),))
    glow_img = glow.final().filter(ImageFilter.GaussianBlur(S * 0.01))
    out = Image.alpha_composite(Image.new("RGBA", (S, S), (0, 0, 0, 0)), glow_img)
    out = Image.alpha_composite(out, c.final())

    apple_img = Image.open(os.path.join(ART, "Food", "food_apple.png")).convert("RGBA")
    size = int(15 * k)
    apple_img = apple_img.resize((size, size), Image.LANCZOS)
    out.alpha_composite(apple_img, (int(ax * k - size / 2), int(ay * k - size / 2)))
    return out


def app_icon():
    """Launcher / store icon. Full-bleed square art; Android rounds or masks it.
    AppIcon/app_icon.png        1024 legacy + round + store (512 downscale)
    AppIcon/app_icon_bg.png     432 adaptive background layer
    AppIcon/app_icon_fg.png     432 adaptive foreground layer"""
    for S, suffix in ((1024, ""),):
        bg = _icon_background(S)
        fg = _icon_foreground(S)
        save_img(Image.alpha_composite(bg, fg), f"AppIcon/app_icon{suffix}.png")
    save_img(_icon_background(432), "AppIcon/app_icon_bg.png")
    save_img(_icon_foreground(432), "AppIcon/app_icon_fg.png")


def splash_logo():
    """Splash-screen logo: the app icon as a rounded tile (transparent corners)."""
    S = 512
    icon_img = Image.open(os.path.join(ART, "AppIcon", "app_icon.png")).convert("RGBA").resize((S, S), Image.LANCZOS)
    mask = Image.new("L", (S * SS, S * SS), 0)
    ImageDraw.Draw(mask).rounded_rectangle([0, 0, S * SS - 1, S * SS - 1], radius=int(S * 0.22 * SS), fill=255)
    icon_img.putalpha(mask.resize((S, S), Image.LANCZOS))
    save_img(icon_img, "AppIcon/splash_logo.png")


def store_graphics():
    """Google Play listing art, written to Store/ (outside Assets)."""
    store = os.path.join(ROOT, "Store")
    os.makedirs(store, exist_ok=True)

    icon_img = Image.open(os.path.join(ART, "AppIcon", "app_icon.png")).convert("RGB")
    icon_img.resize((512, 512), Image.LANCZOS).save(os.path.join(store, "icon-512.png"))
    print("   Store/icon-512.png")

    # Feature graphic 1024 x 500: night board, the logo, the snake chasing an apple.
    W, H = 1024, 500
    bg = _icon_background(1024).crop((0, 262, 1024, 762))
    logo_img = Image.open(os.path.join(ART, "UI", "logo.png")).convert("RGBA")
    lw = 800
    logo_img = logo_img.resize((lw, int(logo_img.height * lw / logo_img.width)), Image.LANCZOS)
    bg.alpha_composite(logo_img, ((W - lw) // 2, (H - logo_img.height) // 2 - 20))

    apple_img = Image.open(os.path.join(ART, "Food", "food_apple.png")).convert("RGBA").resize((72, 72), Image.LANCZOS)
    bg.alpha_composite(apple_img, (58, 278))  # in front of the logo snake's head
    bg.convert("RGB").save(os.path.join(store, "feature-graphic-1024x500.png"))
    print("   Store/feature-graphic-1024x500.png")


# ---------------------------------------------------------------- main

def main():
    print("Sprites:")
    # board / generic
    rounded_rect_sprite(128, 36, "UI/ui_rounded.png")
    rounded_rect_sprite(256, 72, "UI/ui_panel.png")
    rounded_rect_sprite(128, 28, "Board/board_frame.png")
    checker = Image.new("RGBA", (2, 2), (24, 32, 59, 255))
    checker.putpixel((1, 0), (29, 38, 69, 255))
    checker.putpixel((0, 1), (29, 38, 69, 255))
    save_img(checker, "Board/board_checker.png")
    wall_block("Board/board_wall.png")
    shadow_sprite(256, 72, 20, "UI/ui_shadow.png")
    circle_sprite(256, "UI/ui_circle.png")
    circle_sprite(64, "FX/fx_dot.png")
    glow_sprite(128, "FX/fx_glow.png")
    ring_sprite(128, 10, "FX/fx_ring.png")
    star_c = Canvas(64)
    star(star_c, 32, 32, 30, WHITE)
    star_c.save("FX/fx_spark.png")

    # snake
    snake_head()
    snake_eyes()
    snake_eyes_dead()
    for p in ("plain", "stripes", "dots", "scales"):
        body_texture(p)

    # food
    apple(CORAL, "Food/food_apple.png")
    apple(GOLD, "Food/food_golden.png", sparkle=True)
    berries()
    cherry()

    # power-ups
    badge(CYAN, ic_ghost, "PowerUps/pu_ghost.png")
    badge(PURPLE, ic_clock, "PowerUps/pu_slow.png")
    badge(PINK, ic_magnet, "PowerUps/pu_magnet.png")
    badge(ORANGE, ic_x2, "PowerUps/pu_double.png")

    # icons
    icons = {
        "play": ic_play, "pause": ic_pause, "home": ic_home, "restart": ic_restart,
        "settings": ic_gear, "sound_on": ic_sound_on, "sound_off": ic_sound_off,
        "music": ic_music, "vibrate": ic_vibrate, "back": ic_back, "close": ic_close,
        "arrow": ic_arrow, "chevron": ic_chevron, "trophy": ic_trophy, "lock": ic_lock,
        "check": ic_check, "help": ic_help, "skins": ic_palette, "quit": ic_power,
        "star": ic_star, "swipe": ic_swipe, "dpad": ic_dpad, "gift": ic_gift,
        "ghost": ic_ghost, "clock": ic_clock, "magnet": ic_magnet, "x2": ic_x2,
        "maze": ic_maze, "board": ic_board,
    }
    for name, fn in icons.items():
        icon(fn, f"Icons/icon_{name}.png")
    coin("Icons/icon_coin.png")
    logo()
    app_icon()
    splash_logo()
    store_graphics()

    print("Audio:")
    make_audio()


if __name__ == "__main__":
    main()
