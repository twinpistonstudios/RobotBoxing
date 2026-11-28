import math
import os
import random
from PIL import Image, ImageDraw, ImageFilter, ImageChops

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
MODELS_PARTS_DIR = os.path.join(ROOT, "Assets", "Art", "Models", "Parts")
MODELS_ARENA_DIR = os.path.join(ROOT, "Assets", "Art", "Models", "Arena")
TEXTURES_DIR = os.path.join(ROOT, "Assets", "Art", "Textures")
UI_DIR = os.path.join(ROOT, "Assets", "Art", "UI")

for d in [MODELS_PARTS_DIR, MODELS_ARENA_DIR, TEXTURES_DIR, UI_DIR]:
    os.makedirs(d, exist_ok=True)


# ==============================================================================
# 1. MULTI-MATERIAL STYLIZED MECHA 3D MESH BUILDER v2
#    4 Submeshes (70-20-10 Stylized Color Blocking):
#      0 = Armor    (Primary armor paint - 70%)
#      1 = Gunmetal (Inner skeleton, hydraulics, pistons, joints - 20%)
#      2 = Emissive (HDR reactor cores, sensors, vents - 5%)
#      3 = Trim     (Secondary high-contrast metallic stripes, collars, knuckle guards - 5%)
# ==============================================================================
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


