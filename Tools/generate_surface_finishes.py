import math
import os
import random
import time
from PIL import Image, ImageDraw

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
TEX_DIR = os.path.join(ROOT, "Assets", "Art", "Textures")
QA_PATH = r"C:\Users\lenovo\.gemini\antigravity\brain\8fee525d-9a8c-4376-98ac-06fe61887037\scratch\finishes_qa_sheet.png"

SIZE = 512
N = SIZE


def clamp(v, lo=0.0, hi=1.0):
    return lo if v < lo else (hi if v > hi else v)


def clamp255(v):
    iv = int(v + 0.5)
    return 0 if iv < 0 else (255 if iv > 255 else iv)


def hash2(ix, iy, seed=0):
    n = (ix * 374761393 + iy * 668265263 + seed * 1442695041) & 0x7FFFFFFF
    n = (n ^ (n >> 13)) * 1274126177 & 0x7FFFFFFF
    return ((n ^ (n >> 16)) & 0xFFFF) / 65535.0


def value_noise_periodic(u, v, period, seed=0):
    fx = (u % 1.0) * period
    fy = (v % 1.0) * period
    x0 = int(fx) % period
    y0 = int(fy) % period
    x1 = (x0 + 1) % period
    y1 = (y0 + 1) % period
    tx = fx - math.floor(fx)
    ty = fy - math.floor(fy)
    sx = tx * tx * (3.0 - 2.0 * tx)
    sy = ty * ty * (3.0 - 2.0 * ty)
    v00 = hash2(x0, y0, seed)
    v10 = hash2(x1, y0, seed)
    v01 = hash2(x0, y1, seed)
    v11 = hash2(x1, y1, seed)
    a = v00 + (v10 - v00) * sx
    b = v01 + (v11 - v01) * sx
    return a + (b - a) * sy


def build_normal_from_height(heights, strength=2.6):
    out = bytearray(N * N * 3)
    for y in range(N):
        ym = ((y - 1) % N) * N
        yp = ((y + 1) % N) * N
        row = y * N
        for x in range(N):
            xm = (x - 1) % N
            xp = (x + 1) % N
            hl = heights[row + xm]
            hr = heights[row + xp]
            hu = heights[ym + x]
            hd = heights[yp + x]
            dx = (hl - hr) * strength
            dy = (hd - hu) * strength
            dz = 1.0
            inv = 1.0 / math.sqrt(dx * dx + dy * dy + dz * dz)
            i3 = (row + x) * 3
            out[i3] = clamp255((dx * inv * 0.5 + 0.5) * 255.0)
            out[i3 + 1] = clamp255((dy * inv * 0.5 + 0.5) * 255.0)
            out[i3 + 2] = clamp255((dz * inv * 0.5 + 0.5) * 255.0)
    return bytes(out)


def save_triplet(slug, albedo_buf, height_buf, mask_buf, strength=2.8):
    os.makedirs(TEX_DIR, exist_ok=True)
    img_a = Image.frombytes("RGB", (N, N), bytes(albedo_buf))
    norm_bytes = build_normal_from_height(height_buf, strength=strength)
    img_n = Image.frombytes("RGB", (N, N), norm_bytes)
    img_m = Image.frombytes("RGBA", (N, N), bytes(mask_buf))

    img_a.save(os.path.join(TEX_DIR, f"finish_{slug}_albedo.png"))
    img_n.save(os.path.join(TEX_DIR, f"finish_{slug}_normal.png"))
    img_m.save(os.path.join(TEX_DIR, f"finish_{slug}_mask.png"))
    return img_a, img_n, img_m


