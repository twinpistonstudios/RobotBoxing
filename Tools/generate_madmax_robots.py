import math
import os
import random
from PIL import Image, ImageDraw, ImageFilter

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
MODELS_PARTS_DIR = os.path.join(ROOT, "Assets", "Art", "Models", "Parts")
TEXTURES_DIR = os.path.join(ROOT, "Assets", "Art", "Textures")

os.makedirs(MODELS_PARTS_DIR, exist_ok=True)
os.makedirs(TEXTURES_DIR, exist_ok=True)

MAT_NAMES = ["Armor", "Gunmetal", "Emissive", "Trim"]


def rot_euler_deg(px, py, pz, rx=0.0, ry=0.0, rz=0.0):
    if rx != 0.0:
        a = math.radians(rx)
        ca, sa = math.cos(a), math.sin(a)
        py, pz = py * ca - pz * sa, py * sa + pz * ca
    if ry != 0.0:
        a = math.radians(ry)
        ca, sa = math.cos(a), math.sin(a)
        px, pz = px * ca + pz * sa, -px * sa + pz * ca
    if rz != 0.0:
        a = math.radians(rz)
        ca, sa = math.cos(a), math.sin(a)
        px, py = px * ca - py * sa, px * sa + py * ca
    return px, py, pz


def v_norm(x, y, z):
    ln = math.sqrt(x * x + y * y + z * z)
    if ln < 1e-8:
        return (0.0, 1.0, 0.0)
    return (x / ln, y / ln, z / ln)


def v_cross(a, b):
    return (
        a[1] * b[2] - a[2] * b[1],
        a[2] * b[0] - a[0] * b[2],
        a[0] * b[1] - a[1] * b[0],
    )


def ortho_basis(fwd):
    fx, fy, fz = v_norm(*fwd)
    ref = (1.0, 0.0, 0.0) if abs(fx) < 0.8 else (0.0, 1.0, 0.0)
    # Right-handed basis: u x v = fwd
    u = v_norm(*v_cross(ref, (fx, fy, fz)))
    v = v_norm(*v_cross((fx, fy, fz), u))
    return u, v, (fx, fy, fz)