class MeshBuilder:
    def __init__(self):
        self.verts = []
        self.faces = []  # (i0, i1, i2, mat_idx)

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

    def _emit_mirrors(self, fn, cx, cy, cz, *args, mirrored=False, ry=0.0, rz=0.0, **kwargs):
        fn(cx, cy, cz, *args, ry=ry, rz=rz, **kwargs)
        if mirrored and abs(cx) > 1e-4:
            fn(-cx, cy, cz, *args, ry=-ry, rz=-rz, **kwargs)

    def add_box(self, cx, cy, cz, sx, sy, sz, bevel=0.0, taper_top=1.0, taper_front=1.0,
                rx=0.0, ry=0.0, rz=0.0, mat=0, mirrored=False):
        if mirrored and abs(cx) > 1e-4:
            self.add_box(cx, cy, cz, sx, sy, sz, bevel, taper_top, taper_front, rx, ry, rz, mat, False)
            self.add_box(-cx, cy, cz, sx, sy, sz, bevel, taper_top, taper_front, rx, -ry, -rz, mat, False)
            return

        hx, hy, hz = sx * 0.5, sy * 0.5, sz * 0.5
        if bevel <= 0.0:
            pts = [
                (-hx, -hy, -hz), (hx, -hy, -hz), (hx, hy, -hz), (-hx, hy, -hz),
                (-hx, -hy, hz), (hx, -hy, hz), (hx, hy, hz), (-hx, hy, hz),
            ]
            scaled = []
            for px, py, pz in pts:
                t = taper_top if py > 0 else 1.0
                tf = taper_front if pz > 0 else 1.0
                scaled.append((px * t * tf, py, pz * t))
            idx = self.add_transformed_pts(scaled, cx, cy, cz, rx, ry, rz)
            self.add_quad(idx[0], idx[3], idx[2], idx[1], mat)
            self.add_quad(idx[4], idx[5], idx[6], idx[7], mat)
            self.add_quad(idx[0], idx[4], idx[7], idx[3], mat)
            self.add_quad(idx[1], idx[2], idx[6], idx[5], mat)
            self.add_quad(idx[3], idx[7], idx[6], idx[2], mat)
            self.add_quad(idx[0], idx[1], idx[5], idx[4], mat)
            return

        b = min(bevel, hx * 0.45, hy * 0.45, hz * 0.45)
        self.add_rounded_box(cx, cy, cz, sx, sy, sz, b, segs=2, taper_top=taper_top,
                             taper_front=taper_front, rx=rx, ry=ry, rz=rz, mat=mat)

    def add_rounded_box(self, cx, cy, cz, sx, sy, sz, radius, segs=2, taper_top=1.0,
                        taper_front=1.0, rx=0.0, ry=0.0, rz=0.0, mat=0, mirrored=False):
        if mirrored and abs(cx) > 1e-4:
            self.add_rounded_box(cx, cy, cz, sx, sy, sz, radius, segs, taper_top, taper_front, rx, ry, rz, mat, False)
            self.add_rounded_box(-cx, cy, cz, sx, sy, sz, radius, segs, taper_top, taper_front, rx, -ry, -rz, mat, False)
            return

        hx, hy, hz = sx * 0.5, sy * 0.5, sz * 0.5
        r = min(radius, hx * 0.48, hy * 0.48, hz * 0.48)
        ix, iy, iz = hx - r, hy - r, hz - r
        n = segs * 2 + 1
        has_rot = (rx != 0.0 or ry != 0.0 or rz != 0.0)

        def project(px, py, pz):
            qx = max(-ix, min(ix, px))
            qy = max(-iy, min(iy, py))
            qz = max(-iz, min(iz, pz))
            dx, dy, dz = px - qx, py - qy, pz - qz
            length = math.sqrt(dx * dx + dy * dy + dz * dz)
            if length > 1e-6:
                dx /= length
                dy /= length
                dz /= length
            vx, vy, vz = qx + dx * r, qy + dy * r, qz + dz * r
            t = taper_top if vy > 0 else 1.0
            tf = taper_front if vz > 0 else 1.0
            lx, ly, lz = vx * t * tf, vy, vz * t
            if has_rot:
                lx, ly, lz = rot_euler_deg(lx, ly, lz, rx, ry, rz)
            return (cx + lx, cy + ly, cz + lz)

        vert_cache = {}
        def get_v(gx, gy, gz):
            key = (gx, gy, gz)
            if key not in vert_cache:
                px = (gx / n) * 2.0 - 1.0
                py = (gy / n) * 2.0 - 1.0
                pz = (gz / n) * 2.0 - 1.0
                x, y, z = project(px * hx, py * hy, pz * hz)
                vert_cache[key] = self.add_vert(x, y, z)
            return vert_cache[key]

        for i in range(n):
            for j in range(n):
                self.add_quad(get_v(i, j, n), get_v(i + 1, j, n), get_v(i + 1, j + 1, n), get_v(i, j + 1, n), mat)
                self.add_quad(get_v(i + 1, j, 0), get_v(i, j, 0), get_v(i, j + 1, 0), get_v(i + 1, j + 1, 0), mat)
                self.add_quad(get_v(n, j, n - i), get_v(n, j, n - i - 1), get_v(n, j + 1, n - i - 1), get_v(n, j + 1, n - i), mat)
                self.add_quad(get_v(0, j, i), get_v(0, j, i + 1), get_v(0, j + 1, i + 1), get_v(0, j + 1, i), mat)
                self.add_quad(get_v(i, n, n - j), get_v(i + 1, n, n - j), get_v(i + 1, n, n - j - 1), get_v(i, n, n - j - 1), mat)
                self.add_quad(get_v(i, 0, j), get_v(i + 1, 0, j), get_v(i + 1, 0, j + 1), get_v(i, 0, j + 1), mat)

    def add_wedge(self, cx, cy, cz, sx, sy, sz, slope='front', ratio=0.35,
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
        if slope == 'front':
            for k in (6, 7):
                pts[k][1] = -hy + sy * ratio
        elif slope == 'back':
            for k in (2, 3):
                pts[k][1] = -hy + sy * ratio
        elif slope == 'top_z':
            for k in (2, 3, 6, 7):
                pts[k][2] *= ratio
        elif slope == 'chin':
            for k in (0, 1, 4, 5):
                pts[k][0] *= ratio
        idx = self.add_transformed_pts(pts, cx, cy, cz, rx, ry, rz)
        self.add_quad(idx[0], idx[3], idx[2], idx[1], mat)
        self.add_quad(idx[4], idx[5], idx[6], idx[7], mat)
        self.add_quad(idx[0], idx[4], idx[7], idx[3], mat)
        self.add_quad(idx[1], idx[2], idx[6], idx[5], mat)
        self.add_quad(idx[3], idx[7], idx[6], idx[2], mat)
        self.add_quad(idx[0], idx[1], idx[5], idx[4], mat)

    def add_cylinder(self, cx, cy, cz, r_bottom, r_top, height, segs=12, axis='y', bevel=0.0,
                     rx=0.0, ry=0.0, rz=0.0, mat=0, mirrored=False):
        if mirrored and abs(cx) > 1e-4:
            self.add_cylinder(cx, cy, cz, r_bottom, r_top, height, segs, axis, bevel, rx, ry, rz, mat, False)
            self.add_cylinder(-cx, cy, cz, r_bottom, r_top, height, segs, axis, bevel, rx, -ry, -rz, mat, False)
            return

        hy = height * 0.5
        if bevel > 0.0 and bevel < hy * 0.4:
            profile = [
                (-hy, r_bottom * 0.84),
                (-hy + bevel, r_bottom),
                (hy - bevel, r_top),
                (hy, r_top * 0.84),
            ]
        else:
            profile = [(-hy, r_bottom), (hy, r_top)]

        has_rot = (rx != 0.0 or ry != 0.0 or rz != 0.0)

        def make_pt(angle, rad, h):
            a = rad * math.cos(angle)
            b = rad * math.sin(angle)
            if axis == 'y':
                lx, ly, lz = a, h, b
            elif axis == 'z':
                lx, ly, lz = a, b, h
            else:
                lx, ly, lz = h, b, a
            if has_rot:
                lx, ly, lz = rot_euler_deg(lx, ly, lz, rx, ry, rz)
            return (cx + lx, cy + ly, cz + lz)

        rings = []
        for h, rad in profile:
            ring = []
            for s in range(segs):
                ang = (2.0 * math.pi * s) / segs
                ring.append(self.add_vert(*make_pt(ang, rad, h)))
            rings.append(ring)

        for r_idx in range(len(rings) - 1):
            r0, r1 = rings[r_idx], rings[r_idx + 1]
            for s in range(segs):
                sn = (s + 1) % segs
                self.add_quad(r0[s], r0[sn], r1[sn], r1[s], mat)

        bot_center = self.add_vert(*make_pt(0, 0, profile[0][0]))
        top_center = self.add_vert(*make_pt(0, 0, profile[-1][0]))
        for s in range(segs):
            sn = (s + 1) % segs
            self.add_tri(bot_center, rings[0][sn], rings[0][s], mat)
            self.add_tri(top_center, rings[-1][s], rings[-1][sn], mat)

    def add_sphere(self, cx, cy, cz, rx_s, ry_s, rz_s, u_segs=14, v_segs=10,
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
            ring_r = math.sin(phi)
            ring = []
            for u in range(u_segs):
                theta = 2.0 * math.pi * u / u_segs
                ring.append(pt(
                    math.cos(theta) * ring_r * rx_s,
                    y,
                    math.sin(theta) * ring_r * rz_s,
                ))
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

    def add_torus_arc(self, cx, cy, cz, major_r, minor_r, start_deg=0.0, end_deg=360.0,
                      u_segs=16, v_segs=8, axis='z', rx=0.0, ry=0.0, rz=0.0, mat=1, mirrored=False):
        if mirrored and abs(cx) > 1e-4:
            self.add_torus_arc(cx, cy, cz, major_r, minor_r, start_deg, end_deg, u_segs, v_segs, axis, rx, ry, rz, mat, False)
            self.add_torus_arc(-cx, cy, cz, major_r, minor_r, start_deg, end_deg, u_segs, v_segs, axis, rx, -ry, -rz, mat, False)
            return

        closed = abs((end_deg - start_deg) - 360.0) < 1e-3
        has_rot = (rx != 0.0 or ry != 0.0 or rz != 0.0)
        rings = []
        steps = u_segs if closed else u_segs + 1
        for iu in range(steps):
            t = iu / u_segs
            u = math.radians(start_deg + (end_deg - start_deg) * t)
            cu, su = math.cos(u), math.sin(u)
            ring = []
            for iv in range(v_segs):
                v = 2.0 * math.pi * iv / v_segs
                cv, sv = math.cos(v), math.sin(v)
                r = major_r + minor_r * cv
                a = r * cu
                b = r * su
                c = minor_r * sv
                if axis == 'z':
                    lx, ly, lz = a, b, c
                elif axis == 'y':
                    lx, ly, lz = a, c, b
                else:
                    lx, ly, lz = c, b, a
                if has_rot:
                    lx, ly, lz = rot_euler_deg(lx, ly, lz, rx, ry, rz)
                ring.append(self.add_vert(cx + lx, cy + ly, cz + lz))
            rings.append(ring)

        limit = u_segs if closed else u_segs
        for iu in range(limit):
            r0 = rings[iu]
            r1 = rings[(iu + 1) % len(rings)]
            for iv in range(v_segs):
                ivn = (iv + 1) % v_segs
                self.add_quad(r0[iv], r0[ivn], r1[ivn], r1[iv], mat)

    def add_piston(self, cx, cy, cz, length, r_outer=0.045, r_inner=0.025,
                   rx=0.0, ry=0.0, rz=0.0, mat_body=1, mat_collar=3, mirrored=False):
        if mirrored and abs(cx) > 1e-4:
            self.add_piston(cx, cy, cz, length, r_outer, r_inner, rx, ry, rz, mat_body, mat_collar, False)
            self.add_piston(-cx, cy, cz, length, r_outer, r_inner, rx, -ry, -rz, mat_body, mat_collar, False)
            return
        # Lower housing cylinder + collar + upper chrome rod
        self.add_cylinder(cx, cy - length * 0.2, cz, r_outer, r_outer, length * 0.55, segs=10, bevel=0.008, rx=rx, ry=ry, rz=rz, mat=mat_body)
        self.add_cylinder(cx, cy + length * 0.06, cz, r_outer * 1.18, r_outer * 1.18, length * 0.08, segs=10, rx=rx, ry=ry, rz=rz, mat=mat_collar)
        self.add_cylinder(cx, cy + length * 0.22, cz, r_inner, r_inner, length * 0.55, segs=10, bevel=0.006, rx=rx, ry=ry, rz=rz, mat=1)

    def add_vent_array(self, cx, cy, cz, width, height, depth, count=3, mat=1, mirrored=False):
        if mirrored and abs(cx) > 1e-4:
            self.add_vent_array(cx, cy, cz, width, height, depth, count, mat, False)
            self.add_vent_array(-cx, cy, cz, width, height, depth, count, mat, False)
            return
        step = height / max(1, count)
        for i in range(count):
            vy = cy - height * 0.5 + (i + 0.5) * step
            self.add_box(cx, vy, cz, width, step * 0.45, depth, bevel=0.005, rx=18.0, mat=mat)

    def add_plate_stack(self, cx, cy, cz, w, h, d, count=3, overlap=0.02, mat=0, trim_mat=3, mirrored=False):
        if mirrored and abs(cx) > 1e-4:
            self.add_plate_stack(cx, cy, cz, w, h, d, count, overlap, mat, trim_mat, False)
            self.add_plate_stack(-cx, cy, cz, w, h, d, count, overlap, mat, trim_mat, False)
            return
        step = (h - overlap) / max(1, count)
        for i in range(count):
            py = cy + h * 0.5 - (i + 0.5) * step
            self.add_box(cx, py, cz + i * 0.012, w * (1.0 + i * 0.05), step * 1.12, d, bevel=0.015, rx=-8.0, mat=mat)
        self.add_box(cx, cy + h * 0.5, cz, w * 0.96, 0.03, d * 1.05, bevel=0.008, mat=trim_mat)

    def add_plane_xy(self, cx, cy, cz, w, h, mat=0):
        hw, hh = w * 0.5, h * 0.5
        v0 = self.add_vert(cx - hw, cy - hh, cz)
        v1 = self.add_vert(cx + hw, cy - hh, cz)
        v2 = self.add_vert(cx + hw, cy + hh, cz)
        v3 = self.add_vert(cx - hw, cy + hh, cz)
        self.add_quad(v0, v1, v2, v3, mat)

    def write_obj(self, path, explicit_uvs=False, multi_material=True, crease_deg=42.0, uv_tile=1.15):
        if multi_material:
            present = {f[3] for f in self.faces}
            for m_idx in range(len(MAT_NAMES)):
                if m_idx not in present:
                    # Tiny micro-tetrahedron hidden inside origin so all 4 submeshes always exist
                    a = self.add_vert(-0.0015, 0.0, -0.0015)
                    b = self.add_vert(0.0015, 0.0, -0.0015)
                    c = self.add_vert(0.0, 0.0015, 0.0015)
                    self.add_tri(a, b, c, m_idx)

        lines = ["# Iron Knuckle Stylized Mecha v2 (Crease Normals + Box UVs)\n"]
        if multi_material:
            lines.append("mtllib iron_knuckle_parts.mtl\n")

        for vx, vy, vz in self.verts:
            lines.append(f"v {vx:.5f} {vy:.5f} {vz:.5f}\n")

        # Explicit 4-vertex quad UVs (Visor screen)
        if explicit_uvs and len(self.verts) == 4:
            for u, v in [(0.0, 0.0), (1.0, 0.0), (1.0, 1.0), (0.0, 1.0)]:
                lines.append(f"vt {u:.4f} {v:.4f}\n")
            lines.append("vn 0.00000 0.00000 1.00000\n")
            for a, b, c, _ in self.faces:
                lines.append(f"f {a+1}/{a+1}/1 {b+1}/{b+1}/1 {c+1}/{c+1}/1\n")
            with open(path, "w", encoding="utf-8") as f:
                f.writelines(lines)
            return

        # Compute face normals and area weights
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

        # Crease-angle split normal assignment
        cos_thresh = math.cos(math.radians(crease_deg))
        norm_list = []
        face_corner_vn = [None] * len(self.faces)  # [f_idx] -> (vn_a, vn_b, vn_c)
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
                    dot = fnx * jnx + fny * jny + fnz * jnz
                    if dot >= cos_thresh:
                        ax += jnx * w_j
                        ay += jny * w_j
                        az += jnz * w_j
                ln = math.sqrt(ax * ax + ay * ay + az * az)
                if ln > 1e-8:
                    sn = (ax / ln, ay / ln, az / ln)
                else:
                    sn = (fnx, fny, fnz)
                norm_list.append(sn)
                vn_id = len(norm_list)
                fa, fb, fc, _ = self.faces[f_i]
                if fa == v_idx:
                    corner_tmp[f_i][0] = vn_id
                elif fb == v_idx:
                    corner_tmp[f_i][1] = vn_id
                else:
                    corner_tmp[f_i][2] = vn_id

        # Box-projected (Triplanar-style) per-face corner UVs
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

        if multi_material:
            for m_idx, m_name in enumerate(MAT_NAMES):
                lines.append(f"usemtl {m_name}\n")
                for f_idx, (a, b, c, fm) in enumerate(self.faces):
                    if fm == m_idx:
                        ua, ub, uc = uv_indices[f_idx]
                        na, nb, nc = corner_tmp[f_idx]
                        lines.append(f"f {a+1}/{ua}/{na} {b+1}/{ub}/{nb} {c+1}/{uc}/{nc}\n")
        else:
            for f_idx, (a, b, c, _) in enumerate(self.faces):
                ua, ub, uc = uv_indices[f_idx]
                na, nb, nc = corner_tmp[f_idx]
                lines.append(f"f {a+1}/{ua}/{na} {b+1}/{ub}/{nb} {c+1}/{uc}/{nc}\n")

        with open(path, "w", encoding="utf-8") as f:
            f.writelines(lines)


# ==============================================================================
# 2. SCULPTED SKELETON & PART ARCHITECTURES (106 UNIQUE ROBOT MODELS + 9 ARENA)
# ==============================================================================
def build_skeleton_meshes():
    """Creates 12 distinct Robot Endoskeleton Frame families x 3 meshes (36 .obj) + legacy fallbacks."""
    skel_specs = [
        # slug, waistW, hipBulk, padScale, padWing, padSpikes, armBulk, pistonStyle
        ("brawler",       0.54, 1.00, 1.00, 0.00, 0, 1.00, "standard"),
        ("scrap_exo",     0.50, 0.92, 0.95, 0.04, 1, 0.94, "exposed"),
        ("volt_runner",   0.46, 0.85, 0.92, 0.09, 2, 0.86, "coil"),
        ("gorilla",       0.64, 1.18, 1.24, 0.06, 0, 1.24, "heavy_ram"),
        ("sumo",          0.68, 1.28, 1.20, 0.02, 0, 1.20, "broad"),
        ("mantis",        0.42, 0.78, 0.86, 0.14, 1, 0.80, "sleek"),
        ("shogun",        0.56, 1.04, 1.14, 0.12, 0, 1.04, "layered"),
        ("furnace",       0.60, 1.14, 1.16, 0.04, 2, 1.14, "exhaust"),
        ("arachnid",      0.48, 0.94, 1.02, 0.10, 3, 0.90, "split"),
        ("valkyrie",      0.46, 0.86, 1.08, 0.18, 1, 0.88, "wing"),
        ("dreadnought",   0.66, 1.26, 1.32, 0.04, 2, 1.26, "fortress"),
        ("apex_sovereign",0.58, 1.10, 1.22, 0.16, 2, 1.08, "crown"),
    ]

    for slug, ww, hb, ps, pw, spk, ab, pstyle in skel_specs:
        # 1) PELVIS
        m = MeshBuilder()
        m.add_box(0, 0.0, 0, ww, 0.25 * hb, 0.40 * hb, bevel=0.045, mat=1)
        # Sculpted hip ball sockets
        m.add_sphere(ww * 0.42, -0.04, 0, 0.11 * hb, 0.11 * hb, 0.11 * hb, mat=1, mirrored=True)
        # Stylized boxing championship belt / codpiece guard
        m.add_wedge(0, 0.01, 0.16 * hb, ww * 0.54, 0.22 * hb, 0.14 * hb, slope='chin', ratio=0.55, mat=0)
        m.add_box(0, 0.04, 0.22 * hb, ww * 0.28, 0.10 * hb, 0.06, bevel=0.015, mat=3)
        m.add_box(0, 0.04, 0.25 * hb, ww * 0.14, 0.05 * hb, 0.03, bevel=0.008, mat=2)
        # Side hip armor skirts
        m.add_box(ww * 0.48, -0.02, 0, 0.10 * hb, 0.22 * hb, 0.34 * hb, bevel=0.02, rz=10.0, mat=0, mirrored=True)
        m.add_box(ww * 0.52, 0.02, 0, 0.04, 0.14 * hb, 0.26 * hb, bevel=0.01, rz=10.0, mat=3, mirrored=True)
        # Spine lower pistons
        m.add_piston(ww * 0.26, 0.02, -0.18 * hb, 0.24 * hb, r_outer=0.035, rx=-8.0, mat_body=1, mat_collar=3, mirrored=True)
        if pstyle in ("layered", "crown"):
            m.add_plate_stack(ww * 0.48, -0.04, 0.0, 0.16, 0.24, 0.36, count=2, mat=0, trim_mat=3, mirrored=True)
        elif pstyle == "exhaust":
            m.add_cylinder(ww * 0.34, 0.08, -0.20, 0.04, 0.04, 0.16, mat=1, mirrored=True)
            m.add_cylinder(ww * 0.34, 0.15, -0.20, 0.045, 0.045, 0.04, mat=2, mirrored=True)

        p_path = os.path.join(MODELS_PARTS_DIR, f"skel_{slug}_pelvis.obj")
        m.write_obj(p_path)
        if slug == "brawler":
            m.write_obj(os.path.join(MODELS_PARTS_DIR, "pelvis_hip.obj"))

        # 2) SHOULDER PAD (sculpted left shoulder; mirrored for right in RobotBuilder)
        m = MeshBuilder()
        # Ball shoulder gimbal
        m.add_sphere(0.02, -0.01, 0, 0.12 * ps, 0.12 * ps, 0.12 * ps, mat=1)
        # Main pauldron armor bell
        m.add_box(-0.04, 0.04, 0, 0.30 * ps, 0.22 * ps, 0.30 * ps, bevel=0.055, taper_top=0.88, rz=14.0, mat=0)
        # Trim crest ridge
        m.add_box(-0.04, 0.14 * ps, 0, 0.26 * ps, 0.05 * ps, 0.26 * ps, bevel=0.015, rz=14.0, mat=3)
        # Glowing indicator bar
        m.add_box(-0.04, 0.04, 0.14 * ps, 0.18 * ps, 0.05 * ps, 0.05, bevel=0.01, rz=14.0, mat=2)
        if pw > 0.01:
            # Aerodynamic winglet / fin flare
            m.add_wedge(-0.16 * ps, 0.11 * ps, -0.02, 0.18 + pw, 0.10, 0.26 * ps, slope='top_z', ratio=0.6, rz=24.0, mat=0)
            m.add_box(-0.20 * ps, 0.14 * ps, -0.02, 0.10 + pw * 0.5, 0.03, 0.22 * ps, bevel=0.008, rz=24.0, mat=3)
        if spk > 0:
            for si in range(spk):
                zoff = (si - (spk - 1) * 0.5) * 0.09
                m.add_cylinder(-0.14 * ps, 0.17 * ps, zoff, 0.03, 0.008, 0.13, segs=8, rz=22.0, mat=3)
        if pstyle in ("layered", "crown"):
            m.add_plate_stack(-0.08 * ps, -0.02, 0, 0.22 * ps, 0.18 * ps, 0.28 * ps, count=2, mat=0, trim_mat=3)
        if pstyle == "coil":
            m.add_torus_arc(-0.05, 0.08 * ps, 0, 0.14 * ps, 0.022, 0, 360, axis='y', rz=14.0, mat=2)

        s_path = os.path.join(MODELS_PARTS_DIR, f"skel_{slug}_shoulder.obj")
        m.write_obj(s_path)
        if slug == "brawler":
            m.write_obj(os.path.join(MODELS_PARTS_DIR, "shoulder_pad.obj"))

        # 3) UPPER ARM + ELBOW SERVO
        m = MeshBuilder()
        # Structural inner bone + twin hydraulic pistons
        m.add_cylinder(0, -0.22, 0, 0.085 * ab, 0.10 * ab, 0.44, segs=12, bevel=0.02, mat=1)
        m.add_piston(-0.075 * ab, -0.22, -0.04, 0.36, r_outer=0.032, mat_body=1, mat_collar=3)
        m.add_piston(0.075 * ab, -0.22, -0.04, 0.36, r_outer=0.032, mat_body=1, mat_collar=3)
        # Bicep armor cuff
        m.add_box(0, -0.20, 0.02, 0.24 * ab, 0.22, 0.22 * ab, bevel=0.045, taper_top=1.08, mat=0)
        m.add_box(0, -0.20, 0.13 * ab, 0.10 * ab, 0.16, 0.04, bevel=0.01, mat=3)
        m.add_box(0, -0.20, 0.14 * ab, 0.045 * ab, 0.12, 0.03, bevel=0.006, mat=2)
        # Articulated elbow drum joint
        m.add_cylinder(0, -0.44, 0, 0.105 * ab, 0.105 * ab, 0.22 * ab, segs=12, axis='x', bevel=0.02, mat=1)
        m.add_cylinder(0, -0.44, 0, 0.06 * ab, 0.06 * ab, 0.24 * ab, segs=10, axis='x', mat=3)
        if pstyle in ("exposed", "heavy_ram", "fortress"):
            m.add_torus_arc(0, -0.20, 0, 0.13 * ab, 0.018, 0, 360, axis='y', mat=3)

        u_path = os.path.join(MODELS_PARTS_DIR, f"skel_{slug}_upperarm.obj")
        m.write_obj(u_path)
        if slug == "brawler":
            m.write_obj(os.path.join(MODELS_PARTS_DIR, "upper_arm.obj"))


def build_heads():
    """14 Distinct Sculpted Stylized Mecha Boxing Heads + Visor Plane."""
    # Visor screen quad (explicit single submesh)
    m = MeshBuilder()
    m.add_plane_xy(0, 0, 0, 0.34, 0.16, mat=0)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "head_visor_screen.obj"), explicit_uvs=True, multi_material=False)

    # 1. Classic Boxing Helmet (Scrap Visor)
    m = MeshBuilder()
    m.add_box(0, 0.23, 0, 0.42, 0.38, 0.40, bevel=0.07, mat=0)
    m.add_box(0, 0.24, 0.17, 0.38, 0.20, 0.08, bevel=0.02, mat=1)  # recessed visor cowl
    m.add_box(0, 0.43, 0.01, 0.14, 0.07, 0.38, bevel=0.02, mat=3)  # helmet top stripe
    m.add_box(0, 0.45, 0.04, 0.07, 0.04, 0.28, bevel=0.01, mat=2)
    m.add_cylinder(0.22, 0.22, 0, 0.085, 0.085, 0.07, segs=12, axis='x', bevel=0.01, mat=1, mirrored=True)
    m.add_cylinder(0.25, 0.22, 0, 0.05, 0.05, 0.03, segs=10, axis='x', mat=3, mirrored=True)
    m.add_wedge(0, 0.08, 0.17, 0.34, 0.11, 0.12, slope='chin', ratio=0.72, mat=1)
    m.add_cylinder(0, 0.03, 0, 0.12, 0.14, 0.08, segs=10, mat=1)  # neck joint
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "head_classic.obj"))

    # 2. Retro CRT Monitor
    m = MeshBuilder()
    m.add_box(0, 0.24, -0.04, 0.48, 0.42, 0.38, bevel=0.05, taper_front=1.08, mat=0)
    m.add_box(0, 0.24, 0.14, 0.46, 0.36, 0.10, bevel=0.025, mat=3)  # trim monitor bezel
    m.add_box(0, 0.24, 0.16, 0.38, 0.26, 0.07, bevel=0.015, mat=1)
    m.add_vent_array(0.24, 0.26, -0.04, 0.04, 0.22, 0.18, count=4, mat=1, mirrored=True)
    m.add_cylinder(0.16, 0.52, -0.06, 0.025, 0.01, 0.24, segs=8, rz=-12.0, mat=1)
    m.add_sphere(0.19, 0.64, -0.06, 0.035, 0.035, 0.035, mat=2)
    m.add_cylinder(-0.16, 0.49, -0.06, 0.022, 0.01, 0.16, segs=8, rz=10.0, mat=3)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "head_crt_retro.obj"))

    # 3. Iron Cage Brawler
    m = MeshBuilder()
    m.add_box(0, 0.22, -0.02, 0.44, 0.38, 0.38, bevel=0.06, mat=0)
    m.add_torus_arc(0, 0.22, 0.14, 0.21, 0.025, 190, 350, axis='y', mat=3)
    for bx in (-0.12, -0.04, 0.04, 0.12):
        m.add_cylinder(bx, 0.15, 0.22, 0.016, 0.016, 0.22, segs=8, mat=1)
    m.add_box(0, 0.42, 0, 0.28, 0.06, 0.28, bevel=0.02, mat=3)
    m.add_box(0, 0.44, 0.06, 0.14, 0.04, 0.10, bevel=0.01, mat=2)
    m.add_box(0.23, 0.22, 0, 0.06, 0.22, 0.20, bevel=0.02, mat=1, mirrored=True)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "head_cage.obj"))

    # 4. Cyclops Heavy Dome
    m = MeshBuilder()
    m.add_cylinder(0, 0.22, 0, 0.24, 0.20, 0.40, segs=16, bevel=0.06, mat=0)
    m.add_box(0, 0.24, 0.16, 0.38, 0.18, 0.10, bevel=0.03, mat=1)
    m.add_cylinder(0, 0.24, 0.21, 0.09, 0.09, 0.06, segs=14, axis='z', mat=3)  # single camera lens bezel
    m.add_cylinder(0, 0.24, 0.23, 0.055, 0.055, 0.04, segs=12, axis='z', mat=2)  # glowing iris
    m.add_cylinder(0, 0.45, -0.02, 0.07, 0.04, 0.12, segs=10, mat=3)
    m.add_box(0, 0.08, 0.14, 0.32, 0.10, 0.12, bevel=0.02, mat=1)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "head_cyclops.obj"))

    # 5. Twin-Horn Brawler
    m = MeshBuilder()
    m.add_box(0, 0.21, 0, 0.46, 0.36, 0.42, bevel=0.06, taper_top=0.92, mat=0)
    m.add_cylinder(0.20, 0.44, 0.04, 0.06, 0.015, 0.26, segs=10, rz=-18.0, rx=12.0, mat=3, mirrored=True)
    m.add_cylinder(0.18, 0.35, 0.04, 0.075, 0.065, 0.06, segs=10, rz=-12.0, mat=1, mirrored=True)
    m.add_wedge(0, 0.08, 0.18, 0.38, 0.12, 0.14, slope='chin', ratio=0.65, mat=1)
    m.add_box(0, 0.40, 0.14, 0.22, 0.06, 0.08, bevel=0.015, mat=2)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "head_horned.obj"))

    # 6. Spark Mohawk
    m = MeshBuilder()
    m.add_box(0, 0.21, 0, 0.40, 0.36, 0.40, bevel=0.06, mat=0)
    for idx_s, zoff in enumerate((-0.14, -0.05, 0.04, 0.13)):
        h_fin = 0.20 - idx_s * 0.015
        m.add_wedge(0, 0.47, zoff, 0.05, h_fin, 0.07, slope='back', ratio=0.45, mat=2 if idx_s % 2 == 0 else 3)
    m.add_cylinder(0.22, 0.22, 0, 0.09, 0.09, 0.06, segs=12, axis='x', mat=1, mirrored=True)
    m.add_cylinder(0.25, 0.22, 0, 0.05, 0.05, 0.03, segs=10, axis='x', mat=2, mirrored=True)
    m.add_box(0, 0.08, 0.16, 0.32, 0.09, 0.10, bevel=0.02, mat=1)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "head_mohawk.obj"))

    # 7. Aero Samurai (Ronin Crest)
    m = MeshBuilder()
    m.add_box(0, 0.22, 0, 0.38, 0.36, 0.42, bevel=0.06, taper_front=0.80, mat=0)
    m.add_box(0, 0.43, -0.04, 0.46, 0.06, 0.34, bevel=0.02, rx=10.0, mat=0)  # kabuto brim
    m.add_wedge(0.14, 0.50, 0.16, 0.22, 0.14, 0.04, slope='top_z', rz=-26.0, mat=3, mirrored=True)  # V-crest
    m.add_cylinder(0, 0.47, 0.18, 0.04, 0.04, 0.05, segs=10, axis='z', mat=2)
    m.add_plate_stack(0.21, 0.14, -0.05, 0.06, 0.18, 0.24, count=2, mat=0, trim_mat=3, mirrored=True)
    m.add_wedge(0, 0.08, 0.16, 0.28, 0.10, 0.10, slope='chin', ratio=0.6, mat=1)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "head_samurai.obj"))

    # 8. Valkyrie Winged Helm
    m = MeshBuilder()
    m.add_box(0, 0.22, 0, 0.36, 0.36, 0.40, bevel=0.06, taper_front=0.82, mat=0)
    m.add_wedge(0.24, 0.36, -0.06, 0.10, 0.30, 0.32, slope='back', ratio=0.35, rz=-16.0, mat=3, mirrored=True)
    m.add_box(0.27, 0.38, -0.08, 0.04, 0.20, 0.24, bevel=0.01, rz=-16.0, mat=2, mirrored=True)
    m.add_box(0, 0.42, 0.06, 0.10, 0.06, 0.24, bevel=0.015, mat=3)
    m.add_box(0, 0.08, 0.16, 0.28, 0.10, 0.10, bevel=0.02, mat=1)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "head_valkyrie.obj"))

    # 9. Tesla Coil Dome
    m = MeshBuilder()
    m.add_sphere(0, 0.23, 0, 0.22, 0.21, 0.22, u_segs=16, v_segs=10, mat=0)
    m.add_torus_arc(0, 0.44, 0, 0.16, 0.028, 0, 360, axis='y', mat=3)
    m.add_torus_arc(0, 0.52, 0, 0.11, 0.024, 0, 360, axis='y', mat=2)
    m.add_cylinder(0, 0.50, 0, 0.05, 0.04, 0.18, segs=12, mat=1)
    m.add_sphere(0, 0.61, 0, 0.055, 0.055, 0.055, mat=2)
    m.add_box(0, 0.09, 0.15, 0.32, 0.11, 0.12, bevel=0.02, mat=1)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "head_tesla.obj"))

    # 10. Arachnid Quad-Optic
    m = MeshBuilder()
    m.add_sphere(0, 0.22, 0, 0.23, 0.19, 0.24, u_segs=14, v_segs=10, mat=0)
    for ox, oy in ((0.14, 0.32), (0.18, 0.19)):
        m.add_cylinder(ox, oy, 0.18, 0.055, 0.05, 0.08, segs=10, axis='z', mat=1, mirrored=True)
        m.add_cylinder(ox, oy, 0.21, 0.036, 0.036, 0.04, segs=10, axis='z', mat=2, mirrored=True)
    m.add_box(0.18, 0.36, -0.08, 0.05, 0.16, 0.18, bevel=0.01, rz=-22.0, mat=3, mirrored=True)
    m.add_box(0, 0.08, 0.15, 0.30, 0.10, 0.12, bevel=0.02, mat=1)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "head_arachnid.obj"))

    # 11. Overlord Dreadnought
    m = MeshBuilder()
    m.add_box(0, 0.24, 0, 0.50, 0.42, 0.44, bevel=0.06, taper_top=1.08, mat=0)
    m.add_box(0, 0.46, 0.08, 0.54, 0.10, 0.26, bevel=0.02, mat=1)
    m.add_box(0, 0.48, 0.14, 0.44, 0.05, 0.12, bevel=0.01, mat=3)
    m.add_box(0, 0.08, 0.20, 0.42, 0.14, 0.14, bevel=0.02, mat=1)
    m.add_cylinder(0.25, 0.34, 0.02, 0.045, 0.035, 0.18, segs=8, mat=2, mirrored=True)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "head_overlord.obj"))

    # 12. Apex Crown
    m = MeshBuilder()
    m.add_box(0, 0.22, 0, 0.44, 0.38, 0.42, bevel=0.07, mat=0)
    for xoff, hs in ((-0.15, 0.18), (0.0, 0.26), (0.15, 0.18)):
        m.add_wedge(xoff, 0.42 + hs * 0.4, 0.04, 0.07, hs, 0.09, slope='top_z', ratio=0.4, mat=3)
        m.add_box(xoff, 0.42 + hs * 0.3, 0.08, 0.03, hs * 0.6, 0.03, mat=2)
    m.add_box(0, 0.08, 0.18, 0.36, 0.12, 0.12, bevel=0.025, mat=1)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "head_apex.obj"))

    # 13. NEW: Pharaoh Nemes Helm
    m = MeshBuilder()
    m.add_box(0, 0.23, 0, 0.40, 0.38, 0.40, bevel=0.06, mat=0)
    m.add_box(0.24, 0.20, -0.02, 0.12, 0.44, 0.28, bevel=0.025, rz=12.0, mat=0, mirrored=True)
    m.add_box(0.25, 0.20, 0.10, 0.08, 0.40, 0.06, bevel=0.01, rz=12.0, mat=3, mirrored=True)
    m.add_box(0, 0.46, 0.02, 0.34, 0.08, 0.34, bevel=0.02, mat=3)
    m.add_cylinder(0, 0.46, 0.19, 0.045, 0.02, 0.16, segs=8, rx=20.0, mat=2)
    m.add_box(0, 0.06, 0.16, 0.12, 0.14, 0.08, bevel=0.02, mat=3)  # pharaoh chin beard
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "head_pharaoh.obj"))

    # 14. NEW: Gladiator Plume Helm
    m = MeshBuilder()
    m.add_sphere(0, 0.23, 0, 0.22, 0.21, 0.22, u_segs=14, v_segs=10, mat=0)
    m.add_torus_arc(0, 0.34, 0, 0.24, 0.045, 0, 180, u_segs=12, axis='x', mat=3)  # Spartan crest spine
    m.add_torus_arc(0, 0.37, 0, 0.27, 0.025, 10, 170, u_segs=12, axis='x', mat=2)  # Glowing crest edge
    m.add_box(0.18, 0.16, 0.12, 0.08, 0.24, 0.18, bevel=0.02, ry=20.0, mat=1, mirrored=True)  # cheek guards
    m.add_box(0, 0.07, 0.17, 0.24, 0.10, 0.10, bevel=0.02, mat=3)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "head_gladiator.obj"))


