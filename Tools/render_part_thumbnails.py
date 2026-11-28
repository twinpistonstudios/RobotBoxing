import math
import os
import time
from PIL import Image, ImageDraw, ImageFilter

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
PARTS_DIR = os.path.join(ROOT, "Assets", "Art", "Models", "Parts")
OUT_DIR = os.path.join(ROOT, "Assets", "Art", "UI", "PartIcons")
os.makedirs(OUT_DIR, exist_ok=True)

MAT_PALETTE = {
    "Armor":    (176, 94, 42),
    "Gunmetal": (58, 52, 48),
    "Emissive": (255, 118, 22),
    "Trim":     (206, 158, 72),
}

SLUGS_SKEL = [
    ("brawler",       0.49, 0.66, 0.44),
    ("scrap_exo",     0.47, 0.64, 0.43),
    ("volt_runner",   0.44, 0.65, 0.42),
    ("gorilla",       0.57, 0.68, 0.50),
    ("sumo",          0.56, 0.64, 0.43),
    ("mantis",        0.43, 0.66, 0.44),
    ("shogun",        0.51, 0.68, 0.45),
    ("furnace",       0.54, 0.67, 0.46),
    ("arachnid",      0.48, 0.69, 0.46),
    ("valkyrie",      0.46, 0.67, 0.44),
    ("dreadnought",   0.60, 0.70, 0.48),
    ("apex_sovereign",0.54, 0.69, 0.46),
]


def load_obj_tris(path, offset=(0.0, 0.0, 0.0), scale=(1.0, 1.0, 1.0)):
    verts = []
    tris = []
    cur_mat = "Armor"
    ox, oy, oz = offset
    sx, sy, sz = scale
    flip_winding = (sx * sy * sz) < 0.0

    with open(path, "r", encoding="utf-8") as f:
        for line in f:
            if line.startswith("v "):
                parts = line.split()
                verts.append((
                    float(parts[1]) * sx + ox,
                    float(parts[2]) * sy + oy,
                    float(parts[3]) * sz + oz,
                ))
            elif line.startswith("usemtl "):
                cur_mat = line.split()[1].strip()
            elif line.startswith("f "):
                parts = line.split()[1:]
                idx = [int(p.split("/")[0]) - 1 for p in parts]
                for k in range(1, len(idx) - 1):
                    a, b, c = idx[0], idx[k], idx[k + 1]
                    if flip_winding:
                        b, c = c, b
                    va, vb, vc = verts[a], verts[b], verts[c]
                    # Skip hidden micro-tetrahedrons (< 0.006m extent)
                    if (max(abs(va[0] - vb[0]), abs(va[1] - vb[1]), abs(va[2] - vb[2])) < 0.005 and
                        max(abs(va[0] - vc[0]), abs(va[1] - vc[1]), abs(va[2] - vc[2])) < 0.005):
                        continue
                    tris.append((va, vb, vc, cur_mat))
    return tris


