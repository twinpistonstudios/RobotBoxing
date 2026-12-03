import math
import os
import random

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
MODELS_PARTS_DIR = os.path.join(ROOT, "Assets", "Art", "Models", "Parts")
os.makedirs(MODELS_PARTS_DIR, exist_ok=True)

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
    return (0.0, 1.0, 0.0) if ln < 1e-8 else (x / ln, y / ln, z / ln)


def v_cross(a, b):
    return (
        a[1] * b[2] - a[2] * b[1],
        a[2] * b[0] - a[0] * b[2],
        a[0] * b[1] - a[1] * b[0],
    )


def ortho_basis(fwd):
    fx, fy, fz = v_norm(*fwd)
    ref = (1.0, 0.0, 0.0) if abs(fx) < 0.8 else (0.0, 1.0, 0.0)
    u = v_norm(*v_cross(ref, (fx, fy, fz)))
    v = v_norm(*v_cross((fx, fy, fz), u))
    return u, v, (fx, fy, fz)


class FittedScrapBuilder:
    def __init__(self, seed_name="part"):
        self.verts = []
        self.faces = []
        self.rng = random.Random(seed_name)

    def add_vert(self, x, y, z):
        self.verts.append((float(x), float(y), float(z)))
        return len(self.verts) - 1

    def add_pts(self, pts, cx, cy, cz, rx=0.0, ry=0.0, rz=0.0):
        idx = []
        has_rot = (rx != 0.0 or ry != 0.0 or rz != 0.0)
        for px, py, pz in pts:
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

    def add_plate(self, cx, cy, cz, sx, sy, sz, rx=0.0, ry=0.0, rz=0.0,
                  dent=0.008, taper_top=1.0, taper_front=1.0, rivets=True, mat=0, r_mat=3, mirrored=False):
        if mirrored and abs(cx) > 1e-4:
            self.add_plate(cx, cy, cz, sx, sy, sz, rx, ry, rz, dent, taper_top, taper_front, rivets, mat, r_mat, False)
            self.add_plate(-cx, cy, cz, sx, sy, sz, rx, -ry, -rz, dent, taper_top, taper_front, rivets, mat, r_mat, False)
            return
        hx, hy, hz = sx * 0.5, sy * 0.5, sz * 0.5
        base = [
            (-hx, -hy, -hz), (hx, -hy, -hz), (hx, hy, -hz), (-hx, hy, -hz),
            (-hx, -hy, hz), (hx, -hy, hz), (hx, hy, hz), (-hx, hy, hz),
        ]
        pts = []
        for px, py, pz in base:
            t = taper_top if py > 0 else 1.0
            tf = taper_front if pz > 0 else 1.0
            dx = self.rng.uniform(-dent, dent) if dent > 0 else 0.0
            dy = self.rng.uniform(-dent, dent) if dent > 0 else 0.0
            dz = self.rng.uniform(-dent, dent) if dent > 0 else 0.0
            pts.append((px * t * tf + dx, py + dy, pz * t + dz))
        idx = self.add_pts(pts, cx, cy, cz, rx, ry, rz)
        self.add_quad(idx[0], idx[3], idx[2], idx[1], mat)
        self.add_quad(idx[4], idx[5], idx[6], idx[7], mat)
        self.add_quad(idx[0], idx[4], idx[7], idx[3], mat)
        self.add_quad(idx[1], idx[2], idx[6], idx[5], mat)
        self.add_quad(idx[3], idx[7], idx[6], idx[2], mat)
        self.add_quad(idx[0], idx[1], idx[5], idx[4], mat)

        if rivets and sx >= 0.10 and sy >= 0.08:
            ix = hx * 0.72 * min(1.0, taper_top)
            iy = hy * 0.72
            rr = max(0.008, min(0.015, min(sx, sy) * 0.09))
            for ox in (-ix, ix):
                for oy in (-iy, iy):
                    lx, ly, lz = ox, oy, hz + rr * 0.35
                    if rx != 0.0 or ry != 0.0 or rz != 0.0:
                        lx, ly, lz = rot_euler_deg(lx, ly, lz, rx, ry, rz)
                    self.add_sphere(cx + lx, cy + ly, cz + lz, rr, rr, rr * 0.6, u_segs=5, v_segs=3, mat=r_mat)

    def add_arc_shell(self, cx, cy, cz, radius, height, thick, deg_start, deg_end, segs=6,
                      axis="y", rx=0.0, ry=0.0, rz=0.0, mat=0, mirrored=False):
        """Contoured curved wrap plate (never blocks inner chassis)."""
        if mirrored and abs(cx) > 1e-4:
            self.add_arc_shell(cx, cy, cz, radius, height, thick, deg_start, deg_end, segs, axis, rx, ry, rz, mat, False)
            self.add_arc_shell(-cx, cy, cz, radius, height, thick, 180.0 - deg_end, 180.0 - deg_start, segs, axis, rx, -ry, -rz, mat, False)
            return
        step = (deg_end - deg_start) / segs
        chord = max(0.03, 2.0 * radius * math.sin(math.radians(abs(step) * 0.55))) * 1.12
        for i in range(segs):
            ang = math.radians(deg_start + (i + 0.5) * step)
            ca, sa = math.cos(ang), math.sin(ang)
            deg_mid = deg_start + (i + 0.5) * step
            if axis == "y":
                lx, ly, lz = radius * ca, 0.0, radius * sa
                prx, pry, prz = 0.0, 90.0 - deg_mid, 0.0
                sx, sy, sz = chord, height, thick
            else:
                lx, ly, lz = radius * ca, radius * sa, 0.0
                prx, pry, prz = 0.0, 0.0, deg_mid - 90.0
                sx, sy, sz = chord, thick, height
            if rx != 0.0 or ry != 0.0 or rz != 0.0:
                lx, ly, lz = rot_euler_deg(lx, ly, lz, rx, ry, rz)
            self.add_plate(cx + lx, cy + ly, cz + lz, sx, sy, sz, rx=prx + rx, ry=pry + ry, rz=prz + rz, dent=0.004, rivets=(i % 2 == 0), mat=mat)

    def add_wedge(self, cx, cy, cz, sx, sy, sz, slope="front", ratio=0.28,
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
        idx = self.add_pts(pts, cx, cy, cz, rx, ry, rz)
        self.add_quad(idx[0], idx[3], idx[2], idx[1], mat)
        self.add_quad(idx[4], idx[5], idx[6], idx[7], mat)
        self.add_quad(idx[0], idx[4], idx[7], idx[3], mat)
        self.add_quad(idx[1], idx[2], idx[6], idx[5], mat)
        self.add_quad(idx[3], idx[7], idx[6], idx[2], mat)
        self.add_quad(idx[0], idx[1], idx[5], idx[4], mat)

    def add_cylinder(self, cx, cy, cz, r_bot, r_top, height, segs=10, axis="y",
                     rx=0.0, ry=0.0, rz=0.0, mat=0, mirrored=False):
        if mirrored and abs(cx) > 1e-4:
            self.add_cylinder(cx, cy, cz, r_bot, r_top, height, segs, axis, rx, ry, rz, mat, False)
            self.add_cylinder(-cx, cy, cz, r_bot, r_top, height, segs, axis, rx, -ry, -rz, mat, False)
            return
        hy = height * 0.5
        has_rot = (rx != 0.0 or ry != 0.0 or rz != 0.0)

        def mk(ang, rad, h):
            a, b = rad * math.cos(ang), rad * math.sin(ang)
            lx, ly, lz = (a, h, b) if axis == "y" else ((a, b, h) if axis == "z" else (h, b, a))
            if has_rot:
                lx, ly, lz = rot_euler_deg(lx, ly, lz, rx, ry, rz)
            return (cx + lx, cy + ly, cz + lz)

        rb, rt = [], []
        for s in range(segs):
            ang = 2.0 * math.pi * s / segs
            rb.append(self.add_vert(*mk(ang, max(0.002, r_bot), -hy)))
            rt.append(self.add_vert(*mk(ang, max(0.002, r_top), hy)))
        for s in range(segs):
            sn = (s + 1) % segs
            self.add_quad(rb[s], rb[sn], rt[sn], rt[s], mat)
        bc, tc = self.add_vert(*mk(0.0, 0.0, -hy)), self.add_vert(*mk(0.0, 0.0, hy))
        for s in range(segs):
            sn = (s + 1) % segs
            self.add_tri(bc, rb[sn], rb[s], mat)
            self.add_tri(tc, rt[s], rt[sn], mat)

    def add_sphere(self, cx, cy, cz, rx_s, ry_s, rz_s, u_segs=8, v_segs=5,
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

        top, bot = pt(0, ry_s, 0), pt(0, -ry_s, 0)
        rings = []
        for v in range(1, v_segs):
            phi = math.pi * v / v_segs
            y, rr = math.cos(phi) * ry_s, math.sin(phi)
            rings.append([pt(math.cos(2 * math.pi * u / u_segs) * rr * rx_s, y, math.sin(2 * math.pi * u / u_segs) * rr * rz_s) for u in range(u_segs)])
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

    def add_spike(self, base, tip, r_base=0.020, segs=6, mat=3, mirrored=False):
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
        vb, vt = self.add_vert(*base), self.add_vert(*tip)
        for i in range(segs):
            j = (i + 1) % segs
            self.add_tri(ring[i], ring[j], vt, mat)
            self.add_tri(vb, ring[j], ring[i], mat)

    def add_curved_horn(self, base, mid, tip, r_base=0.044, mat=3, mat_collar=1, mirrored=False):
        if mirrored:
            self.add_curved_horn(base, mid, tip, r_base, mat, mat_collar, False)
            self.add_curved_horn((-base[0], base[1], base[2]), (-mid[0], mid[1], mid[2]), (-tip[0], tip[1], tip[2]), r_base, mat, mat_collar, False)
            return
        self.add_spike(base, mid, r_base, segs=6, mat=mat_collar)
        self.add_spike(mid, tip, r_base * 0.62, segs=6, mat=mat)

    def add_rebar_cage(self, pairs, rad=0.011, mat=1):
        for p0, p1 in pairs:
            self.add_beam(p0, p1, rad, rad, mat=mat)

    def add_chain_wrap(self, cx, cy, cz, rx_rad, rz_rad, links=12, axis="y", thick=0.014,
                       rx=0.0, ry=0.0, rz=0.0, mat=1, mirrored=False):
        if mirrored and abs(cx) > 1e-4:
            self.add_chain_wrap(cx, cy, cz, rx_rad, rz_rad, links, axis, thick, rx, ry, rz, mat, False)
            self.add_chain_wrap(-cx, cy, cz, rx_rad, rz_rad, links, axis, thick, rx, -ry, -rz, mat, False)
            return
        pts = []
        for i in range(links):
            ang = 2.0 * math.pi * i / links
            a, b = math.cos(ang) * rx_rad, math.sin(ang) * rz_rad
            lx, ly, lz = (a, 0.0, b) if axis == "y" else ((a, b, 0.0) if axis == "z" else (0.0, b, a))
            if rx != 0.0 or ry != 0.0 or rz != 0.0:
                lx, ly, lz = rot_euler_deg(lx, ly, lz, rx, ry, rz)
            pts.append((cx + lx, cy + ly, cz + lz))
        for i in range(links):
            p0, p1 = pts[i], pts[(i + 1) % links]
            w = thick * (1.25 if i % 2 == 0 else 0.88)
            self.add_beam(p0, p1, w, w * 0.72, mat=mat if i % 2 == 0 else 3)

    def add_saw_blade(self, cx, cy, cz, radius=0.14, thick=0.020, teeth=10, axis="x",
                      rx=0.0, ry=0.0, rz=0.0, mat=3, hub_mat=1, mirrored=False):
        if mirrored and abs(cx) > 1e-4:
            self.add_saw_blade(cx, cy, cz, radius, thick, teeth, axis, rx, ry, rz, mat, hub_mat, False)
            self.add_saw_blade(-cx, cy, cz, radius, thick, teeth, axis, rx, -ry, -rz, mat, hub_mat, False)
            return
        self.add_cylinder(cx, cy, cz, radius * 0.70, radius * 0.70, thick, segs=teeth, axis=axis, rx=rx, ry=ry, rz=rz, mat=hub_mat)
        for i in range(teeth):
            ang = 2.0 * math.pi * i / teeth
            bx, by = math.cos(ang) * radius * 0.64, math.sin(ang) * radius * 0.64
            tx, ty = math.cos(ang + 0.16) * radius * 1.06, math.sin(ang + 0.16) * radius * 1.06
            if axis == "x":
                bl, tl = (0.0, by, bx), (0.0, ty, tx)
            elif axis == "y":
                bl, tl = (bx, 0.0, by), (tx, 0.0, ty)
            else:
                bl, tl = (bx, by, 0.0), (tx, ty, 0.0)
            if rx != 0.0 or ry != 0.0 or rz != 0.0:
                bl = rot_euler_deg(*bl, rx, ry, rz)
                tl = rot_euler_deg(*tl, rx, ry, rz)
            self.add_spike((cx + bl[0], cy + bl[1], cz + bl[2]), (cx + tl[0], cy + tl[1], cz + tl[2]), r_base=radius * 0.14, segs=4, mat=mat)

    def add_exhaust_pipe(self, base, elbow, tip, radius=0.030, mat_pipe=1, mat_tip=3, glow=True, mirrored=False):
        if mirrored and abs(base[0]) > 1e-4:
            self.add_exhaust_pipe(base, elbow, tip, radius, mat_pipe, mat_tip, glow, False)
            self.add_exhaust_pipe((-base[0], base[1], base[2]), (-elbow[0], elbow[1], elbow[2]), (-tip[0], tip[1], tip[2]), radius, mat_pipe, mat_tip, glow, False)
            return
        self.add_beam(base, elbow, radius, radius, mat=mat_pipe)
        self.add_beam(elbow, tip, radius * 0.90, radius * 0.90, mat=mat_pipe)
        mid = (elbow[0] * 0.25 + tip[0] * 0.75, elbow[1] * 0.25 + tip[1] * 0.75, elbow[2] * 0.25 + tip[2] * 0.75)
        self.add_beam(mid, tip, radius * 1.25, radius * 1.25, mat=mat_tip)
        if glow:
            self.add_sphere(tip[0], tip[1], tip[2], radius * 0.72, radius * 0.72, radius * 0.72, u_segs=6, v_segs=4, mat=2)

    def add_piston(self, cx, cy, cz, length, r_outer=0.032, r_inner=0.018, rx=0.0, ry=0.0, rz=0.0, mirrored=False):
        if mirrored and abs(cx) > 1e-4:
            self.add_piston(cx, cy, cz, length, r_outer, r_inner, rx, ry, rz, False)
            self.add_piston(-cx, cy, cz, length, r_outer, r_inner, rx, -ry, -rz, False)
            return
        self.add_cylinder(cx, cy - length * 0.2, cz, r_outer, r_outer, length * 0.55, segs=8, rx=rx, ry=ry, rz=rz, mat=1)
        self.add_cylinder(cx, cy + length * 0.06, cz, r_outer * 1.25, r_outer * 1.25, length * 0.10, segs=8, rx=rx, ry=ry, rz=rz, mat=3)
        self.add_cylinder(cx, cy + length * 0.22, cz, r_inner, r_inner, length * 0.55, segs=8, rx=rx, ry=ry, rz=rz, mat=1)

    def add_torus_ring(self, cx, cy, cz, major_r, minor_r, segs=12, axis="z",
                       rx=0.0, ry=0.0, rz=0.0, mat=3, mirrored=False):
        if mirrored and abs(cx) > 1e-4:
            self.add_torus_ring(cx, cy, cz, major_r, minor_r, segs, axis, rx, ry, rz, mat, False)
            self.add_torus_ring(-cx, cy, cz, major_r, minor_r, segs, axis, rx, -ry, -rz, mat, False)
            return
        pts = []
        for i in range(segs):
            ang = 2.0 * math.pi * i / segs
            a, b = math.cos(ang) * major_r, math.sin(ang) * major_r
            lx, ly, lz = (a, b, 0.0) if axis == "z" else ((a, 0.0, b) if axis == "y" else (0.0, b, a))
            if rx != 0.0 or ry != 0.0 or rz != 0.0:
                lx, ly, lz = rot_euler_deg(lx, ly, lz, rx, ry, rz)
            pts.append((cx + lx, cy + ly, cz + lz))
        for i in range(segs):
            self.add_beam(pts[i], pts[(i + 1) % segs], minor_r, minor_r, mat=mat)

    def write_obj(self, path, crease_deg=34.0, uv_tile=1.45):
        present = {f[3] for f in self.faces}
        for m_idx in range(len(MAT_NAMES)):
            if m_idx not in present:
                a = self.add_vert(-0.001, 0.0, -0.001)
                b = self.add_vert(0.001, 0.0, -0.001)
                c = self.add_vert(0.0, 0.001, 0.001)
                self.add_tri(a, b, c, m_idx)

        lines = [
            "# Iron Knuckle Fitted Mad Max Humanoid Robot Gear\n",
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
            nx, ny, nz = uy * wz - uz * wy, uz * wx - ux * wz, ux * wy - uy * wx
            ln = math.sqrt(nx * nx + ny * ny + nz * nz)
            fnx, fny, fnz = (nx / ln, ny / ln, nz / ln) if ln > 1e-8 else (0.0, 1.0, 0.0)
            face_norms.append((fnx, fny, fnz, ln))
            vert_faces[a].append(f_idx)
            vert_faces[b].append(f_idx)
            vert_faces[c].append(f_idx)

        cos_thresh = math.cos(math.radians(crease_deg))
        norm_list = []
        corner_tmp = [[0, 0, 0] for _ in self.faces]
        for v_idx, inc in enumerate(vert_faces):
            for f_i in inc:
                fnx, fny, fnz, w_i = face_norms[f_i]
                ax, ay, az = fnx * w_i, fny * w_i, fnz * w_i
                for f_j in inc:
                    if f_i != f_j:
                        jnx, jny, jnz, w_j = face_norms[f_j]
                        if fnx * jnx + fny * jny + fnz * jnz >= cos_thresh:
                            ax += jnx * w_j
                            ay += jny * w_j
                            az += jnz * w_j
                norm_list.append(v_norm(ax, ay, az))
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
# 1. FITTED MAD MAX SKELETON HARNESSES (Pelvis Belt, Open Pauldrons, Bicep Splints)
# ==============================================================================
def build_fitted_skeletons():
    specs = [
        # slug, hipR, padW, padWing, spikes, saw, chain, bicepR
        ("brawler",        0.21, 1.00, 0.00, 3, False, True,  0.115),
        ("scrap_exo",      0.20, 0.96, 0.04, 4, False, True,  0.110),
        ("volt_runner",    0.18, 0.92, 0.09, 3, False, False, 0.100),
        ("gorilla",        0.25, 1.24, 0.05, 4, True,  True,  0.138),
        ("sumo",           0.26, 1.20, 0.02, 3, False, True,  0.135),
        ("mantis",         0.18, 0.90, 0.14, 2, True,  False, 0.095),
        ("shogun",         0.22, 1.14, 0.12, 4, False, False, 0.118),
        ("furnace",        0.23, 1.16, 0.04, 4, True,  True,  0.128),
        ("arachnid",       0.19, 1.04, 0.11, 5, True,  False, 0.105),
        ("valkyrie",       0.18, 1.06, 0.16, 3, False, False, 0.102),
        ("dreadnought",    0.26, 1.32, 0.05, 5, True,  True,  0.142),
        ("apex_sovereign", 0.23, 1.24, 0.15, 5, True,  True,  0.122),
    ]

    for slug, hr, ps, pw, spk, has_saw, has_chain, br in specs:
        # 1) PELVIS HARNESS: Open wrap hip skirts + spiked championship belt + rear chains (fits r~0.19..0.26)
        m = FittedScrapBuilder(f"skel_pelvis_{slug}")
        m.add_arc_shell(0, 0.0, 0, hr, 0.14, 0.032, 15, 165, segs=6, axis="y", mat=1)
        m.add_arc_shell(0, 0.0, 0, hr, 0.14, 0.032, 195, 345, segs=6, axis="y", mat=1)
        m.add_plate(hr + 0.02, -0.05, 0, 0.045, 0.22, 0.26, rz=14.0, mat=0, mirrored=True)
        m.add_wedge(0, -0.02, hr + 0.02, 0.20, 0.18, 0.08, slope="chin", ratio=0.45, mat=3)
        m.add_spike((0, -0.02, hr + 0.05), (0, -0.04, hr + 0.15), r_base=0.026, mat=3)
        m.add_plate(0, 0.04, hr + 0.04, 0.10, 0.04, 0.03, dent=0.0, rivets=False, mat=2)
        if has_chain:
            m.add_chain_wrap(0, -0.09, 0, hr + 0.03, hr + 0.01, links=12, axis="y", thick=0.014, mat=1)
        p_path = os.path.join(MODELS_PARTS_DIR, f"skel_{slug}_pelvis.obj")
        m.write_obj(p_path)
        if slug == "brawler":
            m.write_obj(os.path.join(MODELS_PARTS_DIR, "pelvis_hip.obj"))

        # 2) OPEN PAULDRON SHIELD (mounts over LeftShoulder outer -X/+Y cap without burying joint)
        m = FittedScrapBuilder(f"skel_shoulder_{slug}")
        m.add_plate(-0.08 * ps, 0.09 * ps, 0, 0.22 * ps, 0.06, 0.24 * ps, rz=22.0, mat=0)
        m.add_plate(-0.16 * ps, 0.01 * ps, 0, 0.06, 0.18 * ps, 0.22 * ps, rz=12.0, mat=0)
        m.add_rebar_cage([
            ((-0.18 * ps, 0.08 * ps, 0.13 * ps), (0.02, 0.13 * ps, 0.13 * ps)),
            ((-0.18 * ps, 0.08 * ps, -0.13 * ps), (0.02, 0.13 * ps, -0.13 * ps)),
        ], rad=0.012, mat=1)
        m.add_plate(-0.15 * ps, 0.04, 0.12 * ps, 0.10 * ps, 0.04 * ps, 0.03, dent=0.0, rivets=False, mat=2)
        if pw > 0.02:
            m.add_wedge(-0.18 * ps, 0.12 * ps, 0, 0.16 + pw, 0.05, 0.22 * ps, slope="blade_x", ratio=0.30, rz=24.0, mat=3)
        for si in range(spk):
            zoff = (si - (spk - 1) * 0.5) * 0.075
            m.add_spike((-0.11 * ps, 0.11 * ps, zoff), (-0.22 * ps - (si % 2) * 0.03, 0.24 * ps, zoff * 1.1), r_base=0.022, mat=3 if si % 2 == 0 else 1)
        if has_saw:
            m.add_saw_blade(-0.20 * ps, 0.02, 0, radius=0.12 * ps, thick=0.018, teeth=8, axis="x", rz=14.0, mat=3, hub_mat=1)
        s_path = os.path.join(MODELS_PARTS_DIR, f"skel_{slug}_shoulder.obj")
        m.write_obj(s_path)
        if slug == "brawler":
            m.write_obj(os.path.join(MODELS_PARTS_DIR, "shoulder_pad.obj"))

        # 3) OPEN C-CLAMP BICEP SPLINT & PISTON (mounts around Arm0 upper arm y = -0.18..0.04)
        m = FittedScrapBuilder(f"skel_upperarm_{slug}")
        m.add_arc_shell(0, -0.18, 0, br, 0.14, 0.026, -70, 70, segs=4, axis="y", mat=0)
        m.add_piston(-br - 0.02, -0.18, -0.03, 0.26, r_outer=0.024)
        m.add_chain_wrap(0, -0.18, 0, br + 0.02, br + 0.02, links=10, axis="y", thick=0.012, mat=1)
        m.add_spike((0.0, -0.18, br + 0.02), (0.0, -0.16, br + 0.09), r_base=0.020, mat=3)
        m.add_plate(0.0, -0.18, -br - 0.02, 0.04, 0.10, 0.02, dent=0.0, rivets=False, mat=2)
        u_path = os.path.join(MODELS_PARTS_DIR, f"skel_{slug}_upperarm.obj")
        m.write_obj(u_path)
        if slug == "brawler":
            m.write_obj(os.path.join(MODELS_PARTS_DIR, "upper_arm.obj"))


# ==============================================================================
# 2. 14 FITTED OPEN-FACE MAD MAX HEADGEAR (keeps humanoid face visible!)
# ==============================================================================
def build_fitted_heads():
    def open_crown_band(name, rad=0.145):
        m = FittedScrapBuilder(name)
        # Rear & side U-collar leaving front deg 45..135 (+Z face) open for the humanoid robot optics!
        m.add_arc_shell(0, 0.03, 0, rad, 0.16, 0.026, 130, 410, segs=6, axis="y", mat=0)
        m.add_plate(0, 0.13, -0.02, 0.22, 0.045, 0.24, dent=0.008, mat=1)
        return m

    # 1. Scrap Visor -> Welded Rebar Face-Cage + Ear Exhausts + Mohawk Strap
    m = open_crown_band("head_classic", 0.145)
    m.add_plate(0, 0.16, 0.01, 0.10, 0.05, 0.26, dent=0.006, mat=3)
    m.add_rebar_cage([((-0.12, -0.06, 0.15), (0.12, -0.06, 0.15)), ((-0.10, -0.11, 0.14), (0.10, -0.11, 0.14)), ((0.0, 0.13, 0.15), (0.0, 0.15, 0.16))], rad=0.010, mat=3)
    m.add_exhaust_pipe((0.15, 0.02, -0.04), (0.21, 0.14, -0.10), (0.23, 0.25, -0.14), radius=0.022, mirrored=True)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "head_classic.obj"))

    # 2. Retro CRT-Box -> Open-Front Welded TV Bezel Frame + Rabbit-Ear Spikes
    m = open_crown_band("head_crt_retro", 0.155)
    m.add_rebar_cage([
        ((-0.17, 0.14, 0.15), (0.17, 0.14, 0.15)),
        ((-0.17, -0.08, 0.15), (0.17, -0.08, 0.15)),
        ((-0.17, -0.08, 0.15), (-0.17, 0.14, 0.15)),
        ((0.17, -0.08, 0.15), (0.17, 0.14, 0.15)),
    ], rad=0.014, mat=3)
    m.add_exhaust_pipe((0.14, 0.16, -0.04), (0.20, 0.30, -0.10), (0.16, 0.40, -0.12), radius=0.018, glow=True)
    m.add_spike((-0.14, 0.16, -0.04), (-0.22, 0.36, -0.08), r_base=0.022, mat=3)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "head_crt_retro.obj"))

    # 3. Iron Cage -> Full Hannibal Rebar Birdcage Muzzle + Side Temple Spikes
    m = open_crown_band("head_cage", 0.150)
    bars = []
    for bx in (-0.11, -0.04, 0.04, 0.11):
        bars.append(((bx, -0.11, 0.16), (bx * 0.9, 0.14, 0.15)))
    bars.append(((-0.15, -0.07, 0.16), (0.15, -0.07, 0.16)))
    bars.append(((-0.15, 0.11, 0.16), (0.15, 0.11, 0.16)))
    m.add_rebar_cage(bars, rad=0.010, mat=3)
    m.add_spike((0.16, 0.08, 0.0), (0.28, 0.18, 0.04), r_base=0.024, mat=2, mirrored=True)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "head_cage.obj"))

    # 4. Cyclops -> Welded Snorkel Turret Brow + Crosshair Optic Monocle
    m = open_crown_band("head_cyclops", 0.150)
    m.add_cylinder(0, 0.03, 0.155, 0.075, 0.075, 0.04, segs=10, axis="z", mat=3)
    m.add_cylinder(0, 0.03, 0.175, 0.045, 0.045, 0.03, segs=10, axis="z", mat=2)
    m.add_rebar_cage([((-0.07, 0.03, 0.195), (0.07, 0.03, 0.195)), ((0.0, -0.04, 0.195), (0.0, 0.10, 0.195))], rad=0.008, mat=1)
    m.add_exhaust_pipe((0.14, 0.10, -0.06), (0.20, 0.24, -0.12), (0.22, 0.34, -0.15), radius=0.020, mirrored=True)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "head_cyclops.obj"))

    # 5. Bullhorn Helm -> Massive Curved Ram Horns + Spiked Brass Nose Ring
    m = open_crown_band("head_horned", 0.150)
    m.add_curved_horn((0.15, 0.10, 0.02), (0.30, 0.24, 0.10), (0.22, 0.40, 0.22), r_base=0.052, mat=3, mirrored=True)
    m.add_torus_ring(0, -0.08, 0.17, 0.045, 0.011, segs=10, axis="z", mat=3)
    m.add_plate(0, 0.15, 0.08, 0.14, 0.04, 0.05, dent=0.0, rivets=False, mat=2)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "head_horned.obj"))

    # 6. Spark Mohawk -> Giant Circular Buzzsaw Mohawk Crest + Cheek Armor Shields
    m = open_crown_band("head_mohawk", 0.145)
    m.add_saw_blade(0, 0.20, 0.0, radius=0.18, thick=0.026, teeth=10, axis="x", mat=3, hub_mat=2)
    m.add_plate(0.16, -0.03, 0.04, 0.04, 0.18, 0.18, rz=12.0, ry=-12.0, mat=3, mirrored=True)
    m.add_spike((0.18, 0.02, 0.10), (0.27, 0.05, 0.16), r_base=0.020, mat=2, mirrored=True)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "head_mohawk.obj"))

    # 7. Ronin Crest -> Scrap Kabuto Brim + Twin Machete V-Crest + Fanged Jaw
    m = open_crown_band("head_samurai", 0.150)
    m.add_plate(0, 0.14, -0.04, 0.42, 0.045, 0.34, rx=14.0, mat=0)
    m.add_wedge(0.13, 0.23, 0.12, 0.22, 0.14, 0.03, slope="blade_x", ratio=0.25, rz=-30.0, mat=3, mirrored=True)
    m.add_cylinder(0, 0.17, 0.14, 0.038, 0.038, 0.04, segs=8, axis="z", mat=2)
    for tx in (-0.08, -0.03, 0.03, 0.08):
        m.add_spike((tx, -0.10, 0.15), (tx, -0.03, 0.17), r_base=0.013, mat=3)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "head_samurai.obj"))

    # 8. Valkyrie Wing -> Jagged Cleaver Temple Wings + Barbed Forehead Crest
    m = open_crown_band("head_valkyrie", 0.145)
    m.add_wedge(0.18, 0.10, -0.04, 0.06, 0.28, 0.28, slope="back", ratio=0.28, rz=-22.0, mat=3, mirrored=True)
    m.add_spike((0.20, 0.18, -0.12), (0.30, 0.34, -0.24), r_base=0.022, mat=2, mirrored=True)
    m.add_plate(0, 0.15, 0.04, 0.09, 0.05, 0.22, mat=3)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "head_valkyrie.obj"))

    # 9. Tesla Dome -> Ignition-Coil Halo Crown + Lightning Arresters
    m = open_crown_band("head_tesla", 0.148)
    m.add_torus_ring(0, 0.18, 0, 0.15, 0.018, segs=12, axis="y", mat=3)
    m.add_torus_ring(0, 0.26, 0, 0.10, 0.016, segs=10, axis="y", mat=2)
    m.add_cylinder(0, 0.24, 0, 0.04, 0.03, 0.18, segs=8, mat=1)
    m.add_sphere(0, 0.35, 0, 0.055, 0.055, 0.055, mat=2)
    m.add_spike((0.15, 0.14, 0), (0.26, 0.26, 0), r_base=0.018, mat=3, mirrored=True)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "head_tesla.obj"))

    # 10. Arachnid Quad -> Scrap Mandibles + 4 Spotlight Goggle Optics + Spikes
    m = open_crown_band("head_arachnid", 0.148)
    for ox, oy in ((0.10, 0.08), (0.14, -0.01)):
        m.add_cylinder(ox, oy, 0.13, 0.042, 0.038, 0.07, segs=8, axis="z", mat=1, mirrored=True)
        m.add_cylinder(ox, oy, 0.16, 0.026, 0.026, 0.03, segs=8, axis="z", mat=2, mirrored=True)
    m.add_curved_horn((0.12, -0.09, 0.12), (0.15, -0.14, 0.21), (0.07, -0.14, 0.27), r_base=0.022, mat=3, mirrored=True)
    m.add_spike((0.15, 0.14, -0.06), (0.25, 0.32, -0.14), r_base=0.020, mat=3, mirrored=True)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "head_arachnid.obj"))

    # 11. Dreadnought Overlord -> Welded Bunker Brow Visor + Quad Horns + Chimneys
    m = open_crown_band("head_overlord", 0.160)
    m.add_plate(0, 0.13, 0.08, 0.38, 0.07, 0.20, mat=1)
    m.add_plate(0, -0.09, 0.13, 0.30, 0.08, 0.10, mat=3)
    for sx in (-0.14, -0.05, 0.05, 0.14):
        m.add_spike((sx, 0.17, 0.04), (sx * 1.15, 0.33, 0.0), r_base=0.024, mat=3)
    m.add_exhaust_pipe((0.18, 0.06, -0.06), (0.25, 0.22, -0.12), (0.27, 0.36, -0.14), radius=0.026, mirrored=True)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "head_overlord.obj"))

    # 12. Apex Crown -> Warlord Scrap-Iron 5-Blade Crown
    m = open_crown_band("head_apex", 0.150)
    for xo, zo, h in ((-0.13, 0.04, 0.18), (0.0, 0.07, 0.26), (0.13, 0.04, 0.18), (-0.12, -0.08, 0.15), (0.12, -0.08, 0.15)):
        m.add_spike((xo, 0.14, zo), (xo * 1.25, 0.14 + h, zo * 1.2), r_base=0.028, mat=3)
        m.add_plate(xo, 0.20, zo + 0.015, 0.03, 0.06, 0.025, dent=0.0, rivets=False, mat=2)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "head_apex.obj"))

    # 13. Pharaoh Nemes -> Bolted Scrap-Copper Sphinx Flaps + Forehead Spike
    m = open_crown_band("head_pharaoh", 0.148)
    m.add_plate(0.18, -0.01, -0.02, 0.08, 0.34, 0.22, rz=14.0, mat=0, mirrored=True)
    m.add_plate(0.20, -0.01, 0.08, 0.05, 0.30, 0.05, rz=14.0, mat=3, mirrored=True)
    m.add_spike((0, 0.14, 0.13), (0, 0.28, 0.21), r_base=0.028, mat=2)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "head_pharaoh.obj"))

    # 14. Gladiator -> Spiked Corinthian Crest Spine + Cheek Shields
    m = open_crown_band("head_gladiator", 0.148)
    for zi in range(5):
        ang = math.radians(25 + zi * 32)
        bx, by, bz = 0.0, 0.02 + math.sin(ang) * 0.15, math.cos(ang) * 0.15
        m.add_spike((bx, by, bz), (bx, by + math.sin(ang) * 0.14, bz + math.cos(ang) * 0.14), r_base=0.025, mat=3 if zi % 2 == 0 else 2)
    m.add_plate(0.15, -0.04, 0.07, 0.05, 0.19, 0.15, ry=22.0, mat=1, mirrored=True)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "head_gladiator.obj"))