class ScrapMeshBuilder:
    def __init__(self, seed_name="part"):
        self.verts = []
        self.faces = []  # (i0, i1, i2, mat_idx)
        self.rng = random.Random(seed_name)

    def add_vert(self, x, y, z):
        self.verts.append((float(x), float(y), float(z)))
        return len(self.verts) - 1

    def add_transformed_pts(self, local_pts, cx, cy, cz, rx=0.0, ry=0.0, rz=0.0):
        idx = []
        has_rot = (rx != 0.0 or ry != 0.0 or rz != 0.0)
        for px, py, pz in local_pts:
            if has_rot:
                px, py, pz = rot_euler_deg(px, py, pz, rx, ry, rz)
            idx.append(self.add_vert(cx + px, cy + py, cz + pz))
        return idx

    def add_tri(self, a, b, c, mat=0):
        if a != b and b != c and a != c:
            self.faces.append((a, b, c, mat))

    def add_quad(self, a, b, c, d, mat=0):
        self.add_tri(a, b, c, mat)
        self.add_tri(a, c, d, mat)

    def add_scrap_plate(self, cx, cy, cz, sx, sy, sz, rx=0.0, ry=0.0, rz=0.0,
                        dent=0.014, taper_top=1.0, taper_front=1.0, skew_y=0.0,
                        rivets=True, mat=0, rivet_mat=3, mirrored=False):
        if mirrored and abs(cx) > 1e-4:
            self.add_scrap_plate(cx, cy, cz, sx, sy, sz, rx, ry, rz, dent, taper_top, taper_front, skew_y, rivets, mat, rivet_mat, False)
            self.add_scrap_plate(-cx, cy, cz, sx, sy, sz, rx, -ry, -rz, dent, taper_top, taper_front, -skew_y, rivets, mat, rivet_mat, False)
            return

        hx, hy, hz = sx * 0.5, sy * 0.5, sz * 0.5
        base_corners = [
            (-hx, -hy, -hz), (hx, -hy, -hz), (hx, hy, -hz), (-hx, hy, -hz),
            (-hx, -hy, hz), (hx, -hy, hz), (hx, hy, hz), (-hx, hy, hz),
        ]
        pts = []
        for i, (px, py, pz) in enumerate(base_corners):
            t = taper_top if py > 0 else 1.0
            tf = taper_front if pz > 0 else 1.0
            dx = self.rng.uniform(-dent, dent) if dent > 0 else 0.0
            dy = self.rng.uniform(-dent, dent) + (skew_y if px > 0 else -skew_y)
            dz = self.rng.uniform(-dent, dent) if dent > 0 else 0.0
            pts.append((px * t * tf + dx, py + dy, pz * t + dz))

        idx = self.add_transformed_pts(pts, cx, cy, cz, rx, ry, rz)
        self.add_quad(idx[0], idx[3], idx[2], idx[1], mat)
        self.add_quad(idx[4], idx[5], idx[6], idx[7], mat)
        self.add_quad(idx[0], idx[4], idx[7], idx[3], mat)
        self.add_quad(idx[1], idx[2], idx[6], idx[5], mat)
        self.add_quad(idx[3], idx[7], idx[6], idx[2], mat)
        self.add_quad(idx[0], idx[1], idx[5], idx[4], mat)

        if rivets and sx >= 0.14 and sy >= 0.12:
            inset_x = hx * 0.72 * min(1.0, taper_top)
            inset_y = hy * 0.72
            r_rad = max(0.011, min(0.022, min(sx, sy) * 0.08))
            for rx_off in (-inset_x, inset_x):
                for ry_off in (-inset_y, inset_y):
                    lx, ly, lz = rx_off, ry_off, hz + r_rad * 0.35
                    if rx != 0.0 or ry != 0.0 or rz != 0.0:
                        lx, ly, lz = rot_euler_deg(lx, ly, lz, rx, ry, rz)
                    self.add_sphere(cx + lx, cy + ly, cz + lz, r_rad, r_rad, r_rad * 0.7, u_segs=6, v_segs=4, mat=rivet_mat)

    def add_wedge(self, cx, cy, cz, sx, sy, sz, slope="front", ratio=0.32,
                  rx=0.0, ry=0.0, rz=0.0, mat=0, mirrored=False):
        if mirrored and abs(cx) > 1e-4:
            self.add_wedge(cx, cy, cz, sx, sy, sz, slope, ratio, rx, ry, rz, mat, False)
            self.add_wedge(-cx, cy, cz, sx, sy, sz, slope, ratio, rx, -ry, -rz, mat, False)
            return
        hx, hy, hz = sx * 0.5, sy * 0.5, sz * 0.5
        pts = [
            [-hx, -hy, -hz], [hx, -hy, -hz], [hx, hy, -hz], [-hx, hy, -hz],
            [-hx, -hy, hz], [hx, -hy, hz], [hx, hy, hz], [-hx, hy, hz],
        ]
        if slope == "front":
            for k in (6, 7):
                pts[k][1] = -hy + sy * ratio
        elif slope == "back":
            for k in (2, 3):
                pts[k][1] = -hy + sy * ratio
        elif slope == "top_z":
            for k in (2, 3, 6, 7):
                pts[k][2] *= ratio
        elif slope == "chin":
            for k in (0, 1, 4, 5):
                pts[k][0] *= ratio
        elif slope == "blade_x":
            for k in (4, 5, 6, 7):
                pts[k][0] *= ratio
        idx = self.add_transformed_pts(pts, cx, cy, cz, rx, ry, rz)
        self.add_quad(idx[0], idx[3], idx[2], idx[1], mat)
        self.add_quad(idx[4], idx[5], idx[6], idx[7], mat)
        self.add_quad(idx[0], idx[4], idx[7], idx[3], mat)
        self.add_quad(idx[1], idx[2], idx[6], idx[5], mat)
        self.add_quad(idx[3], idx[7], idx[6], idx[2], mat)
        self.add_quad(idx[0], idx[1], idx[5], idx[4], mat)

    def add_cylinder(self, cx, cy, cz, r_bottom, r_top, height, segs=10, axis="y",
                     rx=0.0, ry=0.0, rz=0.0, mat=0, mirrored=False):
        if mirrored and abs(cx) > 1e-4:
            self.add_cylinder(cx, cy, cz, r_bottom, r_top, height, segs, axis, rx, ry, rz, mat, False)
            self.add_cylinder(-cx, cy, cz, r_bottom, r_top, height, segs, axis, rx, -ry, -rz, mat, False)
            return
        hy = height * 0.5
        has_rot = (rx != 0.0 or ry != 0.0 or rz != 0.0)

        def make_pt(angle, rad, h):
            a = rad * math.cos(angle)
            b = rad * math.sin(angle)
            if axis == "y":
                lx, ly, lz = a, h, b
            elif axis == "z":
                lx, ly, lz = a, b, h
            else:
                lx, ly, lz = h, b, a
            if has_rot:
                lx, ly, lz = rot_euler_deg(lx, ly, lz, rx, ry, rz)
            return (cx + lx, cy + ly, cz + lz)

        r_bot, r_up = [], []
        for s in range(segs):
            ang = (2.0 * math.pi * s) / segs
            r_bot.append(self.add_vert(*make_pt(ang, max(0.002, r_bottom), -hy)))
            r_up.append(self.add_vert(*make_pt(ang, max(0.002, r_top), hy)))

        for s in range(segs):
            sn = (s + 1) % segs
            self.add_quad(r_bot[s], r_bot[sn], r_up[sn], r_up[s], mat)

        bot_c = self.add_vert(*make_pt(0.0, 0.0, -hy))
        top_c = self.add_vert(*make_pt(0.0, 0.0, hy))
        for s in range(segs):
            sn = (s + 1) % segs
            self.add_tri(bot_c, r_bot[sn], r_bot[s], mat)
            self.add_tri(top_c, r_up[s], r_up[sn], mat)

    def add_sphere(self, cx, cy, cz, rx_s, ry_s, rz_s, u_segs=10, v_segs=6,
                   rx=0.0, ry=0.0, rz=0.0, mat=0, mirrored=False):
        if mirrored and abs(cx) > 1e-4:
            self.add_sphere(cx, cy, cz, rx_s, ry_s, rz_s, u_segs, v_segs, rx, ry, rz, mat, False)
            self.add_sphere(-cx, cy, cz, rx_s, ry_s, rz_s, u_segs, v_segs, rx, -ry, -rz, mat, False)
            return
        has_rot = (rx != 0.0 or ry != 0.0 or rz != 0.0)

        def pt(lx, ly, lz):
            if has_rot:
                lx, ly, lz = rot_euler_deg(lx, ly, lz, rx, ry, rz)
            return self.add_vert(cx + lx, cy + ly, cz + lz)

        top = pt(0, ry_s, 0)
        bot = pt(0, -ry_s, 0)
        rings = []
        for v in range(1, v_segs):
            phi = math.pi * v / v_segs
            y = math.cos(phi) * ry_s
            rr = math.sin(phi)
            ring = [pt(math.cos(2 * math.pi * u / u_segs) * rr * rx_s, y, math.sin(2 * math.pi * u / u_segs) * rr * rz_s)
                    for u in range(u_segs)]
            rings.append(ring)

        for u in range(u_segs):
            un = (u + 1) % u_segs
            self.add_tri(top, rings[0][un], rings[0][u], mat)
            self.add_tri(bot, rings[-1][u], rings[-1][un], mat)
        for r in range(len(rings) - 1):
            r0, r1 = rings[r], rings[r + 1]
            for u in range(u_segs):
                un = (u + 1) % u_segs
                self.add_quad(r0[u], r0[un], r1[un], r1[u], mat)

    def add_beam(self, p0, p1, r_w, r_d, mat=1, mirrored=False):
        if mirrored and (abs(p0[0]) > 1e-4 or abs(p1[0]) > 1e-4):
            self.add_beam(p0, p1, r_w, r_d, mat, False)
            self.add_beam((-p0[0], p0[1], p0[2]), (-p1[0], p1[1], p1[2]), r_w, r_d, mat, False)
            return
        dx, dy, dz = p1[0] - p0[0], p1[1] - p0[1], p1[2] - p0[2]
        if dx * dx + dy * dy + dz * dz < 1e-7:
            return
        u, v, _ = ortho_basis((dx, dy, dz))

        def mk(org, su, sv):
            return self.add_vert(
                org[0] + su * u[0] * r_w + sv * v[0] * r_d,
                org[1] + su * u[1] * r_w + sv * v[1] * r_d,
                org[2] + su * u[2] * r_w + sv * v[2] * r_d,
            )

        b = [mk(p0, -1, -1), mk(p0, 1, -1), mk(p0, 1, 1), mk(p0, -1, 1)]
        t = [mk(p1, -1, -1), mk(p1, 1, -1), mk(p1, 1, 1), mk(p1, -1, 1)]
        self.add_quad(b[0], b[3], b[2], b[1], mat)
        self.add_quad(t[0], t[1], t[2], t[3], mat)
        self.add_quad(b[0], b[1], t[1], t[0], mat)
        self.add_quad(b[1], b[2], t[2], t[1], mat)
        self.add_quad(b[2], b[3], t[3], t[2], mat)
        self.add_quad(b[3], b[0], t[0], t[3], mat)

    def add_spike(self, base, tip, r_base=0.024, segs=6, mat=3, mirrored=False):
        if mirrored and (abs(base[0]) > 1e-4 or abs(tip[0]) > 1e-4):
            self.add_spike(base, tip, r_base, segs, mat, False)
            self.add_spike((-base[0], base[1], base[2]), (-tip[0], tip[1], tip[2]), r_base, segs, mat, False)
            return
        dx, dy, dz = tip[0] - base[0], tip[1] - base[1], tip[2] - base[2]
        if dx * dx + dy * dy + dz * dz < 1e-7:
            return
        u, v, _ = ortho_basis((dx, dy, dz))
        ring = []
        for i in range(segs):
            ang = 2.0 * math.pi * i / segs
            c, s = math.cos(ang), math.sin(ang)
            ring.append(self.add_vert(
                base[0] + (u[0] * c + v[0] * s) * r_base,
                base[1] + (u[1] * c + v[1] * s) * r_base,
                base[2] + (u[2] * c + v[2] * s) * r_base,
            ))
        v_base = self.add_vert(*base)
        v_tip = self.add_vert(*tip)
        for i in range(segs):
            j = (i + 1) % segs
            self.add_tri(ring[i], ring[j], v_tip, mat)
            self.add_tri(v_base, ring[j], ring[i], mat)

    def add_curved_horn(self, base, dir1, tip, r_base=0.055, mat=3, mat_collar=1, mirrored=False):
        if mirrored:
            self.add_curved_horn(base, dir1, tip, r_base, mat, mat_collar, False)
            self.add_curved_horn((-base[0], base[1], base[2]), (-dir1[0], dir1[1], dir1[2]), (-tip[0], tip[1], tip[2]), r_base, mat, mat_collar, False)
            return
        self.add_spike(base, dir1, r_base, segs=6, mat=mat_collar)
        self.add_spike(dir1, tip, r_base * 0.65, segs=6, mat=mat)

    def add_rebar_cage(self, p_list_pairs, rad=0.014, mat=1):
        for p0, p1 in p_list_pairs:
            self.add_beam(p0, p1, rad, rad, mat=mat)

    def add_chain_wrap(self, cx, cy, cz, rx_rad, rz_rad, links=10, axis="y", link_thick=0.016,
                       rx=0.0, ry=0.0, rz=0.0, mat=1, mirrored=False):
        if mirrored and abs(cx) > 1e-4:
            self.add_chain_wrap(cx, cy, cz, rx_rad, rz_rad, links, axis, link_thick, rx, ry, rz, mat, False)
            self.add_chain_wrap(-cx, cy, cz, rx_rad, rz_rad, links, axis, link_thick, rx, -ry, -rz, mat, False)
            return
        pts = []
        for i in range(links):
            ang = 2.0 * math.pi * i / links
            a = math.cos(ang) * rx_rad
            b = math.sin(ang) * rz_rad
            if axis == "y":
                lx, ly, lz = a, 0.0, b
            elif axis == "z":
                lx, ly, lz = a, b, 0.0
            else:
                lx, ly, lz = 0.0, b, a
            if rx != 0.0 or ry != 0.0 or rz != 0.0:
                lx, ly, lz = rot_euler_deg(lx, ly, lz, rx, ry, rz)
            pts.append((cx + lx, cy + ly, cz + lz))
        for i in range(links):
            p0 = pts[i]
            p1 = pts[(i + 1) % links]
            mid = ((p0[0] + p1[0]) * 0.5, (p0[1] + p1[1]) * 0.5, (p0[2] + p1[2]) * 0.5)
            w = link_thick * (1.25 if i % 2 == 0 else 0.90)
            self.add_beam(p0, p1, w, w * 0.75, mat=mat if i % 2 == 0 else 3)
            if i % 3 == 0:
                self.add_sphere(mid[0], mid[1], mid[2], w * 1.1, w * 1.1, w * 1.1, u_segs=6, v_segs=4, mat=3)

    def add_saw_blade(self, cx, cy, cz, radius=0.18, thick=0.022, teeth=10, axis="x",
                      rx=0.0, ry=0.0, rz=0.0, mat=3, hub_mat=1, mirrored=False):
        if mirrored and abs(cx) > 1e-4:
            self.add_saw_blade(cx, cy, cz, radius, thick, teeth, axis, rx, ry, rz, mat, hub_mat, False)
            self.add_saw_blade(-cx, cy, cz, radius, thick, teeth, axis, rx, -ry, -rz, mat, hub_mat, False)
            return
        self.add_cylinder(cx, cy, cz, radius * 0.72, radius * 0.72, thick, segs=teeth, axis=axis, rx=rx, ry=ry, rz=rz, mat=hub_mat)
        self.add_cylinder(cx, cy, cz, radius * 0.25, radius * 0.25, thick * 1.6, segs=8, axis=axis, rx=rx, ry=ry, rz=rz, mat=1)
        for i in range(teeth):
            ang = 2.0 * math.pi * i / teeth
            bx = math.cos(ang) * radius * 0.66
            by = math.sin(ang) * radius * 0.66
            tx = math.cos(ang + 0.16) * radius * 1.05
            ty = math.sin(ang + 0.16) * radius * 1.05
            if axis == "x":
                b_loc, t_loc = (0.0, by, bx), (0.0, ty, tx)
            elif axis == "y":
                b_loc, t_loc = (bx, 0.0, by), (tx, 0.0, ty)
            else:
                b_loc, t_loc = (bx, by, 0.0), (tx, ty, 0.0)
            if rx != 0.0 or ry != 0.0 or rz != 0.0:
                b_loc = rot_euler_deg(*b_loc, rx, ry, rz)
                t_loc = rot_euler_deg(*t_loc, rx, ry, rz)
            self.add_spike((cx + b_loc[0], cy + b_loc[1], cz + b_loc[2]),
                           (cx + t_loc[0], cy + t_loc[1], cz + t_loc[2]),
                           r_base=radius * 0.14, segs=4, mat=mat)

    def add_exhaust_pipe(self, base, elbow, tip, radius=0.042, mat_pipe=1, mat_tip=3, glow=True, mirrored=False):
        if mirrored and abs(base[0]) > 1e-4:
            self.add_exhaust_pipe(base, elbow, tip, radius, mat_pipe, mat_tip, glow, False)
            self.add_exhaust_pipe((-base[0], base[1], base[2]), (-elbow[0], elbow[1], elbow[2]), (-tip[0], tip[1], tip[2]), radius, mat_pipe, mat_tip, glow, False)
            return
        self.add_beam(base, elbow, radius, radius, mat=mat_pipe)
        self.add_beam(elbow, tip, radius * 0.92, radius * 0.92, mat=mat_pipe)
        # Flared slash-cut heat shield collar near tip
        mid = (elbow[0] * 0.25 + tip[0] * 0.75, elbow[1] * 0.25 + tip[1] * 0.75, elbow[2] * 0.25 + tip[2] * 0.75)
        self.add_beam(mid, tip, radius * 1.24, radius * 1.24, mat=mat_tip)
        if glow:
            self.add_sphere(tip[0], tip[1], tip[2], radius * 0.72, radius * 0.72, radius * 0.72, u_segs=6, v_segs=4, mat=2)

    def add_piston(self, cx, cy, cz, length, r_outer=0.045, r_inner=0.025,
                   rx=0.0, ry=0.0, rz=0.0, mat_body=1, mat_collar=3, mirrored=False):
        if mirrored and abs(cx) > 1e-4:
            self.add_piston(cx, cy, cz, length, r_outer, r_inner, rx, ry, rz, mat_body, mat_collar, False)
            self.add_piston(-cx, cy, cz, length, r_outer, r_inner, rx, -ry, -rz, mat_body, mat_collar, False)
            return
        self.add_cylinder(cx, cy - length * 0.2, cz, r_outer, r_outer, length * 0.55, segs=8, rx=rx, ry=ry, rz=rz, mat=mat_body)
        self.add_cylinder(cx, cy + length * 0.06, cz, r_outer * 1.25, r_outer * 1.25, length * 0.10, segs=8, rx=rx, ry=ry, rz=rz, mat=mat_collar)
        self.add_cylinder(cx, cy + length * 0.22, cz, r_inner, r_inner, length * 0.55, segs=8, rx=rx, ry=ry, rz=rz, mat=1)

    def add_torus_ring(self, cx, cy, cz, major_r, minor_r, segs=14, axis="z",
                       rx=0.0, ry=0.0, rz=0.0, mat=3, mirrored=False):
        if mirrored and abs(cx) > 1e-4:
            self.add_torus_ring(cx, cy, cz, major_r, minor_r, segs, axis, rx, ry, rz, mat, False)
            self.add_torus_ring(-cx, cy, cz, major_r, minor_r, segs, axis, rx, -ry, -rz, mat, False)
            return
        pts = []
        for i in range(segs):
            ang = 2.0 * math.pi * i / segs
            a = math.cos(ang) * major_r
            b = math.sin(ang) * major_r
            if axis == "z":
                lx, ly, lz = a, b, 0.0
            elif axis == "y":
                lx, ly, lz = a, 0.0, b
            else:
                lx, ly, lz = 0.0, b, a
            if rx != 0.0 or ry != 0.0 or rz != 0.0:
                lx, ly, lz = rot_euler_deg(lx, ly, lz, rx, ry, rz)
            pts.append((cx + lx, cy + ly, cz + lz))
        for i in range(segs):
            self.add_beam(pts[i], pts[(i + 1) % segs], minor_r, minor_r, mat=mat)

    def write_obj(self, path, crease_deg=34.0, uv_tile=1.35):
        # Guarantee all 4 submeshes exist cleanly inside origin
        present = {f[3] for f in self.faces}
        for m_idx in range(len(MAT_NAMES)):
            if m_idx not in present:
                a = self.add_vert(-0.0012, 0.0, -0.0012)
                b = self.add_vert(0.0012, 0.0, -0.0012)
                c = self.add_vert(0.0, 0.0012, 0.0012)
                self.add_tri(a, b, c, m_idx)

        lines = [
            "# Iron Knuckle Wasteland Scrap-Metal Mecha\n",
            "mtllib iron_knuckle_parts.mtl\n",
        ]
        for vx, vy, vz in self.verts:
            lines.append(f"v {vx:.5f} {vy:.5f} {vz:.5f}\n")

        face_norms = []
        vert_faces = [[] for _ in self.verts]
        for f_idx, (a, b, c, _) in enumerate(self.faces):
            va, vb, vc = self.verts[a], self.verts[b], self.verts[c]
            ux, uy, uz = vb[0] - va[0], vb[1] - va[1], vb[2] - va[2]
            wx, wy, wz = vc[0] - va[0], vc[1] - va[1], vc[2] - va[2]
            nx = uy * wz - uz * wy
            ny = uz * wx - ux * wz
            nz = ux * wy - uy * wx
            ln = math.sqrt(nx * nx + ny * ny + nz * nz)
            if ln > 1e-8:
                fnx, fny, fnz = nx / ln, ny / ln, nz / ln
            else:
                fnx, fny, fnz = 0.0, 1.0, 0.0
            face_norms.append((fnx, fny, fnz, ln))
            vert_faces[a].append(f_idx)
            vert_faces[b].append(f_idx)
            vert_faces[c].append(f_idx)

        cos_thresh = math.cos(math.radians(crease_deg))
        norm_list = []
        corner_tmp = [[0, 0, 0] for _ in self.faces]
        for v_idx, inc in enumerate(vert_faces):
            if not inc:
                continue
            for f_i in inc:
                fnx, fny, fnz, w_i = face_norms[f_i]
                ax, ay, az = fnx * w_i, fny * w_i, fnz * w_i
                for f_j in inc:
                    if f_i == f_j:
                        continue
                    jnx, jny, jnz, w_j = face_norms[f_j]
                    if fnx * jnx + fny * jny + fnz * jnz >= cos_thresh:
                        ax += jnx * w_j
                        ay += jny * w_j
                        az += jnz * w_j
                sn = v_norm(ax, ay, az)
                norm_list.append(sn)
                vn_id = len(norm_list)
                fa, fb, fc, _ = self.faces[f_i]
                if fa == v_idx:
                    corner_tmp[f_i][0] = vn_id
                elif fb == v_idx:
                    corner_tmp[f_i][1] = vn_id
                else:
                    corner_tmp[f_i][2] = vn_id

        uv_list = []
        uv_indices = []
        for f_idx, (a, b, c, _) in enumerate(self.faces):
            fnx, fny, fnz, _ = face_norms[f_idx]
            ax, ay, az = abs(fnx), abs(fny), abs(fnz)
            c_uvs = []
            for vi in (a, b, c):
                vx, vy, vz = self.verts[vi]
                if ax >= ay and ax >= az:
                    u, v = vz * uv_tile + 0.5, vy * uv_tile + 0.5
                elif ay >= ax and ay >= az:
                    u, v = vx * uv_tile + 0.5, vz * uv_tile + 0.5
                else:
                    u, v = vx * uv_tile + 0.5, vy * uv_tile + 0.5
                uv_list.append((u, v))
                c_uvs.append(len(uv_list))
            uv_indices.append(c_uvs)

        for u, v in uv_list:
            lines.append(f"vt {u:.4f} {v:.4f}\n")
        for nx, ny, nz in norm_list:
            lines.append(f"vn {nx:.5f} {ny:.5f} {nz:.5f}\n")

        for m_idx, m_name in enumerate(MAT_NAMES):
            lines.append(f"usemtl {m_name}\n")
            for f_idx, (a, b, c, fm) in enumerate(self.faces):
                if fm == m_idx:
                    ua, ub, uc = uv_indices[f_idx]
                    na, nb, nc = corner_tmp[f_idx]
                    lines.append(f"f {a+1}/{ua}/{na} {b+1}/{ub}/{nb} {c+1}/{uc}/{nc}\n")

        with open(path, "w", encoding="utf-8") as f:
            f.writelines(lines)