def build_torsos():
    """14 Distinct Sculpted Mecha Boxing Torsos."""
    # 1. Scrap Barrel
    m = MeshBuilder()
    m.add_box(0, 0.44, 0, 0.78, 0.76, 0.50, bevel=0.10, taper_top=1.08, mat=0)
    m.add_box(0, 0.58, 0.24, 0.56, 0.20, 0.10, bevel=0.03, mat=3)  # welded chest band
    m.add_cylinder(0, 0.45, 0.26, 0.15, 0.15, 0.07, segs=12, axis='z', bevel=0.015, mat=1)
    m.add_cylinder(0, 0.45, 0.28, 0.08, 0.08, 0.04, segs=12, axis='z', mat=2)
    m.add_piston(0.28, 0.20, 0.18, 0.26, mat_body=1, mat_collar=3, mirrored=True)
    m.add_box(0, 0.12, 0, 0.56, 0.24, 0.40, bevel=0.04, mat=1)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "torso_scrap.obj"))

    # 2. Piston Ribcage
    m = MeshBuilder()
    m.add_box(0, 0.44, 0, 0.62, 0.76, 0.44, bevel=0.07, mat=1)
    for ry in (0.28, 0.46, 0.64):
        m.add_box(0, ry, 0.06, 0.80, 0.09, 0.46, bevel=0.025, mat=0)
        m.add_box(0, ry, 0.28, 0.62, 0.04, 0.05, bevel=0.01, mat=3)
    m.add_cylinder(0, 0.46, 0.18, 0.12, 0.12, 0.14, segs=12, axis='z', mat=2)
    m.add_piston(0.28, 0.46, 0.12, 0.50, r_outer=0.04, mat_body=1, mat_collar=3, mirrored=True)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "torso_ribcage.obj"))

    # 3. Aero Frame
    m = MeshBuilder()
    m.add_box(0, 0.46, 0, 0.64, 0.76, 0.44, bevel=0.08, taper_top=1.24, taper_front=0.90, mat=0)
    m.add_wedge(0.22, 0.56, 0.21, 0.24, 0.24, 0.12, slope='front', ratio=0.45, ry=-12.0, mat=3, mirrored=True)
    m.add_box(0, 0.46, 0.23, 0.12, 0.34, 0.06, bevel=0.015, mat=2)
    m.add_box(0, 0.12, 0, 0.46, 0.20, 0.36, bevel=0.03, mat=1)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "torso_aero.obj"))

    # 4. Bulldozer Hull
    m = MeshBuilder()
    m.add_box(0, 0.44, 0, 0.90, 0.78, 0.56, bevel=0.08, mat=0)
    m.add_wedge(0, 0.24, 0.26, 0.92, 0.28, 0.26, slope='front', ratio=0.4, mat=1)
    m.add_box(0, 0.16, 0.38, 0.88, 0.07, 0.08, bevel=0.015, mat=3)  # dozer blade lip
    m.add_box(0.32, 0.74, 0.24, 0.18, 0.11, 0.10, bevel=0.02, mat=2, mirrored=True)  # twin headlights
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "torso_dozer.obj"))

    # 5. Anvil Heavy Plate
    m = MeshBuilder()
    m.add_box(0, 0.44, 0, 0.94, 0.80, 0.60, bevel=0.09, mat=0)
    m.add_box(0, 0.68, 0.06, 1.04, 0.28, 0.54, bevel=0.06, mat=1)
    m.add_box(0, 0.78, 0.10, 0.94, 0.08, 0.44, bevel=0.02, mat=3)
    m.add_box(0, 0.32, 0.29, 0.60, 0.26, 0.10, bevel=0.025, mat=0)
    m.add_box(0, 0.52, 0.32, 0.42, 0.08, 0.06, bevel=0.01, mat=2)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "torso_anvil.obj"))

    # 6. Twin-Jet Turbine Chest
    m = MeshBuilder()
    m.add_box(0, 0.46, 0, 0.76, 0.76, 0.50, bevel=0.08, taper_top=1.18, mat=0)
    m.add_cylinder(0.20, 0.54, 0.25, 0.14, 0.11, 0.16, segs=14, axis='z', mat=3, mirrored=True)
    m.add_cylinder(0.20, 0.54, 0.29, 0.09, 0.09, 0.08, segs=12, axis='z', mat=2, mirrored=True)
    m.add_vent_array(0, 0.28, 0.25, 0.40, 0.22, 0.06, count=3, mat=1)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "torso_turbine.obj"))

    # 7. Mantis Shell
    m = MeshBuilder()
    m.add_box(0, 0.45, 0, 0.60, 0.78, 0.42, bevel=0.07, taper_top=1.20, mat=0)
    m.add_wedge(0, 0.58, 0.20, 0.48, 0.26, 0.16, slope='front', ratio=0.35, mat=1)
    m.add_box(0.21, 0.44, 0.22, 0.06, 0.30, 0.06, bevel=0.01, rz=-12.0, mat=2, mirrored=True)
    m.add_box(0, 0.74, -0.02, 0.70, 0.10, 0.36, bevel=0.02, mat=3)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "torso_mantis.obj"))

    # 8. Shogun Lamellar
    m = MeshBuilder()
    m.add_box(0, 0.46, 0, 0.78, 0.76, 0.50, bevel=0.08, mat=0)
    m.add_plate_stack(0, 0.40, 0.22, 0.74, 0.42, 0.12, count=3, mat=0, trim_mat=3)
    m.add_box(0, 0.76, 0.02, 0.96, 0.16, 0.44, bevel=0.04, mat=1)
    m.add_box(0, 0.56, 0.29, 0.42, 0.12, 0.07, bevel=0.015, mat=2)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "torso_shogun.obj"))

    # 9. Furnace Boiler
    m = MeshBuilder()
    m.add_cylinder(0, 0.44, 0, 0.38, 0.44, 0.78, segs=14, bevel=0.08, mat=0)
    m.add_box(0, 0.46, 0.34, 0.38, 0.34, 0.12, bevel=0.025, mat=3)
    m.add_box(0, 0.46, 0.38, 0.28, 0.24, 0.06, bevel=0.01, mat=2)  # furnace grate glow
    for gz in (0.38, 0.46, 0.54):
        m.add_box(0, gz, 0.41, 0.30, 0.025, 0.04, mat=1)
    m.add_cylinder(0.28, 0.76, -0.18, 0.065, 0.055, 0.30, segs=10, mat=1, mirrored=True)
    m.add_cylinder(0.28, 0.90, -0.18, 0.07, 0.07, 0.05, segs=10, mat=3, mirrored=True)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "torso_furnace.obj"))

    # 10. Bank Vault Door
    m = MeshBuilder()
    m.add_box(0, 0.45, 0, 0.96, 0.82, 0.62, bevel=0.06, mat=0)
    m.add_cylinder(0, 0.46, 0.31, 0.24, 0.24, 0.08, segs=16, axis='z', mat=1)
    m.add_torus_arc(0, 0.46, 0.35, 0.18, 0.028, 0, 360, axis='z', mat=3)
    m.add_box(0, 0.46, 0.36, 0.36, 0.06, 0.05, bevel=0.01, mat=2)
    m.add_box(0, 0.46, 0.36, 0.06, 0.36, 0.05, bevel=0.01, mat=2)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "torso_vault.obj"))

    # 11. Quantum Exo
    m = MeshBuilder()
    m.add_box(0, 0.46, 0, 0.72, 0.80, 0.48, bevel=0.08, taper_top=1.24, mat=0)
    m.add_sphere(0, 0.52, 0.22, 0.14, 0.14, 0.08, mat=2)
    m.add_torus_arc(0, 0.52, 0.24, 0.17, 0.025, 0, 360, axis='z', mat=3)
    m.add_box(0, 0.78, -0.08, 0.86, 0.14, 0.30, bevel=0.03, mat=1)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "torso_exo.obj"))

    # 12. Titan Aegis
    m = MeshBuilder()
    m.add_box(0, 0.46, 0, 0.88, 0.82, 0.56, bevel=0.09, taper_top=1.14, mat=0)
    m.add_box(0.24, 0.56, 0.26, 0.26, 0.28, 0.12, bevel=0.03, mat=1, mirrored=True)
    m.add_box(0.24, 0.62, 0.31, 0.20, 0.07, 0.04, bevel=0.01, mat=3, mirrored=True)
    m.add_box(0, 0.78, -0.10, 0.78, 0.22, 0.28, bevel=0.04, mat=3)
    m.add_cylinder(0, 0.54, 0.29, 0.11, 0.11, 0.06, segs=12, axis='z', mat=2)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "torso_titan.obj"))

    # 13. NEW: V8 Engine Chest
    m = MeshBuilder()
    m.add_box(0, 0.44, 0, 0.80, 0.76, 0.54, bevel=0.07, mat=0)
    # Angled V8 cylinder banks protruding front-top
    m.add_box(0.20, 0.54, 0.22, 0.24, 0.30, 0.24, bevel=0.03, rz=-28.0, mat=1, mirrored=True)
    for row_y in (0.48, 0.58, 0.68):
        m.add_cylinder(0.26, row_y, 0.28, 0.035, 0.035, 0.12, segs=8, rz=-35.0, mat=3, mirrored=True)
    # Supercharger blower intake + glowing manifold core
    m.add_box(0, 0.62, 0.28, 0.22, 0.16, 0.16, bevel=0.02, mat=3)
    m.add_box(0, 0.34, 0.28, 0.28, 0.12, 0.06, bevel=0.01, mat=2)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "torso_v8engine.obj"))

    # 14. NEW: Cyber Monk Chassis (ringed halo collar & sleek meditation plates)
    m = MeshBuilder()
    m.add_box(0, 0.45, 0, 0.68, 0.78, 0.46, bevel=0.08, taper_top=1.16, mat=0)
    m.add_torus_arc(0, 0.52, 0.22, 0.22, 0.032, 0, 360, axis='z', mat=3)
    m.add_sphere(0, 0.52, 0.23, 0.09, 0.09, 0.06, mat=2)
    m.add_torus_arc(0, 0.86, -0.14, 0.34, 0.026, -30, 210, axis='z', mat=3)
    m.add_box(0, 0.22, 0.22, 0.46, 0.18, 0.08, bevel=0.02, mat=1)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "torso_cyber_monk.obj"))


