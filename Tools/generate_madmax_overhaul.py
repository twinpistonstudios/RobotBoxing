import math
import os
import random
import shutil
from PIL import Image, ImageDraw, ImageFilter

ROOT = r"e:\Programlar\Unity\Projects\RobotBoxing"
PARTS_DIR = os.path.join(ROOT, "Assets", "Art", "Models", "Parts")
TEX_DIR = os.path.join(ROOT, "Assets", "Art", "Textures")
UI_DIR = os.path.join(ROOT, "Assets", "Art", "UI")
PORTRAITS_DIR = os.path.join(UI_DIR, "Portraits")

os.makedirs(TEX_DIR, exist_ok=True)
os.makedirs(UI_DIR, exist_ok=True)
os.makedirs(PORTRAITS_DIR, exist_ok=True)


# ==============================================================================
# 1. PROCEDURAL MAD MAX 3D MESH WELDER (PRESERVES 4 SUBMESHES, UVS, NORMALS)
# ==============================================================================
class ObjWelder:
    def __init__(self, v_base, vt_base, vn_base):
        self.v_off = v_base
        self.vt_off = vt_base
        self.vn_off = vn_base
        self.verts = []
        self.uvs = []
        self.norms = []
        self.faces_by_mat = {}

    def _add_tri(self, mat, p0, p1, p2):
        ux, uy, uz = p1[0] - p0[0], p1[1] - p0[1], p1[2] - p0[2]
        wx, wy, wz = p2[0] - p0[0], p2[1] - p0[1], p2[2] - p0[2]
        nx = uy * wz - uz * wy
        ny = uz * wx - ux * wz
        nz = ux * wy - uy * wx
        ln = math.sqrt(nx * nx + ny * ny + nz * nz)
        if ln < 1e-8:
            return
        nx, ny, nz = nx / ln, ny / ln, nz / ln

        n_idx = self.vn_off + len(self.norms) + 1
        self.norms.append((nx, ny, nz))

        uv0 = self._box_uv(p0, (nx, ny, nz))
        uv1 = self._box_uv(p1, (nx, ny, nz))
        uv2 = self._box_uv(p2, (nx, ny, nz))

        tri_tokens = []
        for p, uv in ((p0, uv0), (p1, uv1), (p2, uv2)):
            vi = self.v_off + len(self.verts) + 1
            vti = self.vt_off + len(self.uvs) + 1
            self.verts.append(p)
            self.uvs.append(uv)
            tri_tokens.append(f"{vi}/{vti}/{n_idx}")

        self.faces_by_mat.setdefault(mat, []).append("f " + " ".join(tri_tokens))

    @staticmethod
    def _box_uv(p, n):
        ax, ay, az = abs(n[0]), abs(n[1]), abs(n[2])
        if ay >= ax and ay >= az:
            u, v = p[0] * 1.4 + 0.5, p[2] * 1.4 + 0.5
        elif ax >= az:
            u, v = p[2] * 1.4 + 0.5, p[1] * 1.4 + 0.5
        else:
            u, v = p[0] * 1.4 + 0.5, p[1] * 1.4 + 0.5
        return (max(0.02, min(0.98, u % 1.0)), max(0.02, min(0.98, v % 1.0)))

    def add_quad(self, mat, p0, p1, p2, p3):
        self._add_tri(mat, p0, p1, p2)
        self._add_tri(mat, p0, p2, p3)

    def add_oriented_box(self, mat, base, tip, r_w, r_d):
        dx, dy, dz = tip[0] - base[0], tip[1] - base[1], tip[2] - base[2]
        ln = math.sqrt(dx * dx + dy * dy + dz * dz)
        if ln < 1e-5:
            return
        fwd = (dx / ln, dy / ln, dz / ln)
        ref = (1.0, 0.0, 0.0) if abs(fwd[0]) < 0.8 else (0.0, 1.0, 0.0)
        rx = fwd[1] * ref[2] - fwd[2] * ref[1]
        ry = fwd[2] * ref[0] - fwd[0] * ref[2]
        rz = fwd[0] * ref[1] - fwd[1] * ref[0]
        rl = max(1e-5, math.sqrt(rx * rx + ry * ry + rz * rz))
        u = (rx / rl * r_w, ry / rl * r_w, rz / rl * r_w)
        vx = u[1] * fwd[2] - u[2] * fwd[1]
        vy = u[2] * fwd[0] - u[0] * fwd[2]
        vz = u[0] * fwd[1] - u[1] * fwd[0]
        vl = max(1e-5, math.sqrt(vx * vx + vy * vy + vz * vz))
        v = (vx / vl * r_d, vy / vl * r_d, vz / vl * r_d)

        def pt(origin, su, sv):
            return (origin[0] + su * u[0] + sv * v[0],
                    origin[1] + su * u[1] + sv * v[1],
                    origin[2] + su * u[2] + sv * v[2])

        b0, b1, b2, b3 = pt(base, -1, -1), pt(base, 1, -1), pt(base, 1, 1), pt(base, -1, 1)
        t0, t1, t2, t3 = pt(tip, -1, -1), pt(tip, 1, -1), pt(tip, 1, 1), pt(tip, -1, 1)

        self.add_quad(mat, b0, b3, b2, b1)
        self.add_quad(mat, t0, t1, t2, t3)
        self.add_quad(mat, b0, b1, t1, t0)
        self.add_quad(mat, b1, b2, t2, t1)
        self.add_quad(mat, b2, b3, t3, t2)
        self.add_quad(mat, b3, b0, t0, t3)

    def add_spike(self, mat, base, tip, r_base):
        dx, dy, dz = tip[0] - base[0], tip[1] - base[1], tip[2] - base[2]
        ln = math.sqrt(dx * dx + dy * dy + dz * dz)
        if ln < 1e-5:
            return
        fwd = (dx / ln, dy / ln, dz / ln)
        ref = (1.0, 0.0, 0.0) if abs(fwd[0]) < 0.8 else (0.0, 1.0, 0.0)
        rx = fwd[1] * ref[2] - fwd[2] * ref[1]
        ry = fwd[2] * ref[0] - fwd[0] * ref[2]
        rz = fwd[0] * ref[1] - fwd[1] * ref[0]
        rl = max(1e-5, math.sqrt(rx * rx + ry * ry + rz * rz))
        u = (rx / rl * r_base, ry / rl * r_base, rz / rl * r_base)
        vx = u[1] * fwd[2] - u[2] * fwd[1]
        vy = u[2] * fwd[0] - u[0] * fwd[2]
        vz = u[0] * fwd[1] - u[1] * fwd[0]
        vl = max(1e-5, math.sqrt(vx * vx + vy * vy + vz * vz))
        v = (vx / vl * r_base, vy / vl * r_base, vz / vl * r_base)

        ring = []
        for i in range(6):
            ang = i * (2.0 * math.pi / 6.0)
            c, s = math.cos(ang), math.sin(ang)
            ring.append((
                base[0] + u[0] * c + v[0] * s,
                base[1] + u[1] * c + v[1] * s,
                base[2] + u[2] * c + v[2] * s,
            ))
        for i in range(6):
            j = (i + 1) % 6
            self._add_tri(mat, ring[i], ring[j], tip)
            self._add_tri(mat, base, ring[j], ring[i])

    def build_lines(self):
        out = ["# MADMAX_WELDED_BEGIN"]
        for vx, vy, vz in self.verts:
            out.append(f"v {vx:.5f} {vy:.5f} {vz:.5f}")
        for u, v in self.uvs:
            out.append(f"vt {u:.5f} {v:.5f}")
        for nx, ny, nz in self.norms:
            out.append(f"vn {nx:.5f} {ny:.5f} {nz:.5f}")
        for mat, faces in self.faces_by_mat.items():
            out.append(f"usemtl {mat}")
            out.extend(faces)
        return out


