import glob
import io
import json
import math
import os
import struct
import time
from PIL import Image, ImageDraw, ImageFont

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
SERI_A_DIR = r"c:\Users\lenovo\OneDrive\Masaüstü\Modeller\Robot_Models\Seri_A"
PARTS_DIR = os.path.join(ROOT, "Assets", "Art", "Models", "Parts")
QA_SHEET_PATH = r"C:\Users\lenovo\.gemini\antigravity\brain\8fee525d-9a8c-4376-98ac-06fe61887037\scratch\seri_a_qa_sheet.png"

os.makedirs(PARTS_DIR, exist_ok=True)
os.makedirs(os.path.dirname(QA_SHEET_PATH), exist_ok=True)

BUCKET_ORDER = ("Armor", "Gunmetal", "Emissive", "Trim")

MODELS = [
    ("a01", "01_wasteland-boxing-mech-unity.glb"),
    ("a02", "02_Ironbrawl_MkIV_Unity_Mech.glb"),
    ("a03", "03_Bastion_MK4_WastelandMech_Unity.glb"),
    ("a04", "04_ironclad-arena-mech-unity.glb"),
    ("a05", "05_M04_Muffler_Brawler_Unity.glb"),
    ("a06", "06_KancaKolluHurdaci_Unity.glb"),
    ("a07", "07_Col_Radyatoru_Mech.glb"),
    ("a08", "08_Percinli_Kaskli_Unity.glb"),
    ("a09", "09_Kompresor_Sirtli.glb"),
    ("a10", "10_Keski_Ceneli.glb"),
    ("a11", "11_Mech_CoilSuspensionBrawler.glb"),
    ("a12", "12_Yag_Varili_Govdeli.glb"),
    ("a13", "13_kafes_maskeli_mech.glb"),
    ("a14", "14_kriko-yumruklu.glb"),
    ("a15", "15_Kum_Firtinasi_Gozlu_Unity.glb"),
]

COMP_INFO = {
    5120: ("b", 1, True, 127.0),
    5121: ("B", 1, False, 255.0),
    5122: ("h", 2, True, 32767.0),
    5123: ("H", 2, False, 65535.0),
    5125: ("I", 4, False, 4294967295.0),
    5126: ("f", 4, True, 1.0),
}
TYPE_CNT = {
    "SCALAR": 1,
    "VEC2": 2,
    "VEC3": 3,
    "VEC4": 4,
    "MAT2": 4,
    "MAT3": 9,
    "MAT4": 16,
}


# ==============================================================================
# Pure Python Vector & 4x4 Matrix Math (glTF column-major conventions)
# ==============================================================================
def mat4_id():
    return [1.0, 0.0, 0.0, 0.0,
            0.0, 1.0, 0.0, 0.0,
            0.0, 0.0, 1.0, 0.0,
            0.0, 0.0, 0.0, 1.0]


def mat4_mul(a, b):
    r = [0.0] * 16
    for c in range(4):
        c4 = c * 4
        b0, b1, b2, b3 = b[c4], b[c4 + 1], b[c4 + 2], b[c4 + 3]
        for row in range(4):
            r[c4 + row] = a[row] * b0 + a[4 + row] * b1 + a[8 + row] * b2 + a[12 + row] * b3
    return r


def trs_to_mat4(t, q, s):
    x, y, z, w = q
    xx, yy, zz = x * x, y * y, z * z
    xy, xz, yz = x * y, x * z, y * z
    wx, wy, wz = w * x, w * y, w * z
    sx, sy, sz = s
    return [
        (1.0 - 2.0 * (yy + zz)) * sx, (2.0 * (xy + wz)) * sx, (2.0 * (xz - wy)) * sx, 0.0,
        (2.0 * (xy - wz)) * sy, (1.0 - 2.0 * (xx + zz)) * sy, (2.0 * (yz + wx)) * sy, 0.0,
        (2.0 * (xz + wy)) * sz, (2.0 * (yz - wx)) * sz, (1.0 - 2.0 * (xx + yy)) * sz, 0.0,
        float(t[0]), float(t[1]), float(t[2]), 1.0,
    ]


def rot_y_mat4(rad):
    c, s = math.cos(rad), math.sin(rad)
    return [
        c, 0.0, -s, 0.0,
        0.0, 1.0, 0.0, 0.0,
        s, 0.0, c, 0.0,
        0.0, 0.0, 0.0, 1.0,
    ]


def xform_pt(m, p):
    x, y, z = p
    return (
        m[0] * x + m[4] * y + m[8] * z + m[12],
        m[1] * x + m[5] * y + m[9] * z + m[13],
        m[2] * x + m[6] * y + m[10] * z + m[14],
    )


def normal_matrix_3x3(m):
    # Upper-left 3x3 (row-indexed helper from col-major m)
    a00, a10, a20 = m[0], m[1], m[2]
    a01, a11, a21 = m[4], m[5], m[6]
    a02, a12, a22 = m[8], m[9], m[10]
    c00 = a11 * a22 - a12 * a21
    c01 = -(a10 * a22 - a12 * a20)
    c02 = a10 * a21 - a11 * a20
    c10 = -(a01 * a22 - a02 * a21)
    c11 = a00 * a22 - a02 * a20
    c12 = -(a00 * a21 - a01 * a20)
    c20 = a01 * a12 - a02 * a11
    c21 = -(a00 * a12 - a02 * a10)
    c22 = a00 * a11 - a01 * a10
    det = a00 * c00 + a01 * c01 + a02 * c02
    if abs(det) < 1e-12:
        return (1, 0, 0, 0, 1, 0, 0, 0, 1), 1.0
    inv = 1.0 / det
    # Inverse transpose of upper 3x3
    return (
        c00 * inv, c01 * inv, c02 * inv,
        c10 * inv, c11 * inv, c12 * inv,
        c20 * inv, c21 * inv, c22 * inv,
    ), det


def xform_nrm(nm, n):
    x, y, z = n
    nx = nm[0] * x + nm[3] * y + nm[6] * z
    ny = nm[1] * x + nm[4] * y + nm[7] * z
    nz = nm[2] * x + nm[5] * y + nm[8] * z
    ln = math.sqrt(nx * nx + ny * ny + nz * nz)
    if ln < 1e-8:
        return (0.0, 1.0, 0.0)
    return (nx / ln, ny / ln, nz / ln)


def vec_norm(v):
    ln = math.sqrt(v[0] * v[0] + v[1] * v[1] + v[2] * v[2])
    if ln < 1e-8:
        return (0.0, 0.0, 1.0)
    return (v[0] / ln, v[1] / ln, v[2] / ln)


def vec_cross(a, b):
    return (a[1] * b[2] - a[2] * b[1],
            a[2] * b[0] - a[0] * b[2],
            a[0] * b[1] - a[1] * b[0])


def vec_dot(a, b):
    return a[0] * b[0] + a[1] * b[1] + a[2] * b[2]


def rot_from_to_vec(v_from, v_to):
    a = vec_norm(v_from)
    b = vec_norm(v_to)
    dot = max(-1.0, min(1.0, vec_dot(a, b)))
    if dot > 0.99999:
        return mat4_id()
    if dot < -0.99999:
        axis = vec_cross(a, (1.0, 0.0, 0.0))
        if math.sqrt(vec_dot(axis, axis)) < 1e-4:
            axis = vec_cross(a, (0.0, 1.0, 0.0))
        axis = vec_norm(axis)
        return trs_to_mat4((0, 0, 0), (axis[0], axis[1], axis[2], 0.0), (1, 1, 1))
    axis = vec_cross(a, b)
    s = math.sqrt((1.0 + dot) * 2.0)
    invs = 1.0 / s
    q = (axis[0] * invs, axis[1] * invs, axis[2] * invs, s * 0.5)
    ql = math.sqrt(sum(c * c for c in q))
    q = tuple(c / ql for c in q)
    return trs_to_mat4((0, 0, 0), q, (1, 1, 1))


