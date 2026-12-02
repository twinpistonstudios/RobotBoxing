"""
Iron Knuckle - procedural hard-surface mesh kit.

Builds smooth-shaded, multi-material meshes (Armor / Gunmetal / Emissive) out of rounded boxes,
cylinders, spheres, tori, pistons and cables, and writes them as Unity-friendly OBJ files with
explicit normals and box-projected UVs.

Coordinates are authored in OBJ space (right-handed, +Y up, +Z = robot front). Unity mirrors X on
import, so "inner side" of a left-hand part is authored at -X.
"""
import math

MAT_ARMOR, MAT_METAL, MAT_GLOW = 0, 1, 2
MAT_NAMES = ["Armor", "Gunmetal", "Emissive"]

# Tessellation multipliers. Curved silhouettes (fists, joints, shoulder pads) are what the camera
# notices first, so round primitives get twice the segments; rounded-box bevels get finer arcs.
DETAIL = 2.0
ARC_DETAIL = 5.0 / 3.0


def _d(n, k=None):
    return max(3, int(round(n * (DETAIL if k is None else k))))


# ----------------------------------------------------------------------------- small vector math
def v_add(a, b): return (a[0] + b[0], a[1] + b[1], a[2] + b[2])
def v_sub(a, b): return (a[0] - b[0], a[1] - b[1], a[2] - b[2])
def v_mul(a, s): return (a[0] * s, a[1] * s, a[2] * s)
def v_dot(a, b): return a[0] * b[0] + a[1] * b[1] + a[2] * b[2]
def v_cross(a, b): return (a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0])
def v_len(a): return math.sqrt(v_dot(a, a))
def v_norm(a):
    l = v_len(a)
    return (a[0] / l, a[1] / l, a[2] / l) if l > 1e-12 else (0.0, 1.0, 0.0)
def v_lerp(a, b, t): return (a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t, a[2] + (b[2] - a[2]) * t)


def rot_matrix(rx=0.0, ry=0.0, rz=0.0):
    """Degrees. Applied Z, then X, then Y (Unity order)."""
    rx, ry, rz = map(math.radians, (rx, ry, rz))
    cx, sx, cy, sy, cz, sz = math.cos(rx), math.sin(rx), math.cos(ry), math.sin(ry), math.cos(rz), math.sin(rz)
    Rx = ((1, 0, 0), (0, cx, -sx), (0, sx, cx))
    Ry = ((cy, 0, sy), (0, 1, 0), (-sy, 0, cy))
    Rz = ((cz, -sz, 0), (sz, cz, 0), (0, 0, 1))
    return m_mul(Ry, m_mul(Rx, Rz))


def m_mul(A, B):
    return tuple(tuple(sum(A[i][k] * B[k][j] for k in range(3)) for j in range(3)) for i in range(3))


def m_apply(M, v):
    return (M[0][0] * v[0] + M[0][1] * v[1] + M[0][2] * v[2],
            M[1][0] * v[0] + M[1][1] * v[1] + M[1][2] * v[2],
            M[2][0] * v[0] + M[2][1] * v[1] + M[2][2] * v[2])


def basis_from_axis(axis):
    """Orthonormal frame whose local +Y is `axis`."""
    y = v_norm(axis)
    ref = (0.0, 0.0, 1.0) if abs(y[2]) < 0.9 else (1.0, 0.0, 0.0)
    x = v_norm(v_cross(y, ref))
    z = v_cross(x, y)
    return x, y, z