def weld_madmax_details_to_obj(filepath):
    fname = os.path.basename(filepath)
    with open(filepath, "r", encoding="utf-8") as f:
        raw_lines = f.read().splitlines()

    clean_lines = []
    for ln in raw_lines:
        if ln.strip() == "# MADMAX_WELDED_BEGIN":
            break
        clean_lines.append(ln)

    v_cnt = vt_cnt = vn_cnt = 0
    xs, ys, zs = [], [], []
    for ln in clean_lines:
        if ln.startswith("v "):
            v_cnt += 1
            p = ln.split()
            xs.append(float(p[1]))
            ys.append(float(p[2]))
            zs.append(float(p[3]))
        elif ln.startswith("vt "):
            vt_cnt += 1
        elif ln.startswith("vn "):
            vn_cnt += 1

    if not xs:
        return

    min_x, max_x = min(xs), max(xs)
    min_y, max_y = min(ys), max(ys)
    min_z, max_z = min(zs), max(zs)
    cx = (min_x + max_x) * 0.5
    cy = (min_y + max_y) * 0.5
    cz = (min_z + max_z) * 0.5
    sx = max(0.05, max_x - min_x)
    sy = max(0.05, max_y - min_y)
    sz = max(0.05, max_z - min_z)

    welder = ObjWelder(v_cnt, vt_cnt, vn_cnt)
    rng = random.Random(fname)

    if fname.startswith("head_") and fname != "head_visor_screen.obj":
        # Rebar face guard bars + asymmetric exhaust horn / antenna spikes
        bar_y = min_y + sy * 0.24
        welder.add_oriented_box("Gunmetal", (min_x * 0.85, bar_y, max_z + 0.014), (max_x * 0.85, bar_y + 0.015, max_z + 0.014), 0.011, 0.011)
        welder.add_oriented_box("Trim", (min_x * 0.55, min_y + sy * 0.05, max_z + 0.008), (min_x * 0.55, bar_y + 0.05, max_z + 0.012), 0.010, 0.010)
        welder.add_spike("Trim", (max_x * 0.72, max_y - sy * 0.14, cz), (max_x + 0.085, max_y + 0.095, cz - 0.04), 0.022)
        welder.add_spike("Gunmetal", (min_x * 0.76, max_y - sy * 0.22, cz - 0.03), (min_x - 0.065, max_y + 0.05, cz - 0.06), 0.018)

    elif fname.startswith("torso_"):
        # Twin angled diesel exhaust stacks + chest rebar bullbar + boiler vent
        for side in (-1.0, 1.0):
            bx = cx + side * sx * 0.34
            by = max_y - sy * 0.18
            bz = min_z + sz * 0.18
            welder.add_oriented_box("Gunmetal", (bx, by, bz), (bx + side * 0.09, max_y + 0.18, bz - 0.07), 0.028, 0.028)
            welder.add_spike("Trim", (bx + side * 0.09, max_y + 0.18, bz - 0.07), (bx + side * 0.11, max_y + 0.24, bz - 0.09), 0.030)
        welder.add_oriented_box("Trim", (cx - sx * 0.36, cy - sy * 0.10, max_z + 0.018), (cx + sx * 0.36, cy - sy * 0.06, max_z + 0.018), 0.015, 0.015)
        welder.add_oriented_box("Emissive", (cx - sx * 0.12, cy + sy * 0.08, max_z + 0.012), (cx + sx * 0.12, cy + sy * 0.08, max_z + 0.012), 0.014, 0.010)

    elif fname.startswith("glove_"):
        # Welded spiked knuckle plates along front (+Z) and hydraulic forearm guard bar
        for k in (-0.34, -0.11, 0.11, 0.34):
            kx = cx + k * sx * 0.72
            ky = cy + (0.01 if k > 0 else -0.005)
            welder.add_spike("Trim", (kx, ky, max_z - 0.01), (kx, ky, max_z + 0.062), 0.018)
        welder.add_oriented_box("Gunmetal", (cx - sx * 0.44, cy - sy * 0.22, min_z + 0.03), (cx + sx * 0.44, cy - sy * 0.22, max_z * 0.55), 0.016, 0.012)

    elif fname.startswith("leg_"):
        # Bolted shin plow plate + twin rear hydraulic dampers
        welder.add_oriented_box("Trim", (cx, min_y + sy * 0.15, max_z + 0.012), (cx, min_y + sy * 0.78, max_z + 0.020), sx * 0.30, 0.014)
        welder.add_oriented_box("Gunmetal", (cx - sx * 0.22, min_y + sy * 0.18, min_z - 0.012), (cx - sx * 0.22, max_y - sy * 0.14, min_z - 0.012), 0.016, 0.016)
        welder.add_spike("Gunmetal", (cx, max_y - sy * 0.25, max_z + 0.01), (cx, max_y - sy * 0.18, max_z + 0.055), 0.020)

    elif fname.startswith("core_"):
        # Asymmetric twin V8 exhaust chimneys + glowing furnace vent
        for side, h_extra in ((-1.0, 0.22), (1.0, 0.17)):
            bx = cx + side * sx * 0.32
            welder.add_oriented_box("Gunmetal", (bx, cy, cz), (bx + side * 0.08, max_y + h_extra, cz - 0.08), 0.028, 0.028)
            welder.add_oriented_box("Emissive", (bx + side * 0.08, max_y + h_extra - 0.015, cz - 0.08), (bx + side * 0.09, max_y + h_extra + 0.01, cz - 0.09), 0.020, 0.020)
        welder.add_oriented_box("Trim", (min_x + sx * 0.08, cy, cz + 0.02), (max_x - sx * 0.08, cy + 0.02, cz + 0.02), 0.015, 0.015)

    elif fname.endswith("_shoulder.obj"):
        # Welded serrated Mad Max shoulder spikes + rebar guard strip
        for idx, (ox, oy, ang_y) in enumerate(((-0.25, 0.65, 0.07), (0.0, 0.78, 0.095), (0.25, 0.65, 0.07))):
            bx = cx + ox * sx
            by = cy + oy * sy * 0.5
            welder.add_spike("Trim" if idx == 1 else "Gunmetal", (bx, by, cz), (bx + ox * 0.14, by + ang_y, cz - 0.02), 0.024)
        welder.add_oriented_box("Gunmetal", (min_x, cy, max_z + 0.012), (max_x, cy + 0.01, min_z - 0.012), 0.014, 0.014)

    extra_lines = welder.build_lines()
    with open(filepath, "w", encoding="utf-8") as f:
        f.write("\n".join(clean_lines + extra_lines) + "\n")