def make_backdrop(size=192):
    bg = Image.new("RGBA", (size, size), (28, 20, 16, 255))
    draw = ImageDraw.Draw(bg)
    cx, cy = size // 2, int(size * 0.45)
    for r in range(size // 2, 8, -4):
        t = 1.0 - (r / (size * 0.5))
        col = (int(28 + t * 44), int(20 + t * 26), int(16 + t * 14), 255)
        draw.ellipse([cx - r, cy - r, cx + r, cy + r], fill=col)
    # Subtle corner tech accent
    draw.rectangle([4, 4, size - 5, size - 5], outline=(180, 118, 52, 200), width=2)
    return bg


BACKDROP_CACHE = make_backdrop(192)


def render_tris(tris, out_path, yaw_deg=32.0, pitch_deg=-16.0, size=192):
    if not tris:
        BACKDROP_CACHE.save(out_path)
        return

    cyaw, syaw = math.cos(math.radians(yaw_deg)), math.sin(math.radians(yaw_deg))
    cpit, spit = math.cos(math.radians(pitch_deg)), math.sin(math.radians(pitch_deg))

    # Transform all triangles into view space
    rot_tris = []
    min_x = min_y = 1e9
    max_x = max_y = -1e9

    def xform(vx, vy, vz):
        # Yaw around Y then pitch around X
        x1 = vx * cyaw + vz * syaw
        z1 = -vx * syaw + vz * cyaw
        y2 = vy * cpit - z1 * spit
        z2 = vy * spit + z1 * cpit
        return x1, y2, z2

    for va, vb, vc, mat in tris:
        p0 = xform(*va)
        p1 = xform(*vb)
        p2 = xform(*vc)

        ux, uy, uz = p1[0] - p0[0], p1[1] - p0[1], p1[2] - p0[2]
        wx, wy, wz = p2[0] - p0[0], p2[1] - p0[1], p2[2] - p0[2]
        nx = uy * wz - uz * wy
        ny = uz * wx - ux * wz
        nz = ux * wy - uy * wx
        ln = math.sqrt(nx * nx + ny * ny + nz * nz)
        if ln < 1e-8:
            continue
        # Backface cull (view direction looks toward +Z or camera at -Z so front faces have nz < 0)
        if nz >= 0.0:
            continue

        nx /= ln
        ny /= ln
        nz /= ln

        for px, py, _ in (p0, p1, p2):
            if px < min_x: min_x = px
            if px > max_x: max_x = px
            if py < min_y: min_y = py
            if py > max_y: max_y = py

        rot_tris.append((p0, p1, p2, nx, ny, nz, mat))

    if not rot_tris:
        BACKDROP_CACHE.save(out_path)
        return

    span_x = max(1e-4, max_x - min_x)
    span_y = max(1e-4, max_y - min_y)
    # Leave room at bottom ~24% for overlaid UI part name badge!
    usable_w = size * 0.78
    usable_h = size * 0.66
    scale = min(usable_w / span_x, usable_h / span_y)
    mid_x = (min_x + max_x) * 0.5
    mid_y = (min_y + max_y) * 0.5
    off_x = size * 0.5
    off_y = size * 0.41

    # Light direction in view space (top-left-front studio key)
    lx, ly, lz = -0.45, 0.72, -0.53
    ll = math.sqrt(lx * lx + ly * ly + lz * lz)
    lx, ly, lz = lx / ll, ly / ll, lz / ll

    total_px = size * size
    zbuf = [1e9] * total_px
    cbuf = bytearray(total_px * 4)

    for p0, p1, p2, nx, ny, nz, mat in rot_tris:
        x0 = off_x + (p0[0] - mid_x) * scale
        y0 = off_y - (p0[1] - mid_y) * scale
        z0 = p0[2]
        x1 = off_x + (p1[0] - mid_x) * scale
        y1 = off_y - (p1[1] - mid_y) * scale
        z1 = p1[2]
        x2 = off_x + (p2[0] - mid_x) * scale
        y2 = off_y - (p2[1] - mid_y) * scale
        z2 = p2[2]

        area = (x1 - x0) * (y2 - y0) - (y1 - y0) * (x2 - x0)
        if abs(area) < 0.05:
            continue
        inv_area = 1.0 / area

        bx0 = max(0, int(math.floor(min(x0, x1, x2))))
        bx1 = min(size - 1, int(math.ceil(max(x0, x1, x2))))
        by0 = max(0, int(math.floor(min(y0, y1, y2))))
        by1 = min(size - 1, int(math.ceil(max(y0, y1, y2))))

        # Stylized 3-band cel shade + rim
        base_rgb = MAT_PALETTE.get(mat, (160, 180, 210))
        if mat == "Emissive":
            r, g, b = base_rgb
        else:
            ndotl = (nx * lx + ny * ly + nz * lz) * 0.5 + 0.5
            band = 0.48 if ndotl < 0.42 else (0.82 if ndotl < 0.74 else 1.08)
            rim = max(0.0, 1.0 - abs(nz)) ** 2.4 * 0.35
            r = min(255, int(base_rgb[0] * band + rim * 245))
            g = min(255, int(base_rgb[1] * band + rim * 145))
            b = min(255, int(base_rgb[2] * band + rim * 48))

        for py in range(by0, by1 + 1):
            py_c = py + 0.5
            row_off = py * size
            for px in range(bx0, bx1 + 1):
                px_c = px + 0.5
                w0 = ((x1 - px_c) * (y2 - py_c) - (y1 - py_c) * (x2 - px_c)) * inv_area
                w1 = ((x2 - px_c) * (y0 - py_c) - (y2 - py_c) * (x0 - px_c)) * inv_area
                w2 = 1.0 - w0 - w1
                if (w0 >= -0.002 and w1 >= -0.002 and w2 >= -0.002) or (w0 <= 0.002 and w1 <= 0.002 and w2 <= 0.002):
                    zz = w0 * z0 + w1 * z1 + w2 * z2
                    idx = row_off + px
                    if zz < zbuf[idx]:
                        zbuf[idx] = zz
                        i4 = idx * 4
                        cbuf[i4] = r
                        cbuf[i4 + 1] = g
                        cbuf[i4 + 2] = b
                        cbuf[i4 + 3] = 255

    fg = Image.frombytes("RGBA", (size, size), bytes(cbuf))
    # Add crisp dark ink silhouette outline via alpha dilation
    alpha = fg.split()[3]
    dilated = alpha.filter(ImageFilter.MaxFilter(5))
    outline_img = Image.new("RGBA", (size, size), (8, 12, 22, 240))
    outline_img.putalpha(dilated)

    comp = BACKDROP_CACHE.copy()
    comp.alpha_composite(outline_img)
    comp.alpha_composite(fg)

    # Bottom gradient overlay strip so overlaid UI name is ultra readable
    grad = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    gd = ImageDraw.Draw(grad)
    for y in range(int(size * 0.68), size):
        t = (y - size * 0.68) / (size * 0.32)
        gd.line([(0, y), (size, y)], fill=(8, 12, 22, int(t * 210)))
    comp.alpha_composite(grad)
    comp.save(out_path)


def main():
    t0 = time.time()
    count = 0

    # 1) 12 Composite Robot Skeleton Frame icons
    for slug, sh_w, sh_h, arm_l in SLUGS_SKEL:
        pel_tris = load_obj_tris(os.path.join(PARTS_DIR, f"skel_{slug}_pelvis.obj"), offset=(0.0, 0.0, 0.0))
        lsh_tris = load_obj_tris(os.path.join(PARTS_DIR, f"skel_{slug}_shoulder.obj"), offset=(-sh_w, sh_h, 0.0))
        rsh_tris = load_obj_tris(os.path.join(PARTS_DIR, f"skel_{slug}_shoulder.obj"), offset=(sh_w, sh_h, 0.0), scale=(-1.0, 1.0, 1.0))
        lua_tris = load_obj_tris(os.path.join(PARTS_DIR, f"skel_{slug}_upperarm.obj"), offset=(-sh_w, sh_h, 0.0))
        rua_tris = load_obj_tris(os.path.join(PARTS_DIR, f"skel_{slug}_upperarm.obj"), offset=(sh_w, sh_h, 0.0), scale=(-1.0, 1.0, 1.0))
        all_tris = pel_tris + lsh_tris + rsh_tris + lua_tris + rua_tris
        render_tris(all_tris, os.path.join(OUT_DIR, f"icon_skel_{slug}.png"), yaw_deg=154.0, pitch_deg=-12.0)
        count += 1

    # 2) 70 Part meshes (14 Heads, 14 Torsos, 14 Gloves, 14 Legs, 14 Cores)
    for fname in sorted(os.listdir(PARTS_DIR)):
        if not fname.endswith(".obj"):
            continue
        if fname.startswith("skel_") or fname in ("head_visor_screen.obj", "pelvis_hip.obj", "shoulder_pad.obj", "upper_arm.obj"):
            continue
        stem = fname[:-4]
        if stem.startswith("core_"):
            yaw, pitch = 32.0, -14.0   # -Z rear 3/4 view for back power cores
        elif stem.startswith("glove_"):
            yaw, pitch = 132.0, -16.0 # +Z front-side 3/4 view for fists
        elif stem.startswith("leg_"):
            yaw, pitch = 146.0, -12.0 # +Z front 3/4 view
        else:
            yaw, pitch = 148.0, -14.0 # +Z front 3/4 view for heads & torsos

        tris = load_obj_tris(os.path.join(PARTS_DIR, fname))
        render_tris(tris, os.path.join(OUT_DIR, f"icon_{stem}.png"), yaw_deg=yaw, pitch_deg=pitch)
        count += 1

    print(f"Rendered {count} 3D part/skeleton thumbnails in {time.time() - t0:.2f}s -> {OUT_DIR}")


if __name__ == "__main__":
    main()