def draw_wrapped_line(mask_grid, x0, y0, x1, y1, val=1.0, radius=1):
    steps = max(2, int(max(abs(x1 - x0), abs(y1 - y0)) * 1.5))
    for s in range(steps + 1):
        t = s / steps
        cx = int(round(x0 + (x1 - x0) * t)) % N
        cy = int(round(y0 + (y1 - y0) * t)) % N
        for oy in range(-radius, radius + 1):
            yy = (cy + oy) % N
            row = yy * N
            for ox in range(-radius, radius + 1):
                if ox * ox + oy * oy <= radius * radius + 0.25:
                    xx = (cx + ox) % N
                    dist_w = 1.0 - (math.sqrt(ox * ox + oy * oy) / (radius + 0.8))
                    nv = val * dist_w
                    if nv > mask_grid[row + xx]:
                        mask_grid[row + xx] = nv


def gen_matte():
    # Neutral bright satin plate (0.88..0.98) with subtle brushed grain, clean panel seams & corner rivets
    albedo = bytearray(N * N * 3)
    mask = bytearray(N * N * 4)
    height = [0.65] * (N * N)

    row_grain = [0.95 + 0.03 * math.sin(y * 0.45) + 0.02 * math.cos(y * 1.13) for y in range(N)]
    cell = 256
    for y in range(N):
        ly = y % cell
        d_seam_y = min(ly, cell - ly)
        rg = row_grain[y]
        for x in range(N):
            lx = x % cell
            d_seam_x = min(lx, cell - lx)
            d_seam = min(d_seam_x, d_seam_y)

            n_micro = value_noise_periodic(x / N, y / N, 24, seed=11) * 0.04
            val = clamp(rg - n_micro, 0.84, 0.99)
            h = 0.65 + (val - 0.90) * 0.5
            ao = 0.96
            spec = 0.38
            wear = 0.04

            if d_seam <= 3:
                depth = 1.0 - (d_seam / 4.0)
                val *= 1.0 - 0.48 * depth
                h -= 0.40 * depth
                ao = 0.55
                spec = 0.22
            elif d_seam <= 7:
                wear = 0.22
                val = clamp(val + 0.03, 0.0, 1.0)
                h += 0.04

            # Subtle corner rivets inside panel corners
            for rx, ry in ((16, 16), (cell - 16, 16), (16, cell - 16), (cell - 16, cell - 16)):
                dd = math.hypot(lx - rx, ly - ry)
                if dd < 6.5:
                    if dd < 4.5:
                        h = 0.88 - (dd / 4.5) * 0.16
                        val = clamp(0.86 + (1.0 - dd / 4.5) * 0.12, 0.0, 1.0)
                        spec = 0.62
                        wear = 0.25
                    else:
                        val *= 0.78
                        h = 0.48
                        ao = 0.70

            idx = y * N + x
            height[idx] = h
            b = clamp255(val * 255.0)
            i3 = idx * 3
            albedo[i3] = albedo[i3 + 1] = albedo[i3 + 2] = b
            i4 = idx * 4
            mask[i4] = clamp255(ao * 255.0)
            mask[i4 + 1] = clamp255(spec * 255.0)
            mask[i4 + 2] = 0
            mask[i4 + 3] = clamp255(wear * 255.0)
    return save_triplet("matte", albedo, height, mask, strength=2.4)


def gen_chrome():
    # Bright brushed chrome streaks (0.84..1.00) with crisp horizontal anisotropic sheen
    albedo = bytearray(N * N * 3)
    mask = bytearray(N * N * 4)
    height = [0.5] * (N * N)
    x_wave = [math.sin(x * (2.0 * math.pi / N) * 6.0) for x in range(N)]
    for y in range(N):
        v = y / N
        s1 = math.sin(v * 2.0 * math.pi * 64.0) * 0.5 + 0.5
        s2 = value_noise_periodic(0.0, v, 96, seed=22)
        s3 = value_noise_periodic(0.0, v, 192, seed=23)
        streak = 0.84 + 0.07 * s1 + 0.05 * s2 + 0.04 * s3
        for x in range(N):
            fin = value_noise_periodic(x / N, v, 32, seed=24) * 0.03 * x_wave[x]
            val = clamp(streak + fin, 0.80, 1.0)
            idx = y * N + x
            height[idx] = 0.50 + (val - 0.88) * 1.4
            bv = clamp255(val * 255.0)
            i3 = idx * 3
            albedo[i3] = bv
            albedo[i3 + 1] = bv
            albedo[i3 + 2] = clamp255(min(1.0, val + 0.015) * 255.0)
            i4 = idx * 4
            mask[i4] = 248
            mask[i4 + 1] = clamp255((0.88 + 0.12 * s1) * 255.0)
            mask[i4 + 2] = 0
            mask[i4 + 3] = clamp255((0.30 + 0.20 * s2) * 255.0)
    return save_triplet("chrome", albedo, height, mask, strength=2.2)