# ==============================================================================
# 2. GRITTY MAD MAX TEXTURES (RUST, RIVETS, SCRAP OIL, DESERT DUST, ARENAS)
# ==============================================================================
def heightmap_to_normal(height_img, strength=2.6):
    w, h = height_img.size
    pix = height_img.load()
    out = Image.new("RGBA", (w, h), (128, 128, 255, 255))
    op = out.load()
    for y in range(h):
        ym = (y - 1) % h
        yp = (y + 1) % h
        for x in range(w):
            xm = (x - 1) % w
            xp = (x + 1) % w
            dx = (pix[xp, y] - pix[xm, y]) / 255.0 * strength
            dy = (pix[x, yp] - pix[x, ym]) / 255.0 * strength
            nx, ny, nz = -dx, -dy, 1.0
            ln = math.sqrt(nx * nx + ny * ny + nz * nz)
            op[x, y] = (
                max(0, min(255, int((nx / ln * 0.5 + 0.5) * 255))),
                max(0, min(255, int((ny / ln * 0.5 + 0.5) * 255))),
                max(0, min(255, int((nz / ln * 0.5 + 0.5) * 255))),
                255,
            )
    return out


def save_finish_triplet(slug, albedo, height, spec, emis, wear):
    albedo.save(os.path.join(TEX_DIR, f"finish_{slug}_albedo.png"))
    heightmap_to_normal(height, 2.8).save(os.path.join(TEX_DIR, f"finish_{slug}_normal.png"))
    r = height.convert("L")
    g = spec.convert("L")
    b = emis.convert("L")
    a = wear.convert("L")
    Image.merge("RGBA", (r, g, b, a)).save(os.path.join(TEX_DIR, f"finish_{slug}_mask.png"))