# ==============================================================================
# 3. 14 FITTED MAD MAX CHEST HARNESSES (Mounts onto Chest bone cleanly!)
# ==============================================================================
def build_fitted_torsos():
    def wrap_harness(name):
        m = FittedScrapBuilder(name)
        m.add_chain_wrap(0, -0.10, 0, 0.24, 0.18, links=12, axis="y", thick=0.015, mat=1)
        m.add_plate(0.14, 0.02, 0.17, 0.20, 0.26, 0.05, ry=-18.0, mat=0, mirrored=True)
        m.add_plate(0, 0.04, -0.16, 0.28, 0.28, 0.05, mat=1)
        return m

    # 1. Barrel Harness -> Strapped Iron Breastplate + Diagonal Chain + Stacks
    m = wrap_harness("torso_scrap")
    m.add_beam((-0.24, 0.16, 0.19), (0.24, -0.14, 0.19), 0.024, 0.018, mat=3)
    m.add_cylinder(0, 0.02, 0.19, 0.08, 0.08, 0.05, segs=10, axis="z", mat=1)
    m.add_cylinder(0, 0.02, 0.21, 0.045, 0.045, 0.03, segs=8, axis="z", mat=2)
    m.add_exhaust_pipe((0.20, 0.08, -0.14), (0.28, 0.24, -0.20), (0.30, 0.36, -0.22), radius=0.032, mirrored=True)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "torso_scrap.obj"))

    # 2. Piston Ribcage -> Bolted Steel Ribs + Chest Furnace Core
    m = wrap_harness("torso_ribcage")
    for ry in (-0.10, 0.02, 0.12):
        m.add_plate(0, ry, 0.18, 0.44, 0.06, 0.06, mat=3 if ry == 0.02 else 0)
        m.add_spike((0.22, ry, 0.16), (0.31, ry + 0.02, 0.20), r_base=0.020, mat=3, mirrored=True)
    m.add_sphere(0, 0.02, 0.19, 0.08, 0.09, 0.06, mat=2)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "torso_ribcage.obj"))

    # 3. Aero Frame -> Interceptor Collar Blades + Center Vent
    m = wrap_harness("torso_aero")
    m.add_wedge(0.18, 0.08, 0.16, 0.18, 0.20, 0.10, slope="front", ratio=0.30, ry=-18.0, mat=3, mirrored=True)
    m.add_plate(0, 0.02, 0.19, 0.10, 0.18, 0.04, dent=0.0, rivets=False, mat=2)
    m.add_exhaust_pipe((0.18, 0.08, -0.14), (0.28, 0.24, -0.22), (0.30, 0.36, -0.24), radius=0.028, mirrored=True)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "torso_aero.obj"))

    # 4. Bulldozer Hull -> Serrated Plow Bib + Twin Floodlights + Smokestacks
    m = wrap_harness("torso_dozer")
    m.add_wedge(0, -0.06, 0.20, 0.56, 0.20, 0.18, slope="front", ratio=0.32, mat=1)
    for tx in (-0.22, -0.11, 0.0, 0.11, 0.22):
        m.add_spike((tx, -0.13, 0.28), (tx, -0.17, 0.38), r_base=0.024, mat=3)
    m.add_plate(0.18, 0.14, 0.19, 0.11, 0.07, 0.06, dent=0.002, mat=2, mirrored=True)
    m.add_exhaust_pipe((0.22, 0.12, -0.14), (0.30, 0.30, -0.18), (0.30, 0.44, -0.18), radius=0.036, mirrored=True)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "torso_dozer.obj"))

    # 5. Anvil Plate -> I-Beam Bumper Yoke + Collar Spikes
    m = wrap_harness("torso_anvil")
    m.add_plate(0, 0.14, 0.04, 0.58, 0.12, 0.38, mat=1)
    m.add_beam((-0.34, 0.02, 0.22), (0.34, 0.0, 0.22), 0.038, 0.032, mat=3)
    m.add_spike((0.24, 0.18, 0.02), (0.34, 0.34, 0.0), r_base=0.032, mat=3, mirrored=True)
    m.add_plate(0, 0.08, 0.23, 0.26, 0.05, 0.04, dent=0.0, rivets=False, mat=2)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "torso_anvil.obj"))

    # 6. Twin-Jet Chest -> Salvaged Bomber Intakes + Rebar Grate
    m = wrap_harness("torso_turbine")
    m.add_cylinder(0.14, 0.04, 0.19, 0.10, 0.08, 0.12, segs=10, axis="z", mat=3, mirrored=True)
    m.add_cylinder(0.14, 0.04, 0.22, 0.06, 0.06, 0.05, segs=8, axis="z", mat=2, mirrored=True)
    m.add_rebar_cage([((0.06, 0.04, 0.25), (0.22, 0.04, 0.25)), ((-0.22, 0.04, 0.25), (-0.06, 0.04, 0.25))], rad=0.010, mat=1)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "torso_turbine.obj"))

    # 7. Mantis Shell -> Crossed Cleaver Ribs
    m = wrap_harness("torso_mantis")
    m.add_wedge(0, 0.04, 0.19, 0.38, 0.22, 0.12, slope="front", ratio=0.28, mat=3)
    m.add_spike((0.18, 0.12, 0.10), (0.32, 0.28, 0.16), r_base=0.024, mat=3, mirrored=True)
    m.add_plate(0.14, 0.0, 0.21, 0.04, 0.22, 0.04, rz=-14.0, dent=0.0, rivets=False, mat=2, mirrored=True)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "torso_mantis.obj"))

    # 8. Shogun Lamellar -> Overlapping Scrap License Plates + Oni Fangs
    m = wrap_harness("torso_shogun")
    for ry in (-0.10, 0.0, 0.10):
        m.add_plate(0, ry, 0.19, 0.46, 0.08, 0.06, rx=-14.0, mat=3 if ry == 0.0 else 0)
    m.add_spike((0.18, 0.16, 0.16), (0.26, 0.28, 0.22), r_base=0.024, mat=3, mirrored=True)
    m.add_plate(0, 0.05, 0.22, 0.24, 0.06, 0.04, dent=0.0, rivets=False, mat=2)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "torso_shogun.obj"))

    # 9. Furnace Boiler -> Glowing Rebar Firebox + Twin High Smokestacks
    m = wrap_harness("torso_furnace")
    m.add_plate(0, 0.0, 0.18, 0.30, 0.26, 0.08, mat=3)
    m.add_plate(0, 0.0, 0.21, 0.22, 0.18, 0.04, dent=0.0, rivets=False, mat=2)
    m.add_rebar_cage([((-0.12, ry, 0.235), (0.12, ry, 0.235)) for ry in (-0.06, 0.0, 0.06)], rad=0.011, mat=1)
    m.add_exhaust_pipe((0.20, 0.10, -0.14), (0.26, 0.32, -0.18), (0.26, 0.48, -0.18), radius=0.040, mirrored=True)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "torso_furnace.obj"))

    # 10. Bank Vault Door -> Salvaged Safe Door Chest Shield & Wheel
    m = wrap_harness("torso_vault")
    m.add_cylinder(0, 0.02, 0.19, 0.18, 0.18, 0.06, segs=10, axis="z", mat=1)
    m.add_torus_ring(0, 0.02, 0.22, 0.13, 0.018, segs=10, axis="z", mat=3)
    m.add_plate(0, 0.02, 0.23, 0.26, 0.045, 0.03, dent=0.0, rivets=False, mat=2)
    m.add_plate(0, 0.02, 0.23, 0.045, 0.26, 0.03, dent=0.0, rivets=False, mat=2)
    m.add_spike((0.24, 0.14, 0.18), (0.34, 0.24, 0.24), r_base=0.026, mat=3, mirrored=True)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "torso_vault.obj"))

    # 11. Quantum Exo -> Caged Arc-Reactor Ring on Chest
    m = wrap_harness("torso_exo")
    m.add_sphere(0, 0.03, 0.19, 0.10, 0.10, 0.05, mat=2)
    m.add_torus_ring(0, 0.03, 0.21, 0.13, 0.018, segs=10, axis="z", mat=3)
    m.add_rebar_cage([((-0.14, 0.03, 0.24), (0.14, 0.03, 0.24)), ((0.0, -0.11, 0.24), (0.0, 0.17, 0.24))], rad=0.010, mat=1)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "torso_exo.obj"))

    # 12. Titan Aegis -> Siege Collar Spikes & Twin Breast Shields
    m = wrap_harness("torso_titan")
    m.add_plate(0.16, 0.04, 0.19, 0.22, 0.24, 0.08, mat=0, mirrored=True)
    m.add_plate(0.16, 0.08, 0.22, 0.16, 0.07, 0.04, mat=3, mirrored=True)
    for sx in (-0.20, -0.10, 0.0, 0.10, 0.20):
        m.add_spike((sx, 0.17, -0.12), (sx * 1.15, 0.34, -0.18), r_base=0.024, mat=3)
    m.add_cylinder(0, 0.03, 0.20, 0.07, 0.07, 0.04, segs=8, axis="z", mat=2)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "torso_titan.obj"))

    # 13. V8 Supercharger -> Exposed Twin-Bank V8 Engine + 6 Header Exhausts
    m = wrap_harness("torso_v8engine")
    m.add_plate(0.14, 0.04, 0.20, 0.19, 0.24, 0.14, rz=-24.0, mat=1, mirrored=True)
    for ry in (-0.02, 0.06, 0.14):
        m.add_exhaust_pipe((0.18, ry, 0.22), (0.29, ry + 0.06, 0.16), (0.34, ry + 0.16, 0.06), radius=0.024, glow=True, mirrored=True)
    m.add_plate(0, 0.12, 0.23, 0.18, 0.12, 0.12, mat=3)
    m.add_plate(0, -0.06, 0.21, 0.20, 0.08, 0.04, dent=0.0, rivets=False, mat=2)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "torso_v8engine.obj"))

    # 14. Halo Monk Shell -> Wasteland Shaman Chest Ring + Giant Spiked Cogwheel Back-Halo
    m = wrap_harness("torso_cyber_monk")
    m.add_torus_ring(0, 0.03, 0.19, 0.14, 0.018, segs=10, axis="z", mat=3)
    m.add_sphere(0, 0.03, 0.20, 0.06, 0.06, 0.04, mat=2)
    m.add_saw_blade(0, 0.24, -0.22, radius=0.34, thick=0.024, teeth=12, axis="z", mat=3, hub_mat=1)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "torso_cyber_monk.obj"))