def build_gloves():
    """14 Distinct Sculpted Mecha Boxing Gloves & Forearms."""
    # 1. Riveted Scrap
    m = MeshBuilder()
    m.add_cylinder(0, 0, 0.14, 0.11, 0.13, 0.28, segs=12, axis='z', bevel=0.03, mat=1)
    m.add_box(0, 0, 0.36, 0.31, 0.29, 0.28, bevel=0.075, mat=0)
    m.add_box(0, 0, 0.49, 0.28, 0.20, 0.07, bevel=0.02, mat=3)  # knuckle bumper
    m.add_box(0, 0.11, 0.41, 0.22, 0.05, 0.08, bevel=0.01, mat=2)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "glove_riveted.obj"))

    # 2. Wrecking Ball
    m = MeshBuilder()
    m.add_cylinder(0, 0, 0.14, 0.09, 0.10, 0.28, segs=10, axis='z', mat=1)
    m.add_sphere(0, 0, 0.40, 0.22, 0.22, 0.22, u_segs=14, v_segs=10, mat=0)
    m.add_torus_arc(0, 0, 0.40, 0.22, 0.026, 0, 360, axis='z', mat=3)
    m.add_cylinder(0, 0, 0.40, 0.235, 0.235, 0.05, segs=14, axis='z', mat=2)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "glove_wreckball.obj"))

    # 3. Buzzguard Circular Cuff
    m = MeshBuilder()
    m.add_cylinder(0, 0, 0.18, 0.16, 0.16, 0.30, segs=14, axis='z', bevel=0.03, mat=1)
    m.add_box(0, 0, 0.38, 0.30, 0.30, 0.26, bevel=0.06, mat=0)
    m.add_cylinder(0, 0, 0.22, 0.21, 0.21, 0.05, segs=16, axis='z', mat=3)
    m.add_cylinder(0, 0, 0.22, 0.18, 0.18, 0.06, segs=14, axis='z', mat=2)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "glove_buzzguard.obj"))

    # 4. Volt Shock
    m = MeshBuilder()
    m.add_cylinder(0, 0, 0.14, 0.10, 0.12, 0.28, segs=10, axis='z', bevel=0.03, mat=1)
    m.add_box(0, 0, 0.36, 0.29, 0.27, 0.30, bevel=0.06, mat=0)
    m.add_torus_arc(0, 0, 0.26, 0.17, 0.022, 0, 360, axis='z', mat=3)
    m.add_box(0, 0.12, 0.38, 0.24, 0.08, 0.18, bevel=0.02, mat=2)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "glove_shock.obj"))

    # 5. Piledriver Heavy Fist
    m = MeshBuilder()
    m.add_cylinder(0, 0, 0.14, 0.13, 0.16, 0.28, segs=12, axis='z', bevel=0.03, mat=1)
    m.add_box(0, 0, 0.40, 0.36, 0.34, 0.34, bevel=0.08, mat=0)
    m.add_box(0, 0, 0.57, 0.30, 0.26, 0.09, bevel=0.02, mat=3)
    m.add_piston(-0.15, 0.12, 0.22, 0.24, rx=90.0, mat_body=1, mat_collar=3)
    m.add_box(0, 0.15, 0.40, 0.24, 0.05, 0.12, bevel=0.01, mat=2)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "glove_piledriver.obj"))

    # 6. Jackhammer Pneumatic Fist
    m = MeshBuilder()
    m.add_box(0, 0, 0.16, 0.22, 0.22, 0.32, bevel=0.04, mat=1)
    m.add_box(0, 0, 0.40, 0.32, 0.30, 0.28, bevel=0.05, mat=0)
    m.add_cylinder(0, 0, 0.55, 0.10, 0.09, 0.16, segs=12, axis='z', mat=3)
    m.add_cylinder(0, 0, 0.58, 0.06, 0.06, 0.14, segs=10, axis='z', mat=2)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "glove_jackhammer.obj"))

    # 7. Mantis Blade Glove
    m = MeshBuilder()
    m.add_box(0, 0, 0.16, 0.18, 0.18, 0.32, bevel=0.04, mat=1)
    m.add_box(0, 0, 0.38, 0.24, 0.24, 0.30, bevel=0.05, taper_front=0.76, mat=0)
    m.add_wedge(-0.14, 0.02, 0.34, 0.05, 0.14, 0.40, slope='front', ratio=0.25, mat=3)
    m.add_box(0, 0.10, 0.40, 0.08, 0.06, 0.22, bevel=0.01, mat=2)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "glove_mantis.obj"))

    # 8. Riot Shield Buckler
    m = MeshBuilder()
    m.add_cylinder(0, 0, 0.14, 0.12, 0.14, 0.28, segs=10, axis='z', mat=1)
    m.add_box(0, 0, 0.36, 0.32, 0.30, 0.28, bevel=0.06, mat=0)
    m.add_box(-0.15, 0, 0.24, 0.08, 0.46, 0.44, bevel=0.025, mat=0)
    m.add_box(-0.19, 0, 0.24, 0.03, 0.40, 0.36, bevel=0.01, mat=3)
    m.add_box(-0.20, 0, 0.24, 0.03, 0.26, 0.20, bevel=0.01, mat=2)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "glove_shield.obj"))

    # 9. Magma Piston
    m = MeshBuilder()
    m.add_cylinder(0, 0, 0.15, 0.12, 0.15, 0.30, segs=12, axis='z', bevel=0.03, mat=1)
    m.add_sphere(0, 0, 0.38, 0.19, 0.18, 0.20, u_segs=14, v_segs=10, mat=0)
    m.add_box(0, 0, 0.52, 0.24, 0.18, 0.06, bevel=0.015, mat=3)
    m.add_cylinder(0, 0.16, 0.22, 0.045, 0.045, 0.14, segs=8, mat=2)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "glove_magma.obj"))

    # 10. Plasma Claw Gauntlet
    m = MeshBuilder()
    m.add_box(0, 0, 0.16, 0.20, 0.20, 0.32, bevel=0.04, mat=0)
    m.add_box(0, 0, 0.38, 0.28, 0.24, 0.26, bevel=0.05, mat=1)
    m.add_box(0, 0.12, 0.38, 0.24, 0.04, 0.18, bevel=0.01, mat=3)
    for kx in (-0.09, 0.0, 0.09):
        m.add_wedge(kx, 0.04, 0.54, 0.04, 0.14, 0.16, slope='front', ratio=0.25, mat=2)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "glove_plasmaclaw.obj"))

    # 11. Gravity Orb
    m = MeshBuilder()
    m.add_box(0, 0, 0.16, 0.22, 0.22, 0.30, bevel=0.05, mat=1)
    m.add_sphere(0, 0, 0.40, 0.19, 0.19, 0.19, u_segs=14, v_segs=10, mat=2)
    m.add_torus_arc(0, 0, 0.40, 0.23, 0.025, 0, 360, axis='y', mat=3)
    m.add_box(0, 0, 0.40, 0.38, 0.12, 0.26, bevel=0.03, mat=0)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "glove_gravity.obj"))

    # 12. Titan Mega Knuckle
    m = MeshBuilder()
    m.add_box(0, 0, 0.15, 0.24, 0.24, 0.30, bevel=0.05, mat=1)
    m.add_box(0, 0, 0.40, 0.36, 0.33, 0.32, bevel=0.08, mat=0)
    m.add_box(0, 0, 0.55, 0.32, 0.22, 0.08, bevel=0.02, mat=3)
    m.add_box(0, 0.15, 0.42, 0.30, 0.09, 0.18, bevel=0.02, mat=2)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "glove_titan.obj"))

    # 13. NEW: Spiral Drill Gauntlet
    m = MeshBuilder()
    m.add_box(0, 0, 0.16, 0.24, 0.24, 0.32, bevel=0.05, mat=0)
    m.add_cylinder(0, 0, 0.34, 0.16, 0.14, 0.10, segs=14, axis='z', mat=3)
    m.add_cylinder(0, 0, 0.52, 0.13, 0.02, 0.30, segs=12, axis='z', mat=1)  # nose cone
    m.add_torus_arc(0, 0, 0.44, 0.11, 0.02, 0, 360, axis='z', mat=2)
    m.add_torus_arc(0, 0, 0.54, 0.075, 0.018, 0, 360, axis='z', mat=3)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "glove_drill.obj"))

    # 14. NEW: Brass Knuckleduster Fist
    m = MeshBuilder()
    m.add_cylinder(0, 0, 0.14, 0.12, 0.13, 0.28, segs=12, axis='z', mat=1)
    m.add_box(0, 0, 0.38, 0.32, 0.28, 0.28, bevel=0.07, mat=0)
    # 4 raised metallic knuckle rings + brass impact bridge
    for kx in (-0.11, -0.04, 0.04, 0.11):
        m.add_cylinder(kx, 0.02, 0.53, 0.045, 0.045, 0.06, segs=10, axis='y', mat=3)
    m.add_box(0, 0.02, 0.56, 0.30, 0.07, 0.05, bevel=0.01, mat=3)
    m.add_box(0, 0.14, 0.38, 0.22, 0.04, 0.10, bevel=0.01, mat=2)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "glove_knuckleduster.obj"))