# ==============================================================================
# 1. SAVAGE MAD MAX SKELETONS (12 FAMILIES x 3 = 36 + 3 FALLBACKS)
# ==============================================================================
def build_madmax_skeletons():
    specs = [
        # slug, waistW, hipBulk, padScale, padWing, spikes, saw, chain, armBulk
        ("brawler",       0.54, 1.00, 1.04, 0.00, 3, False, True,  1.00),
        ("scrap_exo",     0.50, 0.94, 1.00, 0.05, 4, False, True,  0.96),
        ("volt_runner",   0.46, 0.88, 0.96, 0.10, 3, False, False, 0.88),
        ("gorilla",       0.64, 1.18, 1.26, 0.06, 4, True,  True,  1.24),
        ("sumo",          0.68, 1.26, 1.22, 0.02, 3, False, True,  1.20),
        ("mantis",        0.43, 0.82, 0.92, 0.16, 2, True,  False, 0.84),
        ("shogun",        0.56, 1.05, 1.16, 0.14, 4, False, False, 1.05),
        ("furnace",       0.60, 1.14, 1.18, 0.05, 4, True,  True,  1.15),
        ("arachnid",      0.48, 0.95, 1.06, 0.12, 5, True,  False, 0.92),
        ("valkyrie",      0.46, 0.88, 1.10, 0.18, 3, False, False, 0.90),
        ("dreadnought",   0.66, 1.26, 1.34, 0.06, 5, True,  True,  1.26),
        ("apex_sovereign",0.58, 1.12, 1.26, 0.16, 5, True,  True,  1.10),
    ]

    for slug, ww, hb, ps, pw, spk, has_saw, has_chain, ab in specs:
        # 1) PELVIS: bolted girder frame + iron codpiece plow + hanging chain skirt
        m = ScrapMeshBuilder(f"pelvis_{slug}")
        m.add_scrap_plate(0, 0.0, 0, ww, 0.24 * hb, 0.40 * hb, dent=0.012, rivets=False, mat=1)
        m.add_sphere(ww * 0.42, -0.04, 0, 0.11 * hb, 0.11 * hb, 0.11 * hb, mat=1, mirrored=True)
        m.add_wedge(0, 0.0, 0.18 * hb, ww * 0.56, 0.24 * hb, 0.16 * hb, slope="chin", ratio=0.45, mat=0)
        m.add_scrap_plate(0, 0.04, 0.24 * hb, ww * 0.34, 0.12 * hb, 0.06, dent=0.008, mat=3)
        m.add_spike((0, 0.02, 0.27 * hb), (0, -0.02, 0.36 * hb), r_base=0.032, mat=3)
        m.add_scrap_plate(0, 0.05, 0.26 * hb, 0.12 * hb, 0.04 * hb, 0.04, dent=0.0, rivets=False, mat=2)
        m.add_scrap_plate(ww * 0.48, -0.03, 0, 0.11 * hb, 0.24 * hb, 0.36 * hb, rz=14.0, dent=0.014, mat=0, mirrored=True)
        m.add_spike((ww * 0.54, 0.04, 0.12), (ww * 0.64, 0.09, 0.16), r_base=0.022, mat=3, mirrored=True)
        if has_chain:
            m.add_chain_wrap(0, -0.08, 0.02, ww * 0.52, 0.23 * hb, links=12, axis="y", link_thick=0.018, mat=1)
        m.add_piston(ww * 0.26, 0.02, -0.18 * hb, 0.26 * hb, r_outer=0.038, rx=-8.0, mirrored=True)

        p_path = os.path.join(MODELS_PARTS_DIR, f"skel_{slug}_pelvis.obj")
        m.write_obj(p_path)
        if slug == "brawler":
            m.write_obj(os.path.join(MODELS_PARTS_DIR, "pelvis_hip.obj"))

        # 2) SHOULDER PAD: raw welded bulldozer/tractor pauldron + spikes + rebar cage / buzzsaw
        m = ScrapMeshBuilder(f"shoulder_{slug}")
        m.add_sphere(0.02, -0.01, 0, 0.125 * ps, 0.125 * ps, 0.125 * ps, mat=1)
        m.add_scrap_plate(-0.04, 0.05, 0, 0.32 * ps, 0.22 * ps, 0.32 * ps, rz=16.0, dent=0.018, taper_top=0.86, mat=0)
        # Welded rebar roll-cage over pauldron
        m.add_beam((-0.18 * ps, 0.12 * ps, 0.17 * ps), (0.08 * ps, 0.16 * ps, 0.17 * ps), 0.016, 0.016, mat=1)
        m.add_beam((-0.18 * ps, 0.12 * ps, -0.17 * ps), (0.08 * ps, 0.16 * ps, -0.17 * ps), 0.016, 0.016, mat=1)
        m.add_beam((-0.18 * ps, 0.12 * ps, -0.17 * ps), (-0.18 * ps, 0.12 * ps, 0.17 * ps), 0.016, 0.016, mat=3)
        m.add_scrap_plate(-0.05, 0.05, 0.16 * ps, 0.16 * ps, 0.05 * ps, 0.04, rz=16.0, dent=0.0, rivets=False, mat=2)
        if pw > 0.02:
            m.add_wedge(-0.18 * ps, 0.13 * ps, 0, 0.18 + pw, 0.08, 0.28 * ps, slope="blade_x", ratio=0.35, rz=24.0, mat=3)
        for si in range(spk):
            zoff = (si - (spk - 1) * 0.5) * 0.095
            m.add_spike((-0.10 * ps, 0.15 * ps, zoff), (-0.22 * ps - (si % 2) * 0.04, 0.28 * ps, zoff * 1.15), r_base=0.028, mat=3 if si % 2 == 0 else 1)
        if has_saw:
            m.add_saw_blade(-0.20 * ps, 0.05, 0, radius=0.14 * ps, thick=0.02, teeth=8, axis="x", rz=14.0, mat=3, hub_mat=1)
        elif has_chain:
            m.add_chain_wrap(-0.04, 0.02, 0, 0.18 * ps, 0.18 * ps, links=8, axis="y", link_thick=0.014, rz=16.0, mat=1)

        s_path = os.path.join(MODELS_PARTS_DIR, f"skel_{slug}_shoulder.obj")
        m.write_obj(s_path)
        if slug == "brawler":
            m.write_obj(os.path.join(MODELS_PARTS_DIR, "shoulder_pad.obj"))

        # 3) UPPER ARM: exposed dual hydraulic shock rams + chained steel bicep splint + heavy elbow drum
        m = ScrapMeshBuilder(f"upperarm_{slug}")
        m.add_cylinder(0, -0.22, 0, 0.088 * ab, 0.102 * ab, 0.44, segs=10, mat=1)
        m.add_piston(-0.08 * ab, -0.22, -0.04, 0.36, r_outer=0.035, mirrored=True)
        m.add_scrap_plate(0, -0.20, 0.02, 0.25 * ab, 0.22, 0.23 * ab, dent=0.014, mat=0)
        m.add_chain_wrap(0, -0.20, 0, 0.145 * ab, 0.145 * ab, links=10, axis="y", link_thick=0.015, mat=1)
        m.add_spike((0.0, -0.20, 0.13 * ab), (0.0, -0.18, 0.21 * ab), r_base=0.024, mat=3)
        m.add_scrap_plate(0, -0.20, 0.14 * ab, 0.05 * ab, 0.12, 0.03, dent=0.0, rivets=False, mat=2)
        m.add_cylinder(0, -0.44, 0, 0.11 * ab, 0.11 * ab, 0.24 * ab, segs=10, axis="x", mat=1)
        m.add_spike((0, -0.44, -0.09 * ab), (0, -0.46, -0.20 * ab), r_base=0.028, mat=3)

        u_path = os.path.join(MODELS_PARTS_DIR, f"skel_{slug}_upperarm.obj")
        m.write_obj(u_path)
        if slug == "brawler":
            m.write_obj(os.path.join(MODELS_PARTS_DIR, "upper_arm.obj"))