# ==============================================================================
# GLB Binary Accessor & Texture Sampling
# ==============================================================================
def read_glb(path):
    with open(path, "rb") as f:
        magic, ver, total_len = struct.unpack("<4sII", f.read(12))
        if magic != b"glTF":
            raise ValueError(f"Not a GLB file: {path}")
        c0_len, _ = struct.unpack("<I4s", f.read(8))
        gltf = json.loads(f.read(c0_len).decode("utf-8"))
        hdr = f.read(8)
        bin_data = b""
        if len(hdr) == 8:
            c1_len, _ = struct.unpack("<I4s", hdr)
            bin_data = f.read(c1_len)
    return gltf, bin_data


def read_accessor(gltf, bin_data, acc_idx):
    acc = gltf["accessors"][acc_idx]
    bv_idx = acc.get("bufferView")
    cnt = acc["count"]
    n_comp = TYPE_CNT[acc["type"]]
    fmt_char, comp_sz, is_signed, norm_div = COMP_INFO[acc["componentType"]]
    normalized = acc.get("normalized", False)

    if bv_idx is None:
        val = (0.0,) * n_comp if n_comp > 1 else 0.0
        return [val] * cnt

    bv = gltf["bufferViews"][bv_idx]
    base_off = bv.get("byteOffset", 0) + acc.get("byteOffset", 0)
    elem_sz = comp_sz * n_comp
    stride = bv.get("byteStride", elem_sz)
    packer = struct.Struct("<" + fmt_char * n_comp)

    out = []
    for i in range(cnt):
        off = base_off + i * stride
        vals = packer.unpack_from(bin_data, off)
        if normalized and fmt_char != "f":
            vals = tuple(max(-1.0, v / norm_div) for v in vals)
        out.append(vals[0] if n_comp == 1 else vals)
    return out


def classify_materials(gltf, bin_data):
    mats = gltf.get("materials", [])
    imgs = gltf.get("images", [])
    texs = gltf.get("textures", [])
    bvs = gltf.get("bufferViews", [])

    # Cache average RGB of images if referenced by baseColorTexture
    img_avg_cache = {}

    def get_tex_avg_rgb(tex_idx):
        if tex_idx is None or tex_idx >= len(texs):
            return None
        src = texs[tex_idx].get("source")
        if src is None or src >= len(imgs):
            return None
        if src in img_avg_cache:
            return img_avg_cache[src]
        im = imgs[src]
        if "bufferView" not in im:
            img_avg_cache[src] = None
            return None
        bv = bvs[im["bufferView"]]
        off = bv.get("byteOffset", 0)
        raw = bin_data[off:off + bv["byteLength"]]
        try:
            pil_im = Image.open(io.BytesIO(raw)).convert("RGB").resize((16, 16))
            px = list(pil_im.getdata())
            r = sum(p[0] for p in px) / (len(px) * 255.0)
            g = sum(p[1] for p in px) / (len(px) * 255.0)
            b = sum(p[2] for p in px) / (len(px) * 255.0)
            img_avg_cache[src] = (r, g, b)
        except Exception:
            img_avg_cache[src] = None
        return img_avg_cache[src]

    buckets = []
    for m in mats:
        nm = (m.get("name") or "").lower()
        pbr = m.get("pbrMetallicRoughness", {})
        em = m.get("emissiveFactor", [0.0, 0.0, 0.0])
        has_em = any(v > 0.02 for v in em) or (m.get("emissiveTexture") is not None)
        met = pbr.get("metallicFactor", 1.0)
        rgh = pbr.get("roughnessFactor", 1.0)
        bc = pbr.get("baseColorFactor")
        bt = pbr.get("baseColorTexture")
        rgb = tuple(bc[:3]) if bc else (get_tex_avg_rgb(bt["index"]) if bt else (0.5, 0.5, 0.5))
        if rgb is None:
            rgb = (0.5, 0.5, 0.5)
        luma = 0.299 * rgb[0] + 0.587 * rgb[1] + 0.114 * rgb[2]
        sat = max(rgb) - min(rgb)

        if has_em or any(k in nm for k in ("visor", "optic", "eye", "indicator_lens")):
            buckets.append("Emissive")
        elif any(k in nm for k in ("chrome", "piston", "bolt", "rivet", "hex", "brass", "bushing", "chain", "towhook", "chisel", "hazard", "tankcap", "heat_stained", "heavysteelhead")):
            buckets.append("Trim")
        elif ("hydraulic" in nm and "sleeve" not in nm and "barrel" not in nm):
            buckets.append("Trim")
        elif any(k in nm for k in ("socket", "joint", "frame", "recess", "seam", "sleeve", "barrel", "endoskeleton", "rollcage", "darksteel", "dark_steel", "charcoal", "darkgrey", "warmgunmetal", "gunmetal")):
            buckets.append("Gunmetal")
        elif met >= 0.85 and rgh <= 0.38 and luma > 0.25:
            buckets.append("Trim")
        elif bc is not None and not bt and luma < 0.14 and sat < 0.08:
            buckets.append("Gunmetal")
        elif bc is not None and not bt and met >= 0.70 and sat > 0.15 and rgb[0] > rgb[2]:
            # Brass / bronze / bright copper hardware
            buckets.append("Trim")
        elif sat < 0.07 and luma < 0.22:
            buckets.append("Gunmetal")
        else:
            buckets.append("Armor")
    return buckets


# ==============================================================================
# Segmentation Helpers
# ==============================================================================
def split_arm_part(arm_segs, side_char, cy, arm_sh_y, arm_el_y):
    target = "larm" if side_char == "L" else "rarm"
    # Any descendant segment at/below elbow/forearm/fist belongs to forearm weapon slot
    forearm_kws = ("elbow", "forearm", "fist", "glove", "wrist", "bracer", "gauntlet", "hook", "knuckle", "palm", "finger", "reinforcedshield")
    for seg in arm_segs:
        if any(k in seg for k in forearm_kws):
            return target
        if "drum" in seg and "shoulder" not in seg:
            return target

    if side_char != "L":
        return None

    for seg in arm_segs:
        if any(k in seg for k in ("pauldron", "shouldercap", "shoulderdrum", "socketcup", "socket_cup")):
            return "shoulder"
    for seg in arm_segs:
        if any(k in seg for k in ("bicep", "tricep", "upperarm", "upper_arm", "upperassembly", "upper_assembly")):
            return "upperarm"

    # Unnamed nodes inside arm (or pistons directly under shoulder): split smoothly by height
    mid_y = arm_el_y + (arm_sh_y - arm_el_y) * 0.56
    return "shoulder" if cy >= mid_y else "upperarm"