class Mesh:
    def __init__(self):
        self.pos = []
        self.nrm = []
        self.uv = []
        self.tris = []  # (a, b, c, mat)

    # ------------------------------------------------------------------ low level
    def _vert(self, p, n, uv_scale=1.6):
        n = v_norm(n)
        ax, ay, az = abs(n[0]), abs(n[1]), abs(n[2])
        if ax >= ay and ax >= az:
            uv = (p[2] * uv_scale, p[1] * uv_scale)
        elif ay >= az:
            uv = (p[0] * uv_scale, p[2] * uv_scale)
        else:
            uv = (p[0] * uv_scale, p[1] * uv_scale)
        self.pos.append(p)
        self.nrm.append(n)
        self.uv.append(uv)
        return len(self.pos) - 1

    def _tri(self, a, b, c, mat):
        self.tris.append((a, b, c, mat))

    def _quad(self, a, b, c, d, mat):
        self._tri(a, b, c, mat)
        self._tri(a, c, d, mat)

    def merge(self, other):
        off = len(self.pos)
        self.pos += other.pos
        self.nrm += other.nrm
        self.uv += other.uv
        self.tris += [(a + off, b + off, c + off, m) for a, b, c, m in other.tris]

    def _grid(self, rows, mat, flip=False):
        """rows: list of lists of vertex indices; quads between consecutive rows/cols."""
        for i in range(len(rows) - 1):
            r0, r1 = rows[i], rows[i + 1]
            for j in range(len(r0) - 1):
                a, b, c, d = r0[j], r0[j + 1], r1[j + 1], r1[j]
                if flip:
                    self._quad(a, d, c, b, mat)
                else:
                    self._quad(a, b, c, d, mat)

    # ------------------------------------------------------------------ primitives
    def rbox(self, center, size, radius=0.02, mat=MAT_ARMOR, rot=(0, 0, 0), taper=1.0, taper_z=None,
             shear_z=0.0, arc=3, bulge=0.0):
        """
        Rounded box. `taper` scales X (and Z unless taper_z given) at the top face relative to bottom.
        `shear_z` slides the top face forward (+Z) by that many metres. `bulge` puffs the middle out.
        """
        arc = max(1, int(round(arc * ARC_DETAIL)))
        hx, hy, hz = size[0] * 0.5, size[1] * 0.5, size[2] * 0.5
        r = max(0.0005, min(radius, hx * 0.98, hy * 0.98, hz * 0.98))
        tz = taper if taper_z is None else taper_z
        M = rot_matrix(*rot)

        def coords(h):
            inner = h - r
            out = []
            for i in range(arc, 0, -1):
                th = (math.pi / 4) * i / arc
                out.append(-inner - r * math.tan(th))
            out.append(-inner)
            if inner > 1e-4:
                out.append(0.0)
                out.append(inner)
            for i in range(1, arc + 1):
                th = (math.pi / 4) * i / arc
                out.append(inner + r * math.tan(th))
            # clamp the extreme samples to the face (tan(45)=1 -> exactly h)
            return out

        cx, cy, cz = coords(hx), coords(hy), coords(hz)
        ix, iy, iz = hx - r, hy - r, hz - r

        def surf(q):
            inner = (max(-ix, min(ix, q[0])), max(-iy, min(iy, q[1])), max(-iz, min(iz, q[2])))
            d = v_sub(q, inner)
            n = v_norm(d) if v_len(d) > 1e-9 else (0.0, 1.0, 0.0)
            p = v_add(inner, v_mul(n, r))
            # deformations
            t = (p[1] + hy) / (2 * hy) if hy > 0 else 0.5
            sx = 1.0 + (taper - 1.0) * t
            sz = 1.0 + (tz - 1.0) * t
            b = 1.0 + bulge * math.sin(math.pi * t)
            p = (p[0] * sx * b, p[1], p[2] * sz * b + shear_z * t)
            if taper != 1.0 or tz != 1.0 or shear_z != 0.0:
                # bend normal roughly to follow the taper
                n = v_norm((n[0] / max(0.2, sx), n[1] - (n[0] * (taper - 1) * p[0] + n[2] * ((tz - 1) * p[2] - shear_z)) / max(0.05, 2 * hy) * 0.5, n[2] / max(0.2, sz)))
            pw = v_add(m_apply(M, p), center)
            nw = m_apply(M, n)
            return pw, nw

        def face(axis, sign):
            # axis: 0,1,2 ; build grid over the other two axes
            a1, a2 = [k for k in range(3) if k != axis]
            l1 = [cx, cy, cz][a1]
            l2 = [cx, cy, cz][a2]
            h = [hx, hy, hz][axis]
            rows = []
            for u in l1:
                row = []
                for w in l2:
                    q = [0.0, 0.0, 0.0]
                    q[axis] = h * sign
                    q[a1] = u
                    q[a2] = w
                    p, n = surf(tuple(q))
                    row.append(self._vert(p, n))
                rows.append(row)
            # orientation: outward normal must follow right-hand rule
            flip = (sign > 0) != ((a1, a2) in ((1, 2), (2, 0), (0, 1)))
            self._grid(rows, mat, flip=not flip)

        for ax in range(3):
            face(ax, 1)
            face(ax, -1)
        return self

    def cyl(self, p0, p1, r0, r1=None, mat=MAT_METAL, segs=18, cap0=True, cap1=True, bevel=0.0, rings=1):
        """Cylinder / cone frustum between two points. Optional small bevel on the caps."""
        r1 = r0 if r1 is None else r1
        segs = _d(segs)
        ax = v_sub(p1, p0)
        L = v_len(ax)
        if L < 1e-6:
            return self
        bx, by, bz = basis_from_axis(ax)
        slope = (r0 - r1) / L
        prof = []  # (t along axis, radius, normal_axis_component)
        b = min(bevel, L * 0.3, r0 * 0.5, r1 * 0.5)
        if b > 0:
            prof.append((0.0, r0 - b, -1.0))
            prof.append((b / L, r0, slope))
            for k in range(1, rings):
                t = k / rings
                prof.append((t, r0 + (r1 - r0) * t, slope))
            prof.append((1 - b / L, r1, slope))
            prof.append((1.0, r1 - b, 1.0))
        else:
            for k in range(rings + 1):
                t = k / rings
                prof.append((t, r0 + (r1 - r0) * t, slope))
        rows = []
        for t, r, ny in prof:
            row = []
            c = v_add(p0, v_mul(ax, t))
            for s in range(segs + 1):
                a = 2 * math.pi * s / segs
                radial = v_add(v_mul(bx, math.cos(a)), v_mul(bz, math.sin(a)))
                p = v_add(c, v_mul(radial, r))
                n = v_norm(v_add(radial, v_mul(by, ny * 0.7 if abs(ny) == 1.0 else ny)))
                row.append(self._vert(p, n))
            rows.append(row)
        self._grid(rows, mat, flip=True)
        for capt, cap, rr, sign in ((0.0, cap0, prof[0][1], -1), (1.0, cap1, prof[-1][1], 1)):
            if not cap or rr <= 1e-5:
                continue
            c = v_add(p0, v_mul(ax, capt))
            n = v_mul(by, sign)
            ci = self._vert(c, n)
            ring = []
            for s in range(segs + 1):
                a = 2 * math.pi * s / segs
                radial = v_add(v_mul(bx, math.cos(a)), v_mul(bz, math.sin(a)))
                ring.append(self._vert(v_add(c, v_mul(radial, rr)), n))
            for s in range(segs):
                if sign > 0:
                    self._tri(ci, ring[s + 1], ring[s], mat)
                else:
                    self._tri(ci, ring[s], ring[s + 1], mat)
        return self

    def sphere(self, center, radii, mat=MAT_METAL, u=18, v=12, rot=(0, 0, 0), cut_bottom=0.0):
        rx, ry, rz = radii if isinstance(radii, (tuple, list)) else (radii, radii, radii)
        u, v = _d(u), _d(v)
        M = rot_matrix(*rot)
        rows = []
        v0 = cut_bottom  # 0..1 fraction of the lower hemisphere to drop
        for i in range(v + 1):
            phi = math.pi * (v0 * 0.5 + (1 - v0 * 0.5) * i / v) - math.pi / 2
            row = []
            for j in range(u + 1):
                th = 2 * math.pi * j / u
                n0 = (math.cos(phi) * math.cos(th), math.sin(phi), math.cos(phi) * math.sin(th))
                p = (n0[0] * rx, n0[1] * ry, n0[2] * rz)
                n = v_norm((n0[0] / rx, n0[1] / ry, n0[2] / rz))
                row.append(self._vert(v_add(m_apply(M, p), center), m_apply(M, n)))
            rows.append(row)
        self._grid(rows, mat, flip=True)
        return self

    def torus(self, center, R, r, axis=(0, 1, 0), mat=MAT_METAL, u=28, v=10, arc_deg=360.0, start_deg=0.0):
        bx, by, bz = basis_from_axis(axis)
        u, v = _d(u), _d(v)
        rows = []
        for i in range(u + 1):
            a = math.radians(start_deg + arc_deg * i / u)
            ring_dir = v_add(v_mul(bx, math.cos(a)), v_mul(bz, math.sin(a)))
            c = v_add(center, v_mul(ring_dir, R))
            row = []
            for j in range(v + 1):
                b = 2 * math.pi * j / v
                n = v_add(v_mul(ring_dir, math.cos(b)), v_mul(by, math.sin(b)))
                row.append(self._vert(v_add(c, v_mul(n, r)), n))
            rows.append(row)
        self._grid(rows, mat, flip=False)
        return self

    # ------------------------------------------------------------------ composites
    def piston(self, p0, p1, r=0.03, mat_body=MAT_METAL, mat_rod=MAT_METAL, split=0.55):
        """Hydraulic piston: fat sleeve from p0, polished rod to p1, eye joints at both ends."""
        m = v_lerp(p0, p1, split)
        self.cyl(p0, m, r, r, mat_body, segs=14, bevel=r * 0.25)
        self.cyl(v_lerp(p0, p1, split - 0.04), p1, r * 0.55, r * 0.55, mat_rod, segs=12)
        self.sphere(p0, r * 1.15, mat_body, u=10, v=6)
        self.sphere(p1, r * 0.95, mat_body, u=10, v=6)
        return self

    def cable(self, pts, r=0.012, mat=MAT_METAL, segs=8, steps=10):
        """Smooth cable through control points (Catmull-Rom)."""
        segs, steps = _d(segs), _d(steps)
        if len(pts) < 2:
            return self
        P = [pts[0]] + list(pts) + [pts[-1]]
        samples = []
        for i in range(1, len(P) - 2):
            p0, p1, p2, p3 = P[i - 1], P[i], P[i + 1], P[i + 2]
            for k in range(steps):
                t = k / steps
                t2, t3 = t * t, t * t * t
                samples.append(tuple(0.5 * ((2 * p1[c]) + (-p0[c] + p2[c]) * t + (2 * p0[c] - 5 * p1[c] + 4 * p2[c] - p3[c]) * t2 + (-p0[c] + 3 * p1[c] - 3 * p2[c] + p3[c]) * t3) for c in range(3)))
        samples.append(pts[-1])
        rows = []
        prev_x = None
        for i, c in enumerate(samples):
            d = v_sub(samples[min(i + 1, len(samples) - 1)], samples[max(i - 1, 0)])
            bx, by, bz = basis_from_axis(d)
            if prev_x is not None and v_dot(bx, prev_x) < 0:
                bx, bz = v_mul(bx, -1), v_mul(bz, -1)
            prev_x = bx
            row = []
            for s in range(segs + 1):
                a = 2 * math.pi * s / segs
                n = v_add(v_mul(bx, math.cos(a)), v_mul(bz, math.sin(a)))
                row.append(self._vert(v_add(c, v_mul(n, r)), n))
            rows.append(row)
        self._grid(rows, mat, flip=True)
        return self

    def bolts(self, pts, normal, r=0.012, h=0.008, mat=MAT_METAL):
        n = v_norm(normal)
        for p in pts:
            self.cyl(p, v_add(p, v_mul(n, h)), r, r * 0.8, mat, segs=8, cap0=False)
        return self

    def vents(self, center, width, height, count, depth=0.012, normal_axis=2, sign=1, mat=MAT_METAL, rot=(0, 0, 0)):
        """Row of horizontal slats on a face (default facing +Z)."""
        gap = height / count
        for i in range(count):
            y = center[1] - height / 2 + gap * (i + 0.5)
            c = (center[0], y, center[2])
            self.rbox(c, (width, gap * 0.45, depth), radius=gap * 0.18, mat=mat, rot=rot, arc=1)
        return self

    def coil(self, p0, p1, R, r, turns, mat=MAT_GLOW, segs_per_turn=14):
        ax = v_sub(p1, p0)
        bx, by, bz = basis_from_axis(ax)
        n = int(turns * _d(segs_per_turn))
        pts = []
        for i in range(n + 1):
            t = i / n
            a = 2 * math.pi * turns * t
            pts.append(v_add(v_add(p0, v_mul(ax, t)), v_add(v_mul(bx, math.cos(a) * R), v_mul(bz, math.sin(a) * R))))
        # cable() with dense points and no extra smoothing
        return self.cable(pts, r, mat, segs=6, steps=1)

    # ------------------------------------------------------------------ output
    def ensure_all_materials(self):
        present = {t[3] for t in self.tris}
        for m in (0, 1, 2):
            if m not in present:
                # micro sliver hidden inside the part so Unity always creates 3 submeshes
                a = self._vert((0.0, 0.0, 0.0), (0, 1, 0))
                b = self._vert((0.001, 0.0, 0.0), (0, 1, 0))
                c = self._vert((0.0, 0.0, 0.001), (0, 1, 0))
                self._tri(a, c, b, m)

    def write_obj(self, path, multi_material=True):
        if multi_material:
            self.ensure_all_materials()
        out = ["# Iron Knuckle procedural hard-surface mesh (generated by Tools/generate_robot_parts.py)\n"]
        if multi_material:
            out.append("mtllib iron_knuckle_parts.mtl\n")
        for p in self.pos:
            out.append("v %.5f %.5f %.5f\n" % p)
        for t in self.uv:
            out.append("vt %.4f %.4f\n" % t)
        for n in self.nrm:
            out.append("vn %.4f %.4f %.4f\n" % n)
        groups = range(3) if multi_material else [None]
        for m in groups:
            if m is not None:
                out.append("usemtl %s\n" % MAT_NAMES[m])
            for a, b, c, mm in self.tris:
                if m is not None and mm != m:
                    continue
                out.append("f %d/%d/%d %d/%d/%d %d/%d/%d\n" % (a + 1, a + 1, a + 1, b + 1, b + 1, b + 1, c + 1, c + 1, c + 1))
        with open(path, "w") as f:
            f.writelines(out)

    def bounds(self):
        xs = [p[0] for p in self.pos]; ys = [p[1] for p in self.pos]; zs = [p[2] for p in self.pos]
        return (min(xs), min(ys), min(zs)), (max(xs), max(ys), max(zs))