# ==============================================================================
# 4. 14 FITTED FOREARM & FIST WEAPONS (Mounts on Hand, +Z punch direction)
#    Extends z = -0.18 (forearm) to +0.18..+0.30 (weapon/knuckle impact!)
# ==============================================================================
def build_fitted_gloves():
    def forearm_cuff(name):
        m = FittedScrapBuilder(name)
        m.add_arc_shell(0, 0, -0.10, 0.095, 0.18, 0.024, -75, 75, segs=4, axis="z", rx=90.0, mat=1)
        m.add_chain_wrap(0, 0, -0.04, 0.11, 0.11, links=10, axis="z", thick=0.013, mat=1)
        return m

    # 1. Riveted Scrap -> Chain-Wrapped Spiked Boxing Knuckle
    m = forearm_cuff("glove_riveted")
    m.add_plate(0, 0, 0.07, 0.18, 0.17, 0.16, mat=0)
    for kx in (-0.06, -0.02, 0.02, 0.06):
        m.add_spike((kx, 0.0, 0.15), (kx, 0.0, 0.24), r_base=0.018, mat=3)
    m.add_plate(0, 0.09, 0.07, 0.12, 0.03, 0.08, dent=0.0, rivets=False, mat=2)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "glove_riveted.obj"))

    # 2. Wrecking Ball -> Spiked Demolition Mace Head
    m = forearm_cuff("glove_wreckball")
    m.add_sphere(0, 0, 0.11, 0.16, 0.16, 0.16, mat=0)
    m.add_torus_ring(0, 0, 0.11, 0.165, 0.016, segs=10, axis="z", mat=3)
    for dx, dy, dz in ((1, 0, 0), (-1, 0, 0), (0, 1, 0), (0, -1, 0), (0, 0, 1)):
        m.add_spike((dx * 0.14, dy * 0.14, 0.11 + dz * 0.14), (dx * 0.25, dy * 0.25, 0.11 + dz * 0.25), r_base=0.024, mat=3)
    m.add_cylinder(0, 0, 0.11, 0.17, 0.17, 0.03, segs=10, axis="z", mat=2)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "glove_wreckball.obj"))

    # 3. Buzzguard -> Spinning Road-Saw Gauntlet
    m = forearm_cuff("glove_buzzguard")
    m.add_plate(0, 0, 0.06, 0.17, 0.17, 0.15, mat=0)
    m.add_saw_blade(0, 0, -0.02, radius=0.22, thick=0.022, teeth=12, axis="z", mat=3, hub_mat=2)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "glove_buzzguard.obj"))

    # 4. Volt Shock -> Caged Electro-Coil Stun Knuckle
    m = forearm_cuff("glove_shock")
    m.add_plate(0, 0, 0.06, 0.17, 0.16, 0.17, mat=0)
    m.add_torus_ring(0, 0, 0.01, 0.12, 0.016, segs=10, axis="z", mat=3)
    m.add_plate(0, 0.09, 0.07, 0.14, 0.04, 0.11, dent=0.0, rivets=False, mat=2)
    for sx in (-0.05, 0.05):
        m.add_spike((sx, 0.01, 0.15), (sx, 0.01, 0.26), r_base=0.020, mat=2)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "glove_shock.obj"))

    # 5. Piledriver -> Heavy Hydraulic Ram Block + Spikes
    m = forearm_cuff("glove_piledriver")
    m.add_plate(0, 0, 0.08, 0.22, 0.20, 0.19, mat=0)
    m.add_plate(0, 0, 0.19, 0.20, 0.17, 0.06, mat=3)
    m.add_piston(-0.11, 0.07, -0.05, 0.20, rx=90.0)
    for sx in (-0.07, 0.07):
        for sy in (-0.06, 0.06):
            m.add_spike((sx, sy, 0.21), (sx, sy, 0.28), r_base=0.020, mat=3)
    m.add_plate(0, 0.10, 0.08, 0.14, 0.03, 0.09, dent=0.0, rivets=False, mat=2)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "glove_piledriver.obj"))

    # 6. Jackhammer -> Pneumatic Concrete-Breaker Chisel Spike
    m = forearm_cuff("glove_jackhammer")
    m.add_plate(0, 0, 0.06, 0.18, 0.17, 0.16, mat=0)
    m.add_cylinder(0, 0, 0.16, 0.075, 0.06, 0.10, segs=8, axis="z", mat=3)
    m.add_spike((0, 0, 0.19), (0, 0, 0.34), r_base=0.048, segs=6, mat=2)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "glove_jackhammer.obj"))

    # 7. Mantis Blade -> Welded Scrap Cleaver Side-Blade
    m = forearm_cuff("glove_mantis")
    m.add_plate(0, 0, 0.06, 0.16, 0.15, 0.16, mat=0)
    m.add_wedge(-0.11, 0.01, 0.03, 0.035, 0.13, 0.34, slope="front", ratio=0.18, mat=3)
    m.add_spike((-0.11, 0.04, 0.18), (-0.11, 0.01, 0.32), r_base=0.020, mat=2)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "glove_mantis.obj"))

    # 8. Riot Buckler -> Rusted Cross-Braced Spiked Shield Door
    m = forearm_cuff("glove_shield")
    m.add_plate(0, 0, 0.06, 0.17, 0.16, 0.16, mat=0)
    m.add_plate(-0.13, 0, 0.0, 0.05, 0.36, 0.34, mat=0)
    m.add_beam((-0.16, -0.15, -0.13), (-0.16, 0.15, 0.13), 0.016, 0.012, mat=3)
    m.add_beam((-0.16, 0.15, -0.13), (-0.16, -0.15, 0.13), 0.016, 0.012, mat=3)
    m.add_spike((-0.16, 0, 0.0), (-0.26, 0, 0.0), r_base=0.030, mat=2)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "glove_shield.obj"))

    # 9. Magma Piston -> Slag-Crucible Heated Hammer Fist + Stack
    m = forearm_cuff("glove_magma")
    m.add_sphere(0, 0, 0.08, 0.14, 0.13, 0.14, mat=0)
    m.add_plate(0, 0, 0.17, 0.18, 0.14, 0.05, mat=3)
    m.add_exhaust_pipe((0, 0.09, -0.06), (0, 0.19, -0.12), (0, 0.26, -0.15), radius=0.026, glow=True)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "glove_magma.obj"))

    # 10. Plasma Claw -> Triple Excavator Ripper Claws
    m = forearm_cuff("glove_plasmaclaw")
    m.add_plate(0, 0, 0.05, 0.17, 0.16, 0.15, mat=0)
    for kx in (-0.065, 0.0, 0.065):
        m.add_wedge(kx, 0.02, 0.17, 0.032, 0.10, 0.14, slope="front", ratio=0.18, mat=3)
        m.add_spike((kx, 0.01, 0.22), (kx * 1.1, -0.01, 0.31), r_base=0.016, mat=2)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "glove_plasmaclaw.obj"))

    # 11. Gravity Orb -> Industrial Electromagnet Ring Claw
    m = forearm_cuff("glove_gravity")
    m.add_sphere(0, 0, 0.10, 0.13, 0.13, 0.13, mat=2)
    m.add_torus_ring(0, 0, 0.10, 0.17, 0.018, segs=10, axis="y", mat=3)
    m.add_plate(0, 0, 0.08, 0.26, 0.09, 0.16, mat=0)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "glove_gravity.obj"))

    # 12. Titan Mega -> Heavy Bulldozer Tread Block + Rebar Guard
    m = forearm_cuff("glove_titan")
    m.add_plate(0, 0, 0.08, 0.22, 0.20, 0.18, mat=0)
    m.add_plate(0, 0, 0.18, 0.20, 0.16, 0.05, mat=3)
    m.add_beam((-0.12, 0.05, 0.21), (0.12, 0.05, 0.21), 0.018, 0.018, mat=3)
    m.add_beam((-0.12, -0.05, 0.21), (0.12, -0.05, 0.21), 0.018, 0.018, mat=3)
    m.add_plate(0, 0.10, 0.09, 0.16, 0.04, 0.10, dent=0.0, rivets=False, mat=2)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "glove_titan.obj"))

    # 13. Auger Drill -> Massive Rotary Bore Cone + Saw Collar
    m = forearm_cuff("glove_drill")
    m.add_saw_blade(0, 0, 0.04, radius=0.16, thick=0.022, teeth=8, axis="z", mat=3, hub_mat=1)
    m.add_spike((0, 0, 0.06), (0, 0, 0.34), r_base=0.11, segs=8, mat=1)
    m.add_torus_ring(0, 0, 0.16, 0.072, 0.014, segs=10, axis="z", mat=2)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "glove_drill.obj"))

    # 14. Brass Duster -> Oversized Spiked Brass Knuckleduster
    m = forearm_cuff("glove_knuckleduster")
    m.add_plate(0, 0, 0.06, 0.18, 0.16, 0.15, mat=0)
    for kx in (-0.07, -0.025, 0.025, 0.07):
        m.add_cylinder(kx, 0.01, 0.16, 0.032, 0.032, 0.04, segs=8, axis="y", mat=3)
        m.add_spike((kx, 0.01, 0.18), (kx, 0.01, 0.25), r_base=0.016, mat=3)
    m.add_plate(0, 0.09, 0.06, 0.14, 0.03, 0.07, dent=0.0, rivets=False, mat=2)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "glove_knuckleduster.obj"))