def classify_primitive_slot(path_names, prim_center, model_stats):
    cx, cy, _cz = prim_center
    segs = [p.lower() for p in path_names]
    leaf = segs[-1]

    if any("hitproxy" in s for s in segs):
        return None

    # 1. Explicit Leg modules (Left leg -> legs, Right leg -> mirrored in Unity)
    for s in segs:
        if any(k in s for k in ("leftleg", "left_leg", "leg_left", "leg_l", "hip_pivot_l", "rig_left_hip_pivot", "lefthip_pivot")):
            return "legs"
        if any(k in s for k in ("rightleg", "right_leg", "leg_right", "leg_r", "hip_pivot_r", "rig_right_hip_pivot", "righthip_pivot")):
            return None
    if any("legs" in s for s in segs) and not any(k in s for s in segs for k in ("pelvis", "hip_trunnion", "hip_socket", "hip_axle", "waist")):
        return "legs" if cx >= 0.0 else None

    # 2. Explicit Arm modules — locate the arm module root index so parent "Shoulder_Pivot_L" never masks "Elbow_Pivot_L"
    left_arm_kws = ("leftarm", "left_arm", "arm_left", "module_left_arm", "shoulder_pivot_l", "shoulder_l_pivot", "leftshoulder_pivot", "arm_l_shoulderpivot", "left_arm_module")
    right_arm_kws = ("rightarm", "right_arm", "arm_right", "module_right_arm", "shoulder_pivot_r", "shoulder_r_pivot", "rightshoulder_pivot", "arm_r_shoulderpivot", "right_arm_module")
    for idx, s in enumerate(segs):
        if any(k in s for k in left_arm_kws):
            return split_arm_part(segs[idx:], "L", cy, model_stats["l_sh_y"], model_stats["l_el_y"])
        if any(k in s for k in right_arm_kws):
            return split_arm_part(segs[idx:], "R", cy, model_stats["r_sh_y"], model_stats["r_el_y"])

    # 3. Head module
    if any("head" in s for s in segs):
        if not leaf.startswith("torso_") and leaf not in ("neck_collar", "neckjointsocketrim", "neck_baseflange"):
            return "head"

    # 4. Core / Dorsal Back Pack (check before pelvis/torso)
    core_kws = (
        "dorsal", "exhaust", "compressor", "reactor", "powerpack",
        "back_fin", "backfin", "back_heatsink", "heatsink", "back_carapace",
        "back_spineplate", "coolanttank", "tankcap", "tankband", "muffler"
    )
    if any(any(k in s for k in core_kws) for s in segs[1:]):
        return "core"

    # 5. Pelvis (skip the scene-graph root container like Pelvis_Root / Rig_Pelvis_Pivot / Mech_PelvisAnchor so children of Torso are not captured!)
    pelvis_root_containers = ("pelvis_root", "rig_pelvis_pivot", "mech_pelvisanchor", "mech06_pelvis_root", "pelvis_root_rig")
    non_root_segs = [s for s in segs[1:] if s not in pelvis_root_containers]
    pelvis_kws = (
        "pelvis", "groin", "codpiece", "waistbelt", "waist_belt",
        "hip_socket", "hipsockethousing", "hip_collar", "hip_flange",
        "hip_axle", "hip_trunnion", "hip_ball", "hipsocket", "waist_gimbalbase"
    )
    if any(any(k in s for k in pelvis_kws) for s in non_root_segs):
        return "pelvis"

    # 6. Geometric fallback for unnamed Torso children (e.g. a14 Torso/n2..n50 or a02 Module_Torso/n198..n200)
    in_upper_torso = any(k in s for s in segs for k in ("uppertorso", "torso_upper", "waistpivot", "waist_gimbal", "torso_hull", "mech_torso", "uppercarapace"))
    if not in_upper_torso and cy < model_stats["pelvis_cut_y"]:
        return "pelvis"
    if _cz < model_stats["core_cut_z"] and not any("chest" in s or "sternum" in s or "front" in s for s in non_root_segs):
        return "core"
    return "torso"


# ==============================================================================
# Mesh Extraction, Transform, Canonical Normalization, and OBJ Export
# ==============================================================================
def extract_all_instances(gltf, bin_data):
    nodes = gltf.get("nodes", [])
    meshes = gltf.get("meshes", [])
    accs = gltf.get("accessors", [])
    scene = gltf.get("scenes", [{}])[gltf.get("scene", 0)]
    mat_buckets = classify_materials(gltf, bin_data)

    # Pre-decode glTF primitive geometry (mesh_idx, prim_idx) -> data dict
    prim_cache = {}
    for mi, m in enumerate(meshes):
        for pi, p in enumerate(m.get("primitives", [])):
            if p.get("mode", 4) != 4:
                continue
            attrs = p.get("attributes", {})
            if "POSITION" not in attrs:
                continue
            pos = read_accessor(gltf, bin_data, attrs["POSITION"])
            nrm = read_accessor(gltf, bin_data, attrs["NORMAL"]) if "NORMAL" in attrs else None
            uv = read_accessor(gltf, bin_data, attrs["TEXCOORD_0"]) if "TEXCOORD_0" in attrs else None
            if "indices" in p:
                idxs = read_accessor(gltf, bin_data, p["indices"])
            else:
                idxs = list(range(len(pos)))
            a_pos = accs[attrs["POSITION"]]
            mn = a_pos.get("min", [0, 0, 0])
            mx = a_pos.get("max", [0, 0, 0])
            mat_i = p.get("material", 0)
            bucket = mat_buckets[mat_i] if mat_i < len(mat_buckets) else "Armor"
            prim_cache[(mi, pi)] = {
                "pos": pos,
                "nrm": nrm,
                "uv": uv,
                "idxs": idxs,
                "mn": mn,
                "mx": mx,
                "bucket": bucket,
            }

    entries = []  # (path_names, world_mat, prim_data)

    def node_local(n):
        if "matrix" in n:
            return list(n["matrix"])
        return trs_to_mat4(n.get("translation", [0, 0, 0]),
                           n.get("rotation", [0, 0, 0, 1]),
                           n.get("scale", [1, 1, 1]))

    named_positions = []  # (path_lower, world_pos)

    def walk(idx, parent_m, path):
        n = nodes[idx]
        nm = n.get("name", f"n{idx}")
        p2 = path + [nm]
        pl = "/".join(x.lower() for x in p2)
        if "hitproxy" in nm.lower():
            return
        wm = mat4_mul(parent_m, node_local(n))
        named_positions.append((pl, (wm[12], wm[13], wm[14])))

        if "mesh" in n:
            mi = n["mesh"]
            m_obj = meshes[mi]
            inst_ext = n.get("extensions", {}).get("EXT_mesh_gpu_instancing")
            inst_mats = [wm]
            if inst_ext:
                ia = inst_ext.get("attributes", {})
                ts = read_accessor(gltf, bin_data, ia["TRANSLATION"]) if "TRANSLATION" in ia else None
                rs = read_accessor(gltf, bin_data, ia["ROTATION"]) if "ROTATION" in ia else None
                ss = read_accessor(gltf, bin_data, ia["SCALE"]) if "SCALE" in ia else None
                cnt = len(ts or rs or ss or [])
                if cnt > 0:
                    inst_mats = []
                    for k in range(cnt):
                        tk = ts[k] if ts else (0, 0, 0)
                        rk = rs[k] if rs else (0, 0, 0, 1)
                        sk = ss[k] if ss else (1, 1, 1)
                        inst_mats.append(mat4_mul(wm, trs_to_mat4(tk, rk, sk)))
            for pi in range(len(m_obj.get("primitives", []))):
                pd = prim_cache.get((mi, pi))
                if pd is None:
                    continue
                for im in inst_mats:
                    entries.append((p2, im, pd))

        for c in n.get("children", []):
            walk(c, wm, p2)

    for r in scene.get("nodes", []):
        walk(r, mat4_id(), [])

    return entries, named_positions


def detect_yaw_fix(named_positions):
    # Find LeftArm vs RightArm shoulder-level anchor to fix yawed models like 15
    l_pts = [p for pl, p in named_positions if any(k in pl for k in ("leftshoulder", "shoulder_pivot_l", "left_shoulder"))]
    r_pts = [p for pl, p in named_positions if any(k in pl for k in ("rightshoulder", "shoulder_pivot_r", "right_shoulder"))]
    if l_pts and r_pts:
        lx, _, lz = l_pts[0]
        rx, _, rz = r_pts[0]
        dx = lx - rx
        dz = lz - rz
        if abs(dx) > 0.1 and abs(dz) > 0.08:
            # We want L-R vector purely along +X (dz -> 0)
            angle = math.atan2(dz, dx)
            return angle  # rotate around Y by +angle? Wait: in rot_y_mat4, x' = x*cos + z*sin, z' = -x*sin + z*cos
    return 0.0


def pt_in_bb(pos, bb, pad=0.14):
    if bb is None:
        return False
    mn, mx, _ = bb
    return (mn[0] - pad <= pos[0] <= mx[0] + pad and
            mn[1] - pad <= pos[1] <= mx[1] + pad and
            mn[2] - pad <= pos[2] <= mx[2] + pad)


def find_pivot_in_bb(named_positions, kws, bb, side_x=0, pad=0.14, fallback=None):
    for pl, pos in named_positions:
        leaf = pl.split("/")[-1]
        if side_x > 0 and pos[0] <= 0.05:
            continue
        if side_x < 0 and pos[0] >= -0.05:
            continue
        if any(k in leaf for k in kws) and pt_in_bb(pos, bb, pad):
            return pos
    return fallback