def gen_carbon():
    # Seamless 2x2 twill carbon weave (period = 16 px = 32 repeats across 512px)
    albedo = bytearray(N * N * 3)
    mask = bytearray(N * N * 4)
    height = [0.5] * (N * N)
    cell = 16  # divides 512 evenly (32x32 tiles)
    for y in range(N):
        ty = y // cell
        py = (y % cell) / cell
        for x in range(N):
            tx = x // cell
            px = (x % cell) / cell
            diag = (tx + ty) % 4
            is_warp = diag < 2  # 2x2 twill step
            if is_warp:
                fiber = math.sin(px * math.pi)
                sub = 0.5 + 0.5 * math.cos(px * math.pi * 6.0)
                val = 0.40 + 0.16 * fiber + 0.04 * sub
                h = 0.32 + 0.26 * fiber + 0.03 * sub
                spec = 0.45 + 0.20 * fiber
            else:
                fiber = math.sin(py * math.pi)
                sub = 0.5 + 0.5 * math.cos(py * math.pi * 6.0)
                val = 0.78 + 0.18 * fiber + 0.04 * sub
                h = 0.58 + 0.34 * fiber + 0.03 * sub
                spec = 0.78 + 0.18 * fiber

            idx = y * N + x
            height[idx] = h
            bv = clamp255(clamp(val) * 255.0)
            i3 = idx * 3
            albedo[i3] = albedo[i3 + 1] = albedo[i3 + 2] = bv
            i4 = idx * 4
            mask[i4] = clamp255((0.72 + 0.28 * fiber) * 255.0)
            mask[i4 + 1] = clamp255(clamp(spec) * 255.0)
            mask[i4 + 2] = 0
            mask[i4 + 3] = 28
    return save_triplet("carbon", albedo, height, mask, strength=3.4)


def gen_hazard():
    # Crisp 45-deg industrial warning stripes: bright paintable base vs dark charcoal stripes + border chips
    albedo = bytearray(N * N * 3)
    mask = bytearray(N * N * 4)
    height = [0.5] * (N * N)
    # Use integer diagonal period = 64 px (since 512 % 64 == 0, (x+y)%64 is 100% seamless!)
    period = 64
    for y in range(N):
        v = y / N
        for x in range(N):
            u = x / N
            jitter = (value_noise_periodic(u, v, 32, seed=31) - 0.5) * 3.0
            phase = ((x + y + jitter) % period) / period  # [0, 1)
            # 0.0..0.52 = bright paintable band, 0.52..1.0 = charcoal band
            dist_edge = min(abs(phase - 0.52), abs(phase - 1.0), phase) * period
            if phase < 0.52:
                grain = value_noise_periodic(u, v, 24, seed=32) * 0.06
                val = 0.94 + grain * 0.4
                h = 0.62 + grain * 0.3
                spec = 0.50
                wear = 0.12
            else:
                grain = value_noise_periodic(u, v, 24, seed=32) * 0.04
                val = 0.13 + grain
                h = 0.44 + grain * 0.2
                spec = 0.64
                wear = 0.08

            if dist_edge < 2.2:
                # Subtle worn metallic chip border between stripes
                chip = value_noise_periodic(u, v, 64, seed=33)
                if chip > 0.45:
                    wear = 0.62
                    val = clamp(val + 0.18 * (chip - 0.45), 0.0, 1.0)
                h = 0.50

            idx = y * N + x
            height[idx] = h
            bv = clamp255(clamp(val) * 255.0)
            i3 = idx * 3
            albedo[i3] = albedo[i3 + 1] = albedo[i3 + 2] = bv
            i4 = idx * 4
            mask[i4] = 238
            mask[i4 + 1] = clamp255(spec * 255.0)
            mask[i4 + 2] = 0
            mask[i4 + 3] = clamp255(wear * 255.0)
    return save_triplet("hazard", albedo, height, mask, strength=2.6)