# ==============================================================================
# 2. 14 SAVAGE MAD MAX HEADS (preserving visor screen slot around z~0.215)
# ==============================================================================
def build_madmax_heads():
    def base_helm(name, w=0.40, h=0.34, d=0.38):
        m = ScrapMeshBuilder(name)
        # Tapered inner iron skull core + sloped welded crown + jaw + spine neck pistons
        m.add_cylinder(0, 0.23, -0.02, w * 0.46, w * 0.39, h, segs=8, mat=1)
        # Angled welded front/side cheek armor plates (keeps z~0.215 clear for visor screen)
        m.add_scrap_plate(w * 0.38, 0.22, -0.01, 0.11, h * 0.85, d * 0.78, ry=16.0, rz=8.0, dent=0.012, mat=0, mirrored=True)
        m.add_scrap_plate(0, 0.39, -0.02, w * 0.84, 0.11, d * 0.88, rx=-10.0, taper_top=0.85, dent=0.012, mat=0)
        m.add_scrap_plate(0, 0.25, -d * 0.44, w * 0.68, h * 0.72, 0.10, rx=12.0, dent=0.010, mat=1)
        m.add_cylinder(0, 0.03, 0, 0.11, 0.14, 0.09, segs=8, mat=1)
        m.add_piston(0.08, 0.14, -d * 0.42, 0.22, r_outer=0.026, rx=14.0, mirrored=True)
        return m

    # 1. Scrap Visor -> Welded Bucket + Rebar Jaw Grille + Bolt Horns + Rear Exhausts
    m = base_helm("head_classic", 0.42, 0.36, 0.38)
    m.add_scrap_plate(0, 0.44, 0.0, 0.18, 0.08, 0.36, dent=0.01, mat=3)
    m.add_rebar_cage([((-0.18, 0.13, 0.22), (0.18, 0.14, 0.22)), ((-0.16, 0.08, 0.22), (0.16, 0.09, 0.22))], rad=0.013, mat=3)
    m.add_spike((0.20, 0.34, -0.02), (0.32, 0.46, -0.06), r_base=0.032, mat=3, mirrored=True)
    m.add_exhaust_pipe((0.18, 0.20, -0.14), (0.26, 0.34, -0.20), (0.28, 0.46, -0.24), radius=0.026, mirrored=True)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "head_classic.obj"))

    # 2. Retro CRT-Box -> Barbed Wire Armored TV Box + Bent Exhaust Antenna
    m = ScrapMeshBuilder("head_crt_retro")
    m.add_scrap_plate(0, 0.24, -0.04, 0.46, 0.40, 0.34, taper_top=0.90, dent=0.016, mat=0)
    m.add_scrap_plate(0, 0.24, 0.14, 0.46, 0.34, 0.08, dent=0.008, mat=3)
    m.add_scrap_plate(0, 0.24, 0.16, 0.36, 0.24, 0.06, dent=0.0, rivets=False, mat=1)
    m.add_scrap_plate(0, 0.24, -0.22, 0.32, 0.28, 0.12, taper_top=0.80, dent=0.012, mat=1)
    m.add_rebar_cage([((-0.22, 0.18, 0.225), (0.22, 0.20, 0.225)), ((0.17, 0.08, 0.225), (0.17, 0.40, 0.225)), ((-0.17, 0.08, 0.225), (-0.17, 0.40, 0.225))], rad=0.011, mat=1)
    m.add_exhaust_pipe((0.18, 0.42, -0.06), (0.24, 0.56, -0.12), (0.18, 0.66, -0.16), radius=0.022, glow=True)
    m.add_spike((-0.18, 0.42, -0.04), (-0.28, 0.60, -0.08), r_base=0.026, mat=3)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "head_crt_retro.obj"))

    # 3. Iron Cage -> Heavy Welded Rebar Birdcage + Muzzle Spikes
    m = base_helm("head_cage", 0.42, 0.36, 0.38)
    bars = []
    for bx in (-0.16, -0.08, 0.0, 0.08, 0.16):
        bars.append(((bx, 0.06, 0.225), (bx * 0.92, 0.40, 0.225)))
    bars.append(((-0.20, 0.12, 0.225), (0.20, 0.12, 0.225)))
    bars.append(((-0.20, 0.34, 0.225), (0.20, 0.34, 0.225)))
    m.add_rebar_cage(bars, rad=0.013, mat=3)
    m.add_spike((0.22, 0.36, 0.04), (0.34, 0.48, 0.08), r_base=0.028, mat=3, mirrored=True)
    m.add_chain_wrap(0, 0.08, 0, 0.22, 0.20, links=10, axis="y", link_thick=0.014, mat=1)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "head_cage.obj"))

    # 4. Cyclops -> Deep-Sea Diving Bell Riveted Turret + Armored Shutter Slit
    m = ScrapMeshBuilder("head_cyclops")
    m.add_cylinder(0, 0.22, -0.02, 0.24, 0.19, 0.38, segs=10, mat=0)
    m.add_scrap_plate(0, 0.24, 0.15, 0.36, 0.19, 0.10, dent=0.008, mat=1)
    m.add_cylinder(0, 0.24, 0.22, 0.11, 0.11, 0.06, segs=10, axis="z", mat=3)
    m.add_cylinder(0, 0.24, 0.24, 0.065, 0.065, 0.04, segs=10, axis="z", mat=2)
    m.add_rebar_cage([((-0.09, 0.24, 0.265), (0.09, 0.24, 0.265)), ((0.0, 0.15, 0.265), (0.0, 0.33, 0.265))], rad=0.01, mat=1)
    m.add_exhaust_pipe((0.16, 0.38, -0.08), (0.22, 0.50, -0.14), (0.24, 0.60, -0.18), radius=0.024, mirrored=True)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "head_cyclops.obj"))

    # 5. Bullhorn Helm -> Massive Curved Ram Horns + Spiked Nose-Ring Jaw
    m = base_helm("head_horned", 0.44, 0.36, 0.40)
    m.add_curved_horn((0.20, 0.36, 0.04), (0.35, 0.50, 0.12), (0.25, 0.66, 0.24), r_base=0.065, mat=3, mirrored=True)
    m.add_wedge(0, 0.08, 0.20, 0.38, 0.14, 0.16, slope="chin", ratio=0.55, mat=1)
    m.add_torus_ring(0, 0.10, 0.27, 0.055, 0.014, segs=10, axis="z", mat=3)
    m.add_scrap_plate(0, 0.42, 0.10, 0.18, 0.06, 0.08, dent=0.0, rivets=False, mat=2)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "head_horned.obj"))

    # 6. Spark Mohawk -> Jagged Buzzsaw Blade Crest + Scrap Cheek Shovels + Exhausts
    m = base_helm("head_mohawk", 0.40, 0.34, 0.38)
    m.add_saw_blade(0, 0.46, 0.0, radius=0.22, thick=0.032, teeth=10, axis="x", mat=3, hub_mat=1)
    m.add_scrap_plate(0.23, 0.17, 0.06, 0.07, 0.24, 0.22, rz=14.0, ry=-12.0, dent=0.012, mat=3, mirrored=True)
    m.add_spike((0.25, 0.20, 0.14), (0.35, 0.22, 0.20), r_base=0.024, mat=2, mirrored=True)
    m.add_rebar_cage([((-0.16, 0.11, 0.22), (0.16, 0.11, 0.22))], rad=0.012, mat=1)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "head_mohawk.obj"))

    # 7. Ronin Crest -> Scrap Kabuto with Machete-Blade V-Horns & Toothed Mask
    m = base_helm("head_samurai", 0.38, 0.34, 0.40)
    m.add_scrap_plate(0, 0.43, -0.05, 0.52, 0.07, 0.38, rx=14.0, dent=0.015, mat=0)
    m.add_wedge(0.16, 0.52, 0.16, 0.26, 0.16, 0.04, slope="blade_x", ratio=0.25, rz=-30.0, mat=3, mirrored=True)
    m.add_cylinder(0, 0.46, 0.18, 0.045, 0.045, 0.06, segs=8, axis="z", mat=2)
    for tx in (-0.10, -0.05, 0.0, 0.05, 0.10):
        m.add_spike((tx, 0.09, 0.21), (tx, 0.16, 0.24), r_base=0.016, mat=3)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "head_samurai.obj"))

    # 8. Valkyrie Wing -> Jagged Cleaver Side-Wings + Barbed Visor Hood
    m = base_helm("head_valkyrie", 0.38, 0.34, 0.38)
    m.add_wedge(0.24, 0.36, -0.06, 0.09, 0.34, 0.36, slope="back", ratio=0.30, rz=-20.0, mat=3, mirrored=True)
    m.add_spike((0.28, 0.44, -0.14), (0.38, 0.62, -0.26), r_base=0.028, mat=2, mirrored=True)
    m.add_spike((0.26, 0.28, -0.14), (0.36, 0.38, -0.26), r_base=0.024, mat=3, mirrored=True)
    m.add_scrap_plate(0, 0.42, 0.04, 0.12, 0.07, 0.28, dent=0.008, mat=3)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "head_valkyrie.obj"))

    # 9. Tesla Dome -> Caged Ignition-Coil Dome + Lightning Spark Arresters
    m = ScrapMeshBuilder("head_tesla")
    m.add_sphere(0, 0.23, 0, 0.22, 0.20, 0.21, u_segs=10, v_segs=6, mat=0)
    m.add_torus_ring(0, 0.44, 0, 0.17, 0.024, segs=12, axis="y", mat=3)
    m.add_torus_ring(0, 0.53, 0, 0.12, 0.020, segs=10, axis="y", mat=2)
    m.add_cylinder(0, 0.52, 0, 0.055, 0.045, 0.20, segs=8, mat=1)
    m.add_sphere(0, 0.64, 0, 0.065, 0.065, 0.065, mat=2)
    m.add_spike((0.18, 0.38, 0), (0.30, 0.52, 0), r_base=0.020, mat=3, mirrored=True)
    m.add_rebar_cage([((-0.14, 0.10, 0.22), (0.14, 0.10, 0.22))], rad=0.013, mat=1)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "head_tesla.obj"))

    # 10. Arachnid Quad -> Scrap Spider Mask with 4 Caged Spotlight Optics + Mandibles
    m = base_helm("head_arachnid", 0.42, 0.34, 0.40)
    for ox, oy in ((0.14, 0.32), (0.19, 0.20)):
        m.add_cylinder(ox, oy, 0.19, 0.058, 0.052, 0.09, segs=8, axis="z", mat=1, mirrored=True)
        m.add_cylinder(ox, oy, 0.23, 0.036, 0.036, 0.04, segs=8, axis="z", mat=2, mirrored=True)
    m.add_curved_horn((0.16, 0.09, 0.18), (0.20, 0.03, 0.28), (0.10, 0.00, 0.34), r_base=0.028, mat=3, mirrored=True)
    m.add_spike((0.20, 0.38, -0.06), (0.30, 0.56, -0.14), r_base=0.024, mat=3, mirrored=True)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "head_arachnid.obj"))

    # 11. Dreadnought Overlord -> Massive Steel Bunker Brow + Quad Spikes + Chimney Stacks
    m = base_helm("head_overlord", 0.48, 0.40, 0.44)
    m.add_scrap_plate(0, 0.46, 0.08, 0.56, 0.12, 0.28, dent=0.015, mat=1)
    m.add_scrap_plate(0, 0.08, 0.20, 0.42, 0.14, 0.16, dent=0.012, mat=3)
    for sx in (-0.18, -0.06, 0.06, 0.18):
        m.add_spike((sx, 0.51, 0.04), (sx * 1.15, 0.68, 0.0), r_base=0.030, mat=3)
    m.add_exhaust_pipe((0.24, 0.32, -0.08), (0.32, 0.48, -0.14), (0.34, 0.62, -0.16), radius=0.032, mirrored=True)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "head_overlord.obj"))

    # 12. Apex Crown -> Warlord Scrap-Iron Crown of Blades & Piston-Jaw
    m = base_helm("head_apex", 0.43, 0.37, 0.40)
    for xoff, zoff, h in ((-0.16, 0.04, 0.22), (0.0, 0.08, 0.30), (0.16, 0.04, 0.22), (-0.14, -0.10, 0.18), (0.14, -0.10, 0.18)):
        m.add_spike((xoff, 0.41, zoff), (xoff * 1.25, 0.41 + h, zoff * 1.2), r_base=0.036, mat=3)
        m.add_scrap_plate(xoff, 0.46, zoff + 0.02, 0.04, 0.08, 0.03, dent=0.0, rivets=False, mat=2)
    m.add_rebar_cage([((-0.18, 0.10, 0.23), (0.18, 0.10, 0.23))], rad=0.014, mat=1)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "head_apex.obj"))

    # 13. Pharaoh Nemes -> Bolted Scrap-Copper Sphinx Flaps + Exhaust Urn
    m = base_helm("head_pharaoh", 0.38, 0.36, 0.38)
    m.add_scrap_plate(0.25, 0.20, -0.02, 0.13, 0.46, 0.30, rz=14.0, dent=0.015, mat=0, mirrored=True)
    m.add_scrap_plate(0.27, 0.20, 0.11, 0.08, 0.42, 0.06, rz=14.0, dent=0.008, mat=3, mirrored=True)
    m.add_spike((0, 0.43, 0.19), (0, 0.58, 0.28), r_base=0.034, mat=2)
    m.add_scrap_plate(0, 0.04, 0.17, 0.12, 0.16, 0.08, dent=0.008, mat=3)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "head_pharaoh.obj"))

    # 14. Gladiator -> Spiked Corinthian Iron Mask + Chain-Mail Crest
    m = ScrapMeshBuilder("head_gladiator")
    m.add_sphere(0, 0.23, 0, 0.22, 0.21, 0.21, u_segs=10, v_segs=6, mat=0)
    for zi in range(5):
        ang = math.radians(20 + zi * 35)
        bx, by, bz = 0.0, 0.23 + math.sin(ang) * 0.20, math.cos(ang) * 0.20
        m.add_spike((bx, by, bz), (bx, by + math.sin(ang) * 0.16, bz + math.cos(ang) * 0.16), r_base=0.032, mat=3 if zi % 2 == 0 else 2)
    m.add_scrap_plate(0.20, 0.16, 0.12, 0.08, 0.26, 0.20, ry=22.0, dent=0.012, mat=1, mirrored=True)
    m.add_rebar_cage([((-0.14, 0.10, 0.225), (0.14, 0.10, 0.225))], rad=0.013, mat=3)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "head_gladiator.obj"))


# ==============================================================================
# 3. 14 SAVAGE MAD MAX TORSOS
# ==============================================================================
def add_torso_spine_core(m, width=0.58, depth=0.38):
    # Tapered iron girder core + exposed spine pistons + diagonal welded cross-straps (looks rugged from 360 deg!)
    m.add_scrap_plate(0, 0.42, 0, width, 0.72, depth, taper_top=1.18, dent=0.014, rivets=False, mat=1)
    m.add_scrap_plate(0, 0.12, 0, width * 0.86, 0.20, depth * 0.92, dent=0.010, mat=1)
    for sy in (0.20, 0.34, 0.48, 0.62):
        m.add_cylinder(0, sy, -depth * 0.54, 0.08, 0.07, 0.09, segs=6, mat=3)
    m.add_piston(0.16, 0.44, -depth * 0.50, 0.56, r_outer=0.038, mirrored=True)
    m.add_chain_wrap(0, 0.22, 0, width * 0.56, depth * 0.58, links=12, axis="y", link_thick=0.016, mat=1)