def build_triangles_transformed(entry_list, post_mat4):
    # Returns dict bucket -> list of ((p0,p1,p2), (n0,n1,n2), (uv0,uv1,uv2))
    out = {b: [] for b in BUCKET_ORDER}
    for _, wm, pd in entry_list:
        fm = mat4_mul(post_mat4, wm)
        nm, det = normal_matrix_3x3(fm)
        flip = det < 0.0
        pos_arr = pd["pos"]
        nrm_arr = pd["nrm"]
        uv_arr = pd["uv"]
        idxs = pd["idxs"]
        bucket = pd["bucket"]

        xform_v = [xform_pt(fm, p) for p in pos_arr]
        if nrm_arr is not None:
            xform_n = [xform_nrm(nm, n) for n in nrm_arr]
        else:
            xform_n = None

        bucket_list = out[bucket]
        for k in range(0, len(idxs) - 2, 3):
            i0, i1, i2 = idxs[k], idxs[k + 1], idxs[k + 2]
            if flip:
                i1, i2 = i2, i1
            v0, v1, v2 = xform_v[i0], xform_v[i1], xform_v[i2]
            # Degenerate check
            e1 = (v1[0] - v0[0], v1[1] - v0[1], v1[2] - v0[2])
            e2 = (v2[0] - v0[0], v2[1] - v0[1], v2[2] - v0[2])
            cr = vec_cross(e1, e2)
            cr_len = math.sqrt(vec_dot(cr, cr))
            if cr_len < 1e-11:
                continue

            if xform_n is not None:
                n0, n1, n2 = xform_n[i0], xform_n[i1], xform_n[i2]
            else:
                fn = (cr[0] / cr_len, cr[1] / cr_len, cr[2] / cr_len)
                n0 = n1 = n2 = fn

            if uv_arr is not None:
                u0, u1, u2 = uv_arr[i0], uv_arr[i1], uv_arr[i2]
            else:
                # Box projection fallback
                an = (abs(n0[0]), abs(n0[1]), abs(n0[2]))
                def proj(v):
                    if an[1] >= an[0] and an[1] >= an[2]:
                        return (v[0] * 1.4 + 0.5, v[2] * 1.4 + 0.5)
                    elif an[0] >= an[2]:
                        return (v[2] * 1.4 + 0.5, v[1] * 1.4 + 0.5)
                    return (v[0] * 1.4 + 0.5, v[1] * 1.4 + 0.5)
                u0, u1, u2 = proj(v0), proj(v1), proj(v2)

            bucket_list.append(((v0, v1, v2), (n0, n1, n2), (u0, u1, u2)))
    return out


def compute_tris_bbox(bucket_dict):
    mn = [1e9, 1e9, 1e9]
    mx = [-1e9, -1e9, -1e9]
    cnt = 0
    for tris in bucket_dict.values():
        for verts, _, _ in tris:
            cnt += 1
            for vx, vy, vz in verts:
                if vx < mn[0]: mn[0] = vx
                if vx > mx[0]: mx[0] = vx
                if vy < mn[1]: mn[1] = vy
                if vy > mx[1]: mx[1] = vy
                if vz < mn[2]: mn[2] = vz
                if vz > mx[2]: mx[2] = vz
    if cnt == 0:
        return None
    return mn, mx, cnt


def apply_transform_fn(bucket_dict, fn):
    for b in BUCKET_ORDER:
        new_list = []
        for (v0, v1, v2), (n0, n1, n2), (u0, u1, u2) in bucket_dict[b]:
            new_list.append(((fn(v0), fn(v1), fn(v2)), (n0, n1, n2), (u0, u1, u2)))
        bucket_dict[b] = new_list


def apply_mat4_to_bucket_dict(bucket_dict, m):
    nm, det = normal_matrix_3x3(m)
    flip = det < 0.0
    for b in BUCKET_ORDER:
        new_list = []
        for (v0, v1, v2), (n0, n1, n2), uvs in bucket_dict[b]:
            tv = (xform_pt(m, v0), xform_pt(m, v1), xform_pt(m, v2))
            tn = (xform_nrm(nm, n0), xform_nrm(nm, n1), xform_nrm(nm, n2))
            if flip:
                tv = (tv[0], tv[2], tv[1])
                tn = (tn[0], tn[2], tn[1])
                uvs = (uvs[0], uvs[2], uvs[1])
            new_list.append((tv, tn, uvs))
        bucket_dict[b] = new_list


SLOT_TRI_BUDGETS = {
    "head": 1600,
    "torso": 2000,
    "larm": 1500,
    "rarm": 1500,
    "legs": 1600,
    "core": 1200,
    "pelvis": 1000,
    "shoulder": 900,
    "upperarm": 800,
}


def _cluster_tris_at_cell(tris, min_pt, inv_cell):
    """Quantize vertices into grid cells, collapsing degenerate triangles while averaging attributes."""
    cell_sum_v = {}
    cell_sum_n = {}
    cell_sum_u = {}
    cell_cnt = {}

    def quant(v):
        return (
            int(math.floor((v[0] - min_pt[0]) * inv_cell)),
            int(math.floor((v[1] - min_pt[1]) * inv_cell)),
            int(math.floor((v[2] - min_pt[2]) * inv_cell)),
        )

    for (v0, v1, v2), (n0, n1, n2), (u0, u1, u2) in tris:
        for v, n, u in ((v0, n0, u0), (v1, n1, u1), (v2, n2, u2)):
            q = quant(v)
            if q not in cell_cnt:
                cell_sum_v[q] = [v[0], v[1], v[2]]
                cell_sum_n[q] = [n[0], n[1], n[2]]
                cell_sum_u[q] = [u[0], u[1]]
                cell_cnt[q] = 1
            else:
                sv = cell_sum_v[q]; sv[0] += v[0]; sv[1] += v[1]; sv[2] += v[2]
                sn = cell_sum_n[q]; sn[0] += n[0]; sn[1] += n[1]; sn[2] += n[2]
                su = cell_sum_u[q]; su[0] += u[0]; su[1] += u[1]
                cell_cnt[q] += 1

    rep_v = {}
    rep_n = {}
    rep_u = {}
    for q, cnt in cell_cnt.items():
        inv = 1.0 / cnt
        sv = cell_sum_v[q]
        rep_v[q] = (sv[0] * inv, sv[1] * inv, sv[2] * inv)
        sn = cell_sum_n[q]
        nx, ny, nz = sn[0] * inv, sn[1] * inv, sn[2] * inv
        nl = math.sqrt(nx * nx + ny * ny + nz * nz)
        rep_n[q] = (nx / nl, ny / nl, nz / nl) if nl > 1e-6 else (0.0, 1.0, 0.0)
        su = cell_sum_u[q]
        rep_u[q] = (su[0] * inv, su[1] * inv)

    out = []
    seen_tris = set()
    for (v0, v1, v2), _, _ in tris:
        q0, q1, q2 = quant(v0), quant(v1), quant(v2)
        if q0 == q1 or q1 == q2 or q2 == q0:
            continue
        # Deduplicate coincident triangles with identical vertex cycle
        key = min((q0, q1, q2), (q1, q2, q0), (q2, q0, q1))
        if key in seen_tris:
            continue
        seen_tris.add(key)
        out.append(((rep_v[q0], rep_v[q1], rep_v[q2]),
                    (rep_n[q0], rep_n[q1], rep_n[q2]),
                    (rep_u[q0], rep_u[q1], rep_u[q2])))
    return out