def build_legs():
    """14 Distinct Sculpted Mecha Boxing Legs."""
    # 1. Spring Coil
    m = MeshBuilder()
    m.add_cylinder(0, -0.22, 0, 0.12, 0.10, 0.42, segs=10, bevel=0.02, mat=1)
    m.add_torus_arc(0, -0.26, 0, 0.13, 0.02, 0, 360, axis='y', mat=3)
    m.add_torus_arc(0, -0.18, 0, 0.13, 0.02, 0, 360, axis='y', mat=3)
    m.add_cylinder(0, -0.56, 0, 0.14, 0.11, 0.36, segs=12, bevel=0.03, mat=0)
    m.add_box(0, -0.80, 0.06, 0.26, 0.14, 0.38, bevel=0.03, mat=1)
    m.add_box(0, -0.56, 0.13, 0.10, 0.14, 0.04, bevel=0.01, mat=2)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "leg_spring.obj"))

    # 2. Roller Skates
    m = MeshBuilder()
    m.add_box(0, -0.24, 0, 0.22, 0.42, 0.24, bevel=0.04, mat=0)
    m.add_box(0, -0.56, 0, 0.24, 0.34, 0.26, bevel=0.04, mat=0)
    m.add_cylinder(0, -0.78, -0.07, 0.14, 0.14, 0.20, segs=14, axis='x', mat=1)
    m.add_cylinder(0, -0.78, 0.17, 0.12, 0.12, 0.20, segs=14, axis='x', mat=3)
    m.add_cylinder(0, -0.78, 0.17, 0.07, 0.07, 0.22, segs=12, axis='x', mat=2)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "leg_wheels.obj"))

    # 3. Sumo Pillars
    m = MeshBuilder()
    m.add_cylinder(0, -0.24, 0, 0.18, 0.17, 0.44, segs=14, bevel=0.03, mat=0)
    m.add_cylinder(0, -0.58, 0, 0.21, 0.18, 0.36, segs=14, bevel=0.03, mat=0)
    m.add_box(0, -0.80, 0.06, 0.38, 0.18, 0.46, bevel=0.04, mat=1)
    m.add_box(0, -0.76, 0.26, 0.34, 0.08, 0.08, bevel=0.02, mat=3)
    m.add_box(0, -0.42, 0.18, 0.20, 0.12, 0.06, bevel=0.02, mat=2)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "leg_sumo.obj"))

    # 4. Hover Thrusters
    m = MeshBuilder()
    m.add_box(0, -0.24, 0, 0.22, 0.42, 0.24, bevel=0.05, taper_top=1.1, mat=0)
    m.add_cylinder(0, -0.62, -0.02, 0.16, 0.10, 0.36, segs=12, bevel=0.03, mat=1)
    m.add_cylinder(0, -0.78, -0.02, 0.13, 0.15, 0.08, segs=12, mat=2)
    m.add_box(0, -0.81, 0.07, 0.24, 0.12, 0.36, bevel=0.03, mat=3)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "leg_hover.obj"))

    # 5. Tread Stompers
    m = MeshBuilder()
    m.add_box(0, -0.22, 0, 0.28, 0.42, 0.28, bevel=0.05, mat=0)
    m.add_box(0, -0.58, 0, 0.30, 0.36, 0.32, bevel=0.05, mat=0)
    m.add_box(0, -0.80, 0.08, 0.34, 0.16, 0.46, bevel=0.04, mat=1)
    m.add_box(0, -0.44, 0.17, 0.22, 0.16, 0.08, bevel=0.02, mat=3)
    m.add_box(0, -0.44, 0.20, 0.14, 0.08, 0.04, bevel=0.01, mat=2)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "leg_tread.obj"))

    # 6. Raptor Reverse-Joint
    m = MeshBuilder()
    m.add_box(0, -0.20, 0.06, 0.22, 0.38, 0.24, bevel=0.04, rx=14.0, mat=0)
    m.add_box(0, -0.52, -0.08, 0.18, 0.40, 0.22, bevel=0.04, rx=-18.0, mat=1)
    m.add_box(0, -0.80, 0.08, 0.26, 0.14, 0.42, bevel=0.03, mat=3)
    m.add_box(0, -0.44, -0.18, 0.08, 0.16, 0.06, bevel=0.01, mat=2)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "leg_reverse.obj"))

    # 7. Agile Strider
    m = MeshBuilder()
    m.add_box(0, -0.24, 0, 0.20, 0.44, 0.22, bevel=0.04, mat=0)
    m.add_box(0, -0.58, -0.03, 0.18, 0.38, 0.20, bevel=0.04, mat=1)
    m.add_box(0, -0.81, 0.08, 0.22, 0.12, 0.38, bevel=0.03, taper_front=0.75, mat=0)
    m.add_box(0, -0.40, 0.11, 0.09, 0.26, 0.05, bevel=0.01, mat=2)
    m.add_box(0.11, -0.56, 0, 0.04, 0.28, 0.16, bevel=0.01, mat=3, mirrored=True)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "leg_strider.obj"))

    # 8. Shogun Hakama Greaves
    m = MeshBuilder()
    m.add_box(0, -0.24, 0, 0.24, 0.44, 0.24, bevel=0.04, mat=1)
    m.add_box(0, -0.56, 0, 0.34, 0.40, 0.34, bevel=0.05, taper_top=0.80, mat=0)
    m.add_box(0, -0.74, 0, 0.35, 0.05, 0.35, bevel=0.01, mat=3)
    m.add_box(0, -0.81, 0.08, 0.28, 0.14, 0.40, bevel=0.03, mat=1)
    m.add_box(0, -0.56, 0.18, 0.12, 0.22, 0.04, bevel=0.01, mat=2)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "leg_hakama.obj"))

    # 9. Hydraulic Pistons
    m = MeshBuilder()
    m.add_cylinder(0, -0.22, 0, 0.14, 0.14, 0.42, segs=12, bevel=0.03, mat=1)
    m.add_piston(0.11, -0.44, -0.08, 0.42, r_outer=0.035, mat_body=1, mat_collar=3, mirrored=True)
    m.add_box(0, -0.56, 0, 0.28, 0.38, 0.28, bevel=0.05, mat=0)
    m.add_box(0, -0.80, 0.07, 0.32, 0.16, 0.42, bevel=0.04, mat=1)
    m.add_cylinder(0, -0.56, 0.14, 0.05, 0.05, 0.20, segs=8, mat=2)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "leg_hydraulic.obj"))

    # 10. Rocket Jetboots
    m = MeshBuilder()
    m.add_box(0, -0.24, 0, 0.24, 0.42, 0.24, bevel=0.04, mat=0)
    m.add_box(0, -0.58, 0, 0.28, 0.36, 0.30, bevel=0.05, mat=0)
    m.add_cylinder(0, -0.62, -0.18, 0.095, 0.06, 0.28, segs=10, mat=3)
    m.add_cylinder(0, -0.76, -0.18, 0.08, 0.08, 0.06, segs=10, mat=2)
    m.add_box(0, -0.80, 0.08, 0.28, 0.14, 0.40, bevel=0.03, mat=1)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "leg_jetboot.obj"))

    # 11. Quantum Struts
    m = MeshBuilder()
    m.add_box(0, -0.24, 0, 0.24, 0.42, 0.24, bevel=0.05, mat=0)
    m.add_box(0, -0.56, 0, 0.26, 0.38, 0.28, bevel=0.05, mat=0)
    m.add_box(0.15, -0.52, -0.06, 0.05, 0.30, 0.18, bevel=0.01, mat=2, mirrored=True)
    m.add_box(0, -0.40, 0.15, 0.20, 0.14, 0.08, bevel=0.02, mat=3)
    m.add_box(0, -0.80, 0.08, 0.28, 0.14, 0.42, bevel=0.03, mat=1)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "leg_quantum.obj"))

    # 12. Apex Greaves
    m = MeshBuilder()
    m.add_box(0, -0.22, 0, 0.26, 0.44, 0.26, bevel=0.05, mat=0)
    m.add_box(0, -0.56, 0.02, 0.28, 0.38, 0.30, bevel=0.05, mat=0)
    m.add_wedge(0, -0.44, 0.15, 0.20, 0.20, 0.12, slope='top_z', mat=3)
    m.add_box(0, -0.44, 0.18, 0.10, 0.12, 0.06, bevel=0.01, mat=2)
    m.add_box(0, -0.80, 0.08, 0.30, 0.15, 0.42, bevel=0.04, mat=1)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "leg_apex.obj"))

    # 13. NEW: Piston Hopper Legs
    m = MeshBuilder()
    m.add_box(0, -0.22, 0.04, 0.20, 0.40, 0.22, bevel=0.04, rx=18.0, mat=0)
    m.add_piston(0, -0.54, -0.04, 0.42, r_outer=0.075, r_inner=0.045, rx=-12.0, mat_body=1, mat_collar=3)
    m.add_box(0, -0.80, 0.10, 0.26, 0.12, 0.40, bevel=0.03, mat=0)
    m.add_box(0, -0.82, 0.28, 0.22, 0.08, 0.08, bevel=0.02, mat=2)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "leg_piston_hopper.obj"))

    # 14. NEW: Centurion Greaves
    m = MeshBuilder()
    m.add_box(0, -0.22, 0, 0.26, 0.44, 0.26, bevel=0.05, mat=0)
    m.add_plate_stack(0, -0.54, 0.06, 0.30, 0.36, 0.26, count=3, mat=0, trim_mat=3)
    m.add_box(0, -0.40, 0.18, 0.18, 0.16, 0.08, bevel=0.02, mat=3)
    m.add_box(0, -0.40, 0.21, 0.08, 0.10, 0.04, bevel=0.01, mat=2)
    m.add_box(0, -0.80, 0.08, 0.30, 0.15, 0.44, bevel=0.04, mat=1)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "leg_centurion.obj"))