def build_madmax_torsos():
    # 1. Barrel Chassis -> Crushed 55-Gallon Oil Drum + Diagonal Chain Sash + Exhaust Stacks
    m = ScrapMeshBuilder("torso_scrap")
    m.add_cylinder(0, 0.44, 0, 0.37, 0.41, 0.76, segs=10, mat=0)
    for ry in (0.24, 0.44, 0.64):
        m.add_torus_ring(0, ry, 0, 0.41, 0.022, segs=10, axis="y", mat=1)
    m.add_beam((-0.34, 0.76, 0.26), (0.34, 0.16, 0.26), 0.030, 0.022, mat=3)
    m.add_cylinder(0, 0.46, 0.34, 0.14, 0.14, 0.09, segs=10, axis="z", mat=1)
    m.add_cylinder(0, 0.46, 0.38, 0.08, 0.08, 0.05, segs=10, axis="z", mat=2)
    m.add_exhaust_pipe((0.28, 0.68, -0.18), (0.38, 0.86, -0.24), (0.40, 0.98, -0.26), radius=0.042, mirrored=True)
    m.add_scrap_plate(0, 0.12, 0, 0.54, 0.22, 0.40, dent=0.012, mat=1)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "torso_scrap.obj"))

    # 2. Piston Ribcage -> Exposed Girder Spine + Glowing Furnace Core + 3 Steel Ribs
    m = ScrapMeshBuilder("torso_ribcage")
    add_torso_spine_core(m, 0.46, 0.32)
    for ry in (0.26, 0.45, 0.64):
        m.add_scrap_plate(0, ry, 0.06, 0.80, 0.10, 0.42, dent=0.014, mat=0)
        m.add_spike((0.39, ry, 0.14), (0.50, ry + 0.03, 0.20), r_base=0.026, mat=3, mirrored=True)
    m.add_sphere(0, 0.46, 0.20, 0.14, 0.16, 0.10, mat=2)
    m.add_piston(0.28, 0.45, 0.14, 0.52, r_outer=0.045, mirrored=True)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "torso_ribcage.obj"))

    # 3. Aero Frame -> Interceptor Wedge Armor Plates + Blower + Rear Fin Exhausts
    m = ScrapMeshBuilder("torso_aero")
    add_torso_spine_core(m, 0.54, 0.36)
    m.add_scrap_plate(0.20, 0.52, 0.18, 0.26, 0.46, 0.14, ry=-18.0, rz=-10.0, dent=0.014, mat=0, mirrored=True)
    m.add_wedge(0.24, 0.62, 0.20, 0.24, 0.24, 0.14, slope="front", ratio=0.32, ry=-16.0, mat=3, mirrored=True)
    m.add_scrap_plate(0, 0.50, 0.25, 0.14, 0.26, 0.06, dent=0.0, rivets=False, mat=2)
    m.add_exhaust_pipe((0.26, 0.64, -0.18), (0.36, 0.84, -0.26), (0.38, 0.96, -0.28), radius=0.036, mirrored=True)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "torso_aero.obj"))

    # 4. Bulldozer Hull -> Serrated Plow Blade + Welded Angled Armor + Twin Smokestacks
    m = ScrapMeshBuilder("torso_dozer")
    add_torso_spine_core(m, 0.68, 0.42)
    m.add_scrap_plate(0.24, 0.56, 0.20, 0.38, 0.38, 0.16, ry=-14.0, dent=0.016, mat=0, mirrored=True)
    m.add_wedge(0, 0.24, 0.26, 0.94, 0.30, 0.28, slope="front", ratio=0.34, mat=1)
    for tx in (-0.38, -0.19, 0.0, 0.19, 0.38):
        m.add_spike((tx, 0.14, 0.39), (tx, 0.09, 0.51), r_base=0.034, mat=3)
    m.add_scrap_plate(0.30, 0.72, 0.24, 0.17, 0.11, 0.10, dent=0.004, mat=2, mirrored=True)
    m.add_exhaust_pipe((0.36, 0.72, -0.20), (0.44, 0.94, -0.24), (0.44, 1.08, -0.24), radius=0.046, mirrored=True)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "torso_dozer.obj"))

    # 5. Anvil Plate -> Layered Forged Iron Slabs + I-Beam Bumper + Shoulder Spikes
    m = ScrapMeshBuilder("torso_anvil")
    add_torso_spine_core(m, 0.72, 0.44)
    m.add_scrap_plate(0, 0.46, 0.22, 0.82, 0.50, 0.18, dent=0.018, mat=0)
    m.add_scrap_plate(0, 0.70, 0.08, 1.02, 0.24, 0.48, dent=0.016, mat=1)
    m.add_beam((-0.52, 0.46, 0.33), (0.52, 0.44, 0.33), 0.055, 0.045, mat=3)
    m.add_spike((0.40, 0.78, 0.06), (0.52, 0.96, 0.02), r_base=0.042, mat=3, mirrored=True)
    m.add_scrap_plate(0, 0.58, 0.33, 0.40, 0.07, 0.05, dent=0.0, rivets=False, mat=2)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "torso_anvil.obj"))

    # 6. Twin-Jet Chest -> Salvaged Bomber Turbine Intakes + Spin Blades
    m = ScrapMeshBuilder("torso_turbine")
    add_torso_spine_core(m, 0.62, 0.38)
    m.add_scrap_plate(0.24, 0.54, 0.16, 0.34, 0.42, 0.18, ry=-12.0, dent=0.014, mat=0, mirrored=True)
    m.add_cylinder(0.21, 0.54, 0.27, 0.15, 0.12, 0.18, segs=10, axis="z", mat=3, mirrored=True)
    m.add_cylinder(0.21, 0.54, 0.31, 0.095, 0.095, 0.08, segs=10, axis="z", mat=2, mirrored=True)
    m.add_rebar_cage([((0.09, 0.54, 0.36), (0.33, 0.54, 0.36)), ((-0.33, 0.54, 0.36), (-0.09, 0.54, 0.36))], rad=0.012, mat=1)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "torso_turbine.obj"))

    # 7. Mantis Shell -> Jagged Scrap-Carapace + Crossed Cleaver Ribs
    m = ScrapMeshBuilder("torso_mantis")
    add_torso_spine_core(m, 0.52, 0.34)
    m.add_wedge(0, 0.56, 0.20, 0.62, 0.34, 0.20, slope="front", ratio=0.30, mat=0)
    m.add_spike((0.28, 0.68, 0.12), (0.44, 0.86, 0.18), r_base=0.032, mat=3, mirrored=True)
    m.add_scrap_plate(0.20, 0.44, 0.24, 0.06, 0.30, 0.05, rz=-14.0, dent=0.0, rivets=False, mat=2, mirrored=True)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "torso_mantis.obj"))

    # 8. Shogun Lamellar -> Overlapping Scrap License-Plate Armor + Oni Fangs
    m = ScrapMeshBuilder("torso_shogun")
    add_torso_spine_core(m, 0.62, 0.38)
    for ry in (0.24, 0.38, 0.52):
        m.add_scrap_plate(0, ry, 0.20, 0.74, 0.12, 0.14, rx=-12.0, dent=0.012, mat=3 if ry == 0.38 else 0)
    m.add_scrap_plate(0, 0.76, 0.0, 0.96, 0.16, 0.44, dent=0.014, mat=1)
    m.add_spike((0.26, 0.76, 0.22), (0.34, 0.90, 0.28), r_base=0.03, mat=3, mirrored=True)
    m.add_scrap_plate(0, 0.58, 0.28, 0.38, 0.10, 0.06, dent=0.0, rivets=False, mat=2)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "torso_shogun.obj"))

    # 9. Furnace Boiler -> Cast-Iron Smelter Belly with Glowing Rebar Grate + Twin Smokestacks
    m = ScrapMeshBuilder("torso_furnace")
    m.add_cylinder(0, 0.44, 0, 0.38, 0.43, 0.78, segs=10, mat=0)
    m.add_torus_ring(0, 0.26, 0, 0.41, 0.022, segs=10, axis="y", mat=1)
    m.add_scrap_plate(0, 0.46, 0.35, 0.42, 0.36, 0.12, dent=0.01, mat=3)
    m.add_scrap_plate(0, 0.46, 0.39, 0.30, 0.26, 0.06, dent=0.0, rivets=False, mat=2)
    m.add_rebar_cage([((-0.16, ry, 0.425), (0.16, ry, 0.425)) for ry in (0.38, 0.46, 0.54)], rad=0.014, mat=1)
    m.add_exhaust_pipe((0.30, 0.68, -0.18), (0.38, 0.94, -0.22), (0.38, 1.12, -0.22), radius=0.052, mirrored=True)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "torso_furnace.obj"))

    # 10. Bank Vault Door -> Salvaged Safe Door with Thick Steel Spoke Wheel & Corner Hinges
    m = ScrapMeshBuilder("torso_vault")
    add_torso_spine_core(m, 0.74, 0.44)
    m.add_scrap_plate(0, 0.46, 0.20, 0.92, 0.74, 0.22, dent=0.018, mat=0)
    m.add_cylinder(0, 0.46, 0.32, 0.25, 0.25, 0.08, segs=12, axis="z", mat=1)
    m.add_torus_ring(0, 0.46, 0.36, 0.19, 0.025, segs=12, axis="z", mat=3)
    m.add_scrap_plate(0, 0.46, 0.37, 0.38, 0.06, 0.04, dent=0.0, rivets=False, mat=2)
    m.add_scrap_plate(0, 0.46, 0.37, 0.06, 0.38, 0.04, dent=0.0, rivets=False, mat=2)
    m.add_spike((0.40, 0.72, 0.26), (0.50, 0.84, 0.32), r_base=0.036, mat=3, mirrored=True)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "torso_vault.obj"))

    # 11. Quantum Exo -> Caged Arc-Reactor Chest + Heavy Roll-Bar Halo
    m = ScrapMeshBuilder("torso_exo")
    add_torso_spine_core(m, 0.60, 0.38)
    m.add_scrap_plate(0.24, 0.50, 0.16, 0.28, 0.54, 0.14, ry=-14.0, dent=0.014, mat=0, mirrored=True)
    m.add_sphere(0, 0.52, 0.24, 0.15, 0.15, 0.08, mat=2)
    m.add_torus_ring(0, 0.52, 0.26, 0.18, 0.024, segs=12, axis="z", mat=3)
    m.add_rebar_cage([((-0.18, 0.52, 0.30), (0.18, 0.52, 0.30)), ((0.0, 0.34, 0.30), (0.0, 0.70, 0.30))], rad=0.012, mat=1)
    m.add_scrap_plate(0, 0.80, -0.08, 0.86, 0.14, 0.30, dent=0.012, mat=1)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "torso_exo.obj"))

    # 12. Titan Aegis -> Heavy Siege Citadel Breastplate + Chain Sash + Spiked Collar
    m = ScrapMeshBuilder("torso_titan")
    add_torso_spine_core(m, 0.70, 0.42)
    m.add_scrap_plate(0.25, 0.56, 0.22, 0.38, 0.42, 0.20, ry=-12.0, dent=0.016, mat=0, mirrored=True)
    m.add_scrap_plate(0.25, 0.62, 0.31, 0.24, 0.10, 0.06, dent=0.008, mat=3, mirrored=True)
    for sx in (-0.30, -0.15, 0.0, 0.15, 0.30):
        m.add_spike((sx, 0.82, -0.10), (sx * 1.15, 1.00, -0.16), r_base=0.032, mat=3)
    m.add_cylinder(0, 0.54, 0.29, 0.11, 0.11, 0.06, segs=10, axis="z", mat=2)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "torso_titan.obj"))

    # 13. V8 Supercharger -> Exposed Twin-Bank V8 Engine + 6 Header Exhausts + Blower Intake
    m = ScrapMeshBuilder("torso_v8engine")
    add_torso_spine_core(m, 0.58, 0.36)
    m.add_scrap_plate(0.21, 0.52, 0.20, 0.28, 0.38, 0.24, rz=-24.0, dent=0.010, mat=0, mirrored=True)
    m.add_scrap_plate(0, 0.30, 0.20, 0.64, 0.22, 0.20, dent=0.012, mat=1)
    for row_y in (0.44, 0.55, 0.66):
        m.add_exhaust_pipe((0.26, row_y, 0.24), (0.40, row_y + 0.08, 0.16), (0.46, row_y + 0.20, 0.04), radius=0.030, glow=True, mirrored=True)
    m.add_scrap_plate(0, 0.64, 0.26, 0.26, 0.18, 0.18, dent=0.008, mat=3)
    m.add_scrap_plate(0, 0.32, 0.28, 0.28, 0.12, 0.06, dent=0.0, rivets=False, mat=2)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "torso_v8engine.obj"))

    # 14. Halo Monk Shell -> Wasteland Shaman Chassis + Giant Spiked Cogwheel Back-Halo
    m = ScrapMeshBuilder("torso_cyber_monk")
    add_torso_spine_core(m, 0.56, 0.36)
    m.add_scrap_plate(0.20, 0.50, 0.16, 0.26, 0.46, 0.14, ry=-14.0, dent=0.012, mat=0, mirrored=True)
    m.add_torus_ring(0, 0.52, 0.23, 0.22, 0.026, segs=12, axis="z", mat=3)
    m.add_sphere(0, 0.52, 0.24, 0.09, 0.09, 0.06, mat=2)
    m.add_saw_blade(0, 0.82, -0.18, radius=0.42, thick=0.03, teeth=12, axis="z", mat=3, hub_mat=1)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "torso_cyber_monk.obj"))