def gen_circuit():
    # Crisp machined dark armor with geometric PCB circuit traces & round via pads (B = glowing mask)
    albedo = bytearray(N * N * 3)
    mask = bytearray(N * N * 4)
    height = [0.60] * (N * N)
    glow = [0.0] * (N * N)

    # Tileable circuit traces on a 128px repeating subgrid (4x4 across 512px)
    paths = [
        [(0, 32), (48, 32), (72, 56), (128, 56)],
        [(0, 96), (36, 96), (60, 72), (104, 72), (128, 96)],
        [(32, 0), (32, 40), (56, 64), (56, 128)],
        [(96, 0), (96, 28), (112, 44), (112, 92), (96, 108), (96, 128)],
        [(16, 16), (40, 16), (54, 30)],
        [(74, 108), (108, 108)],
    ]
    vias = [(48, 32), (72, 56), (36, 96), (104, 72), (32, 40), (96, 28), (54, 30), (74, 108), (108, 108), (16, 16)]

    # Draw tiled across 4x4 grid (with neighbor wrap)
    for gy in range(4):
        oy = gy * 128
        for gx in range(4):
            ox = gx * 128
            for poly in paths:
                for i in range(len(poly) - 1):
                    x0, y0 = poly[i]
                    x1, y1 = poly[i + 1]
                    draw_wrapped_line(glow, ox + x0, oy + y0, ox + x1, oy + y1, val=1.0, radius=2)
            for vx, vy in vias:
                cx, cy = (ox + vx) % N, (oy + vy) % N
                for dy in range(-5, 6):
                    yy = (cy + dy) % N
                    row = yy * N
                    for dx in range(-5, 6):
                        dd = math.hypot(dx, dy)
                        if dd <= 4.6:
                            xx = (cx + dx) % N
                            gv = 1.0 if dd < 2.8 else 0.72
                            if gv > glow[row + xx]:
                                glow[row + xx] = gv

    for y in range(N):
        v = y / N
        for x in range(N):
            u = x / N
            idx = y * N + x
            g = glow[idx]
            plate = 0.72 + value_noise_periodic(u, v, 32, seed=41) * 0.10
            if g > 0.15:
                val = clamp(plate + g * 0.34, 0.0, 1.0)
                h = 0.42 + (1.0 - g) * 0.18
                spec = 0.85
                em = clamp(g * 1.15, 0.0, 1.0)
                ao = 0.90
            else:
                val = plate
                h = 0.62 + (plate - 0.75) * 0.4
                spec = 0.62
                em = 0.0
                ao = 0.92
            height[idx] = h
            bv = clamp255(val * 255.0)
            i3 = idx * 3
            albedo[i3] = bv
            albedo[i3 + 1] = bv
            albedo[i3 + 2] = clamp255(min(1.0, val + g * 0.06) * 255.0)
            i4 = idx * 4
            mask[i4] = clamp255(ao * 255.0)
            mask[i4 + 1] = clamp255(spec * 255.0)
            mask[i4 + 2] = clamp255(em * 255.0)
            mask[i4 + 3] = clamp255((0.18 + 0.3 * g) * 255.0)
    return save_triplet("circuit", albedo, height, mask, strength=3.0)