# ==============================================================================
# 5. 14 FITTED SHIN GREAVES & KNEE RAMS (y = -0.22..+0.20 around Leg1)
# ==============================================================================
def build_fitted_legs():
    def shin_greave(name, width=0.18, has_saw=False, has_chain=False, has_jet=False):
        m = FittedScrapBuilder(name)
        m.add_arc_shell(0, 0.0, 0, width * 0.56, 0.32, 0.026, 20, 160, segs=5, axis="y", mat=0)
        m.add_plate(0, 0.12, width * 0.54, width * 0.72, 0.13, 0.06, mat=3)
        m.add_spike((0, 0.13, width * 0.58), (0, 0.16, width * 0.58 + 0.09), r_base=0.024, mat=3)
        m.add_piston(width * 0.48, 0.0, -width * 0.42, 0.32, r_outer=0.024)
        m.add_plate(0, -0.04, width * 0.56, 0.07, 0.11, 0.03, dent=0.0, rivets=False, mat=2)
        if has_saw:
            m.add_saw_blade(width * 0.54, 0.06, 0, radius=0.11, thick=0.020, teeth=8, axis="x", mat=3, hub_mat=1)
        if has_chain:
            m.add_chain_wrap(0, -0.06, 0, width * 0.62, width * 0.60, links=10, axis="y", thick=0.013, mat=1)
        if has_jet:
            m.add_exhaust_pipe((0, 0.08, -width * 0.52), (0, -0.06, -width * 0.68), (0, -0.18, -width * 0.74), radius=0.034, glow=True)
        return m

    for slug, kw, hs, hc, hj in (
        ("spring",        0.18, False, True,  False),
        ("wheels",        0.18, True,  False, False),
        ("sumo",          0.23, False, True,  False),
        ("hover",         0.17, False, False, True),
        ("tread",         0.22, True,  True,  False),
        ("reverse",       0.18, False, False, True),
        ("strider",       0.16, False, False, True),
        ("hakama",        0.22, False, True,  False),
        ("hydraulic",     0.20, False, True,  False),
        ("jetboot",       0.19, True,  False, True),
        ("quantum",       0.18, False, False, True),
        ("apex",          0.21, True,  True,  False),
        ("piston_hopper", 0.19, False, True,  False),
        ("centurion",     0.21, False, True,  False),
    ):
        shin_greave(f"leg_{slug}", kw, hs, hc, hj).write_obj(os.path.join(MODELS_PARTS_DIR, f"leg_{slug}.obj"))