# ==============================================================================
# 4. 14 SAVAGE MAD MAX GLOVES & WEAPON FISTS (+Z forward 0..0.56)
# ==============================================================================
def build_madmax_gloves():
    # 1. Riveted Scrap -> Chain-Wrapped Iron Knuckle + Welded Spikes
    m = ScrapMeshBuilder("glove_riveted")
    m.add_cylinder(0, 0, 0.14, 0.11, 0.13, 0.28, segs=10, axis="z", mat=1)
    m.add_scrap_plate(0, 0, 0.36, 0.32, 0.30, 0.28, dent=0.015, mat=0)
    m.add_chain_wrap(0, 0, 0.36, 0.19, 0.18, links=10, axis="z", link_thick=0.018, mat=1)
    for kx in (-0.11, -0.04, 0.04, 0.11):
        m.add_spike((kx, 0.0, 0.49), (kx, 0.0, 0.59), r_base=0.024, mat=3)
    m.add_scrap_plate(0, 0.13, 0.38, 0.20, 0.05, 0.10, dent=0.0, rivets=False, mat=2)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "glove_riveted.obj"))

    # 2. Wrecking Ball -> Spiked Chain Demolition Flail Ball
    m = ScrapMeshBuilder("glove_wreckball")
    m.add_chain_wrap(0, 0, 0.14, 0.11, 0.11, links=8, axis="z", link_thick=0.018, mat=1)
    m.add_sphere(0, 0, 0.40, 0.23, 0.23, 0.23, u_segs=10, v_segs=6, mat=0)
    m.add_torus_ring(0, 0, 0.40, 0.23, 0.022, segs=10, axis="z", mat=3)
    for dx, dy, dz in ((1, 0, 0), (-1, 0, 0), (0, 1, 0), (0, -1, 0), (0, 0, 1), (0.7, 0.7, 0.5), (-0.7, -0.7, 0.5)):
        ln = math.sqrt(dx * dx + dy * dy + dz * dz)
        nx, ny, nz = dx / ln, dy / ln, dz / ln
        m.add_spike((nx * 0.20, ny * 0.20, 0.40 + nz * 0.20), (nx * 0.32, ny * 0.32, 0.40 + nz * 0.32), r_base=0.030, mat=3)
    m.add_cylinder(0, 0, 0.40, 0.24, 0.24, 0.04, segs=10, axis="z", mat=2)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "glove_wreckball.obj"))

    # 3. Buzzguard -> Spinning Road-Saw Gauntlet
    m = ScrapMeshBuilder("glove_buzzguard")
    m.add_cylinder(0, 0, 0.18, 0.16, 0.16, 0.30, segs=10, axis="z", mat=1)
    m.add_scrap_plate(0, 0, 0.38, 0.30, 0.30, 0.26, dent=0.012, mat=0)
    m.add_saw_blade(0, 0, 0.24, radius=0.29, thick=0.028, teeth=12, axis="z", mat=3, hub_mat=2)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "glove_buzzguard.obj"))

    # 4. Volt Shock -> Caged Tesla-Coil Stun Fist + Spark Rods
    m = ScrapMeshBuilder("glove_shock")
    m.add_cylinder(0, 0, 0.14, 0.11, 0.13, 0.28, segs=10, axis="z", mat=1)
    m.add_scrap_plate(0, 0, 0.36, 0.30, 0.28, 0.30, dent=0.014, mat=0)
    m.add_torus_ring(0, 0, 0.28, 0.18, 0.022, segs=10, axis="z", mat=3)
    m.add_scrap_plate(0, 0.13, 0.38, 0.24, 0.07, 0.18, dent=0.0, rivets=False, mat=2)
    for sx in (-0.09, 0.09):
        m.add_spike((sx, 0.02, 0.50), (sx, 0.02, 0.62), r_base=0.026, mat=2)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "glove_shock.obj"))

    # 5. Piledriver -> Hydraulic Demolition Ram Block + Corner Spikes
    m = ScrapMeshBuilder("glove_piledriver")
    m.add_cylinder(0, 0, 0.14, 0.13, 0.16, 0.28, segs=10, axis="z", mat=1)
    m.add_scrap_plate(0, 0, 0.40, 0.38, 0.36, 0.34, dent=0.018, mat=0)
    m.add_scrap_plate(0, 0, 0.58, 0.34, 0.30, 0.09, dent=0.012, mat=3)
    m.add_piston(-0.16, 0.12, 0.24, 0.26, rx=90.0)
    for sx in (-0.12, 0.12):
        for sy in (-0.10, 0.10):
            m.add_spike((sx, sy, 0.61), (sx, sy, 0.70), r_base=0.028, mat=3)
    m.add_scrap_plate(0, 0.16, 0.40, 0.24, 0.05, 0.12, dent=0.0, rivets=False, mat=2)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "glove_piledriver.obj"))

    # 6. Jackhammer -> Pneumatic Concrete-Breaker Spike Fist
    m = ScrapMeshBuilder("glove_jackhammer")
    m.add_scrap_plate(0, 0, 0.16, 0.24, 0.24, 0.32, dent=0.012, mat=1)
    m.add_scrap_plate(0, 0, 0.40, 0.32, 0.30, 0.28, dent=0.014, mat=0)
    m.add_cylinder(0, 0, 0.56, 0.11, 0.09, 0.14, segs=8, axis="z", mat=3)
    m.add_spike((0, 0, 0.60), (0, 0, 0.76), r_base=0.068, segs=6, mat=2)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "glove_jackhammer.obj"))

    # 7. Mantis Blade -> Welded Scrap Cleaver & Twin Forearm Serrations
    m = ScrapMeshBuilder("glove_mantis")
    m.add_scrap_plate(0, 0, 0.16, 0.20, 0.20, 0.32, dent=0.01, mat=1)
    m.add_scrap_plate(0, 0, 0.38, 0.25, 0.25, 0.30, taper_front=0.76, dent=0.012, mat=0)
    m.add_wedge(-0.15, 0.02, 0.36, 0.05, 0.18, 0.48, slope="front", ratio=0.20, mat=3)
    m.add_spike((-0.15, 0.06, 0.56), (-0.15, 0.02, 0.72), r_base=0.028, mat=2)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "glove_mantis.obj"))

    # 8. Riot Buckler -> Rusted Highway Sign / Truck-Door Spiked Buckler
    m = ScrapMeshBuilder("glove_shield")
    m.add_cylinder(0, 0, 0.14, 0.12, 0.14, 0.28, segs=8, axis="z", mat=1)
    m.add_scrap_plate(0, 0, 0.36, 0.32, 0.30, 0.28, dent=0.014, mat=0)
    m.add_scrap_plate(-0.17, 0, 0.26, 0.08, 0.52, 0.48, dent=0.018, mat=0)
    m.add_beam((-0.21, -0.22, 0.08), (-0.21, 0.22, 0.44), 0.022, 0.014, mat=3)
    m.add_beam((-0.21, 0.22, 0.08), (-0.21, -0.22, 0.44), 0.022, 0.014, mat=3)
    m.add_spike((-0.22, 0, 0.26), (-0.34, 0, 0.26), r_base=0.042, mat=2)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "glove_shield.obj"))

    # 9. Magma Piston -> Slag-Crucible Heated Hammer Fist + Exhaust Chimney
    m = ScrapMeshBuilder("glove_magma")
    m.add_cylinder(0, 0, 0.15, 0.12, 0.15, 0.30, segs=10, axis="z", mat=1)
    m.add_sphere(0, 0, 0.38, 0.20, 0.19, 0.21, u_segs=10, v_segs=6, mat=0)
    m.add_scrap_plate(0, 0, 0.54, 0.26, 0.20, 0.07, dent=0.012, mat=3)
    m.add_exhaust_pipe((0, 0.14, 0.20), (0, 0.26, 0.14), (0, 0.34, 0.10), radius=0.036, glow=True)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "glove_magma.obj"))

    # 10. Plasma Claw -> 3 Jagged Excavator Ripper Claws
    m = ScrapMeshBuilder("glove_plasmaclaw")
    m.add_scrap_plate(0, 0, 0.16, 0.22, 0.22, 0.32, dent=0.012, mat=0)
    m.add_scrap_plate(0, 0, 0.38, 0.30, 0.26, 0.26, dent=0.012, mat=1)
    for kx in (-0.10, 0.0, 0.10):
        m.add_wedge(kx, 0.03, 0.54, 0.045, 0.15, 0.18, slope="front", ratio=0.20, mat=3)
        m.add_spike((kx, 0.01, 0.61), (kx * 1.1, -0.02, 0.72), r_base=0.022, mat=2)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "glove_plasmaclaw.obj"))

    # 11. Gravity Orb -> Industrial Electromagnet Scrap Claw
    m = ScrapMeshBuilder("glove_gravity")
    m.add_scrap_plate(0, 0, 0.16, 0.22, 0.22, 0.30, dent=0.012, mat=1)
    m.add_sphere(0, 0, 0.40, 0.19, 0.19, 0.19, mat=2)
    m.add_torus_ring(0, 0, 0.40, 0.24, 0.024, segs=10, axis="y", mat=3)
    m.add_scrap_plate(0, 0, 0.40, 0.40, 0.12, 0.26, dent=0.012, mat=0)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "glove_gravity.obj"))

    # 12. Titan Mega -> Caterpillar Tread Knuckle Block + Spiked Guard
    m = ScrapMeshBuilder("glove_titan")
    m.add_scrap_plate(0, 0, 0.15, 0.24, 0.24, 0.30, dent=0.014, mat=1)
    m.add_scrap_plate(0, 0, 0.40, 0.38, 0.34, 0.32, dent=0.018, mat=0)
    m.add_scrap_plate(0, 0, 0.56, 0.34, 0.24, 0.08, dent=0.010, mat=3)
    for sy in (-0.08, 0.08):
        m.add_beam((-0.18, sy, 0.60), (0.18, sy, 0.60), 0.024, 0.024, mat=3)
    m.add_scrap_plate(0, 0.16, 0.42, 0.30, 0.08, 0.16, dent=0.0, rivets=False, mat=2)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "glove_titan.obj"))

    # 13. Auger Drill -> Massive Spiral Mining Bore Cone + Barbed Collar
    m = ScrapMeshBuilder("glove_drill")
    m.add_scrap_plate(0, 0, 0.16, 0.24, 0.24, 0.32, dent=0.012, mat=0)
    m.add_saw_blade(0, 0, 0.33, radius=0.20, thick=0.03, teeth=8, axis="z", mat=3, hub_mat=1)
    m.add_spike((0, 0, 0.35), (0, 0, 0.72), r_base=0.145, segs=8, mat=1)
    m.add_torus_ring(0, 0, 0.48, 0.095, 0.018, segs=10, axis="z", mat=2)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "glove_drill.obj"))

    # 14. Brass Duster -> Oversized Spiked Chain Knuckleduster
    m = ScrapMeshBuilder("glove_knuckleduster")
    m.add_cylinder(0, 0, 0.14, 0.12, 0.14, 0.28, segs=10, axis="z", mat=1)
    m.add_scrap_plate(0, 0, 0.38, 0.32, 0.28, 0.28, dent=0.014, mat=0)
    for kx in (-0.11, -0.04, 0.04, 0.11):
        m.add_cylinder(kx, 0.02, 0.53, 0.045, 0.045, 0.06, segs=8, axis="y", mat=3)
        m.add_spike((kx, 0.02, 0.56), (kx, 0.02, 0.65), r_base=0.022, mat=3)
    m.add_scrap_plate(0, 0.15, 0.38, 0.22, 0.04, 0.10, dent=0.0, rivets=False, mat=2)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "glove_knuckleduster.obj"))