def build_cores():
    """14 Distinct Sculpted Back Power Cores."""
    # 1. Lead Battery
    m = MeshBuilder()
    m.add_box(0, 0, -0.10, 0.34, 0.36, 0.20, bevel=0.04, mat=0)
    m.add_box(0, 0.12, -0.20, 0.24, 0.08, 0.05, bevel=0.01, mat=2)
    m.add_cylinder(0.11, 0.20, -0.10, 0.04, 0.04, 0.08, mat=3, mirrored=True)
    m.add_box(0, -0.10, -0.18, 0.28, 0.12, 0.08, bevel=0.02, mat=1)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "core_battery.obj"))

    # 2. V8 Exhaust Pack
    m = MeshBuilder()
    m.add_box(0, 0, -0.10, 0.40, 0.34, 0.20, bevel=0.04, mat=1)
    for sx in (-0.18, 0.18):
        m.add_cylinder(sx, 0.22, -0.16, 0.055, 0.045, 0.38, segs=10, mat=3)
        m.add_cylinder(sx, 0.40, -0.16, 0.06, 0.06, 0.06, segs=10, mat=2)
    m.add_box(0, 0.04, -0.20, 0.28, 0.24, 0.08, bevel=0.02, mat=0)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "core_v8pipes.obj"))

    # 3. Twin Volt Coils
    m = MeshBuilder()
    m.add_cylinder(0.13, 0, -0.12, 0.08, 0.08, 0.38, segs=12, bevel=0.02, mat=1, mirrored=True)
    m.add_torus_arc(0.13, 0.06, -0.12, 0.095, 0.018, 0, 360, axis='y', mat=3, mirrored=True)
    m.add_box(0, 0, -0.06, 0.28, 0.24, 0.12, bevel=0.02, mat=0)
    m.add_cylinder(0.13, 0.20, -0.12, 0.09, 0.09, 0.06, segs=10, mat=2, mirrored=True)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "core_volt.obj"))

    # 4. Kinetic Flywheel
    m = MeshBuilder()
    m.add_cylinder(0, 0, -0.12, 0.23, 0.23, 0.18, segs=16, axis='z', bevel=0.04, mat=0)
    m.add_torus_arc(0, 0, -0.20, 0.19, 0.026, 0, 360, axis='z', mat=3)
    m.add_cylinder(0, 0, -0.18, 0.14, 0.14, 0.10, segs=12, axis='z', mat=1)
    m.add_cylinder(0, 0, -0.22, 0.08, 0.08, 0.06, segs=10, axis='z', mat=2)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "core_flywheel.obj"))

    # 5. Twin Thruster
    m = MeshBuilder()
    m.add_box(0, 0.04, -0.12, 0.48, 0.36, 0.22, bevel=0.05, mat=0)
    m.add_box(0, 0.16, -0.21, 0.38, 0.08, 0.08, bevel=0.02, mat=3)
    m.add_cylinder(0.16, -0.14, -0.18, 0.11, 0.08, 0.24, segs=12, mat=1, mirrored=True)
    m.add_cylinder(0.16, -0.26, -0.18, 0.09, 0.09, 0.06, segs=10, mat=2, mirrored=True)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "core_jetpack.obj"))

    # 6. Tesla Arc Tower
    m = MeshBuilder()
    m.add_box(0, -0.02, -0.10, 0.34, 0.34, 0.20, bevel=0.04, mat=0)
    m.add_cylinder(0, 0.26, -0.14, 0.05, 0.04, 0.42, segs=10, mat=1)
    m.add_torus_arc(0, 0.34, -0.14, 0.11, 0.022, 0, 360, axis='y', mat=3)
    m.add_sphere(0, 0.48, -0.14, 0.12, 0.12, 0.12, mat=2)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "core_teslatower.obj"))

    # 7. Plasma Heart
    m = MeshBuilder()
    m.add_sphere(0, 0, -0.14, 0.18, 0.18, 0.16, mat=2)
    m.add_torus_arc(0, 0, -0.15, 0.22, 0.026, 0, 360, axis='z', mat=3)
    m.add_box(0, 0, -0.06, 0.38, 0.30, 0.12, bevel=0.03, mat=0)
    m.add_box(0, 0, -0.14, 0.44, 0.08, 0.12, bevel=0.02, mat=1)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "core_plasma.obj"))

    # 8. Twin Shoulder Missile Pods
    m = MeshBuilder()
    m.add_box(0, 0, -0.08, 0.42, 0.28, 0.16, bevel=0.03, mat=1)
    m.add_box(0.34, 0.26, -0.06, 0.24, 0.24, 0.26, bevel=0.03, mat=0, mirrored=True)
    m.add_box(0.34, 0.38, -0.06, 0.20, 0.05, 0.20, bevel=0.01, mat=3, mirrored=True)
    m.add_box(0.34, 0.26, 0.08, 0.16, 0.16, 0.04, bevel=0.01, mat=2, mirrored=True)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "core_pods.obj"))

    # 9. Fusion Stack
    m = MeshBuilder()
    m.add_box(0, 0, -0.12, 0.42, 0.40, 0.24, bevel=0.05, mat=0)
    m.add_cylinder(0.15, 0.24, -0.14, 0.06, 0.05, 0.24, segs=10, mat=1, mirrored=True)
    m.add_cylinder(0.15, 0.34, -0.14, 0.07, 0.07, 0.05, segs=10, mat=3, mirrored=True)
    m.add_box(0, 0, -0.24, 0.24, 0.20, 0.05, bevel=0.01, mat=2)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "core_fusion.obj"))

    # 10. Halo Ring Generator
    m = MeshBuilder()
    m.add_box(0, 0, -0.08, 0.34, 0.32, 0.16, bevel=0.04, mat=0)
    m.add_torus_arc(0, 0.10, -0.18, 0.34, 0.025, 0, 360, u_segs=20, axis='z', mat=3)
    for i in range(8):
        ang = i * math.pi / 4.0
        px = math.cos(ang) * 0.34
        py = math.sin(ang) * 0.34 + 0.10
        m.add_box(px, py, -0.18, 0.09, 0.09, 0.08, bevel=0.02, mat=2 if i % 2 == 0 else 1)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "core_halo.obj"))

    # 11. Quantum Wings
    m = MeshBuilder()
    m.add_box(0, 0, -0.12, 0.38, 0.42, 0.22, bevel=0.05, mat=0)
    m.add_wedge(0.32, 0.12, -0.14, 0.24, 0.50, 0.08, slope='top_z', rz=-16.0, mat=3, mirrored=True)
    m.add_box(0.32, 0.12, -0.17, 0.16, 0.36, 0.05, bevel=0.01, rz=-16.0, mat=2, mirrored=True)
    m.add_box(0, 0, -0.22, 0.20, 0.26, 0.06, bevel=0.02, mat=1)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "core_quantum.obj"))

    # 12. Apex Seraphim Wings
    m = MeshBuilder()
    m.add_box(0, 0.02, -0.10, 0.36, 0.38, 0.20, bevel=0.04, mat=0)
    m.add_box(0.40, 0.26, -0.16, 0.42, 0.58, 0.06, bevel=0.02, taper_top=1.18, rz=-18.0, mat=0, mirrored=True)
    m.add_box(0.44, 0.32, -0.18, 0.34, 0.46, 0.04, bevel=0.01, rz=-18.0, mat=3, mirrored=True)
    m.add_box(0.38, 0.26, -0.21, 0.24, 0.38, 0.04, bevel=0.01, rz=-18.0, mat=2, mirrored=True)
    m.add_box(0, 0.02, -0.21, 0.18, 0.24, 0.06, bevel=0.01, mat=1)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "core_angelwings.obj"))

    # 13. NEW: Drum Reactor Battery
    m = MeshBuilder()
    m.add_box(0, 0, -0.08, 0.40, 0.32, 0.14, bevel=0.03, mat=1)
    m.add_cylinder(0, 0.04, -0.20, 0.19, 0.19, 0.24, segs=16, axis='x', bevel=0.03, mat=0)
    m.add_torus_arc(0, 0.04, -0.20, 0.20, 0.024, 0, 360, axis='x', mat=3)
    m.add_cylinder(0.14, 0.04, -0.20, 0.08, 0.08, 0.04, segs=12, axis='x', mat=2, mirrored=True)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "core_drumbattery.obj"))

    # 14. NEW: Twin Nitro Tanks
    m = MeshBuilder()
    m.add_box(0, 0, -0.06, 0.38, 0.30, 0.12, bevel=0.03, mat=1)
    m.add_cylinder(0.14, 0.04, -0.16, 0.10, 0.10, 0.42, segs=14, bevel=0.04, rz=-6.0, mat=0, mirrored=True)
    m.add_cylinder(0.14, 0.24, -0.16, 0.08, 0.05, 0.10, segs=12, rz=-6.0, mat=3, mirrored=True)
    m.add_box(0.14, 0.04, -0.25, 0.06, 0.24, 0.04, bevel=0.01, rz=-6.0, mat=2, mirrored=True)
    m.write_obj(os.path.join(MODELS_PARTS_DIR, "core_nitro_tanks.obj"))