def build_gritty_metal_base(w=512, seed=10, base_col=(188, 176, 164), rust_patches=22, spec_val=145):
    random.seed(seed)
    albedo = Image.new("RGBA", (w, w), (*base_col, 255))
    height = Image.new("L", (w, w), 145)
    spec = Image.new("L", (w, w), spec_val)
    emis = Image.new("L", (w, w), 0)
    wear = Image.new("L", (w, w), 55)

    ad, hd, sd, ed, wd = ImageDraw.Draw(albedo), ImageDraw.Draw(height), ImageDraw.Draw(spec), ImageDraw.Draw(emis), ImageDraw.Draw(wear)

    # Welded armor plates & heavy rivets
    for p in range(0, w, 128):
        ad.line([(p, 0), (p, w)], fill=(58, 42, 34, 255), width=4)
        ad.line([(0, p), (w, p)], fill=(58, 42, 34, 255), width=4)
        hd.line([(p, 0), (p, w)], fill=40, width=5)
        hd.line([(0, p), (w, p)], fill=40, width=5)
        wd.line([(p + 4, 0), (p + 4, w)], fill=175, width=2)
        for o in range(18, w, 32):
            for rx, ry in ((p + 10, o), (o, p + 10)):
                rx, ry = rx % w, ry % w
                ad.ellipse([rx - 4, ry - 4, rx + 4, ry + 4], fill=(215, 205, 195, 255), outline=(65, 45, 34, 255), width=1)
                hd.ellipse([rx - 4, ry - 4, rx + 4, ry + 4], fill=235)
                sd.ellipse([rx - 4, ry - 4, rx + 4, ry + 4], fill=220)

    # Oxidized rust / oil stain splatters
    for _ in range(rust_patches):
        rx, ry = random.randint(0, w), random.randint(0, w)
        rr = random.randint(14, 48)
        col = random.choice([(138, 66, 28, 255), (105, 52, 26, 255), (82, 64, 52, 255)])
        ad.ellipse([rx - rr, ry - rr // 2, rx + rr, ry + rr // 2], fill=col)
        sd.ellipse([rx - rr, ry - rr // 2, rx + rr, ry + rr // 2], fill=55)
        wd.ellipse([rx - rr, ry - rr // 2, rx + rr, ry + rr // 2], fill=120)

    # Battle gouges & bare metal scratches
    for _ in range(28):
        x0, y0 = random.randint(0, w), random.randint(0, w)
        x1 = x0 + random.randint(-75, 75)
        y1 = y0 + random.randint(-35, 35)
        ad.line([(x0, y0), (x1, y1)], fill=(232, 224, 214, 255), width=2)
        hd.line([(x0, y0), (x1, y1)], fill=75, width=3)
        sd.line([(x0, y0), (x1, y1)], fill=235, width=2)
        wd.line([(x0, y0), (x1, y1)], fill=215, width=2)

    return albedo, height, spec, emis, wear, ad, hd, sd, ed, wd


def generate_madmax_textures():
    w = 512
    finishes = [
        ("matte",   (186, 174, 160), 20, 115),
        ("chrome",  (228, 224, 218), 10, 235),
        ("carbon",  (92,  86,  82),  12, 165),
        ("hazard",  (210, 172, 64),  24, 155),
        ("circuit", (150, 132, 112), 18, 170),
        ("scarred", (156, 138, 124), 38, 145),
        ("hex",     (112, 108, 102), 16, 160),
        ("shogun",  (178, 138, 110), 22, 185),
        ("magma",   (110, 96,  92),  26, 135),
        ("champ",   (222, 198, 142), 8,  230),
        ("gunmetal",(138, 132, 128), 18, 200),
    ]
    for idx, (slug, col, patches, sp) in enumerate(finishes):
        al, he, se, em, we, ad, hd, sd, ed, wd = build_gritty_metal_base(w, 100 + idx * 17, col, patches, sp)
        if slug == "hazard":
            for i in range(-w, w * 2, 64):
                ad.polygon([(i, 0), (i + 24, 0), (i + 24 - 160, w), (i - 160, w)], fill=(38, 32, 26, 255))
        elif slug == "circuit" or slug == "magma":
            glow_val = 230
            for _ in range(12):
                x0, y0 = random.randint(20, w - 20), random.randint(20, w - 20)
                x1, y1 = x0 + random.randint(-90, 90), y0 + random.randint(30, 110)
                ed.line([(x0, y0), (x1, y1)], fill=glow_val, width=4)
                ad.line([(x0, y0), (x1, y1)], fill=(255, 195, 110, 255), width=4)
        save_finish_triplet(slug, al, he, se, em, we)

    # 4 Distinct Mad Max Arena Canvas Textures + Wasteland Desert Terrain
    aw = 1024
    # Arena 0: Rustpit Cage (Desert dust, oil spills, chalk brawl ring)
    rp = Image.new("RGBA", (aw, aw), (66, 48, 34, 255))
    rpd = ImageDraw.Draw(rp)
    random.seed(501)
    for _ in range(260):
        x, y, rad = random.randint(0, aw), random.randint(0, aw), random.randint(12, 65)
        tone = random.choice([(54, 38, 27, 255), (78, 57, 39, 255), (36, 28, 24, 220)])
        rpd.ellipse([x - rad, y - rad // 2, x + rad, y + rad // 2], fill=tone)
    rpd.rectangle([28, 28, aw - 28, aw - 28], outline=(228, 206, 172, 255), width=14)
    rpd.ellipse([aw // 2 - 280, aw // 2 - 280, aw // 2 + 280, aw // 2 + 280], outline=(235, 152, 52, 220), width=10)
    rpd.ellipse([aw // 2 - 190, aw // 2 - 190, aw // 2 + 190, aw // 2 + 190], outline=(228, 206, 172, 180), width=6)
    rp.save(os.path.join(TEX_DIR, "arena_rustpit_floor.png"))
    rp.save(os.path.join(TEX_DIR, "ring_canvas.png"))

    # Arena 1: Gasworks Refinery (Oiled diamond steel grates + hazard border)
    gf = Image.new("RGBA", (aw, aw), (34, 30, 28, 255))
    gfd = ImageDraw.Draw(gf)
    for g in range(0, aw, 64):
        gfd.line([(g, 0), (g, aw)], fill=(58, 48, 42, 255), width=4)
        gfd.line([(0, g), (aw, g)], fill=(58, 48, 42, 255), width=4)
    for x in range(16, aw, 64):
        for y in range(16, aw, 64):
            gfd.line([(x, y), (x + 24, y + 18)], fill=(86, 78, 70, 255), width=3)
    gfd.rectangle([24, 24, aw - 24, aw - 24], outline=(242, 172, 32, 255), width=18)
    gfd.ellipse([aw // 2 - 240, aw // 2 - 240, aw // 2 + 240, aw // 2 + 240], fill=(28, 24, 22, 255), outline=(242, 140, 28, 255), width=12)
    gf.save(os.path.join(TEX_DIR, "arena_refinery_floor.png"))

    # Arena 2: Red Canyon Convoy (Red wasteland canyon slab + heavy tire ruts)
    cc = Image.new("RGBA", (aw, aw), (108, 52, 34, 255))
    ccd = ImageDraw.Draw(cc)
    for t in range(120, aw - 120, 140):
        ccd.line([(t, 0), (t, aw)], fill=(72, 34, 24, 255), width=36)
    ccd.rectangle([32, 32, aw - 32, aw - 32], outline=(240, 200, 145, 255), width=12)
    ccd.ellipse([aw // 2 - 220, aw // 2 - 220, aw // 2 + 220, aw // 2 + 220], outline=(255, 165, 58, 240), width=10)
    cc.save(os.path.join(TEX_DIR, "arena_canyon_floor.png"))

    # Arena 3: Citadel Thunderdome (Scorched obsidian war-iron slabs + spiked gear crest)
    ct = Image.new("RGBA", (aw, aw), (26, 22, 24, 255))
    ctd = ImageDraw.Draw(ct)
    for g in range(0, aw, 128):
        ctd.line([(g, 0), (g, aw)], fill=(78, 52, 32, 255), width=6)
        ctd.line([(0, g), (aw, g)], fill=(78, 52, 32, 255), width=6)
    ctd.rectangle([24, 24, aw - 24, aw - 24], outline=(228, 62, 38, 255), width=16)
    ctd.ellipse([aw // 2 - 260, aw // 2 - 260, aw // 2 + 260, aw // 2 + 260], fill=(38, 20, 18, 255), outline=(245, 178, 48, 255), width=14)
    ct.save(os.path.join(TEX_DIR, "arena_citadel_floor.png"))

    # Wasteland Open-World Terrain
    wt = Image.new("RGBA", (aw, aw), (132, 88, 54, 255))
    wtd = ImageDraw.Draw(wt)
    random.seed(808)
    for _ in range(420):
        x, y = random.randint(0, aw), random.randint(0, aw)
        rw, rh = random.randint(18, 95), random.randint(10, 55)
        col = random.choice([(112, 72, 44, 255), (154, 108, 68, 255), (92, 60, 38, 255)])
        wtd.ellipse([x - rw, y - rh, x + rw, y + rh], fill=col)
    # Tire tracks & rusty road veins leading between hubs
    wtd.line([(aw // 2, 0), (aw // 2, aw)], fill=(96, 68, 46, 255), width=36)
    wtd.line([(0, aw // 2), (aw, aw // 2)], fill=(96, 68, 46, 255), width=36)
    wtd.ellipse([aw // 2 - 140, aw // 2 - 140, aw // 2 + 140, aw // 2 + 140], outline=(168, 124, 72, 255), width=18)
    wt.save(os.path.join(TEX_DIR, "wasteland_terrain.png"))

    # Garage Foundry Deck (Oiled steel + amber ember turntable)
    gr = Image.new("RGBA", (aw, aw), (26, 20, 17, 255))
    grd = ImageDraw.Draw(gr)
    for g in range(0, aw, 64):
        grd.line([(g, 0), (g, aw)], fill=(48, 36, 28, 255), width=2)
        grd.line([(0, g), (aw, g)], fill=(48, 36, 28, 255), width=2)
    grd.ellipse([230, 230, aw - 230, aw - 230], outline=(255, 132, 32, 255), width=12)
    grd.ellipse([285, 285, aw - 285, aw - 285], outline=(218, 165, 62, 230), width=6)
    gr.save(os.path.join(TEX_DIR, "garage_floor_grid.png"))

    # Jumbotron Stencil Banner
    bb = Image.new("RGBA", (1024, 256), (26, 18, 14, 255))
    bd = ImageDraw.Draw(bb)
    for x in range(-256, 1280, 64):
        bd.polygon([(x, 0), (x + 28, 0), (x - 40, 36), (x - 68, 36)], fill=(238, 164, 34, 255))
        bd.polygon([(x, 220), (x + 28, 220), (x - 40, 256), (x - 68, 256)], fill=(238, 164, 34, 255))
    bd.rectangle([10, 44, 1014, 212], fill=(22, 16, 14, 255), outline=(255, 124, 28, 255), width=6)
    for x in range(60, 964, 42):
        h_b = 26 + int(56 * abs(math.sin(x * 0.04)))
        bd.rectangle([x, 128 - h_b, x + 22, 128 + h_b], fill=(255, 142, 38, 210) if (x // 42) % 2 == 0 else (218, 176, 86, 180))
    bb.save(os.path.join(TEX_DIR, "arena_billboard.png"))


# ==============================================================================
# 3. MAD MAX RIVETED STEEL UI KIT & NPC PORTRAITS
# ==============================================================================
def chamfer_poly(w, h, c_tl, c_tr, c_br, c_bl, inset=0):
    x0, y0 = inset, inset
    x1, y1 = w - 1 - inset, h - 1 - inset
    return [
        (x0 + c_tl, y0), (x1 - c_tr, y0), (x1, y0 + c_tr), (x1, y1 - c_br),
        (x1 - c_br, y1), (x0 + c_bl, y1), (x0, y1 - c_bl), (x0, y0 + c_tl),
    ]


def draw_rivets(draw, w, h):
    for rx, ry in ((14, 28), (28, 14), (w - 15, 22), (w - 22, h - 15), (22, h - 15), (15, h - 24)):
        draw.ellipse([rx - 4, ry - 4, rx + 4, ry + 4], fill=(205, 175, 130, 230), outline=(22, 14, 10, 255), width=2)


def generate_madmax_ui_kit():
    # Panels
    for fname, bg_top, bg_bot, rim, hazard in (
        ("ui_panel_rounded.png", (30, 22, 18, 244), (19, 14, 11, 248), (112, 82, 54, 235), False),
        ("ui_panel_accent.png",  (34, 24, 18, 246), (20, 14, 10, 250), (242, 142, 42, 245), True),
    ):
        w = 256
        img = Image.new("RGBA", (w, w), (0, 0, 0, 0))
        poly = chamfer_poly(w, w, 24, 10, 24, 10, inset=2)
        d = ImageDraw.Draw(img)
        d.polygon(poly, fill=bg_top)
        for y in range(18, w - 18, 10):
            d.line([(18, y), (w - 18, y)], fill=(255, 200, 140, 8), width=1)
        d.polygon(poly, outline=rim, width=4)
        d.polygon(chamfer_poly(w, w, 20, 8, 20, 8, inset=8), outline=(255, 196, 120, 32), width=1)
        draw_rivets(d, w, w)
        if hazard:
            d.line([(4, 48), (4, 24), (26, 4), (68, 4)], fill=(255, 178, 48, 255), width=5)
            d.line([(w - 68, w - 4), (w - 26, w - 4), (w - 4, w - 24), (w - 4, w - 48)], fill=(255, 178, 48, 255), width=5)
        img.save(os.path.join(UI_DIR, fname))

    # Buttons (White-tintable metallic plates with bolts)
    for fname, top_c, bot_c, border_c in (
        ("ui_button_primary.png",   (248, 242, 234, 255), (186, 172, 158, 255), (255, 248, 236, 245)),
        ("ui_button_secondary.png", (196, 184, 170, 245), (132, 120, 108, 245), (242, 210, 165, 250)),
    ):
        w, h = 256, 128
        img = Image.new("RGBA", (w, h), (0, 0, 0, 0))
        poly = chamfer_poly(w, h, 20, 8, 20, 8, inset=2)
        mask = Image.new("L", (w, h), 0)
        ImageDraw.Draw(mask).polygon(poly, fill=255)
        grad = Image.new("RGBA", (w, h))
        gd = ImageDraw.Draw(grad)
        for y in range(h):
            t = y / max(1, h - 1)
            gd.line([(0, y), (w, y)], fill=tuple(int(top_c[i] * (1 - t) + bot_c[i] * t) for i in range(4)))
        img.paste(grad, (0, 0), mask)
        d = ImageDraw.Draw(img)
        d.polygon(poly, outline=border_c, width=4)
        d.line([(26, 6), (w - 14, 6)], fill=(255, 255, 255, 235), width=3)
        draw_rivets(d, w, h)
        img.save(os.path.join(UI_DIR, fname))

    # Pressure-gauge meters
    bw, bh = 256, 64
    bg = Image.new("RGBA", (bw, bh), (0, 0, 0, 0))
    d = ImageDraw.Draw(bg)
    d.polygon(chamfer_poly(bw, bh, 10, 4, 10, 4, inset=2), fill=(24, 18, 14, 245), outline=(128, 92, 56, 230), width=3)
    bg.save(os.path.join(UI_DIR, "ui_bar_bg.png"))

    fl = Image.new("RGBA", (bw, bh), (0, 0, 0, 0))
    fd = ImageDraw.Draw(fl)
    fd.polygon(chamfer_poly(bw, bh, 8, 3, 8, 3, inset=4), fill=(255, 248, 236, 255))
    for x in range(28, bw - 16, 28):
        fd.line([(x, 8), (x - 6, bh - 8)], fill=(180, 150, 120, 75), width=2)
    fl.save(os.path.join(UI_DIR, "ui_bar_fill.png"))

    # Bolted Gear-Wheel Tactical Joystick
    s = 256
    ring = Image.new("RGBA", (s, s), (0, 0, 0, 0))
    rd = ImageDraw.Draw(ring)
    c = s // 2
    rd.ellipse([10, 10, s - 10, s - 10], fill=(24, 18, 14, 185), outline=(255, 152, 48, 235), width=6)
    rd.ellipse([28, 28, s - 28, s - 28], outline=(218, 165, 62, 130), width=2)
    for deg in range(0, 360, 45):
        rad = math.radians(deg)
        x0, y0 = c + int(102 * math.cos(rad)), c + int(102 * math.sin(rad))
        rd.ellipse([x0 - 5, y0 - 5, x0 + 5, y0 + 5], fill=(245, 195, 110, 240))
    ring.save(os.path.join(UI_DIR, "ui_joystick_ring.png"))

    ks = 128
    knob = Image.new("RGBA", (ks, ks), (0, 0, 0, 0))
    kd = ImageDraw.Draw(knob)
    kd.ellipse([6, 6, ks - 6, ks - 6], fill=(235, 185, 125, 245), outline=(255, 125, 28, 255), width=6)
    kd.ellipse([24, 24, ks - 24, ks - 24], fill=(42, 30, 22, 255), outline=(255, 176, 62, 240), width=3)
    kd.ellipse([46, 46, ks - 46, ks - 46], fill=(255, 138, 32, 255))
    knob.save(os.path.join(UI_DIR, "ui_joystick_knob.png"))

    # Wasteland Gear-Skull-Fist Badge
    img = Image.new("RGBA", (s, s), (0, 0, 0, 0))
    ld = ImageDraw.Draw(img)
    for deg in range(0, 360, 30):
        a = math.radians(deg)
        ld.polygon([
            (c + int(118 * math.cos(a - 0.1)), c + int(118 * math.sin(a - 0.1))),
            (c + int(118 * math.cos(a + 0.1)), c + int(118 * math.sin(a + 0.1))),
            (c + int(94 * math.cos(a + 0.16)), c + int(94 * math.sin(a + 0.16))),
            (c + int(94 * math.cos(a - 0.16)), c + int(94 * math.sin(a - 0.16))),
        ], fill=(215, 140, 42, 255))
    ld.ellipse([26, 26, s - 26, s - 26], fill=(26, 18, 14, 255), outline=(255, 165, 42, 255), width=7)
    ld.rounded_rectangle([c - 44, c - 26, c + 44, c + 44], radius=12, fill=(224, 208, 184, 255), outline=(20, 14, 10, 255), width=5)
    for kx in (-30, -10, 10, 30):
        ld.polygon([(c + kx - 8, c - 24), (c + kx + 8, c - 24), (c + kx, c - 56)], fill=(255, 140, 32, 255))
    img.save(os.path.join(UI_DIR, "ui_logo_badge.png"))

    # 4 Stylized Wasteland NPC Portraits
    specs = [
        ("npc_vex.png",      (56, 36, 24, 255), (255, 158, 42, 255), (68, 224, 212, 255), "goggles"),
        ("npc_crankjaw.png", (62, 28, 22, 255), (228, 86, 38, 255),  (255, 178, 48, 255), "jaw"),
        ("npc_valkyrie.png", (42, 34, 44, 255), (242, 184, 72, 255), (255, 122, 38, 255), "scarf"),
        ("npc_krom.png",     (48, 20, 18, 255), (245, 58, 38, 255),  (255, 196, 56, 255), "crown"),
    ]
    for pname, bg_c, acc_c, eye_c, style in specs:
        pimg = Image.new("RGBA", (256, 256), bg_c)
        pd = ImageDraw.Draw(pimg)
        pd.rectangle([6, 6, 250, 250], outline=acc_c, width=6)
        # Shoulders / Wasteland Armor
        pd.polygon([(34, 250), (64, 178), (192, 178), (222, 250)], fill=(78, 62, 50, 255), outline=(24, 16, 12, 255), width=4)
        # Head silhouette
        pd.rounded_rectangle([76, 62, 180, 176], radius=28, fill=(192, 152, 120, 255), outline=(28, 18, 12, 255), width=4)
        if style == "goggles":
            pd.rounded_rectangle([72, 90, 124, 124], radius=10, fill=(32, 28, 26, 255), outline=acc_c, width=4)
            pd.rounded_rectangle([132, 90, 184, 124], radius=10, fill=(32, 28, 26, 255), outline=acc_c, width=4)
            pd.ellipse([86, 98, 110, 116], fill=eye_c)
            pd.ellipse([146, 98, 170, 116], fill=eye_c)
        elif style == "jaw":
            pd.polygon([(74, 126), (182, 126), (170, 182), (86, 182)], fill=(96, 88, 82, 255), outline=(20, 14, 10, 255), width=4)
            for gx in (96, 114, 132, 150):
                pd.line([(gx, 134), (gx, 172)], fill=(26, 20, 16, 255), width=4)
            pd.rectangle([90, 98, 116, 112], fill=eye_c)
            pd.rectangle([140, 98, 166, 112], fill=eye_c)
        elif style == "scarf":
            pd.polygon([(66, 124), (190, 124), (198, 198), (58, 198)], fill=(158, 52, 34, 255), outline=(28, 14, 10, 255), width=3)
            pd.rectangle([88, 96, 116, 110], fill=eye_c)
            pd.rectangle([140, 96, 168, 110], fill=eye_c)
        elif style == "crown":
            for sx in (80, 104, 128, 152, 176):
                pd.polygon([(sx - 10, 68), (sx + 10, 68), (sx, 28)], fill=acc_c, outline=(24, 14, 10, 255), width=3)
            pd.polygon([(74, 132), (182, 132), (168, 180), (88, 180)], fill=(48, 42, 40, 255))
            pd.polygon([(84, 96), (118, 106), (88, 114)], fill=eye_c)
            pd.polygon([(172, 96), (138, 106), (168, 114)], fill=eye_c)
        pimg.save(os.path.join(PORTRAITS_DIR, pname))


if __name__ == "__main__":
    obj_files = sorted(f for f in os.listdir(PARTS_DIR) if f.endswith(".obj"))
    welded = 0
    for fn in obj_files:
        weld_madmax_details_to_obj(os.path.join(PARTS_DIR, fn))
        welded += 1
    generate_madmax_textures()
    generate_madmax_ui_kit()
    print(f"Mad Max overhaul complete: welded {welded} OBJ meshes, regenerated all wasteland textures, UI sprites, and 4 NPC portraits.")