# ==============================================================================
# 5. 14 SAVAGE MAD MAX LEGS (y = 0 down to -0.88)
# ==============================================================================
def build_madmax_legs():
    def knee_spike_greave(name, thigh_w=0.24, shin_w=0.26, has_saw=False, has_chain=False, has_jet=False):
        m = ScrapMeshBuilder(name)
        m.add_scrap_plate(0, -0.22, 0, thigh_w, 0.42, 0.24, dent=0.012, mat=0)
        m.add_scrap_plate(0, -0.56, 0, shin_w, 0.36, 0.28, dent=0.014, mat=0)
        m.add_piston(0.11, -0.44, -0.09, 0.44, r_outer=0.034)
        m.add_scrap_plate(0, -0.42, 0.16, shin_w * 0.78, 0.18, 0.08, dent=0.010, mat=3)
        m.add_spike((0, -0.42, 0.20), (0, -0.39, 0.30), r_base=0.032, mat=3)
        m.add_scrap_plate(0, -0.80, 0.07, shin_w + 0.06, 0.15, 0.42, dent=0.012, mat=1)
        m.add_scrap_plate(0, -0.58, 0.15, 0.10, 0.14, 0.04, dent=0.0, rivets=False, mat=2)
        if has_saw:
            m.add_saw_blade(0.14, -0.46, 0, radius=0.14, thick=0.025, teeth=8, axis="x", mat=3, hub_mat=1)
        if has_chain:
            m.add_chain_wrap(0, -0.56, 0, shin_w * 0.62, 0.18, links=8, axis="y", link_thick=0.015, mat=1)
        if has_jet:
            m.add_exhaust_pipe((0, -0.52, -0.14), (0, -0.66, -0.22), (0, -0.78, -0.26), radius=0.052, glow=True)
        return m

    # 1. Spring Coil -> Truck Leaf-Spring & Helical Coil Struts
    m = ScrapMeshBuilder("leg_spring")
    m.add_cylinder(0, -0.22, 0, 0.12, 0.11, 0.42, segs=8, mat=1)
    for y_c in (-0.30, -0.22, -0.14):
        m.add_torus_ring(0, y_c, 0, 0.145, 0.022, segs=10, axis="y", mat=3)
    m.add_scrap_plate(0, -0.56, 0.02, 0.25, 0.36, 0.26, dent=0.014, mat=0)
    m.add_spike((0, -0.42, 0.16), (0, -0.38, 0.25), r_base=0.025, mat=3)
    m.add_scrap_plate(0, -0.80, 0.07, 0.28, 0.14, 0.40, dent=0.012, mat=1)
    m.add_scrap_plate(0, -0.56, 0.15, 0.09, 0.12, 0.03, dent=0.0, rivets=False, mat=2)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "leg_spring.obj"))

    # 2. Roller Skates -> Twin Spiked Tractor Tire Boots
    m = knee_spike_greave("leg_wheels", 0.22, 0.24)
    m.add_saw_blade(0, -0.78, -0.08, radius=0.16, thick=0.14, teeth=8, axis="x", mat=1, hub_mat=3)
    m.add_saw_blade(0, -0.78, 0.17, radius=0.14, thick=0.14, teeth=8, axis="x", mat=3, hub_mat=2)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "leg_wheels.obj"))

    # 3..14: Distinct specialized scrap silhouettes
    knee_spike_greave("leg_sumo", 0.32, 0.36, has_chain=True).write_obj(os.path.join(MODELS_PARTS_DIR, "leg_sumo.obj"))
    knee_spike_greave("leg_hover", 0.22, 0.24, has_jet=True).write_obj(os.path.join(MODELS_PARTS_DIR, "leg_hover.obj"))
    knee_spike_greave("leg_tread", 0.30, 0.34, has_saw=True, has_chain=True).write_obj(os.path.join(MODELS_PARTS_DIR, "leg_tread.obj"))

    m_rev = ScrapMeshBuilder("leg_reverse")
    m_rev.add_scrap_plate(0, -0.20, 0.06, 0.22, 0.38, 0.24, rx=16.0, dent=0.012, mat=0)
    m_rev.add_scrap_plate(0, -0.52, -0.08, 0.19, 0.40, 0.22, rx=-20.0, dent=0.012, mat=1)
    m_rev.add_spike((0, -0.34, 0.16), (0, -0.30, 0.28), r_base=0.028, mat=3)
    m_rev.add_scrap_plate(0, -0.80, 0.08, 0.28, 0.14, 0.42, dent=0.012, mat=3)
    m_rev.add_scrap_plate(0, -0.44, -0.18, 0.08, 0.16, 0.05, dent=0.0, rivets=False, mat=2)
    m_rev.write_obj(os.path.join(MODELS_PARTS_DIR, "leg_reverse.obj"))

    knee_spike_greave("leg_strider", 0.20, 0.20, has_jet=True).write_obj(os.path.join(MODELS_PARTS_DIR, "leg_strider.obj"))
    knee_spike_greave("leg_hakama", 0.24, 0.35, has_chain=True).write_obj(os.path.join(MODELS_PARTS_DIR, "leg_hakama.obj"))
    knee_spike_greave("leg_hydraulic", 0.26, 0.29, has_chain=True).write_obj(os.path.join(MODELS_PARTS_DIR, "leg_hydraulic.obj"))
    knee_spike_greave("leg_jetboot", 0.24, 0.28, has_saw=True, has_jet=True).write_obj(os.path.join(MODELS_PARTS_DIR, "leg_jetboot.obj"))
    knee_spike_greave("leg_quantum", 0.24, 0.26, has_jet=True).write_obj(os.path.join(MODELS_PARTS_DIR, "leg_quantum.obj"))
    knee_spike_greave("leg_apex", 0.26, 0.30, has_saw=True, has_chain=True).write_obj(os.path.join(MODELS_PARTS_DIR, "leg_apex.obj"))

    m_hop = ScrapMeshBuilder("leg_piston_hopper")
    m_hop.add_scrap_plate(0, -0.22, 0.04, 0.22, 0.40, 0.22, rx=18.0, dent=0.012, mat=0)
    m_hop.add_piston(0, -0.54, -0.04, 0.42, r_outer=0.075, r_inner=0.045, rx=-12.0)
    m_hop.add_spike((0, -0.40, 0.15), (0, -0.36, 0.26), r_base=0.025, mat=3)
    m_hop.add_scrap_plate(0, -0.80, 0.10, 0.26, 0.12, 0.40, dent=0.010, mat=0)
    m_hop.add_scrap_plate(0, -0.82, 0.28, 0.22, 0.08, 0.08, dent=0.0, rivets=False, mat=2)
    m_hop.write_obj(os.path.join(MODELS_PARTS_DIR, "leg_piston_hopper.obj"))

    knee_spike_greave("leg_centurion", 0.26, 0.32, has_chain=True).write_obj(os.path.join(MODELS_PARTS_DIR, "leg_centurion.obj"))


# ==============================================================================
# 6. 14 SAVAGE MAD MAX BACK CORES (z = -0.06..-0.30)
# ==============================================================================
def build_madmax_cores():
    # 1. Lead Battery -> Rebar-Caged Jumper Battery Pack + Crooked Exhaust
    m = ScrapMeshBuilder("core_battery")
    m.add_scrap_plate(0, 0, -0.11, 0.36, 0.36, 0.20, dent=0.014, mat=0)
    m.add_rebar_cage([((-0.18, 0.18, -0.22), (0.18, -0.18, -0.22)), ((-0.18, -0.18, -0.22), (0.18, 0.18, -0.22))], rad=0.013, mat=1)
    m.add_exhaust_pipe((0.12, 0.12, -0.12), (0.16, 0.26, -0.18), (0.16, 0.34, -0.22), radius=0.028, mirrored=True)
    m.add_scrap_plate(0, 0.12, -0.21, 0.22, 0.08, 0.04, dent=0.0, rivets=False, mat=2)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "core_battery.obj"))

    # 2. V8 Exhaust Pack -> 4 Organ-Pipe V8 Stacks + Manifold Header
    m = ScrapMeshBuilder("core_v8pipes")
    m.add_scrap_plate(0, 0, -0.10, 0.42, 0.34, 0.20, dent=0.014, mat=1)
    for sx, h_top in ((-0.22, 0.42), (-0.11, 0.50), (0.11, 0.50), (0.22, 0.42)):
        m.add_exhaust_pipe((sx * 0.7, 0.06, -0.12), (sx, 0.24, -0.18), (sx * 1.15, h_top, -0.24), radius=0.036, glow=True)
    m.add_scrap_plate(0, 0.02, -0.20, 0.26, 0.22, 0.07, dent=0.01, mat=0)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "core_v8pipes.obj"))

    # 3. Twin Volt Coils -> Barbed Spark Coils + Chain Frame
    m = ScrapMeshBuilder("core_volt")
    m.add_cylinder(0.14, 0, -0.12, 0.085, 0.085, 0.38, segs=8, mat=1, mirrored=True)
    m.add_torus_ring(0.14, 0.06, -0.12, 0.10, 0.020, segs=10, axis="y", mat=3, mirrored=True)
    m.add_spike((0.14, 0.20, -0.12), (0.19, 0.34, -0.16), r_base=0.032, mat=2, mirrored=True)
    m.add_scrap_plate(0, 0, -0.06, 0.28, 0.24, 0.12, dent=0.01, mat=0)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "core_volt.obj"))

    # 4. Kinetic Flywheel -> Giant Exposed Spiked Circular Flywheel Saw
    m = ScrapMeshBuilder("core_flywheel")
    m.add_saw_blade(0, 0, -0.16, radius=0.28, thick=0.08, teeth=12, axis="z", mat=3, hub_mat=0)
    m.add_cylinder(0, 0, -0.22, 0.09, 0.09, 0.06, segs=8, axis="z", mat=2)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "core_flywheel.obj"))

    # 5. Twin Thruster -> Salvaged Jet-Truck Engine Pod + Afterburners
    m = ScrapMeshBuilder("core_jetpack")
    m.add_scrap_plate(0, 0.04, -0.12, 0.48, 0.36, 0.22, dent=0.014, mat=0)
    m.add_scrap_plate(0, 0.16, -0.22, 0.38, 0.09, 0.08, dent=0.01, mat=3)
    m.add_exhaust_pipe((0.16, 0.0, -0.18), (0.20, -0.16, -0.22), (0.22, -0.28, -0.24), radius=0.08, glow=True, mirrored=True)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "core_jetpack.obj"))

    # 6. Tesla Spire -> Rebar Lightning Mast + Spiked Ring
    m = ScrapMeshBuilder("core_teslatower")
    m.add_scrap_plate(0, -0.02, -0.10, 0.36, 0.34, 0.20, dent=0.014, mat=0)
    m.add_cylinder(0, 0.28, -0.14, 0.06, 0.04, 0.44, segs=8, mat=1)
    m.add_torus_ring(0, 0.36, -0.14, 0.14, 0.022, segs=10, axis="y", mat=3)
    m.add_sphere(0, 0.52, -0.14, 0.12, 0.12, 0.12, mat=2)
    m.add_spike((0, 0.52, -0.14), (0, 0.72, -0.14), r_base=0.032, mat=3)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "core_teslatower.obj"))

    # 7. Plasma Heart -> Chained Furnace Bomb Core
    m = ScrapMeshBuilder("core_plasma")
    m.add_sphere(0, 0, -0.14, 0.18, 0.18, 0.16, mat=2)
    m.add_torus_ring(0, 0, -0.15, 0.23, 0.025, segs=10, axis="z", mat=3)
    m.add_chain_wrap(0, 0, -0.14, 0.21, 0.21, links=10, axis="z", link_thick=0.016, mat=1)
    m.add_scrap_plate(0, 0, -0.06, 0.38, 0.30, 0.12, dent=0.012, mat=0)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "core_plasma.obj"))

    # 8. Twin Missile Pods -> Armored Scrap Rocket Racks + Side Spikes
    m = ScrapMeshBuilder("core_pods")
    m.add_scrap_plate(0, 0, -0.08, 0.42, 0.28, 0.16, dent=0.012, mat=1)
    m.add_scrap_plate(0.34, 0.26, -0.06, 0.25, 0.25, 0.26, dent=0.014, mat=0, mirrored=True)
    m.add_spike((0.46, 0.34, -0.06), (0.58, 0.42, -0.06), r_base=0.032, mat=3, mirrored=True)
    m.add_scrap_plate(0.34, 0.26, 0.08, 0.16, 0.16, 0.04, dent=0.0, rivets=False, mat=2, mirrored=True)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "core_pods.obj"))

    # 9. Fusion Stack -> Twin Heavy Blast Furnace Chimneys
    m = ScrapMeshBuilder("core_fusion")
    m.add_scrap_plate(0, 0, -0.12, 0.44, 0.40, 0.24, dent=0.016, mat=0)
    m.add_exhaust_pipe((0.15, 0.16, -0.14), (0.20, 0.34, -0.18), (0.22, 0.48, -0.22), radius=0.055, glow=True, mirrored=True)
    m.add_scrap_plate(0, 0, -0.24, 0.24, 0.20, 0.05, dent=0.0, rivets=False, mat=2)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "core_fusion.obj"))

    # 10. Halo Ring Core -> Giant Spiked Wreath Cog + Rebar Cage
    m = ScrapMeshBuilder("core_halo")
    m.add_scrap_plate(0, 0, -0.08, 0.34, 0.32, 0.16, dent=0.012, mat=0)
    m.add_saw_blade(0, 0.10, -0.19, radius=0.40, thick=0.032, teeth=12, axis="z", mat=3, hub_mat=1)
    m.add_torus_ring(0, 0.10, -0.20, 0.26, 0.022, segs=12, axis="z", mat=2)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "core_halo.obj"))

    # 11. Quantum Wings -> Forged Scrap-Machete War Wings
    m = ScrapMeshBuilder("core_quantum")
    m.add_scrap_plate(0, 0, -0.12, 0.38, 0.42, 0.22, dent=0.014, mat=0)
    m.add_wedge(0.34, 0.14, -0.14, 0.26, 0.56, 0.08, slope="blade_x", ratio=0.25, rz=-18.0, mat=3, mirrored=True)
    m.add_scrap_plate(0.32, 0.12, -0.17, 0.14, 0.38, 0.04, rz=-18.0, dent=0.0, rivets=False, mat=2, mirrored=True)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "core_quantum.obj"))

    # 12. Seraphim Wings -> Jagged Warlord Scrap-Blade Panoply (6 Blades!)
    m = ScrapMeshBuilder("core_angelwings")
    m.add_scrap_plate(0, 0.02, -0.10, 0.38, 0.38, 0.20, dent=0.014, mat=0)
    for idx, (ox, oy, ang, h) in enumerate(((0.34, 0.36, -24.0, 0.62), (0.44, 0.20, -40.0, 0.52), (0.36, 0.04, -56.0, 0.42))):
        m.add_wedge(ox, oy, -0.18, 0.22, h, 0.05, slope="blade_x", ratio=0.2, rz=ang, mat=3 if idx != 1 else 0, mirrored=True)
        m.add_spike((ox * 1.1, oy + h * 0.35, -0.18), (ox * 1.4, oy + h * 0.55, -0.22), r_base=0.024, mat=2, mirrored=True)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "core_angelwings.obj"))

    # 13. Drum Reactor -> Strapped Sideways Toxic Oil Drum + Exhaust Pipe
    m = ScrapMeshBuilder("core_drumbattery")
    m.add_scrap_plate(0, 0, -0.08, 0.40, 0.32, 0.14, dent=0.012, mat=1)
    m.add_cylinder(0, 0.04, -0.20, 0.19, 0.19, 0.44, segs=10, axis="x", mat=0)
    m.add_chain_wrap(0.11, 0.04, -0.20, 0.21, 0.21, links=10, axis="x", link_thick=0.015, mat=1, mirrored=True)
    m.add_cylinder(0.22, 0.04, -0.20, 0.08, 0.08, 0.04, segs=8, axis="x", mat=2, mirrored=True)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "core_drumbattery.obj"))

    # 14. Twin Nitro Tanks -> Caged Pressurized NOS Tanks + Burn Valves
    m = ScrapMeshBuilder("core_nitro_tanks")
    m.add_scrap_plate(0, 0, -0.06, 0.38, 0.30, 0.12, dent=0.012, mat=1)
    m.add_cylinder(0.15, 0.04, -0.17, 0.105, 0.105, 0.44, segs=10, rz=-6.0, mat=0, mirrored=True)
    m.add_torus_ring(0.15, 0.16, -0.17, 0.12, 0.018, segs=8, axis="y", rz=-6.0, mat=3, mirrored=True)
    m.add_torus_ring(0.15, -0.08, -0.17, 0.12, 0.018, segs=8, axis="y", rz=-6.0, mat=3, mirrored=True)
    m.add_scrap_plate(0.15, 0.04, -0.27, 0.06, 0.26, 0.04, rz=-6.0, dent=0.0, rivets=False, mat=2, mirrored=True)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "core_nitro_tanks.obj"))


