import math
import os
import random
from PIL import Image, ImageDraw

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
TEX_DIR = os.path.join(ROOT, "Assets", "Art", "Textures")
os.makedirs(TEX_DIR, exist_ok=True)


def make_saltflats_tex(size=512):
    rng = random.Random(401)
    img = Image.new("RGB", (size, size), (218, 206, 182))
    px = img.load()
    # Voronoi-like cracked sun-bleached salt crust
    pts = [(rng.uniform(0, size), rng.uniform(0, size)) for _ in range(38)]
    for y in range(size):
        for x in range(size):
            d1, d2 = 1e9, 1e9
            for cx, cy in pts:
                dx = min(abs(x - cx), size - abs(x - cx))
                dy = min(abs(y - cy), size - abs(y - cy))
                d = math.sqrt(dx * dx + dy * dy)
                if d < d1:
                    d2 = d1
                    d1 = d
                elif d < d2:
                    d2 = d
            crack = max(0.0, min(1.0, (d2 - d1) / 5.5))
            n = rng.randint(-7, 7)
            base_r = int(172 + 52 * crack + n)
            base_g = int(162 + 50 * crack + n)
            base_b = int(146 + 44 * crack + n)
            px[x, y] = (max(0, min(255, base_r)), max(0, min(255, base_g)), max(0, min(255, base_b)))
    d = ImageDraw.Draw(img)
    # Center cyan/gold desert ring emblem
    c = size // 2
    d.ellipse([c - 175, c - 175, c + 175, c + 175], outline=(62, 178, 196), width=5)
    d.ellipse([c - 120, c - 120, c + 120, c + 120], outline=(212, 166, 64), width=3)
    img.save(os.path.join(TEX_DIR, "arena_saltflats.png"))


def make_subway_tex(size=512):
    rng = random.Random(502)
    img = Image.new("RGB", (size, size), (48, 52, 58))
    d = ImageDraw.Draw(img)
    # Tiled industrial subway pit concrete slabs + rail tracks
    step = 64
    for y in range(0, size, step):
        for x in range(0, size, step):
            tone = rng.randint(42, 58)
            d.rectangle([x + 2, y + 2, x + step - 2, y + step - 2], fill=(tone, tone + 4, tone + 9))
            d.rectangle([x, y, x + step, y + step], outline=(26, 28, 32), width=2)
    # Hazard yellow caution border strips
    for x in range(0, size, 32):
        col = (224, 172, 24) if (x // 32) % 2 == 0 else (28, 28, 30)
        d.rectangle([x, 12, x + 32, 26], fill=col)
        d.rectangle([x, size - 26, x + 32, size - 12], fill=col)
    # Steel metro rail sleepers
    d.rectangle([90, 0, 102, size], fill=(92, 96, 104))
    d.rectangle([size - 102, 0, size - 90, size], fill=(92, 96, 104))
    img.save(os.path.join(TEX_DIR, "arena_subway.png"))


def make_underground_tex(size=512):
    rng = random.Random(603)
    img = Image.new("RGB", (size, size), (22, 14, 16))
    d = ImageDraw.Draw(img)
    # Illegal underground perforated steel grate + crimson fight circle
    for y in range(0, size, 16):
        for x in range(0, size, 16):
            tint = rng.randint(24, 34)
            d.rectangle([x + 2, y + 2, x + 13, y + 13], fill=(tint + 4, tint - 2, tint))
    c = size // 2
    d.ellipse([c - 190, c - 190, c + 190, c + 190], outline=(185, 24, 38), width=8)
    d.ellipse([c - 170, c - 170, c + 170, c + 170], outline=(240, 88, 34), width=3)
    d.ellipse([c - 75, c - 75, c + 75, c + 75], outline=(185, 24, 38), width=4)
    img.save(os.path.join(TEX_DIR, "arena_underground.png"))


if __name__ == "__main__":
    make_saltflats_tex()
    make_subway_tex()
    make_underground_tex()
    print("Generated 3 new arena textures in", TEX_DIR)