def build_arena_props():
    """9 Stylized Arena & Hangar Studio Props."""
    m = MeshBuilder()
    m.add_box(0, -0.20, 0, 10.0, 0.40, 10.0, bevel=0.08)
    m.add_box(0, -0.55, 0, 9.2, 0.30, 9.2, bevel=0.04)
    m.write_obj(os.path.join(MODELS_ARENA_DIR, "ring_platform.obj"), multi_material=False)

    m = MeshBuilder()
    m.add_cylinder(0, 0.85, 0, 0.18, 0.16, 1.70, segs=12, bevel=0.03)
    m.add_box(0, 0.90, 0, 0.34, 1.30, 0.34, bevel=0.06)
    m.write_obj(os.path.join(MODELS_ARENA_DIR, "ring_post.obj"), multi_material=False)

    m = MeshBuilder()
    m.add_cylinder(0, 0, 0, 0.045, 0.045, 9.0, segs=8, axis='x')
    m.write_obj(os.path.join(MODELS_ARENA_DIR, "ring_rope.obj"), multi_material=False)

    m = MeshBuilder()
    m.add_box(0, 0, 0, 11.0, 0.35, 0.35, bevel=0.04)
    m.write_obj(os.path.join(MODELS_ARENA_DIR, "arena_truss.obj"), multi_material=False)

    m = MeshBuilder()
    m.add_cylinder(0, -0.10, 0, 1.65, 1.55, 0.20, segs=24, bevel=0.04)
    m.add_cylinder(0, -0.28, 0, 1.90, 1.75, 0.16, segs=24, bevel=0.03)
    m.write_obj(os.path.join(MODELS_ARENA_DIR, "garage_turntable.obj"), multi_material=False)

    m = MeshBuilder()
    m.add_box(0, 2.5, 0, 0.65, 6.0, 0.65, bevel=0.05)
    m.add_box(0, 5.4, 0, 1.25, 0.55, 0.75, bevel=0.04)
    m.write_obj(os.path.join(MODELS_ARENA_DIR, "arena_pillar.obj"), multi_material=False)

    m = MeshBuilder()
    m.add_box(0, 0, 0, 6.5, 0.9, 0.22, bevel=0.03)
    m.write_obj(os.path.join(MODELS_ARENA_DIR, "arena_billboard.obj"), multi_material=False)

    m = MeshBuilder()
    m.add_box(-3.6, 2.2, 0, 0.55, 4.8, 0.65, bevel=0.04)
    m.add_box(3.6, 2.2, 0, 0.55, 4.8, 0.65, bevel=0.04)
    m.add_box(0, 4.6, 0, 7.8, 0.55, 0.65, bevel=0.04)
    m.write_obj(os.path.join(MODELS_ARENA_DIR, "garage_arch.obj"), multi_material=False)

    m = MeshBuilder()
    m.add_cylinder(0, 0, 0, 2.2, 0.28, 5.2, segs=16)
    m.write_obj(os.path.join(MODELS_ARENA_DIR, "light_cone.obj"), multi_material=False)


# ==============================================================================
# 3. STYLIZED SURFACE TEXTURE PIPELINE (ALBEDO + NORMAL + MASK MAP)
#    Mask Channels (linear RGBA):
#      R = Crevice AO (0.35..1.0)
#      G = Specular/Gloss multiplier (0.15..1.0)
#      B = Selective Pattern Emissive Mask (0.0..1.0)
#      A = Edge-Wear Highlight Boost (0.0..1.0)
# ==============================================================================
def heightmap_to_normal(height_img, strength=2.6):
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


def build_mask_map(ao_img, spec_img, emis_img, wear_img):
    return Image.merge("RGBA", (ao_img, spec_img, emis_img, wear_img))


def save_finish_triplet(slug, albedo, height, spec, emis, wear, normal_strength=2.4):
    # Compute AO automatically from blurred height concavity combined with explicit wear/panel grooves
    blurred = height.filter(ImageFilter.GaussianBlur(radius=3.5))
    # Darker in deep crevices -> build crevice AO grayscale
    h_bytes = height.tobytes()
    b_bytes = blurred.tobytes()
    ao_bytes = bytearray(len(h_bytes))
    for i in range(len(h_bytes)):
        diff = h_bytes[i] - b_bytes[i]
        # recessed grooves have diff < 0
        ao_val = 238 + max(-125, min(15, diff * 2))
        if h_bytes[i] < 80:
            ao_val = min(ao_val, 125)
        ao_bytes[i] = max(70, min(255, ao_val))
    ao_img = Image.frombytes("L", height.size, bytes(ao_bytes))

    norm = heightmap_to_normal(height, strength=normal_strength)
    mask = build_mask_map(ao_img, spec, emis, wear)

    albedo.save(os.path.join(TEXTURES_DIR, f"finish_{slug}_albedo.png"))
    norm.save(os.path.join(TEXTURES_DIR, f"finish_{slug}_normal.png"))
    mask.save(os.path.join(TEXTURES_DIR, f"finish_{slug}_mask.png"))
    return albedo, norm, mask


def draw_panel_grid_base(w, h, base_col=(232, 236, 244), spec_val=155):
    albedo = Image.new("RGBA", (w, h), (*base_col, 255))
    height = Image.new("L", (w, h), 145)
    spec = Image.new("L", (w, h), spec_val)
    emis = Image.new("L", (w, h), 0)
    wear = Image.new("L", (w, h), 25)
    ad, hd, sd, ed, wd = [ImageDraw.Draw(im) for im in (albedo, height, spec, emis, wear)]
    return albedo, height, spec, emis, wear, ad, hd, sd, ed, wd