# ==============================================================================
# 7. HEAVY OXIDIZED SCRAP-METAL SURFACE TEXTURES (11 FINISHES + BASE)
# ==============================================================================
def heightmap_to_normal(height_img, strength=4.2):
    w, h = height_img.size
    buf = height_img.tobytes()
    out = bytearray(w * h * 3)
    s_half = strength * 0.5 / 255.0
    for y in range(h):
        ym = ((y - 1) % h) * w
        yc = y * w
        yp = ((y + 1) % h) * w
        out_row = yc * 3
        for x in range(w):
            xm = (x - 1) % w
            xp = (x + 1) % w
            dx = (buf[yc + xp] - buf[yc + xm]) * s_half
            dy = (buf[yp + x] - buf[ym + x]) * s_half
            nx, ny, nz = -dx, -dy, 1.0
            inv = 1.0 / math.sqrt(nx * nx + ny * ny + nz * nz)
            i3 = out_row + x * 3
            out[i3]     = int((nx * inv * 0.5 + 0.5) * 255.0)
            out[i3 + 1] = int((ny * inv * 0.5 + 0.5) * 255.0)
            out[i3 + 2] = int((nz * inv * 0.5 + 0.5) * 255.0)
    return Image.frombytes("RGB", (w, h), bytes(out))


def build_heavy_scrap_textures():
    w = 512
    finishes = [
        # slug, base_rgb, rust_count, scratch_count, base_spec, pit_count
        ("matte",    (168, 152, 138), 36, 36, 105, 110),
        ("chrome",   (216, 208, 198), 16, 48, 225, 65),
        ("carbon",   (78,  72,  68),  22, 34, 145, 95),
        ("hazard",   (202, 156, 54),  38, 42, 130, 105),
        ("circuit",  (132, 112, 96),  32, 36, 150, 90),
        ("scarred",  (138, 116, 102), 54, 64, 125, 145),
        ("hex",      (102, 96,  90),  28, 36, 145, 90),
        ("shogun",   (166, 122, 92),  34, 42, 165, 100),
        ("magma",    (88,  72,  68),  42, 40, 120, 120),
        ("champ",    (212, 182, 122), 14, 30, 215, 70),
        ("gunmetal", (118, 110, 104), 32, 42, 175, 110),
    ]

    for idx, (slug, col, r_cnt, s_cnt, sp_val, pit_cnt) in enumerate(finishes):
        rng = random.Random(700 + idx * 31)
        albedo = Image.new("RGBA", (w, w), (*col, 255))
        height = Image.new("L", (w, w), 142)
        spec = Image.new("L", (w, w), sp_val)
        emis = Image.new("L", (w, w), 0)
        wear = Image.new("L", (w, w), 75)

        ad, hd, sd, ed, wd = [ImageDraw.Draw(im) for im in (albedo, height, spec, emis, wear)]

        # Patchwork welded scrap panels
        rects = [
            (0, 0, 260, 240), (260, 0, 512, 190),
            (0, 240, 195, 512), (195, 190, 512, 360), (195, 360, 512, 512)
        ]
        for pi, (x0, y0, x1, y1) in enumerate(rects):
            shift = rng.randint(-18, 18)
            pcol = tuple(max(18, min(245, c + shift)) for c in col) + (255,)
            ad.rectangle([x0, y0, x1, y1], fill=pcol, outline=(36, 22, 16, 255), width=6)
            hd.rectangle([x0, y0, x1, y1], fill=140 + (pi % 3) * 10, outline=28, width=7)
            wd.rectangle([x0 + 6, y0 + 6, x1 - 6, y1 - 6], outline=190, width=2)

            # Weld bead dots along seams
            for bx in range(x0 + 10, x1 - 8, 14):
                ad.ellipse([bx - 3, y0 - 3, bx + 3, y0 + 3], fill=(95, 62, 44, 255))
                hd.ellipse([bx - 3, y0 - 3, bx + 3, y0 + 3], fill=195)
            for by in range(y0 + 10, y1 - 8, 14):
                ad.ellipse([x0 - 3, by - 3, x0 + 3, by + 3], fill=(95, 62, 44, 255))
                hd.ellipse([x0 - 3, by - 3, x0 + 3, by + 3], fill=195)

            # Heavy hex bolts + vertical rust drip streaks
            for rx, ry in ((x0 + 22, y0 + 22), (x1 - 22, y0 + 22), (x0 + 22, y1 - 22), (x1 - 22, y1 - 22)):
                drip_len = rng.randint(24, 68)
                ad.line([(rx, ry), (rx + rng.randint(-3, 3), min(w - 1, ry + drip_len))], fill=(116, 48, 20, 255), width=4)
                ad.ellipse([rx - 7, ry - 7, rx + 7, ry + 7], fill=(186, 174, 162, 255), outline=(42, 26, 18, 255), width=2)
                hd.ellipse([rx - 7, ry - 7, rx + 7, ry + 7], fill=240)
                sd.ellipse([rx - 7, ry - 7, rx + 7, ry + 7], fill=225)

        if slug == "hazard":
            for i in range(-w, w * 2, 56):
                ad.polygon([(i, 0), (i + 22, 0), (i + 22 - 160, w), (i - 160, w)], fill=(34, 26, 22, 255))

        # Deep hammered corrosion pits & oil grime patches
        for _ in range(r_cnt):
            rx, ry = rng.randint(0, w), rng.randint(0, w)
            rr_x, rr_y = rng.randint(14, 52), rng.randint(10, 38)
            rcol = rng.choice([(132, 56, 22, 255), (96, 42, 18, 255), (62, 44, 34, 255)])
            ad.ellipse([rx - rr_x, ry - rr_y, rx + rr_x, ry + rr_y], fill=rcol)
            sd.ellipse([rx - rr_x, ry - rr_y, rx + rr_x, ry + rr_y], fill=32)
            hd.ellipse([rx - rr_x // 2, ry - rr_y // 2, rx + rr_x // 2, ry + rr_y // 2], fill=102)
            wd.ellipse([rx - rr_x, ry - rr_y, rx + rr_x, ry + rr_y], fill=95)

        for _ in range(pit_cnt):
            px, py, pr = rng.randint(4, w - 5), rng.randint(4, w - 5), rng.randint(2, 5)
            hd.ellipse([px - pr, py - pr, px + pr, py + pr], fill=70)
            ad.ellipse([px - pr, py - pr, px + pr, py + pr], fill=(74, 46, 30, 255))

        # Exposed bright steel sword/axe gouges
        for _ in range(s_cnt):
            x0, y0 = rng.randint(0, w), rng.randint(0, w)
            x1 = x0 + rng.randint(-85, 85)
            y1 = y0 + rng.randint(-45, 45)
            ad.line([(x0, y0), (x1, y1)], fill=(235, 228, 220, 255), width=2)
            hd.line([(x0, y0), (x1, y1)], fill=52, width=3)
            sd.line([(x0, y0), (x1, y1)], fill=245, width=2)
            wd.line([(x0, y0), (x1, y1)], fill=240, width=2)

        if slug in ("circuit", "magma", "champ"):
            for _ in range(14):
                x0, y0 = rng.randint(20, w - 20), rng.randint(20, w - 20)
                x1, y1 = x0 + rng.randint(-95, 95), y0 + rng.randint(20, 105)
                ed.line([(x0, y0), (x1, y1)], fill=235, width=4)
                ad.line([(x0, y0), (x1, y1)], fill=(255, 196, 102, 255), width=4)

        blurred = height.filter(ImageFilter.GaussianBlur(radius=3.5))
        hb, bb = height.tobytes(), blurred.tobytes()
        ao_b = bytearray(len(hb))
        for i in range(len(hb)):
            ao = 232 + max(-140, min(15, (hb[i] - bb[i]) * 2))
            if hb[i] < 86:
                ao = min(ao, 110)
            ao_b[i] = max(55, min(255, ao))
        ao_img = Image.frombytes("L", (w, w), bytes(ao_b))

        norm = heightmap_to_normal(height, strength=4.2)
        mask = Image.merge("RGBA", (ao_img, spec, emis, wear))

        albedo.save(os.path.join(TEXTURES_DIR, f"finish_{slug}_albedo.png"))
        norm.save(os.path.join(TEXTURES_DIR, f"finish_{slug}_normal.png"))
        mask.save(os.path.join(TEXTURES_DIR, f"finish_{slug}_mask.png"))
        if slug == "matte":
            albedo.save(os.path.join(TEXTURES_DIR, "armor_stylized_albedo.png"))
            norm.save(os.path.join(TEXTURES_DIR, "armor_stylized_normal.png"))


def main():
    build_madmax_skeletons()
    build_madmax_heads()
    build_madmax_torsos()
    build_madmax_gloves()
    build_madmax_legs()
    build_madmax_cores()
    build_heavy_scrap_textures()

    objs = sorted(f for f in os.listdir(MODELS_PARTS_DIR) if f.endswith(".obj"))
    print(f"Generated savage Mad Max scrap-metal meshes ({len(objs)} total .obj files) + 11 heavy oxidized texture sets.")


if __name__ == "__main__":
    main()