# ==============================================================================
# 6. 14 FITTED BACK CORES (Mounts behind Chest along -Z)
# ==============================================================================
def build_fitted_cores():
    def back_mount(name):
        m = FittedScrapBuilder(name)
        m.add_plate(0, 0, -0.04, 0.28, 0.26, 0.06, mat=1)
        return m

    m = back_mount("core_battery")
    m.add_plate(0, 0, -0.10, 0.26, 0.24, 0.10, mat=0)
    m.add_rebar_cage([((-0.14, 0.12, -0.16), (0.14, -0.12, -0.16)), ((-0.14, -0.12, -0.16), (0.14, 0.12, -0.16))], rad=0.011, mat=1)
    m.add_exhaust_pipe((0.10, 0.08, -0.08), (0.14, 0.22, -0.14), (0.14, 0.30, -0.18), radius=0.022, mirrored=True)
    m.add_plate(0, 0.08, -0.16, 0.16, 0.05, 0.03, dent=0.0, rivets=False, mat=2)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "core_battery.obj"))

    m = back_mount("core_v8pipes")
    for sx, h_top in ((-0.18, 0.36), (-0.09, 0.44), (0.09, 0.44), (0.18, 0.36)):
        m.add_exhaust_pipe((sx * 0.65, 0.04, -0.08), (sx, 0.20, -0.14), (sx * 1.15, h_top, -0.20), radius=0.028, glow=True)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "core_v8pipes.obj"))

    m = back_mount("core_volt")
    m.add_cylinder(0.11, 0.02, -0.10, 0.065, 0.065, 0.30, segs=8, mat=1, mirrored=True)
    m.add_torus_ring(0.11, 0.06, -0.10, 0.08, 0.015, segs=10, axis="y", mat=3, mirrored=True)
    m.add_spike((0.11, 0.17, -0.10), (0.16, 0.30, -0.14), r_base=0.025, mat=2, mirrored=True)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "core_volt.obj"))

    m = back_mount("core_flywheel")
    m.add_saw_blade(0, 0.02, -0.14, radius=0.24, thick=0.055, teeth=12, axis="z", mat=3, hub_mat=0)
    m.add_cylinder(0, 0.02, -0.18, 0.07, 0.07, 0.05, segs=8, axis="z", mat=2)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "core_flywheel.obj"))

    m = back_mount("core_jetpack")
    m.add_plate(0, 0.03, -0.10, 0.36, 0.26, 0.14, mat=0)
    m.add_exhaust_pipe((0.13, 0.0, -0.14), (0.16, -0.14, -0.18), (0.18, -0.24, -0.20), radius=0.06, glow=True, mirrored=True)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "core_jetpack.obj"))

    m = back_mount("core_teslatower")
    m.add_cylinder(0, 0.24, -0.12, 0.048, 0.032, 0.36, segs=8, mat=1)
    m.add_torus_ring(0, 0.30, -0.12, 0.11, 0.016, segs=10, axis="y", mat=3)
    m.add_sphere(0, 0.44, -0.12, 0.09, 0.09, 0.09, mat=2)
    m.add_spike((0, 0.44, -0.12), (0, 0.62, -0.12), r_base=0.024, mat=3)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "core_teslatower.obj"))

    m = back_mount("core_plasma")
    m.add_sphere(0, 0.0, -0.12, 0.13, 0.13, 0.12, mat=2)
    m.add_torus_ring(0, 0.0, -0.13, 0.17, 0.018, segs=10, axis="z", mat=3)
    m.add_chain_wrap(0, 0.0, -0.12, 0.16, 0.16, links=10, axis="z", thick=0.013, mat=1)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "core_plasma.obj"))

    m = back_mount("core_pods")
    m.add_plate(0.28, 0.20, -0.06, 0.18, 0.18, 0.20, mat=0, mirrored=True)
    m.add_spike((0.36, 0.26, -0.06), (0.46, 0.34, -0.06), r_base=0.024, mat=3, mirrored=True)
    m.add_plate(0.28, 0.20, 0.05, 0.12, 0.12, 0.03, dent=0.0, rivets=False, mat=2, mirrored=True)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "core_pods.obj"))

    m = back_mount("core_fusion")
    m.add_exhaust_pipe((0.12, 0.12, -0.10), (0.17, 0.28, -0.14), (0.19, 0.42, -0.18), radius=0.042, glow=True, mirrored=True)
    m.add_plate(0, 0, -0.14, 0.20, 0.16, 0.04, dent=0.0, rivets=False, mat=2)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "core_fusion.obj"))

    m = back_mount("core_halo")
    m.add_saw_blade(0, 0.10, -0.15, radius=0.34, thick=0.024, teeth=12, axis="z", mat=3, hub_mat=1)
    m.add_torus_ring(0, 0.10, -0.16, 0.22, 0.016, segs=12, axis="z", mat=2)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "core_halo.obj"))

    m = back_mount("core_quantum")
    m.add_wedge(0.28, 0.12, -0.12, 0.20, 0.46, 0.06, slope="blade_x", ratio=0.25, rz=-18.0, mat=3, mirrored=True)
    m.add_plate(0.26, 0.10, -0.14, 0.10, 0.30, 0.03, rz=-18.0, dent=0.0, rivets=False, mat=2, mirrored=True)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "core_quantum.obj"))

    m = back_mount("core_angelwings")
    for idx, (ox, oy, ang, h) in enumerate(((0.28, 0.28, -24.0, 0.50), (0.36, 0.14, -40.0, 0.42), (0.28, 0.02, -56.0, 0.34))):
        m.add_wedge(ox, oy, -0.14, 0.16, h, 0.04, slope="blade_x", ratio=0.20, rz=ang, mat=3 if idx != 1 else 0, mirrored=True)
        m.add_spike((ox * 1.1, oy + h * 0.32, -0.14), (ox * 1.4, oy + h * 0.50, -0.18), r_base=0.018, mat=2, mirrored=True)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "core_angelwings.obj"))

    m = back_mount("core_drumbattery")
    m.add_cylinder(0, 0.04, -0.15, 0.14, 0.14, 0.34, segs=10, axis="x", mat=0)
    m.add_chain_wrap(0.08, 0.04, -0.15, 0.155, 0.155, links=10, axis="x", thick=0.013, mat=1, mirrored=True)
    m.add_cylinder(0.17, 0.04, -0.15, 0.06, 0.06, 0.03, segs=8, axis="x", mat=2, mirrored=True)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "core_drumbattery.obj"))

    m = back_mount("core_nitro_tanks")
    m.add_cylinder(0.12, 0.04, -0.13, 0.08, 0.08, 0.34, segs=10, rz=-6.0, mat=0, mirrored=True)
    m.add_torus_ring(0.12, 0.13, -0.13, 0.095, 0.014, segs=8, axis="y", rz=-6.0, mat=3, mirrored=True)
    m.add_torus_ring(0.12, -0.06, -0.13, 0.095, 0.014, segs=8, axis="y", rz=-6.0, mat=3, mirrored=True)
    m.add_plate(0.12, 0.04, -0.21, 0.045, 0.20, 0.03, rz=-6.0, dent=0.0, rivets=False, mat=2, mirrored=True)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "core_nitro_tanks.obj"))


def main():
    build_fitted_skeletons()
    build_fitted_heads()
    build_fitted_torsos()
    build_fitted_gloves()
    build_fitted_legs()
    build_fitted_cores()
    objs = [f for f in os.listdir(MODELS_PARTS_DIR) if f.endswith(".obj") and f != "head_visor_screen.obj"]
    bad = [f for f in objs if open(os.path.join(MODELS_PARTS_DIR, f), encoding="utf-8").read().count("usemtl ") != 4]
    print(f"Generated {len(objs)} fitted Mad Max humanoid attachments. NON4={bad}")


if __name__ == "__main__":
    main()