def gen_scarred():
    # Weathered steel with razor-sharp crossed battle gouges, scrape highlights & micro-pitting
    albedo = bytearray(N * N * 3)
    mask = bytearray(N * N * 4)
    height = [0.62] * (N * N)
    gouge = [0.0] * (N * N)

    rng = random.Random(707)
    for _ in range(36):
        x0 = rng.uniform(0, N)
        y0 = rng.uniform(0, N)
        ang = rng.uniform(-1.3, 1.3)
        ln = rng.uniform(45, 165)
        x1 = x0 + math.cos(ang) * ln
        y1 = y0 + math.sin(ang) * ln
        rad = rng.choice([1, 1, 2])
        draw_wrapped_line(gouge, x0, y0, x1, y1, val=rng.uniform(0.7, 1.0), radius=rad)

    for y in range(N):
        v = y / N
        for x in range(N):
            u = x / N
            idx = y * N + x
            n1 = value_noise_periodic(u, v, 16, seed=51)
            n2 = value_noise_periodic(u, v, 48, seed=52)
            pit = 1.0 if value_noise_periodic(u, v, 36, seed=53) < 0.16 else 0.0
            base = 0.78 + n1 * 0.14 + n2 * 0.06 - pit * 0.18
            g = gouge[idx]
            if g > 0.1:
                val = clamp(base * (1.0 - g * 0.42) + 0.35 * (g if g < 0.45 else 0.0), 0.25, 1.0)
                h = 0.62 - g * 0.46 - pit * 0.12
                wear = clamp(0.45 + g * 0.55, 0.0, 1.0)
                spec = 0.88 if g < 0.55 else 0.36
                ao = 1.0 - g * 0.45
            else:
                val = clamp(base, 0.25, 0.98)
                h = 0.62 + (n2 - 0.5) * 0.10 - pit * 0.16
                wear = 0.16 + n1 * 0.22
                spec = 0.56 - pit * 0.25
                ao = 0.95 - pit * 0.35
            height[idx] = h
            bv = clamp255(val * 255.0)
            i3 = idx * 3
            albedo[i3] = albedo[i3 + 1] = albedo[i3 + 2] = bv
            i4 = idx * 4
            mask[i4] = clamp255(ao * 255.0)
            mask[i4 + 1] = clamp255(spec * 255.0)
            mask[i4 + 2] = 0
            mask[i4 + 3] = clamp255(wear * 255.0)
    return save_triplet("scarred", albedo, height, mask, strength=3.4)


def gen_hex():
    # Crisp seamless honeycomb hex grid (8 cols across X, 8 rows in hex aspect -> exact period)
    albedo = bytearray(N * N * 3)
    mask = bytearray(N * N * 4)
    height = [0.5] * (N * N)

    cols = 12.0
    rows = 14.0  # ratio ~ 14 / 12 = 1.166 ~ 2/sqrt(3) = 1.1547 (almost exact regular hexagons + integer period!)
    for y in range(N):
        v = (y / N) * rows
        for x in range(N):
            u = (x / N) * cols
            # Rectangular cell search over 2 offset grids for nearest hex center (wrapped toroidally)
            best_d2 = 1e9
            second_d2 = 1e9
            best_id = (0, 0)
            ix0 = int(math.floor(u))
            iy0 = int(math.floor(v))
            for dy in (-1, 0, 1, 2):
                ry = iy0 + dy
                x_off = 0.5 if (ry % 2) != 0 else 0.0
                for dx in (-1, 0, 1, 2):
                    cx = (ix0 + dx) + x_off
                    cy = ry + 0.5
                    ddx = (u - cx)
                    ddy = (v - cy) * (cols / rows)
                    d2 = ddx * ddx + ddy * ddy
                    if d2 < best_d2:
                        second_d2 = best_d2
                        best_d2 = d2
                        best_id = ((ix0 + dx) % int(cols), ry % int(rows))
                    elif d2 < second_d2:
                        second_d2 = d2
            edge_dist = math.sqrt(second_d2) - math.sqrt(best_d2)
            cell_var = hash2(best_id[0], best_id[1], seed=61) * 0.08
            if edge_dist < 0.085:
                # Deep hex groove
                val = 0.28 + edge_dist * 1.2
                h = 0.25 + edge_dist * 2.0
                ao = 0.55
                spec = 0.35
                wear = 0.20
            elif edge_dist < 0.16:
                # Crisp metallic bevel lip
                t = (edge_dist - 0.085) / 0.075
                val = 0.88 + cell_var
                h = 0.52 + t * 0.28
                ao = 0.90
                spec = 0.88
                wear = 0.55 * (1.0 - t)
            else:
                val = 0.85 + cell_var
                h = 0.80
                ao = 0.96
                spec = 0.68
                wear = 0.08
            idx = y * N + x
            height[idx] = h
            bv = clamp255(clamp(val) * 255.0)
            i3 = idx * 3
            albedo[i3] = albedo[i3 + 1] = albedo[i3 + 2] = bv
            i4 = idx * 4
            mask[i4] = clamp255(ao * 255.0)
            mask[i4 + 1] = clamp255(spec * 255.0)
            mask[i4 + 2] = 0
            mask[i4 + 3] = clamp255(wear * 255.0)
    return save_triplet("hex", albedo, height, mask, strength=3.0)