def decimate_slot_tris(bucket_dict, max_total_tris):
    """Proportionally decimate oversized mesh parts using spatial vertex clustering while preserving all 4 submeshes."""
    total = sum(len(bucket_dict[b]) for b in BUCKET_ORDER)
    if total <= max_total_tris:
        return

    bb = compute_tris_bbox(bucket_dict)
    if bb is None:
        return
    mn, mx, _ = bb
    diag = max(0.05, math.sqrt((mx[0] - mn[0]) ** 2 + (mx[1] - mn[1]) ** 2 + (mx[2] - mn[2]) ** 2))

    # Binary search grid cell size so surviving triangles fit under max_total_tris with maximum fidelity
    lo = diag * 0.002
    hi = diag * 0.14
    best_result = None
    for _ in range(7):
        mid = (lo + hi) * 0.5
        inv_cell = 1.0 / max(1e-5, mid)
        cand = {}
        cnt = 0
        for b in BUCKET_ORDER:
            tris = bucket_dict[b]
            if not tris:
                cand[b] = []
            elif len(tris) <= 12:
                cand[b] = tris
                cnt += len(tris)
            else:
                dec = _cluster_tris_at_cell(tris, mn, inv_cell)
                cand[b] = dec if dec else tris[:min(len(tris), 4)]
                cnt += len(cand[b])
        if cnt <= max_total_tris:
            best_result = cand
            hi = mid  # try finer cell (more detail)
        else:
            lo = mid  # need coarser cell

    if best_result is None:
        inv_cell = 1.0 / max(1e-5, hi)
        best_result = {}
        for b in BUCKET_ORDER:
            tris = bucket_dict[b]
            if not tris:
                best_result[b] = []
            else:
                dec = _cluster_tris_at_cell(tris, mn, inv_cell)
                best_result[b] = dec if dec else tris[:min(len(tris), 4)]

    for b in BUCKET_ORDER:
        bucket_dict[b] = best_result[b]


def write_obj(path, name, bucket_dict):
    bb = compute_tris_bbox(bucket_dict)
    if bb is None:
        cx = cy = cz = 0.0
    else:
        mn, mx, _ = bb
        cx = (mn[0] + mx[0]) * 0.5
        cy = (mn[1] + mx[1]) * 0.5
        cz = (mn[2] + mx[2]) * 0.5

    # Guarantee every bucket has at least 1 tiny hidden interior triangle so Unity imports 4 submeshes cleanly
    for b in BUCKET_ORDER:
        if not bucket_dict[b]:
            d = 0.0025
            v0 = (cx - d, cy, cz - d)
            v1 = (cx + d, cy, cz - d)
            v2 = (cx, cy + d, cz + d)
            n = (0.0, 1.0, 0.0)
            uv = (0.5, 0.5)
            bucket_dict[b].append(((v0, v1, v2), (n, n, n), (uv, uv, uv)))

    lines = [
        f"# Iron Knuckle Seri A - {name}",
        "mtllib iron_knuckle_parts.mtl",
    ]
    v_lines = []
    vt_lines = []
    vn_lines = []
    f_lines = []
    v_map = {}
    vt_map = {}
    vn_map = {}
    v_idx = 1
    vt_idx = 1
    vn_idx = 1
    total_tris = 0

    for b in BUCKET_ORDER:
        tris = bucket_dict[b]
        f_lines.append(f"usemtl {b}")
        for (v0, v1, v2), (n0, n1, n2), (u0, u1, u2) in tris:
            face_refs = []
            for v, n, u in ((v0, n0, u0), (v1, n1, u1), (v2, n2, u2)):
                vk = (round(v[0], 5), round(v[1], 5), round(v[2], 5))
                vi = v_map.get(vk)
                if vi is None:
                    vi = v_idx
                    v_map[vk] = vi
                    v_idx += 1
                    v_lines.append(f"v {vk[0]:.5f} {vk[1]:.5f} {vk[2]:.5f}")

                uk = (round(u[0], 4), round(u[1], 4))
                uti = vt_map.get(uk)
                if uti is None:
                    uti = vt_idx
                    vt_map[uk] = uti
                    vt_idx += 1
                    vt_lines.append(f"vt {uk[0]:.4f} {uk[1]:.4f}")

                nk = (round(n[0], 4), round(n[1], 4), round(n[2], 4))
                vni = vn_map.get(nk)
                if vni is None:
                    vni = vn_idx
                    vn_map[nk] = vni
                    vn_idx += 1
                    vn_lines.append(f"vn {nk[0]:.4f} {nk[1]:.4f} {nk[2]:.4f}")

                face_refs.append(f"{vi}/{uti}/{vni}")

            f_lines.append(f"f {face_refs[0]} {face_refs[1]} {face_refs[2]}")
            total_tris += 1

    with open(path, "w", encoding="utf-8") as f:
        f.write("\n".join(lines + v_lines + vt_lines + vn_lines + f_lines) + "\n")
    return v_idx - 1, total_tris


