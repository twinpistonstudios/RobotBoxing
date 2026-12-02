"""
High-resolution surface textures for Iron Knuckle.

    .venv/Scripts/python Tools/generate_textures_hd.py

Writes the same file names as generate_game_assets.make_textures(), so every material keeps its
GUID reference. Each texture is drawn at SS x the output size and downsampled with Lanczos, which
gives clean anti-aliased panel lines instead of the jagged 512px originals. Layouts are authored in
the original 512-unit space and scaled, so tiling density on the meshes is unchanged.
"""
import os

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
TEX = os.path.join(ROOT, "Assets", "Art", "Textures")
OUT = 2048          # output resolution of the tiling surface textures
SS = 2              # supersampling factor
RNG = np.random.default_rng(1337)


class SDraw:
    """ImageDraw wrapper that maps a fixed authoring space (e.g. 512) onto a larger canvas."""

    def __init__(self, img, units):
        self.d = ImageDraw.Draw(img)
        self.k = img.size[0] / float(units)

    def _p(self, pts):
        k = self.k
        if isinstance(pts[0], (tuple, list)):
            return [(x * k, y * k) for x, y in pts]
        return [v * k for v in pts]

    def _w(self, w):
        return max(1, int(round(w * self.k)))

    def line(self, pts, fill, width=1):
        self.d.line(self._p(pts), fill=fill, width=self._w(width))

    def rect(self, box, fill=None, outline=None, width=1):
        self.d.rectangle(self._p(box), fill=fill, outline=outline, width=self._w(width))

    def rrect(self, box, radius, fill=None, outline=None, width=1):
        self.d.rounded_rectangle(self._p(box), radius=radius * self.k, fill=fill, outline=outline,
                                 width=self._w(width))

    def ellipse(self, box, fill=None, outline=None, width=1):
        self.d.ellipse(self._p(box), fill=fill, outline=outline, width=self._w(width))

    def polygon(self, pts, fill):
        self.d.polygon(self._p(pts), fill=fill)


def canvas(mode, color, size=OUT):
    return Image.new(mode, (size * SS, size * SS), color)


def finish(img, size=OUT):
    return img.resize((size, size), Image.LANCZOS)


def tileable_noise(size, scale, octaves=4, seed=0):
    """Seamless value noise in 0..1 (wraps on both axes so tiling never shows a seam)."""
    rng = np.random.default_rng(seed)
    out = np.zeros((size, size), np.float32)
    amp, total = 1.0, 0.0
    for o in range(octaves):
        cells = max(2, int(scale * (2 ** o)))
        grid = rng.random((cells, cells)).astype(np.float32)
        img = Image.fromarray((grid * 255).astype(np.uint8), "L")
        # tile 3x3 then crop the middle so bicubic interpolation wraps cleanly
        big = Image.new("L", (cells * 3, cells * 3))
        for i in range(3):
            for j in range(3):
                big.paste(img, (i * cells, j * cells))
        big = big.resize((size * 3, size * 3), Image.BICUBIC).crop((size, size, size * 2, size * 2))
        out += np.asarray(big, np.float32) / 255.0 * amp
        total += amp
        amp *= 0.5
    return out / total


def apply_grain(img, strength, seed, scale=48, tint=(1.0, 1.0, 1.0)):
    """Multiplies subtle surface variation into an RGB(A) image."""
    arr = np.asarray(img).astype(np.float32)
    n = tileable_noise(img.size[0], scale, 4, seed)
    fine = RNG.normal(0.0, 1.0, n.shape).astype(np.float32)
    m = 1.0 + (n - 0.5) * strength + fine * strength * 0.12
    for c in range(3):
        arr[..., c] *= m * tint[c]
    return Image.fromarray(np.clip(arr, 0, 255).astype(np.uint8), img.mode)