def gen_shogun():
    # Folded Damascus steel ripples: organic periodic bands across 0..1
    albedo = bytearray(N * N * 3)
    mask = bytearray(N * N * 4)
    height = [0.5] * (N * N)
    tau = 2.0 * math.pi
    for y in range(N):
        v = y / N
        sy1 = math.sin(v * tau * 3.0)
        cy2 = math.cos(v * tau * 5.0 + 0.8)
        for x in range(N):
            u = x / N
            warp = 0.14 * math.sin(u * tau * 4.0 + sy1 * 2.4) + 0.09 * math.cos((u - v) * tau * 6.0 + cy2 * 1.9)
            n = value_noise_periodic(u, v, 8, seed=71) * 0.22
            contour = math.sin((u * 3.0 + v * 5.0 + warp + n) * tau * 3.5)
            band = 0.5 + 0.5 * math.tanh(contour * 2.4)
            val = 0.52 + 0.45 * band
            idx = y * N + x
            height[idx] = 0.35 + 0.50 * band
            bv = clamp255(val * 255.0)
            i3 = idx * 3
            albedo[i3] = bv
            albedo[i3 + 1] = bv
            albedo[i3 + 2] = clamp255(min(1.0, val + 0.02) * 255.0)
            i4 = idx * 4
            mask[i4] = clamp255((0.78 + 0.22 * band) * 255.0)
            mask[i4 + 1] = clamp255((0.76 + 0.24 * band) * 255.0)
            mask[i4 + 2] = 0
            mask[i4 + 3] = clamp255((0.35 * band) * 255.0)
    return save_triplet("shogun", albedo, height, mask, strength=2.6)