def make_textures():
    w, h = 512, 512

    # --------------------------------------------------------------------------
    # FINISH 0: PAINTED MATTE (Hand-painted double-line stylized armor panels)
    # --------------------------------------------------------------------------
    albedo, height, spec, emis, wear, ad, hd, sd, ed, wd = draw_panel_grid_base(w, h, (234, 238, 246), 140)
    for y in range(0, h, 128):
        ad.line([(0, y), (w, y)], fill=(150, 160, 178, 255), width=4)
        ad.line([(0, y + 4), (w, y + 4)], fill=(254, 255, 255, 255), width=2)
        hd.line([(0, y), (w, y)], fill=40, width=5)
        wd.line([(0, y + 5), (w, y + 5)], fill=175, width=2)
    for x in range(0, w, 128):
        ad.line([(x, 0), (x, h)], fill=(150, 160, 178, 255), width=4)
        ad.line([(x + 4, 0), (x + 4, h)], fill=(254, 255, 255, 255), width=2)
        hd.line([(x, 0), (x, h)], fill=40, width=5)
        wd.line([(x + 5, 0), (x + 5, h)], fill=175, width=2)
    for y in range(0, h, 128):
        for x in range(0, w, 128):
            if ((x // 128) + (y // 128)) % 2 == 0:
                for vy in range(42, 88, 12):
                    ad.rectangle([x + 34, y + vy, x + 94, y + vy + 5], fill=(172, 182, 198, 255))
                    hd.rectangle([x + 34, y + vy, x + 94, y + vy + 5], fill=65)
            for rx, ry in [(16, 16), (112, 16), (16, 112), (112, 112)]:
                ad.ellipse([x + rx - 5, y + ry - 5, x + rx + 5, y + ry + 5], fill=(156, 166, 184, 255))
                ad.ellipse([x + rx - 3, y + ry - 3, x + rx + 2, y + ry + 2], fill=(252, 254, 255, 255))
                hd.ellipse([x + rx - 4, y + ry - 4, x + rx + 4, y + ry + 4], fill=232)
                wd.ellipse([x + rx - 3, y + ry - 3, x + rx + 3, y + ry + 3], fill=190)

    alb0, norm0, _ = save_finish_triplet("matte", albedo, height, spec, emis, wear)
    alb0.save(os.path.join(TEXTURES_DIR, "armor_stylized_albedo.png"))
    norm0.save(os.path.join(TEXTURES_DIR, "armor_stylized_normal.png"))

    # --------------------------------------------------------------------------
    # FINISH 1: BRUSHED CHROME
    # --------------------------------------------------------------------------
    albedo, height, spec, emis, wear, ad, hd, sd, ed, wd = draw_panel_grid_base(w, h, (240, 245, 255), 240)
    random.seed(7)
    for y in range(0, h, 2):
        v = random.randint(216, 255)
        ad.line([(0, y), (w, y)], fill=(v, min(255, v + 3), 255, 255), width=2)
        hd.line([(0, y), (w, y)], fill=135 + (v - 235), width=2)
    for x in range(0, w, 128):
        ad.line([(x, 0), (x, h)], fill=(170, 185, 210, 255), width=3)
        hd.line([(x, 0), (x, h)], fill=55, width=4)
        wd.line([(x + 3, 0), (x + 3, h)], fill=215, width=2)
    save_finish_triplet("chrome", albedo, height, spec, emis, wear, normal_strength=2.0)

    # --------------------------------------------------------------------------
    # FINISH 2: CARBON FIBER
    # --------------------------------------------------------------------------
    albedo, height, spec, emis, wear, ad, hd, sd, ed, wd = draw_panel_grid_base(w, h, (62, 68, 78), 195)
    step = 16
    for y in range(0, h, step):
        for x in range(0, w, step):
            even = ((x // step) + (y // step)) % 2 == 0
            c = (102, 110, 126, 255) if even else (46, 50, 60, 255)
            ad.rectangle([x, y, x + step - 2, y + step - 2], fill=c)
            hd.rectangle([x, y, x + step - 2, y + step - 2], fill=175 if even else 110)
            sd.rectangle([x, y, x + step - 2, y + step - 2], fill=215 if even else 130)
    save_finish_triplet("carbon", albedo, height, spec, emis, wear, normal_strength=2.2)

    # --------------------------------------------------------------------------
    # FINISH 3: HAZARD INDUSTRIAL
    # --------------------------------------------------------------------------
    albedo, height, spec, emis, wear, ad, hd, sd, ed, wd = draw_panel_grid_base(w, h, (232, 234, 240), 130)
    for i in range(-h, w + h, 64):
        pts = [(i, 0), (i + 32, 0), (i + 32 - h, h), (i - h, h)]
        ad.polygon(pts, fill=(92, 98, 110, 255))
        hd.polygon(pts, fill=128)
    for y in range(0, h, 128):
        ad.line([(0, y), (w, y)], fill=(60, 64, 72, 255), width=5)
        hd.line([(0, y), (w, y)], fill=45, width=5)
        wd.line([(0, y + 4), (w, y + 4)], fill=185, width=3)
    save_finish_triplet("hazard", albedo, height, spec, emis, wear)

    # --------------------------------------------------------------------------
    # FINISH 4: NEON CIRCUIT (Mask B triggers selective emissive circuit traces!)
    # --------------------------------------------------------------------------
    albedo, height, spec, emis, wear, ad, hd, sd, ed, wd = draw_panel_grid_base(w, h, (145, 156, 178), 185)
    for y in range(32, h, 64):
        ad.line([(0, y), (w, y)], fill=(246, 252, 255, 255), width=4)
        hd.line([(0, y), (w, y)], fill=205, width=4)
        ed.line([(0, y), (w, y)], fill=235, width=4)
        for x in range(32, w, 64):
            pts = [(x, y), (x + 24, y - 24), (x + 48, y - 24)]
            ad.line(pts, fill=(255, 255, 255, 255), width=3)
            hd.line(pts, fill=205, width=3)
            ed.line(pts, fill=245, width=3)
            ad.ellipse([x - 7, y - 7, x + 7, y + 7], fill=(255, 255, 255, 255))
            ed.ellipse([x - 6, y - 6, x + 6, y + 6], fill=255)
    save_finish_triplet("circuit", albedo, height, spec, emis, wear, normal_strength=2.5)

    # --------------------------------------------------------------------------
    # FINISH 5: BATTLE-SCARRED STEEL
    # --------------------------------------------------------------------------
    albedo, height, spec, emis, wear, ad, hd, sd, ed, wd = draw_panel_grid_base(w, h, (206, 212, 224), 165)
    random.seed(21)
    for y in range(0, h, 128):
        ad.line([(0, y), (w, y)], fill=(120, 128, 142, 255), width=4)
        hd.line([(0, y), (w, y)], fill=45, width=5)
        wd.line([(0, y + 4), (w, y + 4)], fill=215, width=3)
    for x in range(0, w, 128):
        ad.line([(x, 0), (x, h)], fill=(120, 128, 142, 255), width=4)
        hd.line([(x, 0), (x, h)], fill=45, width=5)
    # Stylized boxing impact gouges & silver scratches
    for _ in range(28):
        sx = random.randint(20, w - 70)
        sy = random.randint(20, h - 70)
        dx = random.randint(22, 56)
        dy = random.randint(-28, 28)
        ad.line([(sx, sy), (sx + dx, sy + dy)], fill=(115, 122, 136, 255), width=5)
        ad.line([(sx, sy + 3), (sx + dx, sy + dy + 3)], fill=(252, 253, 255, 255), width=2)
        hd.line([(sx, sy), (sx + dx, sy + dy)], fill=35, width=5)
        wd.line([(sx, sy + 2), (sx + dx, sy + dy + 2)], fill=235, width=3)
    save_finish_triplet("scarred", albedo, height, spec, emis, wear, normal_strength=2.8)

    # --------------------------------------------------------------------------
    # FINISH 6: HEX STEALTH
    # --------------------------------------------------------------------------
    albedo, height, spec, emis, wear, ad, hd, sd, ed, wd = draw_panel_grid_base(w, h, (168, 178, 196), 190)
    hex_r = 26
    dy_step = int(hex_r * math.sqrt(3))
    for row in range(-1, h // dy_step + 3):
        for col in range(-1, w // (hex_r * 3) + 3):
            cx = col * hex_r * 3 + (hex_r * 1.5 if row % 2 else 0)
            cy = row * (dy_step // 2) * 2
            pts = [(cx + hex_r * math.cos(math.radians(60 * k)), cy + hex_r * math.sin(math.radians(60 * k))) for k in range(6)]
            pts_in = [(cx + (hex_r - 4) * math.cos(math.radians(60 * k)), cy + (hex_r - 4) * math.sin(math.radians(60 * k))) for k in range(6)]
            shade = 195 if (row + col) % 2 == 0 else 172
            ad.polygon(pts, fill=(108, 118, 134, 255))
            ad.polygon(pts_in, fill=(shade, shade + 6, min(255, shade + 18), 255))
            hd.polygon(pts, fill=55)
            hd.polygon(pts_in, fill=180 if (row + col) % 2 == 0 else 155)
            sd.polygon(pts_in, fill=225 if (row + col) % 2 == 0 else 145)
    save_finish_triplet("hex", albedo, height, spec, emis, wear, normal_strength=2.6)

    # --------------------------------------------------------------------------
    # FINISH 7: DAMASCUS SHOGUN
    # --------------------------------------------------------------------------
    albedo, height, spec, emis, wear, ad, hd, sd, ed, wd = draw_panel_grid_base(w, h, (218, 224, 236), 210)
    for band in range(0, h + 64, 22):
        pts = []
        for x in range(0, w + 16, 16):
            yy = band + math.sin(x * 0.04 + band * 0.1) * 14.0
            pts.append((x, yy))
        col_l = (158, 168, 188, 255) if (band // 22) % 2 == 0 else (246, 249, 255, 255)
        ad.line(pts, fill=col_l, width=6)
        hd.line(pts, fill=175 if (band // 22) % 2 else 115, width=6)
    for x in range(0, w, 128):
        ad.line([(x, 0), (x, h)], fill=(120, 128, 145, 255), width=4)
        hd.line([(x, 0), (x, h)], fill=45, width=5)
        wd.line([(x + 3, 0), (x + 3, h)], fill=200, width=2)
    save_finish_triplet("shogun", albedo, height, spec, emis, wear, normal_strength=2.2)

    # --------------------------------------------------------------------------
    # FINISH 8: MAGMA CRACKED (Selective molten veins in Mask B!)
    # --------------------------------------------------------------------------
    albedo, height, spec, emis, wear, ad, hd, sd, ed, wd = draw_panel_grid_base(w, h, (118, 114, 124), 130)
    random.seed(99)
    for _ in range(18):
        x, y = random.randint(0, w), random.randint(0, h)
        pts = [(x, y)]
        for _seg in range(6):
            x += random.randint(-48, 48)
            y += random.randint(18, 62)
            pts.append((x, y))
        ad.line(pts, fill=(255, 235, 210, 255), width=6)
        hd.line(pts, fill=40, width=7)
        ed.line(pts, fill=255, width=5)
        sd.line(pts, fill=40, width=6)
    save_finish_triplet("magma", albedo, height, spec, emis, wear, normal_strength=2.9)

    # --------------------------------------------------------------------------
    # FINISH 9: CHAMPION CARBON-GOLD (Diamond-quilted pro armor + filigree glow)
    # --------------------------------------------------------------------------
    albedo, height, spec, emis, wear, ad, hd, sd, ed, wd = draw_panel_grid_base(w, h, (230, 234, 244), 235)
    step = 64
    for y in range(-step, h + step, step):
        for x in range(-step, w + step, step):
            diam = [(x + step // 2, y), (x + step, y + step // 2), (x + step // 2, y + step), (x, y + step // 2)]
            ad.polygon(diam, fill=(208, 214, 228, 255), outline=(255, 255, 255, 255), width=3)
            hd.polygon(diam, fill=185, outline=65, width=3)
            ed.polygon(diam, outline=185, width=2)
            wd.polygon(diam, outline=220, width=2)
    save_finish_triplet("champ", albedo, height, spec, emis, wear, normal_strength=2.5)

    # --------------------------------------------------------------------------
    # GUNMETAL MACHINED HYDRAULICS TEXTURE TRIPLET
    # --------------------------------------------------------------------------
    albedo, height, spec, emis, wear, ad, hd, sd, ed, wd = draw_panel_grid_base(w, h, (195, 202, 216), 215)
    for y in range(0, h, 64):
        ad.line([(0, y), (w, y)], fill=(132, 140, 156, 255), width=3)
        hd.line([(0, y), (w, y)], fill=55, width=4)
        wd.line([(0, y + 3), (w, y + 3)], fill=165, width=2)
    for x in range(0, w, 64):
        for y in range(0, h, 64):
            ad.ellipse([x + 26, y + 26, x + 38, y + 38], fill=(238, 242, 250, 255), outline=(110, 118, 134, 255), width=2)
            hd.ellipse([x + 26, y + 26, x + 38, y + 38], fill=225)
    save_finish_triplet("gunmetal", albedo, height, spec, emis, wear, normal_strength=2.3)

    # --------------------------------------------------------------------------
    # ARENA / GARAGE / VISOR MAPS
    # --------------------------------------------------------------------------
    img = Image.new("RGBA", (256, 256), (35, 38, 45, 255))
    d = ImageDraw.Draw(img)
    for i in range(-256, 512, 64):
        d.polygon([(i, 0), (i + 32, 0), (i + 32 - 256, 256), (i - 256, 256)], fill=(245, 185, 35, 255))
    img.save(os.path.join(TEXTURES_DIR, "hazard_stripes.png"))

    gf = Image.new("RGBA", (1024, 1024), (24, 30, 44, 255))
    gfd = ImageDraw.Draw(gf)
    for g in range(0, 1024, 64):
        gfd.line([(g, 0), (g, 1024)], fill=(38, 52, 78, 255), width=2)
        gfd.line([(0, g), (1024, g)], fill=(38, 52, 78, 255), width=2)
    gfd.ellipse([262, 262, 762, 762], outline=(52, 185, 240, 255), width=10)
    gfd.ellipse([320, 320, 704, 704], outline=(245, 175, 40, 255), width=6)
    gf.save(os.path.join(TEXTURES_DIR, "garage_floor_grid.png"))

    rc = Image.new("RGBA", (1024, 1024), (30, 48, 78, 255))
    rcd = ImageDraw.Draw(rc)
    rcd.rectangle([28, 28, 996, 996], outline=(238, 244, 255, 255), width=14)
    rcd.rectangle([64, 64, 960, 960], outline=(82, 185, 245, 255), width=6)
    rcd.polygon([(28, 28), (200, 28), (28, 200)], fill=(220, 52, 52, 255))
    rcd.polygon([(996, 996), (824, 996), (996, 824)], fill=(42, 132, 235, 255))
    cx, cy = 512, 512
    rcd.ellipse([cx - 220, cy - 220, cx + 220, cy + 220], fill=(22, 36, 62, 255), outline=(245, 185, 45, 255), width=14)
    rcd.ellipse([cx - 178, cy - 178, cx + 178, cy + 178], outline=(75, 205, 255, 255), width=6)
    rcd.rounded_rectangle([cx - 65, cy - 55, cx + 65, cy + 55], radius=24, fill=(245, 185, 45, 255), outline=(20, 24, 34, 255), width=6)
    for kx in (-42, -14, 14, 42):
        rcd.rounded_rectangle([cx + kx - 11, cy - 75, cx + kx + 11, cy - 35], radius=6, fill=(255, 215, 90, 255), outline=(20, 24, 34, 255), width=4)
    rc.save(os.path.join(TEXTURES_DIR, "ring_canvas.png"))

    va = Image.new("RGBA", (512, 768), (10, 14, 24, 255))
    vad = ImageDraw.Draw(va)
    cw, ch = 256, 256
    ox, oy = 0, 0
    vad.rounded_rectangle([ox + 42, oy + 82, ox + 106, oy + 162], radius=16, fill=(255, 255, 255, 255))
    vad.rounded_rectangle([ox + 150, oy + 82, ox + 214, oy + 162], radius=16, fill=(255, 255, 255, 255))
    ox, oy = cw, 0
    vad.polygon([(ox + 36, oy + 72), (ox + 112, oy + 106), (ox + 102, oy + 158), (ox + 36, oy + 136)], fill=(255, 255, 255, 255))
    vad.polygon([(ox + 220, oy + 72), (ox + 144, oy + 106), (ox + 154, oy + 158), (ox + 220, oy + 136)], fill=(255, 255, 255, 255))
    ox, oy = 0, ch
    vad.line([(ox + 42, oy + 85), (ox + 105, oy + 128), (ox + 42, oy + 170)], fill=(255, 255, 255, 255), width=20)
    vad.line([(ox + 214, oy + 85), (ox + 151, oy + 128), (ox + 214, oy + 170)], fill=(255, 255, 255, 255), width=20)
    ox, oy = cw, ch
    vad.ellipse([ox + 38, oy + 86, ox + 114, oy + 162], outline=(255, 255, 255, 255), width=16)
    vad.ellipse([ox + 142, oy + 74, ox + 226, oy + 158], outline=(255, 255, 255, 255), width=16)
    vad.ellipse([ox + 174, oy + 106, ox + 194, oy + 126], fill=(255, 255, 255, 255))
    ox, oy = 0, ch * 2
    vad.line([(ox + 42, oy + 86), (ox + 106, oy + 162)], fill=(255, 255, 255, 255), width=18)
    vad.line([(ox + 106, oy + 86), (ox + 42, oy + 162)], fill=(255, 255, 255, 255), width=18)
    vad.line([(ox + 150, oy + 86), (ox + 214, oy + 162)], fill=(255, 255, 255, 255), width=18)
    vad.line([(ox + 214, oy + 86), (ox + 150, oy + 162)], fill=(255, 255, 255, 255), width=18)
    ox, oy = cw, ch * 2
    vad.line([(ox + 38, oy + 146), (ox + 74, oy + 92), (ox + 110, oy + 146)], fill=(255, 255, 255, 255), width=20)
    vad.line([(ox + 146, oy + 146), (ox + 182, oy + 92), (ox + 218, oy + 146)], fill=(255, 255, 255, 255), width=20)
    va.save(os.path.join(TEXTURES_DIR, "visor_faces_atlas.png"))


def main():
    mtl_path = os.path.join(MODELS_PARTS_DIR, "iron_knuckle_parts.mtl")
    with open(mtl_path, "w", encoding="utf-8") as mf:
        mf.write(
            "# Iron Knuckle 4-Channel Mecha Materials\n"
            "newmtl Armor\nKd 0.22 0.56 0.96\n"
            "newmtl Gunmetal\nKd 0.20 0.23 0.30\n"
            "newmtl Emissive\nKd 1.00 0.65 0.15\n"
            "newmtl Trim\nKd 0.95 0.78 0.22\n"
        )

    print("Building 36 sculpted robot skeleton meshes...")
    build_skeleton_meshes()
    print("Building 70 sculpted robot part meshes (14 Heads, 14 Torsos, 14 Gloves, 14 Legs, 14 Cores)...")
    build_heads()
    build_torsos()
    build_gloves()
    build_legs()
    build_cores()
    print("Building 9 Arena & Hangar studio meshes...")
    build_arena_props()
    print("Building 10 stylized Albedo + Normal + Mask finish texture sets & gunmetal maps...")
    make_textures()

    part_objs = [f for f in os.listdir(MODELS_PARTS_DIR) if f.endswith(".obj")]
    arena_objs = [f for f in os.listdir(MODELS_ARENA_DIR) if f.endswith(".obj")]
    tex_pngs = [f for f in os.listdir(TEXTURES_DIR) if f.endswith(".png")]
    print(f"Done! Parts/Skeleton .obj count: {len(part_objs)}, Arena .obj count: {len(arena_objs)}, Textures count: {len(tex_pngs)}")


if __name__ == "__main__":
    main()
