"""
Environment textures for the Rust Barn and Scrap Pit arenas.

    <venv>/python Tools/generate_env_textures.py

All maps tile seamlessly and are written to Assets/Art/Textures/Env/ (albedo + normal pairs).
"""
import os
import sys

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from generate_textures_hd import tileable_noise, height_to_normal  # noqa: E402

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
OUT_DIR = os.path.join(ROOT, "Assets", "Art", "Textures", "Env")
os.makedirs(OUT_DIR, exist_ok=True)
S = 1024


def save(name, rgb, height=None, strength=2.5):
    Image.fromarray(np.clip(rgb, 0, 255).astype(np.uint8), "RGB").save(os.path.join(OUT_DIR, name + ".png"))
    if height is not None:
        h = np.clip(height * 255, 0, 255).astype(np.uint8)
        height_to_normal(Image.fromarray(h, "L"), strength).save(os.path.join(OUT_DIR, name + "_n.png"))


def colorize(t, c0, c1):
    t = t[..., None]
    return np.array(c0, np.float32) * (1 - t) + np.array(c1, np.float32) * t


def _grain_field(seed, rows=12):
    """Values that change quickly across X and slowly along Y: long wood fibres running vertically."""
    rng = np.random.default_rng(seed)
    base = rng.normal(0.0, 1.0, (rows, S)).astype(np.float32)
    base = np.vstack([base, base[:1]])  # repeat first row so the top and bottom edges match
    img = Image.fromarray(((base - base.min()) / (base.max() - base.min()) * 255).astype(np.uint8))
    big = np.asarray(img.resize((S, S + S // rows), Image.BICUBIC), np.float32)[:S] / 255.0
    return big


def wood_planks():
    rng = np.random.default_rng(3)
    yy, xx = np.mgrid[0:S, 0:S].astype(np.float32)
    planks = 8
    pw = S / planks
    idx = np.floor(xx / pw)
    fibres = _grain_field(5)
    warp = tileable_noise(S, 3, 3, 11)
    # growth rings: sine bands bent by low-frequency warp, plus fine fibres
    rings = 0.5 + 0.5 * np.sin((xx / pw) * np.pi * 2 * 3.0 + warp * 9.0 + fibres * 2.0)
    tone = np.zeros_like(xx)
    for i in range(planks):
        tone[idx == i] = rng.uniform(-0.14, 0.14)
    t = np.clip(0.42 + rings * 0.28 + (fibres - 0.5) * 0.45 + tone, 0, 1)
    rgb = colorize(t, (52, 32, 19), (156, 104, 62))
    rgb *= (0.9 + 0.2 * tileable_noise(S, 24, 2, 13))[..., None]
    seam = ((xx % pw) < 3) | ((xx % pw) > pw - 3)
    rgb[seam] *= 0.3
    height = 0.55 + (fibres - 0.5) * 0.3 + rings * 0.1
    height[seam] = 0.08
    img = Image.fromarray(np.clip(rgb, 0, 255).astype(np.uint8))
    d = ImageDraw.Draw(img)
    hd = Image.fromarray((np.clip(height, 0, 1) * 255).astype(np.uint8))
    hdd = ImageDraw.Draw(hd)
    for i in range(planks):
        for ny in (0.12, 0.62):
            for side in (0.22, 0.78):
                cx = i * pw + pw * side
                cy = ny * S + rng.uniform(-6, 6)
                d.ellipse([cx - 4, cy - 4, cx + 4, cy + 4], fill=(34, 32, 30))
                d.ellipse([cx - 2, cy - 2, cx + 1, cy + 1], fill=(120, 118, 112))
                hdd.ellipse([cx - 4, cy - 4, cx + 4, cy + 4], fill=235)
    save("wood_planks", np.asarray(img, np.float32), np.asarray(hd, np.float32) / 255, 3.0)


def wood_log():
    fibres = _grain_field(21, rows=10)
    fine = _grain_field(22, rows=30)
    cracks = np.clip((fibres - 0.62) * 4.0, 0, 1)
    t = np.clip(0.55 + (fine - 0.5) * 0.5 - cracks * 0.55, 0, 1)
    rgb = colorize(t, (34, 24, 16), (122, 88, 56))
    rgb *= (0.88 + 0.24 * tileable_noise(S, 6, 3, 23))[..., None]
    save("wood_log", rgb, 0.6 - cracks * 0.5 + (fine - 0.5) * 0.2, 4.0)


def dirt_hay():
    n = tileable_noise(S, 6, 5, 31)
    fine = tileable_noise(S, 64, 2, 32)
    t = np.clip(0.4 + (n - 0.5) * 0.9 + (fine - 0.5) * 0.4, 0, 1)
    rgb = colorize(t, (66, 48, 32), (128, 98, 66))
    img = Image.fromarray(np.clip(rgb, 0, 255).astype(np.uint8))
    h = Image.fromarray((np.clip(n * 0.6 + fine * 0.4, 0, 1) * 255).astype(np.uint8))
    d, hd = ImageDraw.Draw(img), ImageDraw.Draw(h)
    rng = np.random.default_rng(33)
    for _ in range(2600):  # straw strands
        x, y = rng.random() * S, rng.random() * S
        a = rng.random() * np.pi
        ln = rng.uniform(10, 46)
        c = tuple(int(v) for v in np.array((214, 182, 104)) * rng.uniform(0.7, 1.05))
        for ox in (-S, 0, S):
            for oy in (-S, 0, S):
                pts = [(x + ox, y + oy), (x + ox + np.cos(a) * ln, y + oy + np.sin(a) * ln)]
                d.line(pts, fill=c, width=2)
                hd.line(pts, fill=220, width=2)
    save("dirt_hay", np.asarray(img, np.float32), np.asarray(h.filter(ImageFilter.GaussianBlur(1)), np.float32) / 255, 2.0)


def concrete():
    n = tileable_noise(S, 5, 5, 41)
    fine = tileable_noise(S, 96, 2, 42)
    stains = np.clip((tileable_noise(S, 3, 3, 43) - 0.55) * 3, 0, 1)
    t = np.clip(0.55 + (n - 0.5) * 0.5 + (fine - 0.5) * 0.25 - stains * 0.35, 0, 1)
    rgb = colorize(t, (52, 54, 56), (150, 152, 150))
    # expansion joints every quarter
    yy, xx = np.mgrid[0:S, 0:S]
    joint = ((xx % (S // 2)) < 3) | ((yy % (S // 2)) < 3)
    rgb[joint] *= 0.45
    h = 0.5 + (fine - 0.5) * 0.4
    h[joint] = 0.15
    save("concrete", rgb, h, 2.2)


def chainlink():
    # RGBA: diamond wire mesh, alpha cut-out (tile = 4 diamonds)
    size = 512
    img = Image.new("RGBA", (size * 2, size * 2), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    step = size * 2 // 4
    col = (176, 182, 188, 255)
    for i in range(-4, 9):
        x = i * step
        d.line([(x, 0), (x + size * 2, size * 2)], fill=col, width=9)
        d.line([(x + size * 2, 0), (x, size * 2)], fill=col, width=9)
    img = img.resize((size, size), Image.LANCZOS)
    img.save(os.path.join(OUT_DIR, "chainlink.png"))


def rust_metal():
    n = tileable_noise(S, 4, 5, 51)
    rust = np.clip((tileable_noise(S, 7, 4, 52) - 0.42) * 2.6, 0, 1)
    fine = tileable_noise(S, 128, 2, 53)
    base = colorize(np.clip(0.5 + (n - 0.5) * 0.4, 0, 1), (70, 74, 80), (128, 132, 138))
    rc = colorize(np.clip(fine, 0, 1), (88, 38, 18), (168, 86, 36))
    rgb = base * (1 - rust[..., None]) + rc * rust[..., None]
    save("rust_metal", rgb, rust * 0.5 + fine * 0.2 + 0.2, 2.5)


def corrugated():
    yy, xx = np.mgrid[0:S, 0:S].astype(np.float32)
    ridges = 0.5 + 0.5 * np.sin(xx / S * np.pi * 2 * 16)
    rust = np.clip((tileable_noise(S, 5, 4, 61) - 0.5) * 2.4, 0, 1)
    paint = colorize(ridges * 0.25 + 0.6, (150, 155, 160), (205, 210, 215))
    rc = colorize(tileable_noise(S, 64, 2, 62), (90, 44, 20), (150, 80, 36))
    rgb = paint * (1 - rust[..., None]) + rc * rust[..., None]
    save("corrugated", rgb, ridges * 0.8, 6.0)


def neon_sign(name, text_lines, color):
    """Dark sign board with glowing lettering (emission map = same texture)."""
    w, h = 1024, 384
    img = Image.new("RGB", (w, h), (12, 10, 14))
    glow = Image.new("RGB", (w, h), (0, 0, 0))
    d = ImageDraw.Draw(glow)
    # simple block lettering drawn with thick strokes (no font files needed)
    from PIL import ImageFont
    try:
        font = ImageFont.truetype("arialbd.ttf", 150)
        small = ImageFont.truetype("arialbd.ttf", 70)
    except OSError:
        font = ImageFont.load_default()
        small = font
    y = 40
    for i, line in enumerate(text_lines):
        f = font if i == 0 else small
        tw = d.textlength(line, font=f)
        d.text(((w - tw) / 2, y), line, font=f, fill=color)
        y += 170 if i == 0 else 90
    d.rounded_rectangle([14, 14, w - 14, h - 14], radius=28, outline=color, width=10)
    halo = glow.filter(ImageFilter.GaussianBlur(14))
    out = np.clip(np.asarray(img, np.float32) + np.asarray(halo, np.float32) * 0.9 + np.asarray(glow, np.float32), 0, 255)
    Image.fromarray(out.astype(np.uint8)).save(os.path.join(OUT_DIR, name + ".png"))


if __name__ == "__main__":
    for fn in (wood_planks, wood_log, dirt_hay, concrete, chainlink, rust_metal, corrugated):
        print("generating", fn.__name__)
        fn()
    neon_sign("sign_barn", ["BOLT BARN", "BOT BRAWLS NIGHTLY"], (255, 70, 60))
    neon_sign("sign_bar", ["COLD OIL", "& HOT WINGS"], (60, 210, 255))
    neon_sign("sign_pit", ["SCRAP PIT", "NO RULES  NO REFUNDS"], (120, 255, 90))
    neon_sign("sign_dome", ["STEEL DOME", "WORLD ROBOT BOXING"], (255, 190, 60))
    print("done")