def height_to_normal(height, strength):
    """Wrapping central differences on a float heightmap -> tangent-space normal map (RGB)."""
    h = np.asarray(height, np.float32) / 255.0
    dx = (np.roll(h, -1, axis=1) - np.roll(h, 1, axis=1)) * strength
    dy = (np.roll(h, -1, axis=0) - np.roll(h, 1, axis=0)) * strength
    nz = np.ones_like(h)
    ln = np.sqrt(dx * dx + dy * dy + nz)
    rgb = np.stack([(-dx / ln) * 0.5 + 0.5, (dy / ln) * 0.5 + 0.5, (nz / ln) * 0.5 + 0.5], -1)
    return Image.fromarray((rgb * 255).astype(np.uint8), "RGB")


def scratches(draw, count, seed, color, length=(20, 90), width=(0.6, 1.4), units=512):
    rng = np.random.default_rng(seed)
    for _ in range(count):
        x, y = rng.random() * units, rng.random() * units
        ang = rng.normal(0.35, 0.5)
        ln = rng.uniform(*length)
        draw.line([(x, y), (x + np.cos(ang) * ln, y + np.sin(ang) * ln)], fill=color,
                  width=rng.uniform(*width))


# ----------------------------------------------------------------------------- textures
def armor():
    albedo = canvas("RGBA", (236, 240, 247, 255))
    height = canvas("L", 140)
    ad, hd = SDraw(albedo, 512), SDraw(height, 512)

    for y in range(0, 513, 128):
        ad.line([(0, y), (512, y)], fill=(160, 170, 188, 255), width=3)
        ad.line([(0, y + 3), (512, y + 3)], fill=(253, 254, 255, 255), width=1.2)
        hd.line([(0, y), (512, y)], fill=30, width=4)
    for x in range(0, 513, 128):
        ad.line([(x, 0), (x, 512)], fill=(160, 170, 188, 255), width=3)
        ad.line([(x + 3, 0), (x + 3, 512)], fill=(253, 254, 255, 255), width=1.2)
        hd.line([(x, 0), (x, 512)], fill=30, width=4)

    for y in range(0, 512, 128):
        for x in range(0, 512, 128):
            kind = ((x // 128) * 3 + (y // 128) * 5) % 4
            if kind == 0:  # vent louvers
                for vy in range(40, 88, 10):
                    ad.rrect([x + 34, y + vy, x + 94, y + vy + 5], 2, fill=(176, 186, 204, 255))
                    ad.line([(x + 35, y + vy + 5), (x + 93, y + vy + 5)], fill=(250, 252, 255, 255), width=0.8)
                    hd.rrect([x + 34, y + vy, x + 94, y + vy + 5], 2, fill=60)
            elif kind == 1:  # inset service hatch
                ad.rrect([x + 26, y + 26, x + 102, y + 102], 8, outline=(170, 180, 198, 255), width=2)
                hd.rrect([x + 26, y + 26, x + 102, y + 102], 8, outline=95, width=2.5)
                ad.rrect([x + 52, y + 88, x + 76, y + 96], 3, fill=(150, 160, 178, 255))
                hd.rrect([x + 52, y + 88, x + 76, y + 96], 3, fill=90)
            elif kind == 2:  # raised plate
                hd.rrect([x + 18, y + 40, x + 110, y + 88], 10, fill=175)
                ad.rrect([x + 18, y + 40, x + 110, y + 88], 10, outline=(214, 220, 232, 255), width=1.5)
            for rx, ry in [(13, 13), (115, 13), (13, 115), (115, 115)]:
                ad.ellipse([x + rx - 4.5, y + ry - 4.5, x + rx + 4.5, y + ry + 4.5], fill=(158, 168, 186, 255))
                ad.ellipse([x + rx - 2.6, y + ry - 2.6, x + rx + 1.6, y + ry + 1.6], fill=(250, 252, 255, 255))
                ad.line([(x + rx - 3, y + ry), (x + rx + 3, y + ry)], fill=(140, 150, 168, 255), width=0.9)
                hd.ellipse([x + rx - 4, y + ry - 4, x + rx + 4, y + ry + 4], fill=225)

    scratches(ad, 260, 11, (224, 229, 238, 255), length=(5, 28), width=(0.35, 0.8))
    albedo = apply_grain(finish(albedo), 0.07, 3, scale=24)
    # soft grime collecting near the panel seams
    arr = np.asarray(albedo).astype(np.float32)
    seam = np.asarray(finish(height).filter(ImageFilter.GaussianBlur(10)), np.float32) / 255.0
    arr[..., :3] *= (0.86 + 0.14 * np.clip(seam / 0.55, 0, 1))[..., None]
    Image.fromarray(np.clip(arr, 0, 255).astype(np.uint8), "RGBA").save(os.path.join(TEX, "armor_stylized_albedo.png"))

    hmap = np.asarray(finish(height), np.float32)
    hmap += (tileable_noise(OUT, 32, 3, 9) - 0.5) * 10.0  # fine cast-metal pitting
    height_to_normal(Image.fromarray(np.clip(hmap, 0, 255).astype(np.uint8)), 3.2).save(
        os.path.join(TEX, "armor_stylized_normal.png"))


def chrome():
    size = OUT
    rng = np.random.default_rng(7)
    # anisotropic brushing: noise stretched heavily along X, wrapped
    rows = rng.normal(0.0, 1.0, (size, 64)).astype(np.float32)
    img = Image.fromarray(np.clip(rows * 40 + 128, 0, 255).astype(np.uint8), "L").resize((size, size), Image.BICUBIC)
    streak = np.asarray(img, np.float32) / 255.0
    base = 222 + (streak - 0.5) * 46
    arr = np.stack([base, base + 3, np.minimum(255, base + 10)], -1)
    arr *= (0.94 + 0.12 * tileable_noise(size, 6, 3, 21))[..., None]
    out = Image.fromarray(np.clip(arr, 0, 255).astype(np.uint8), "RGB").convert("RGBA")
    big = out.resize((size * SS, size * SS), Image.BICUBIC)
    d = SDraw(big, 512)
    for x in range(0, 513, 128):
        d.line([(x, 0), (x, 512)], fill=(176, 190, 212, 255), width=2.2)
        d.line([(x + 2.4, 0), (x + 2.4, 512)], fill=(255, 255, 255, 255), width=0.8)
    finish(big).save(os.path.join(TEX, "finish_chrome.png"))


def carbon():
    size = OUT
    tile = 16  # twill weave cell in 512-space
    px = size / 512.0 * tile
    yy, xx = np.mgrid[0:size, 0:size].astype(np.float32)
    u, v = xx / px, yy / px
    cell = (np.floor(u) + np.floor(v)) % 2
    fu, fv = u - np.floor(u), v - np.floor(v)
    # each tow is a rounded strand: brighter in the middle, darker at the edges
    across = np.where(cell == 0, fv, fu)
    along = np.where(cell == 0, fu, fv)
    bump = np.sin(np.pi * across) ** 0.6
    sheen = 0.55 + 0.45 * np.cos((along - 0.5) * np.pi * 0.9)
    lum = 38 + 70 * bump * np.where(cell == 0, sheen, sheen * 0.72)
    arr = np.stack([lum, lum * 1.07, lum * 1.22], -1)
    Image.fromarray(np.clip(arr, 0, 255).astype(np.uint8), "RGB").convert("RGBA").save(
        os.path.join(TEX, "finish_carbon.png"))


def hazard():
    img = canvas("RGBA", (230, 230, 234, 255))
    d = SDraw(img, 512)
    for i in range(-512, 1024, 64):
        d.polygon([(i, 0), (i + 32, 0), (i + 32 - 512, 512), (i - 512, 512)], fill=(88, 92, 104, 255))
    scratches(d, 220, 5, (250, 250, 252, 255), length=(6, 40))
    img = apply_grain(finish(img), 0.10, 8, scale=12)
    img.save(os.path.join(TEX, "finish_hazard.png"))


def circuit():
    img = canvas("RGBA", (150, 160, 182, 255))
    d = SDraw(img, 512)
    rng = np.random.default_rng(42)
    for y in range(32, 512, 64):
        d.line([(0, y), (512, y)], fill=(250, 252, 255, 255), width=3)
        for x in range(32, 512, 64):
            up = 1 if rng.random() > 0.5 else -1
            d.line([(x, y), (x + 20, y - 20 * up), (x + 46, y - 20 * up)], fill=(255, 255, 255, 255), width=2.2)
            d.ellipse([x + 42, y - 20 * up - 4, x + 50, y - 20 * up + 4], fill=(255, 255, 255, 255))
            d.ellipse([x - 5, y - 5, x + 5, y + 5], fill=(255, 255, 255, 255))
            d.ellipse([x - 2.2, y - 2.2, x + 2.2, y + 2.2], fill=(150, 160, 182, 255))
            if rng.random() > 0.6:
                d.rrect([x + 8, y + 12, x + 30, y + 24], 2, fill=(110, 118, 138, 255), outline=(235, 240, 250, 255), width=1)
    apply_grain(finish(img), 0.05, 13, scale=16).save(os.path.join(TEX, "finish_circuit.png"))


def hazard_stripes():
    size = 1024
    img = canvas("RGBA", (34, 37, 44, 255), size)
    d = SDraw(img, 256)
    for i in range(-256, 512, 64):
        d.polygon([(i, 0), (i + 32, 0), (i + 32 - 256, 256), (i - 256, 256)], fill=(246, 186, 34, 255))
    scratches(d, 120, 17, (60, 62, 70, 255), length=(4, 26), units=256)
    apply_grain(finish(img, size), 0.12, 19, scale=10).save(os.path.join(TEX, "hazard_stripes.png"))


def garage_floor():
    size = 2048
    img = canvas("RGBA", (22, 28, 42, 255), size)
    d = SDraw(img, 1024)
    for g in range(0, 1025, 64):
        d.line([(g, 0), (g, 1024)], fill=(40, 55, 82, 255), width=2)
        d.line([(0, g), (1024, g)], fill=(40, 55, 82, 255), width=2)
    for g in range(32, 1024, 64):
        d.line([(g, 0), (g, 1024)], fill=(30, 38, 56, 255), width=0.8)
        d.line([(0, g), (1024, g)], fill=(30, 38, 56, 255), width=0.8)
    d.ellipse([262, 262, 762, 762], outline=(52, 185, 240, 255), width=9)
    d.ellipse([272, 272, 752, 752], outline=(150, 225, 255, 255), width=1.5)
    d.ellipse([320, 320, 704, 704], outline=(245, 175, 40, 255), width=5)
    apply_grain(finish(img, size), 0.18, 23, scale=8).save(os.path.join(TEX, "garage_floor_grid.png"))


def ring_canvas():
    size = 4096  # the hero surface the camera always looks at
    img = canvas("RGBA", (30, 48, 78, 255), size // SS)  # 4096 drawn directly, already large
    img = img.resize((size, size))
    d = SDraw(img, 1024)
    d.rect([28, 28, 996, 996], outline=(238, 244, 255, 255), width=14)
    d.rect([64, 64, 960, 960], outline=(82, 185, 245, 255), width=6)
    d.polygon([(28, 28), (200, 28), (28, 200)], fill=(220, 52, 52, 255))
    d.polygon([(996, 996), (824, 996), (996, 824)], fill=(42, 132, 235, 255))
    cx, cy = 512, 512
    d.ellipse([cx - 220, cy - 220, cx + 220, cy + 220], fill=(22, 36, 62, 255), outline=(245, 185, 45, 255), width=14)
    d.ellipse([cx - 178, cy - 178, cx + 178, cy + 178], outline=(75, 205, 255, 255), width=6)
    d.rrect([cx - 65, cy - 55, cx + 65, cy + 55], 24, fill=(245, 185, 45, 255), outline=(20, 24, 34, 255), width=6)
    for kx in (-42, -14, 14, 42):
        d.rrect([cx + kx - 11, cy - 75, cx + kx + 11, cy - 35], 6, fill=(255, 215, 90, 255), outline=(20, 24, 34, 255), width=4)
    # scuffs from footwork, heavier towards the centre
    rng = np.random.default_rng(31)
    for _ in range(900):
        r = abs(rng.normal(0, 260))
        a = rng.random() * 6.283
        x, y = cx + np.cos(a) * r, cy + np.sin(a) * r
        ln = rng.uniform(3, 18)
        d.line([(x, y), (x + rng.normal() * ln, y + rng.normal() * ln)], fill=(52, 70, 104, 255), width=rng.uniform(0.5, 1.6))
    img = img.filter(ImageFilter.GaussianBlur(0.8))  # canvas weave softness, keeps lines clean
    apply_grain(img, 0.14, 37, scale=64).save(os.path.join(TEX, "ring_canvas.png"))


def visor_atlas():
    w, h = 1024, 1536
    va = Image.new("RGBA", (w * SS, h * SS), (10, 14, 24, 255))
    d = SDraw(va, 512)  # authored in the original 512x768 space
    white = (255, 255, 255, 255)
    cw, ch = 256, 256
    ox, oy = 0, 0
    d.rrect([ox + 42, oy + 82, ox + 106, oy + 162], 16, fill=white)
    d.rrect([ox + 150, oy + 82, ox + 214, oy + 162], 16, fill=white)
    ox, oy = cw, 0
    d.polygon([(ox + 36, oy + 72), (ox + 112, oy + 106), (ox + 102, oy + 158), (ox + 36, oy + 136)], fill=white)
    d.polygon([(ox + 220, oy + 72), (ox + 144, oy + 106), (ox + 154, oy + 158), (ox + 220, oy + 136)], fill=white)
    ox, oy = 0, ch
    d.line([(ox + 42, oy + 85), (ox + 105, oy + 128), (ox + 42, oy + 170)], fill=white, width=20)
    d.line([(ox + 214, oy + 85), (ox + 151, oy + 128), (ox + 214, oy + 170)], fill=white, width=20)
    ox, oy = cw, ch
    d.ellipse([ox + 38, oy + 86, ox + 114, oy + 162], outline=white, width=16)
    d.ellipse([ox + 142, oy + 74, ox + 226, oy + 158], outline=white, width=16)
    d.ellipse([ox + 174, oy + 106, ox + 194, oy + 126], fill=white)
    ox, oy = 0, ch * 2
    for a, b in (((42, 86), (106, 162)), ((106, 86), (42, 162)), ((150, 86), (214, 162)), ((214, 86), (150, 162))):
        d.line([(ox + a[0], oy + a[1]), (ox + b[0], oy + b[1])], fill=white, width=18)
    ox, oy = cw, ch * 2
    d.line([(ox + 38, oy + 146), (ox + 74, oy + 92), (ox + 110, oy + 146)], fill=white, width=20)
    d.line([(ox + 146, oy + 146), (ox + 182, oy + 92), (ox + 218, oy + 146)], fill=white, width=20)
    va = va.resize((w, h), Image.LANCZOS)
    # LED scanlines + glow halo so the faces read as a screen, not flat stickers
    arr = np.asarray(va).astype(np.float32)
    glow = np.asarray(va.filter(ImageFilter.GaussianBlur(10)), np.float32)
    arr[..., :3] = np.maximum(arr[..., :3], glow[..., :3] * 0.55)
    scan = (0.82 + 0.18 * (np.arange(h) % 4 < 2))[:, None, None]
    arr[..., :3] *= scan
    Image.fromarray(np.clip(arr, 0, 255).astype(np.uint8), "RGBA").save(os.path.join(TEX, "visor_faces_atlas.png"))


if __name__ == "__main__":
    for fn in (armor, chrome, carbon, hazard, circuit, hazard_stripes, garage_floor, ring_canvas, visor_atlas):
        print("generating", fn.__name__)
        fn()
    print("done")