def gen_magma():
    # Seamless cracked basalt plates with glowing volcanic magma seams
    albedo = bytearray(N * N * 3)
    mask = bytearray(N * N * 4)
    height = [0.5] * (N * N)

    cells = 6
    pts = []
    rng = random.Random(808)
    for cy in range(cells):
        for cx in range(cells):
            pts.append((cx + 0.18 + rng.uniform(0.0, 0.64), cy + 0.18 + rng.uniform(0.0, 0.64)))

    for y in range(N):
        v = (y / N) * cells
        cy0 = int(v) % cells
        for x in range(N):
            u = (x / N) * cells
            cx0 = int(u) % cells
            d1 = 1e9
            d2 = 1e9
            for oy in (-1, 0, 1):
                ny = (cy0 + oy) % cells
                for ox in (-1, 0, 1):
                    nx = (cx0 + ox) % cells
                    px, py = pts[ny * cells + nx]
                    # Wrapped delta
                    dx = px - u
                    dy = py - v
                    if dx > cells * 0.5: dx -= cells
                    elif dx < -cells * 0.5: dx += cells
                    if dy > cells * 0.5: dy -= cells
                    elif dy < -cells * 0.5: dy += cells
                    dd = dx * dx + dy * dy
                    if dd < d1:
                        d2 = d1; d1 = dd
                    elif dd < d2:
                        d2 = dd

            warp = (value_noise_periodic(x / N, y / N, 24, seed=82) - 0.5) * 0.08
            fissure = (math.sqrt(d2) - math.sqrt(d1)) + warp
            rock_n = value_noise_periodic(x / N, y / N, 32, seed=83)
            if fissure < 0.065:
                # Magma core vein (white in albedo so pattern emission + base tint render intensely)
                core = clamp(1.0 - fissure / 0.065, 0.0, 1.0)
                val = 0.72 + 0.28 * core
                h = 0.15
                em = 0.60 + 0.40 * core
                spec = 0.90
                ao = 0.40
                wear = 0.45
            elif fissure < 0.13:
                # Cracked glowing rim
                t = (fissure - 0.065) / 0.065
                val = 0.66 - t * 0.18 + rock_n * 0.08
                h = 0.35 + t * 0.38
                em = 0.35 * (1.0 - t)
                spec = 0.52
                ao = 0.68
                wear = 0.50 * (1.0 - t)
            else:
                val = 0.46 + rock_n * 0.16
                h = 0.72 + rock_n * 0.18
                em = 0.0
                spec = 0.38
                ao = 0.92
                wear = 0.10

            idx = y * N + x
            height[idx] = h
            bv = clamp255(clamp(val) * 255.0)
            i3 = idx * 3
            albedo[i3] = clamp255(clamp(val + em * 0.08) * 255.0)
            albedo[i3 + 1] = bv
            albedo[i3 + 2] = clamp255(clamp(val - em * 0.06) * 255.0)
            i4 = idx * 4
            mask[i4] = clamp255(ao * 255.0)
            mask[i4 + 1] = clamp255(spec * 255.0)
            mask[i4 + 2] = clamp255(em * 255.0)
            mask[i4 + 3] = clamp255(wear * 255.0)
    return save_triplet("magma", albedo, height, mask, strength=3.6)


def gen_champ():
    # Pillowed 45-degree diamond carbon-gold quilted lattice
    albedo = bytearray(N * N * 3)
    mask = bytearray(N * N * 4)
    height = [0.5] * (N * N)
    # 8 diamonds across 512px -> diamond rotated integer period P = 64
    P = 64.0
    for y in range(N):
        for x in range(N):
            # Rotated diamond coordinates scaled cleanly so (x+y)/P and (x-y)/P tile over 512
            du = abs(((x + y) % P) / P - 0.5) * 2.0
            dv = abs(((x - y) % P) / P - 0.5) * 2.0
            edge = max(du, dv)  # 0 at diamond center, 1 at rib seam
            pillow = math.sqrt(max(0.0, 1.0 - (du * du * 0.45 + dv * dv * 0.45)))
            weave = 0.92 + 0.08 * math.sin(x * 0.785) * math.cos(y * 0.785)
            if edge > 0.88:
                # Raised gold filigree rib
                rib = math.sin(clamp((edge - 0.88) / 0.12, 0.0, 1.0) * math.pi)
                r, g, b = 1.0, 0.94, 0.72
                h = 0.72 + 0.24 * rib
                em = 0.82
                spec = 0.96
                ao = 0.85
                wear = 0.55
            elif edge > 0.81:
                # Quilted stitch channel
                r = g = b = 0.26
                h = 0.28
                em = 0.0
                spec = 0.30
                ao = 0.55
                wear = 0.12
            else:
                v = (0.58 + 0.28 * pillow) * weave
                r = g = b = v
                h = 0.36 + 0.48 * pillow
                em = 0.0
                spec = 0.65 + 0.20 * pillow
                ao = 0.84 + 0.14 * pillow
                wear = 0.10

            idx = y * N + x
            height[idx] = h
            i3 = idx * 3
            albedo[i3] = clamp255(clamp(r) * 255.0)
            albedo[i3 + 1] = clamp255(clamp(g) * 255.0)
            albedo[i3 + 2] = clamp255(clamp(b) * 255.0)
            i4 = idx * 4
            mask[i4] = clamp255(ao * 255.0)
            mask[i4 + 1] = clamp255(spec * 255.0)
            mask[i4 + 2] = clamp255(em * 255.0)
            mask[i4 + 3] = clamp255(wear * 255.0)
    return save_triplet("champ", albedo, height, mask, strength=3.0)