# ==============================================================================
# Process Each Seri A GLB into 9 Canonical Modular OBJs
# ==============================================================================
def process_model(slug, filename):
    glb_path = os.path.join(SERI_A_DIR, filename)
    gltf, bin_data = read_glb(glb_path)
    entries, raw_named = extract_all_instances(gltf, bin_data)

    yaw = detect_yaw_fix(raw_named)
    yaw_m = rot_y_mat4(yaw) if abs(yaw) > 1e-4 else mat4_id()

    # Rotate raw named positions & inspect whole-robot bounds after yaw fix
    named = [(pl, xform_pt(yaw_m, pos)) for pl, pos in raw_named]

    w_min = [1e9, 1e9, 1e9]
    w_max = [-1e9, -1e9, -1e9]
    prim_centers = []
    for path_names, wm, pd in entries:
        fm = mat4_mul(yaw_m, wm)
        a, b = pd["mn"], pd["mx"]
        p_min = [1e9, 1e9, 1e9]
        p_max = [-1e9, -1e9, -1e9]
        for cx in (a[0], b[0]):
            for cy in (a[1], b[1]):
                for cz in (a[2], b[2]):
                    wx, wy, wz = xform_pt(fm, (cx, cy, cz))
                    for i, val in enumerate((wx, wy, wz)):
                        w_min[i] = min(w_min[i], val); w_max[i] = max(w_max[i], val)
                        p_min[i] = min(p_min[i], val); p_max[i] = max(p_max[i], val)
        prim_centers.append(((p_min[0] + p_max[0]) * 0.5,
                             (p_min[1] + p_max[1]) * 0.5,
                             (p_min[2] + p_max[2]) * 0.5))

    raw_h = max(0.2, w_max[1] - w_min[1])
    norm_s = 2.15 / raw_h
    mid_x = (w_min[0] + w_max[0]) * 0.5
    off_y = -w_min[1] * norm_s
    # Root normalize matrix: scale around X_mid, shift Y_min to 0
    norm_mat = [
        norm_s, 0.0, 0.0, 0.0,
        0.0, norm_s, 0.0, 0.0,
        0.0, 0.0, norm_s, 0.0,
        -mid_x * norm_s, off_y, 0.0, 1.0,
    ]
    post_mat = mat4_mul(norm_mat, yaw_m)

    # Transform named positions & primitive centers into 2.15m normalized character space
    norm_named = [(pl, xform_pt(norm_mat, pos)) for pl, pos in named]
    norm_centers = [xform_pt(norm_mat, c) for c in prim_centers]

    # Locate arm joint pivots for geometric fallbacks
    def find_arm_y(side_tag, kind_tag, default_y):
        for pl, pos in norm_named:
            leaf = pl.split("/")[-1]
            if side_tag in pl and kind_tag in leaf:
                return pos[1]
        return default_y

    l_sh_y = find_arm_y("left", "shoulder", 1.56)
    l_el_y = find_arm_y("left", "elbow", 1.24)
    r_sh_y = find_arm_y("right", "shoulder", 1.56)
    r_el_y = find_arm_y("right", "elbow", 1.24)

    # Estimate torso z & pelvis cut height in normalized space (total H = 2.15m, pelvis ~ 0.96m)
    torso_zs = [c[2] for (p, _, _), c in zip(entries, norm_centers) if "torso" in "/".join(p).lower() and not any(k in "/".join(p).lower() for k in ("head", "arm", "leg"))]
    torso_mid_z = (min(torso_zs) + max(torso_zs)) * 0.5 if torso_zs else 0.0
    model_stats = {
        "l_sh_y": l_sh_y,
        "l_el_y": l_el_y,
        "r_sh_y": r_sh_y,
        "r_el_y": r_el_y,
        "pelvis_cut_y": 1.04,
        "core_cut_z": torso_mid_z - 0.14,
    }

    slot_entries = {s: [] for s in ("pelvis", "shoulder", "upperarm", "head", "torso", "larm", "rarm", "legs", "core")}
    slot_centers = {s: [] for s in slot_entries}
    for entry, nc in zip(entries, norm_centers):
        slot = classify_primitive_slot(entry[0], nc, model_stats)
        if slot is not None:
            slot_entries[slot].append(entry)
            slot_centers[slot].append(nc)

    # Edge-case safety: if upperarm or shoulder empty, carve from whichever has triangles
    if not slot_entries["upperarm"] and len(slot_entries["shoulder"]) > 1:
        # Split shoulder into upper (shoulder) and lower (upperarm) halves
        pairs = sorted(zip(slot_entries["shoulder"], slot_centers["shoulder"]), key=lambda t: t[1][1])
        half = max(1, len(pairs) // 2)
        slot_entries["upperarm"] = [p[0] for p in pairs[:half]]
        slot_centers["upperarm"] = [p[1] for p in pairs[:half]]
        slot_entries["shoulder"] = [p[0] for p in pairs[half:]]
        slot_centers["shoulder"] = [p[1] for p in pairs[half:]]

    if not slot_entries["core"] and len(slot_entries["torso"]) > 2:
        # Take rearmost torso primitives (lowest Z) as core
        pairs = sorted(zip(slot_entries["torso"], slot_centers["torso"]), key=lambda t: t[1][2])
        take = max(1, min(6, len(pairs) // 5))
        slot_entries["core"] = [p[0] for p in pairs[:take]]
        slot_centers["core"] = [p[1] for p in pairs[:take]]
        slot_entries["torso"] = [p[0] for p in pairs[take:]]
        slot_centers["torso"] = [p[1] for p in pairs[take:]]

    if not slot_entries["pelvis"] and len(slot_entries["torso"]) > 2:
        pairs = sorted(zip(slot_entries["torso"], slot_centers["torso"]), key=lambda t: t[1][1])
        take = max(1, min(6, len(pairs) // 5))
        slot_entries["pelvis"] = [p[0] for p in pairs[:take]]
        slot_centers["pelvis"] = [p[1] for p in pairs[:take]]
        slot_entries["torso"] = [p[0] for p in pairs[take:]]
        slot_centers["torso"] = [p[1] for p in pairs[take:]]

    # Transform triangles for every slot into 2.15m normalized space
    slot_tris = {s: build_triangles_transformed(slot_entries[s], post_mat) for s in slot_entries}
    slot_bb = {s: compute_tris_bbox(slot_tris[s]) for s in slot_tris}

    # --- CANONICAL SOCKET RE-ROOTING ---
    def slot_pts(tris):
        return [v for b in BUCKET_ORDER for verts, _, _ in tris[b] for v in verts]

    def band_centroid_z(pts, frac_lo, frac_hi):
        zs = sorted(v[2] for v in pts)
        z0 = zs[0]
        span = max(1e-4, zs[-1] - z0)
        sub = [v for v in pts if z0 + span * frac_lo <= v[2] <= z0 + span * frac_hi]
        if not sub:
            sub = pts
        return (sum(v[0] for v in sub) / len(sub), sum(v[1] for v in sub) / len(sub), sum(v[2] for v in sub) / len(sub))

    def band_centroid_y(pts, frac_lo, frac_hi):
        ys = sorted(v[1] for v in pts)
        y0 = ys[0]
        span = max(1e-4, ys[-1] - y0)
        sub = [v for v in pts if y0 + span * frac_lo <= v[1] <= y0 + span * frac_hi]
        if not sub:
            sub = pts
        return (sum(v[0] for v in sub) / len(sub), sum(v[1] for v in sub) / len(sub), sum(v[2] for v in sub) / len(sub))

    # 1. LEGS (Hip pivot near top of thigh at (0, 0, 0), boot sole EXACT at Y = -0.94 -> world Y = 0.00)
    leg_bb = slot_bb["legs"]
    if leg_bb:
        l_mn, l_mx, _ = leg_bb
        l_pts = slot_pts(slot_tris["legs"])
        top_leg = band_centroid_y(l_pts, 0.85, 1.0)
        hx = top_leg[0]
        hy = l_mx[1] - 0.05
        hz = top_leg[2]
        leg_h = max(0.45, hy - l_mn[1])
        ly_scale = 0.94 / leg_h
        apply_transform_fn(slot_tris["legs"], lambda p: ((p[0] - hx) * ly_scale, (p[1] - hy) * ly_scale, (p[2] - hz) * ly_scale))

    # 2. PELVIS (Centered at (0, 0, 0) on PelvisPivot = (0, 0.96, 0))
    pel_bb = slot_bb["pelvis"]
    if pel_bb:
        p_mn, p_mx, _ = pel_bb
        px = (p_mn[0] + p_mx[0]) * 0.5
        py = (p_mn[1] + p_mx[1]) * 0.5
        pz = (p_mn[2] + p_mx[2]) * 0.5
        pw = max(0.15, p_mx[0] - p_mn[0])
        ph = max(0.10, p_mx[1] - p_mn[1])
        sx = min(1.0, 0.54 / pw)
        sy = min(1.0, 0.28 / ph)
        apply_transform_fn(slot_tris["pelvis"], lambda p: ((p[0] - px) * sx, (p[1] - py) * sy, (p[2] - pz) * sx))

    # 3. TORSO (Waist base at (0, 0, 0) on TorsoPivot = (0, 1.08, 0), top/neck collar at Y = +0.68)
    tor_bb = slot_bb["torso"]
    if tor_bb:
        t_mn, t_mx, _ = tor_bb
        tx = (t_mn[0] + t_mx[0]) * 0.5
        ty0 = t_mn[1]
        tz = (t_mn[2] + t_mx[2]) * 0.5
        th = max(0.25, t_mx[1] - t_mn[1])
        tw = max(0.25, t_mx[0] - t_mn[0])
        sy = 0.68 / th
        sx = min(1.08, 0.84 / tw) if tw > 0.84 else max(0.92, 0.64 / tw)
        sz = sx
        apply_transform_fn(slot_tris["torso"], lambda p: ((p[0] - tx) * sx, (p[1] - ty0) * sy, (p[2] - tz) * sz))

    # 4. HEAD (Seated on HeadPivot at (0, -0.02, 0), height in [0.30, 0.42])
    hd_bb = slot_bb["head"]
    if hd_bb:
        h_mn, h_mx, _ = hd_bb
        hx = (h_mn[0] + h_mx[0]) * 0.5
        hy0 = h_mn[1]
        hz = (h_mn[2] + h_mx[2]) * 0.5
        hh = max(0.15, h_mx[1] - h_mn[1])
        hs = max(0.30, min(0.42, hh)) / hh
        apply_transform_fn(slot_tris["head"], lambda p: ((p[0] - hx) * hs, (p[1] - hy0) * hs - 0.02, (p[2] - hz) * hs))

    # 5. CORE / BACK PACK (Front mount seated at (0, 0, +0.02) extending into -Z)
    cor_bb = slot_bb["core"]
    if cor_bb:
        c_mn, c_mx, _ = cor_bb
        cx = (c_mn[0] + c_mx[0]) * 0.5
        cy = (c_mn[1] + c_mx[1]) * 0.5
        cz1 = c_mx[2]
        cw = max(0.12, c_mx[0] - c_mn[0])
        ch = max(0.12, c_mx[1] - c_mn[1])
        cd = max(0.10, c_mx[2] - c_mn[2])
        cs = min(1.0, 0.66 / cw, 0.68 / ch, 0.46 / cd)
        apply_transform_fn(slot_tris["core"], lambda p: ((p[0] - cx) * cs, (p[1] - cy) * cs, (p[2] - cz1) * cs + 0.02))

    # 6. LEFT SHOULDER & LEFT UPPERARM (Centered at Shoulder Pivot (0, 0, 0); UpperArm spans (0,0,0) -> (0,-0.34,0))
    sh_bb = slot_bb["shoulder"]
    ua_bb = slot_bb["upperarm"]
    la_bb = slot_bb["larm"]
    ra_bb = slot_bb["rarm"]

    if sh_bb:
        s_mn, s_mx, _ = sh_bb
        sx0 = (s_mn[0] + s_mx[0]) * 0.5
        sy0 = (s_mn[1] + s_mx[1]) * 0.5
        sz0 = (s_mn[2] + s_mx[2]) * 0.5
        sw = max(0.10, s_mx[0] - s_mn[0])
        sh_scale = min(1.0, 0.34 / sw)
        apply_transform_fn(slot_tris["shoulder"], lambda p: ((p[0] - sx0) * sh_scale, (p[1] - sy0) * sh_scale, (p[2] - sz0) * sh_scale))

    if ua_bb:
        u_pts = slot_pts(slot_tris["upperarm"])
        u_top = band_centroid_y(u_pts, 0.78, 1.0)
        u_bot = band_centroid_y(u_pts, 0.0, 0.22)
        u_mn, u_mx, _ = ua_bb
        ux0, uy0, uz0 = u_top
        apply_transform_fn(slot_tris["upperarm"], lambda p: (p[0] - ux0, p[1] - uy0, p[2] - uz0))
        ua_vec = (u_bot[0] - ux0, u_bot[1] - uy0, u_bot[2] - uz0)
        ua_len = max(0.14, math.sqrt(vec_dot(ua_vec, ua_vec)))
        rot_m = rot_from_to_vec(ua_vec, (0.0, -1.0, 0.0)) if math.sqrt(vec_dot(ua_vec, ua_vec)) >= 0.08 else mat4_id()
        us = min(1.6, 0.34 / ua_len)
        sc_m = trs_to_mat4((0, 0, 0), (0, 0, 0, 1), (us, us, us))
        apply_mat4_to_bucket_dict(slot_tris["upperarm"], mat4_mul(sc_m, rot_m))

    # 7. LEFT & RIGHT FOREARMS (Elbow pivot at (0, 0, 0), strictly aiming rear-elbow -> front-fist along +Z)
    def normalize_forearm(slot_key, elbow_kws, side_x):
        fbb = compute_tris_bbox(slot_tris[slot_key])
        if not fbb:
            return
        pts = slot_pts(slot_tris[slot_key])
        f_mn, f_mx, _ = fbb
        f_z_span = max(0.05, f_mx[2] - f_mn[2])
        rear_fallback = band_centroid_z(pts, 0.0, 0.22)
        rear_pt = find_pivot_in_bb(norm_named, elbow_kws, fbb, side_x=side_x, pad=0.10, fallback=rear_fallback)
        # Ensure selected elbow pivot actually sits in the rear half of the forearm, never the wrist!
        if rear_pt[2] > f_mn[2] + f_z_span * 0.45:
            rear_pt = rear_fallback
        front_pt = band_centroid_z(pts, 0.82, 1.0)

        ex, ey, ez = rear_pt
        apply_transform_fn(slot_tris[slot_key], lambda p: (p[0] - ex, p[1] - ey, p[2] - ez))
        fwd_vec = (front_pt[0] - ex, front_pt[1] - ey, front_pt[2] - ez)
        f_len = math.sqrt(vec_dot(fwd_vec, fwd_vec))
        if f_len < 0.12 or fwd_vec[2] <= 0.05:
            fwd_vec = (0.0, 0.0, max(0.40, f_z_span))
            f_len = fwd_vec[2]
        rot_m = rot_from_to_vec(fwd_vec, (0.0, 0.0, 1.0))
        target_len = 0.50
        fs = target_len / f_len
        sc_m = trs_to_mat4((0, 0, 0), (0, 0, 0, 1), (fs, fs, fs))
        apply_mat4_to_bucket_dict(slot_tris[slot_key], mat4_mul(sc_m, rot_m))

    normalize_forearm("larm", ("elbow_joint_l", "left_elbow", "elbow_pivot_l", "l_elbow", "elbow_l", "elbow_left", "arm_l_elbowpivot", "leftelbow"), +1)
    normalize_forearm("rarm", ("elbow_joint_r", "right_elbow", "elbow_pivot_r", "r_elbow", "elbow_r", "elbow_right", "arm_r_elbowpivot", "rightelbow"), -1)

    # Export all 9 OBJs
    file_map = {
        "pelvis":   f"skel_{slug}_pelvis.obj",
        "shoulder": f"skel_{slug}_shoulder.obj",
        "upperarm": f"skel_{slug}_upperarm.obj",
        "head":     f"head_{slug}.obj",
        "torso":    f"torso_{slug}.obj",
        "larm":     f"larm_{slug}.obj",
        "rarm":     f"rarm_{slug}.obj",
        "legs":     f"legs_{slug}.obj",
        "core":     f"core_{slug}.obj",
    }
    stats = {}
    for skey, fname in file_map.items():
        decimate_slot_tris(slot_tris[skey], SLOT_TRI_BUDGETS.get(skey, 1500))
        out_p = os.path.join(PARTS_DIR, fname)
        v_cnt, t_cnt = write_obj(out_p, f"{skey}_{slug}", slot_tris[skey])
        stats[skey] = (v_cnt, t_cnt)
    return stats


# ==============================================================================
# QA Visual Contact Sheet Renderer (Assembled Stock + Cross-Model Franken-Bots)
# ==============================================================================
MAT_PALETTE = {
    "Armor":    (184, 104, 48),
    "Gunmetal": (58, 60, 64),
    "Emissive": (255, 130, 26),
    "Trim":     (206, 178, 128),
}


def load_obj_tris_transformed(path, offset=(0, 0, 0), scale=(1, 1, 1), rot_x_deg=0.0, rot_y_deg=0.0):
    verts = []
    tris = []
    cur_mat = "Armor"
    ox, oy, oz = offset
    sx, sy, sz = scale
    flip = (sx * sy * sz) < 0.0
    cx, sxr = math.cos(math.radians(rot_x_deg)), math.sin(math.radians(rot_x_deg))
    cy, syr = math.cos(math.radians(rot_y_deg)), math.sin(math.radians(rot_y_deg))

    with open(path, "r", encoding="utf-8") as f:
        for line in f:
            if line.startswith("v "):
                parts = line.split()
                vx, vy, vz = float(parts[1]) * sx, float(parts[2]) * sy, float(parts[3]) * sz
                # Pitch X then Yaw Y (approx local pivot pose)
                y1 = vy * cx - vz * sxr
                z1 = vy * sxr + vz * cx
                x2 = vx * cy + z1 * syr
                z2 = -vx * syr + z1 * cy
                verts.append((x2 + ox, y1 + oy, z2 + oz))
            elif line.startswith("usemtl "):
                cur_mat = line.split()[1].strip()
            elif line.startswith("f "):
                parts = line.split()[1:]
                idx = [int(p.split("/")[0]) - 1 for p in parts]
                a, b, c = idx[0], idx[1], idx[2]
                if flip:
                    b, c = c, b
                va, vb, vc = verts[a], verts[b], verts[c]
                if (max(abs(va[0] - vb[0]), abs(va[1] - vb[1]), abs(va[2] - vb[2])) < 0.004 and
                    max(abs(va[0] - vc[0]), abs(va[1] - vc[1]), abs(va[2] - vc[2])) < 0.004):
                    continue
                tris.append((va, vb, vc, cur_mat))
    return tris


def assemble_bot_tris(skel, head, torso, larm, rarm, legs, core):
    # Matches canonical RobotBuilder hierarchy:
    # Pelvis (0, 0.96, 0), Legs (+/-0.24, 0.94, 0), Torso (0, 1.08, 0),
    # Head (0, 1.76, 0.02), Core (0, 1.52, -0.22), Sh (+/-0.44, 1.60, 0), Elbows (+/-0.44, 1.26, 0)
    t = []
    t += load_obj_tris_transformed(os.path.join(PARTS_DIR, f"skel_{skel}_pelvis.obj"), (0, 0.96, 0))
    t += load_obj_tris_transformed(os.path.join(PARTS_DIR, f"legs_{legs}.obj"), (0.24, 0.94, 0))
    t += load_obj_tris_transformed(os.path.join(PARTS_DIR, f"legs_{legs}.obj"), (-0.24, 0.94, 0), scale=(-1, 1, 1))
    t += load_obj_tris_transformed(os.path.join(PARTS_DIR, f"torso_{torso}.obj"), (0, 1.08, 0))
    t += load_obj_tris_transformed(os.path.join(PARTS_DIR, f"head_{head}.obj"), (0, 1.76, 0.02))
    t += load_obj_tris_transformed(os.path.join(PARTS_DIR, f"core_{core}.obj"), (0, 1.52, -0.22))
    t += load_obj_tris_transformed(os.path.join(PARTS_DIR, f"skel_{skel}_shoulder.obj"), (0.44, 1.60, 0))
    t += load_obj_tris_transformed(os.path.join(PARTS_DIR, f"skel_{skel}_shoulder.obj"), (-0.44, 1.60, 0), scale=(-1, 1, 1))
    t += load_obj_tris_transformed(os.path.join(PARTS_DIR, f"skel_{skel}_upperarm.obj"), (0.44, 1.60, 0))
    t += load_obj_tris_transformed(os.path.join(PARTS_DIR, f"skel_{skel}_upperarm.obj"), (-0.44, 1.60, 0), scale=(-1, 1, 1))
    t += load_obj_tris_transformed(os.path.join(PARTS_DIR, f"larm_{larm}.obj"), (0.44, 1.26, 0))
    t += load_obj_tris_transformed(os.path.join(PARTS_DIR, f"rarm_{rarm}.obj"), (-0.44, 1.26, 0))
    return t


def render_tile(tris, label, size=320, yaw_deg=152.0, pitch_deg=-10.0):
    img = Image.new("RGBA", (size, size), (22, 18, 15, 255))
    cyaw, syaw = math.cos(math.radians(yaw_deg)), math.sin(math.radians(yaw_deg))
    cpit, spit = math.cos(math.radians(pitch_deg)), math.sin(math.radians(pitch_deg))

    def xform(vx, vy, vz):
        x1 = vx * cyaw + vz * syaw
        z1 = -vx * syaw + vz * cyaw
        y2 = vy * cpit - z1 * spit
        z2 = vy * spit + z1 * cpit
        return x1, y2, z2

    rot_tris = []
    min_x = min_y = 1e9
    max_x = max_y = -1e9
    for va, vb, vc, mat in tris:
        p0, p1, p2 = xform(*va), xform(*vb), xform(*vc)
        ux, uy, uz = p1[0] - p0[0], p1[1] - p0[1], p1[2] - p0[2]
        wx, wy, wz = p2[0] - p0[0], p2[1] - p0[1], p2[2] - p0[2]
        nx, ny, nz = uy * wz - uz * wy, uz * wx - ux * wz, ux * wy - uy * wx
        ln = math.sqrt(nx * nx + ny * ny + nz * nz)
        if ln < 1e-8 or nz >= 0.0:
            continue
        nx /= ln; ny /= ln; nz /= ln
        for px, py, _ in (p0, p1, p2):
            min_x = min(min_x, px); max_x = max(max_x, px)
            min_y = min(min_y, py); max_y = max(max_y, py)
        rot_tris.append((p0, p1, p2, nx, ny, nz, mat))

    if rot_tris:
        scale = min((size * 0.80) / max(0.1, max_x - min_x), (size * 0.78) / max(0.1, max_y - min_y))
        mid_x = (min_x + max_x) * 0.5
        mid_y = (min_y + max_y) * 0.5
        off_x = size * 0.5
        off_y = size * 0.47
        lx, ly, lz = -0.45, 0.72, -0.53
        ll = math.sqrt(lx * lx + ly * ly + lz * lz)
        lx, ly, lz = lx / ll, ly / ll, lz / ll

        zbuf = [1e9] * (size * size)
        pxs = img.load()
        for p0, p1, p2, nx, ny, nz, mat in rot_tris:
            x0, y0, z0 = off_x + (p0[0] - mid_x) * scale, off_y - (p0[1] - mid_y) * scale, p0[2]
            x1, y1, z1 = off_x + (p1[0] - mid_x) * scale, off_y - (p1[1] - mid_y) * scale, p1[2]
            x2, y2, z2 = off_x + (p2[0] - mid_x) * scale, off_y - (p2[1] - mid_y) * scale, p2[2]
            area = (x1 - x0) * (y2 - y0) - (y1 - y0) * (x2 - x0)
            if abs(area) < 0.05:
                continue
            inv_area = 1.0 / area
            bx0, bx1 = max(0, int(min(x0, x1, x2))), min(size - 1, int(max(x0, x1, x2)) + 1)
            by0, by1 = max(0, int(min(y0, y1, y2))), min(size - 1, int(max(y0, y1, y2)) + 1)
            base_rgb = MAT_PALETTE.get(mat, (160, 160, 160))
            if mat == "Emissive":
                col = (base_rgb[0], base_rgb[1], base_rgb[2], 255)
            else:
                ndotl = (nx * lx + ny * ly + nz * lz) * 0.5 + 0.5
                band = 0.45 + 0.65 * ndotl
                col = (min(255, int(base_rgb[0] * band)), min(255, int(base_rgb[1] * band)), min(255, int(base_rgb[2] * band)), 255)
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
                            pxs[px, py] = col

    d = ImageDraw.Draw(img)
    d.rectangle([0, size - 26, size, size], fill=(10, 8, 6, 220))
    d.text((8, size - 20), label, fill=(245, 195, 110, 255))
    return img


def main():
    t0 = time.time()
    print(f"Extracting 15 Seri A GLBs from: {SERI_A_DIR}")
    print(f"Output directory: {PARTS_DIR}\n")

    all_ok = True
    for slug, filename in MODELS:
        st = process_model(slug, filename)
        summary = " | ".join(f"{k}:{st[k][1]}" for k in ("pelvis", "shoulder", "upperarm", "head", "torso", "larm", "rarm", "legs", "core"))
        min_t = min(v[1] for v in st.values())
        max_v = max(v[0] for v in st.values())
        ok = (min_t > 4 and max_v < 60000)
        if not ok:
            all_ok = False
        print(f"[{'OK' if ok else 'FAIL'}] {slug} ({filename[:24]:24s}) -> {summary}")

    # Generate visual QA contact sheet: 6 stock mechs + 2 cross-model Franken-bots (4x2 grid)
    cases = [
        ("STOCK a01 Wasteland", assemble_bot_tris("a01", "a01", "a01", "a01", "a01", "a01", "a01")),
        ("STOCK a06 Hook",      assemble_bot_tris("a06", "a06", "a06", "a06", "a06", "a06", "a06")),
        ("STOCK a09 Compressor",assemble_bot_tris("a09", "a09", "a09", "a09", "a09", "a09", "a09")),
        ("STOCK a12 OilDrum",   assemble_bot_tris("a12", "a12", "a12", "a12", "a12", "a12", "a12")),
        ("STOCK a14 JackFist",  assemble_bot_tris("a14", "a14", "a14", "a14", "a14", "a14", "a14")),
        ("STOCK a15 StormEye",  assemble_bot_tris("a15", "a15", "a15", "a15", "a15", "a15", "a15")),
        ("MIX1 sk1+h13+t12+a6+14", assemble_bot_tris("a01", "a13", "a12", "a06", "a14", "a11", "a09")),
        ("MIX2 sk7+h10+t02+a1+6",  assemble_bot_tris("a07", "a10", "a02", "a01", "a06", "a04", "a02")),
    ]
    sheet = Image.new("RGBA", (320 * 4, 320 * 2), (14, 12, 10, 255))
    for idx, (lbl, tris) in enumerate(cases):
        tile = render_tile(tris, lbl, size=320, yaw_deg=148.0, pitch_deg=-10.0)
        sheet.paste(tile, ((idx % 4) * 320, (idx // 4) * 320))
    sheet.save(QA_SHEET_PATH)
    print(f"\nExported 135 modular OBJs (15x9) + QA sheet in {time.time() - t0:.2f}s | ALL_OK={all_ok}")
    print(f"QA Sheet: {QA_SHEET_PATH}")


if __name__ == "__main__":
    main()