def gen_gunmetal():
    # Clean neutral forged steel frame grain (zero muddy brown blotches)
    albedo = bytearray(N * N * 3)
    mask = bytearray(N * N * 4)
    height = [0.5] * (N * N)
    cell = 128
    for y in range(N):
        v = y / N
        ly = y % cell
        d_y = min(ly, cell - ly)
        grain_y = value_noise_periodic(0.0, v, 128, seed=91) * 0.05
        for x in range(N):
            u = x / N
            lx = x % cell
            d_x = min(lx, cell - lx)
            d_seam = min(d_x, d_y)
            n = value_noise_periodic(u, v, 32, seed=92) * 0.08
            val = 0.78 + n + grain_y
            h = 0.58 + (n - 0.04) * 0.6
            ao = 0.92
            spec = 0.72
            wear = 0.16
            if d_seam <= 2:
                val *= 0.55
                h = 0.28
                ao = 0.55
            idx = y * N + x
            height[idx] = h
            bv = clamp255(clamp(val) * 255.0)
            i3 = idx * 3
            albedo[i3] = bv
            albedo[i3 + 1] = bv
            albedo[i3 + 2] = clamp255(clamp(val + 0.02) * 255.0)
            i4 = idx * 4
            mask[i4] = clamp255(ao * 255.0)
            mask[i4 + 1] = clamp255(spec * 255.0)
            mask[i4 + 2] = 0
            mask[i4 + 3] = clamp255(wear * 255.0)
    return save_triplet("gunmetal", albedo, height, mask, strength=2.4)


def main():
    t0 = time.time()
    generators = [
        ("0 Matte", gen_matte),
        ("1 Chrome", gen_chrome),
        ("2 Carbon", gen_carbon),
        ("3 Hazard", gen_hazard),
        ("4 Circuit", gen_circuit),
        ("5 Scarred", gen_scarred),
        ("6 Hex", gen_hex),
        ("7 Shogun", gen_shogun),
        ("8 Magma", gen_magma),
        ("9 Champ", gen_champ),
        ("Gunmetal", gen_gunmetal),
    ]

    sheet = Image.new("RGB", (256 * 4, 256 * 3), (18, 18, 22))
    draw = ImageDraw.Draw(sheet)
    for idx, (label, fn) in enumerate(generators):
        ta = time.time()
        img_a, img_n, img_m = fn()
        print(f"Generated {label:12s} in {time.time() - ta:.2f}s")
        tile = img_a.resize((256, 256), Image.Resampling.BILINEAR)
        px = (idx % 4) * 256
        py = (idx // 4) * 256
        sheet.paste(tile, (px, py))
        draw.rectangle([px, py + 232, px + 256, py + 256], fill=(10, 10, 14))
        draw.text((px + 8, py + 238), label, fill=(240, 200, 120))

    os.makedirs(os.path.dirname(QA_PATH), exist_ok=True)
    sheet.save(QA_PATH)
    print(f"All 11 PBR finish triplets generated in {time.time() - t0:.2f}s -> {TEX_DIR}")
    print(f"QA Sheet: {QA_PATH}")


if __name__ == "__main__":
    main()
