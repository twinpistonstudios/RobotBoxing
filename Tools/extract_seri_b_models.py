import json
import math
import os
import sys
import time
from PIL import Image, ImageDraw

sys.path.insert(0, os.path.dirname(__file__))
import extract_seri_a_models as ex_a

ROOT = ex_a.ROOT
SERI_B_DIR = r"c:\Users\lenovo\OneDrive\Masaüstü\Modeller\Robot_Models\Seri_B"
PARTS_DIR = ex_a.PARTS_DIR
SERI_B_TEX_DIR = os.path.join(ROOT, "Assets", "Art", "Textures", "SeriB")
MANIFEST_PATH = os.path.join(PARTS_DIR, "seri_b_materials.json")
QA_SHEET_PATH = r"C:\Users\lenovo\.gemini\antigravity\brain\8fee525d-9a8c-4376-98ac-06fe61887037\scratch\seri_b_qa_sheet.png"

os.makedirs(PARTS_DIR, exist_ok=True)
os.makedirs(SERI_B_TEX_DIR, exist_ok=True)
os.makedirs(os.path.dirname(QA_SHEET_PATH), exist_ok=True)

BUCKET_ORDER = ex_a.BUCKET_ORDER

FULL_MODELS_B = [
    ("b16", "16_Cakal_Cevikligi_Mech.glb"),
    ("b18", "18_Akrep_Kuyruklu.glb"),
    ("b19", "19_Mech_KavisliPlakali.glb"),
    ("b20", "20-cift-vizorlu-izci-mech.glb"),
    ("b21", "21_Rallici_Farli_Modular.glb"),
    ("b22", "22_Bicak_Kenarli_Kol_Unity.glb"),
    ("b23", "23_Antenli_Haberlesmeci_UnityMech.glb"),
    ("b24", "24_Col_Tilkisi_Unity.glb"),
    ("b25", "25_TurboBorulu.glb"),
    ("b26", "26_Kirbac_Kablolu.glb"),
    ("b27", "27_V_Kanatli_Suratci_Unity.glb"),
    ("b28", "28_Cift_Lensli_Gozcu_Unity.glb"),
    ("b29", "29_IncePlakaliAkrobat_UnityModular.glb"),
    ("b30", "30_Kum_Kayici_Bacakli.glb"),
]

# Kinetic sub-parts discovered across Seri B GLBs (+ b17 Black Market blade)
KINETIC_SPECS_B = {
    ("b16", "head"): [
        ("ear_fin_r", ["EarFin_Right"], "bottom_center", "HingeFlutter", (0.0, 0.0, 1.0), 4.2, 7.0, 18.0, 0.0, "Always", False),
        ("ear_fin_l", ["EarFin_Left"], "bottom_center", "HingeFlutter", (0.0, 0.0, -1.0), 4.2, 7.0, 18.0, 1.4, "Always", False),
    ],
    ("b17", "rarm"): [
        ("gauntlet_blade", ["RightArm_GauntletBlade"], "center", "PistonPump", (0.0, 0.0, 1.0), 3.2, 0.010, 0.145, 0.0, "RightPunch", True),
    ],
    ("b18", "core"): [
        ("scorpion_tail", ["Tail_Fin"], "bottom_center", "HingeFlutter", (1.0, 0.0, 0.0), 3.6, 10.0, 38.0, 0.0, "CombatExertion", False),
    ],
    ("b19", "torso"): [
        ("rad_fin_r", ["Torso_RightRadiatorFin_"], "center", "HingeFlutter", (0.0, -1.0, 0.0), 4.2, 6.0, 22.0, 0.0, "CombatExertion", True),
        ("rad_fin_l", ["Torso_LeftRadiatorFin_"], "center", "HingeFlutter", (0.0, 1.0, 0.0), 4.2, 6.0, 22.0, 0.8, "CombatExertion", True),
    ],
    ("b20", "head"): [
        ("scout_fin", ["Head_Ochre_ScoutFin"], "bottom_center", "HingeFlutter", (1.0, 0.0, 0.0), 3.0, 7.0, 18.0, 0.0, "Always", False),
    ],
    ("b20", "torso"): [
        ("vent_slats", ["Torso_Vent_Slat_"], "center", "HingeFlutter", (-1.0, 0.0, 0.0), 3.8, 7.0, 22.0, 0.0, "CombatExertion", True),
    ],
    ("b21", "torso"): [
        ("rally_lamp_r", ["RallyLamp_Right"], "rear_center", "HingeFlutter", (0.0, 1.0, 0.0), 2.4, 8.0, 14.0, 0.0, "Always", False),
        ("rally_lamp_l", ["RallyLamp_Left"], "rear_center", "HingeFlutter", (0.0, -1.0, 0.0), 2.4, 8.0, 14.0, 1.5, "Always", False),
    ],
    ("b22", "larm"): [
        ("forearm_blade_l", ["ForearmBlade_L", "ForearmBlade_R"], "center", "PistonPump", (0.0, 0.0, 1.0), 3.4, 0.009, 0.115, 0.0, "LeftPunch", True),
    ],
    ("b22", "rarm"): [
        ("forearm_blade_r", ["ForearmBlade_R", "ForearmBlade_L"], "center", "PistonPump", (0.0, 0.0, 1.0), 3.4, 0.009, 0.115, 0.0, "RightPunch", True),
    ],
    ("b22", "torso"): [
        ("sternum_slats", ["SternumVentSlat_"], "center", "HingeFlutter", (-1.0, 0.0, 0.0), 4.0, 7.0, 22.0, 0.0, "CombatExertion", True),
    ],
    ("b23", "core"): [
        ("whip_antenna_l", ["LeftAntennaWhipPivot"], "bottom_center", "HingeFlutter", (1.0, 0.0, 0.0), 4.8, 12.0, 26.0, 0.0, "Always", False),
        ("whip_antenna_r", ["RightAntennaWhipPivot"], "bottom_center", "HingeFlutter", (1.0, 0.0, 0.0), 4.8, 12.0, 26.0, 1.8, "Always", False),
    ],
    ("b25", "core"): [
        ("turbo_impeller", ["Turbo_Compressor_Impeller"], "center", "Spin", (0.0, 0.0, 1.0), 140.0, 1.0, 420.0, 0.0, "CombatExertion", False),
    ],
    ("b25", "torso"): [
        ("vent_slats_b25", ["Torso_Vent_Slat"], "center", "HingeFlutter", (-1.0, 0.0, 0.0), 4.2, 6.5, 22.0, 0.0, "CombatExertion", True),
    ],
    ("b26", "larm"): [
        ("whip_coil_l", ["leftArm_ArmoredHydraulicCoil", "rightArm_ArmoredHydraulicCoil"], "center", "CoilCompress", (0.0, 0.0, 1.0), 3.6, 0.06, 0.22, 0.0, "LeftPunch", False),
    ],
    ("b26", "rarm"): [
        ("whip_coil_r", ["rightArm_ArmoredHydraulicCoil", "leftArm_ArmoredHydraulicCoil"], "center", "CoilCompress", (0.0, 0.0, 1.0), 3.6, 0.06, 0.22, 1.4, "RightPunch", False),
    ],
    ("b27", "core"): [
        ("spoiler_wing_l", ["V_Spoiler_Wing_Left"], "center", "HingeFlutter", (0.0, 0.0, 1.0), 3.6, 5.5, 18.0, 0.0, "CombatExertion", False),
        ("spoiler_wing_r", ["V_Spoiler_Wing_Right"], "center", "HingeFlutter", (0.0, 0.0, -1.0), 3.6, 5.5, 18.0, 0.0, "CombatExertion", False),
    ],
    ("b27", "head"): [
        ("temple_fin_l", ["Head_TempleFin_Left"], "bottom_center", "HingeFlutter", (0.0, 0.0, 1.0), 3.8, 5.0, 14.0, 0.0, "Always", False),
        ("temple_fin_r", ["Head_TempleFin_Right"], "bottom_center", "HingeFlutter", (0.0, 0.0, -1.0), 3.8, 5.0, 14.0, 1.5, "Always", False),
    ],
    ("b28", "head"): [
        ("telephoto_ring", ["PrimaryTelephoto_FocusRing"], "center", "Spin", (0.0, 0.0, 1.0), 48.0, 1.0, 180.0, 0.0, "CombatExertion", False),
        ("rangefinder_ring", ["SecondaryRangefinder_FocusRing"], "center", "Spin", (0.0, 0.0, 1.0), -62.0, 1.0, -210.0, 1.0, "CombatExertion", False),
    ],
    ("b29", "head"): [
        ("sensor_fin_l", ["Head_SensorFin_L"], "bottom_center", "HingeFlutter", (0.0, 0.0, 1.0), 4.0, 6.0, 16.0, 0.0, "Always", False),
        ("sensor_fin_r", ["Head_SensorFin_R"], "bottom_center", "HingeFlutter", (0.0, 0.0, -1.0), 4.0, 6.0, 16.0, 1.4, "Always", False),
    ],
    ("b29", "legs"): [
        ("calf_pistons", ["CalfPistonRod"], "center", "PistonPump", (0.0, 1.0, 0.0), 3.8, 0.008, 0.032, 0.0, "LegLoad", False),
    ],
    ("b30", "torso"): [
        ("dorsal_fin_l", ["Torso_DorsalFin_L"], "bottom_center", "HingeFlutter", (0.0, 1.0, 0.0), 3.8, 6.0, 18.0, 0.0, "CombatExertion", False),
        ("dorsal_fin_r", ["Torso_DorsalFin_R"], "bottom_center", "HingeFlutter", (0.0, -1.0, 0.0), 3.8, 6.0, 18.0, 1.2, "CombatExertion", False),
    ],
}


def classify_seri_b_primitive_slot(path_names, prim_center, model_stats, gltf_mat_override=None):
    cx, cy, cz = prim_center
    segs = [p.lower() for p in path_names]
    leaf = segs[-1]

    if any("hitproxy" in s for s in segs):
        return None

    # Physical glTF X determines left (+X -> Unity -X) vs right (-X -> Unity +X), immune to L/R naming swaps
    physical_is_left = cx >= 0.0

    # Keep explicit torso-mounted kinetic parts on Torso (so KINETIC_SPECS_B matches cleanly)
    if "radiatorfin" in leaf or "dorsalfin" in leaf or "sternumventslat" in leaf:
        return "torso"

    # 1. Special Seri B Core / Dorsal appendages (Scorpion Tail, Turbo Module, V-Spoiler Wing, Dorsal Antenna Cluster)
    seri_b_core_kws = (
        "tail_fin", "turbo_", "part_turbo", "v_spoiler_fin_assembly", "v_spoiler",
        "leftshoulderantenna", "rightshoulderantenna", "dorsalcommscover", "dorsalstabilizer",
        "dorsal", "exhaust", "compressor", "reactor", "powerpack", "back_fin", "backfin",
        "heatsink", "back_carapace", "coolant", "muffler", "thruster"
    )
    if any(any(k in s for k in seri_b_core_kws) for s in segs[1:]):
        return "core"

    # 2. Arms — check BEFORE bare "leg" substring so "knuckleguard" / "clavicleguard" NEVER steals arm parts!
    arm_kws = (
        "leftarm", "left_arm", "arm_left", "module_leftarm", "leftarm_module", "part_leftarm",
        "rightarm", "right_arm", "arm_right", "module_rightarm", "rightarm_module", "part_rightarm",
        "shoulder_pivot_l", "shoulder_l_pivot", "leftshoulder_pivot", "arm_l_shoulderpivot", "arm_shoulderroll_l",
        "shoulder_pivot_r", "shoulder_r_pivot", "rightshoulder_pivot", "arm_r_shoulderpivot", "arm_shoulderroll_r",
        "shouldersocket_left", "shouldersocket_right"
    )
    for idx, s in enumerate(segs):
        if any(k in s for k in arm_kws):
            if "socket" in leaf and idx == len(segs) - 1:
                return "torso"
            arm_segs = segs[idx:]
            side_char = "L" if physical_is_left else "R"
            sh_y = model_stats["l_sh_y"] if physical_is_left else model_stats["r_sh_y"]
            el_y = model_stats["l_el_y"] if physical_is_left else model_stats["r_el_y"]
            target = "larm" if side_char == "L" else "rarm"
            forearm_kws = (
                "elbow", "forearm", "fist", "glove", "wrist", "bracer", "gauntlet", "hook",
                "knuckle", "palm", "finger", "blade", "whip", "impactpiston", "hand"
            )
            for asg in arm_segs[1:]:
                if any(fk in asg for fk in forearm_kws):
                    return target
                if "drum" in asg and "shoulder" not in asg:
                    return target
            # Geometric split for unnamed arm subtrees (e.g., b18 Left_Arm/n149/n153)
            if abs(cz) > 0.14 or cy < el_y + 0.10:
                return target
            if side_char != "L":
                return None
            for asg in arm_segs:
                if any(pk in asg for pk in ("pauldron", "shouldercap", "shoulderdrum", "socketcup", "shouldercluster", "shoulderball", "shoulderbridge")):
                    return "shoulder"
            for asg in arm_segs:
                if any(uk in asg for uk in ("bicep", "tricep", "upperarm", "upper_arm", "upperpivot", "humerus")):
                    return "upperarm"
            mid_y = el_y + (sh_y - el_y) * 0.56
            return "shoulder" if cy >= mid_y else "upperarm"

    # 3. Head
    if any("head" in s or "module_head" in s for s in segs[1:]):
        if not leaf.startswith("torso_") and leaf not in ("neck_collar", "neckjointsocketrim", "neck_baseflange", "neckmountanchor"):
            return "head"

    # 4. Legs (safe word/module matching, never match "knuckleguard" or "clavicleguard")
    leg_kws = (
        "leftleg", "left_leg", "leg_left", "leg_l_", "module_leftleg", "leftleg_module", "part_leftleg",
        "rightleg", "right_leg", "leg_right", "leg_r_", "module_rightleg", "rightleg_module", "part_rightleg",
        "hip_pivot_l", "hip_pivot_r", "lefthip_pivot", "righthip_pivot", "thighpivot", "legs_module", "legs_bipedal",
        "leg_hip", "leg_knee", "leg_shin", "leg_ankle", "leg_thigh", "leg_femur", "leg_calf", "leg_r_", "leg_l_"
    )
    for s in segs:
        if any(k in s for k in leg_kws):
            if "pelvis" in s or "hipsocket" in s or "hip_socket" in s or "hipreceiver" in s or "hip_receiver" in s:
                continue
            return "legs" if physical_is_left else None
    if any("foot" in s or "shin" in s or "knee" in s or "calf" in s or "thigh" in s for s in segs[1:]):
        if not any(k in leaf for k in ("pelvis", "hipsocket", "hip_socket", "hipreceiver", "waist")):
            return "legs" if physical_is_left else None

    # 5. Pelvis (include pelvisroot so b22 Torso/Sternum is never swallowed!)
    pelvis_root_containers = ("pelvis_root", "pelvisroot", "root_pelvispivot", "pelvis_core", "part_torso_pelvis")
    non_root_segs = [s for s in segs[1:] if s not in pelvis_root_containers]
    pelvis_kws = (
        "pelvis", "groin", "codpiece", "waistbelt", "waist_belt",
        "hip_socket", "hipsocket", "hip_collar", "hip_flange",
        "hip_axle", "hip_trunnion", "hip_ball", "hipreceiver", "waist_gimbalbase"
    )
    if any(any(k in s for k in pelvis_kws) for s in non_root_segs):
        return "pelvis"

    # 6. Geometric fallback for Torso children
    in_upper = any(k in s for s in segs for k in ("uppertorso", "torso_upper", "waistpivot", "waist_pivot", "torso_chest", "upper_chest"))
    if not in_upper and cy < model_stats["pelvis_cut_y"]:
        return "pelvis"
    if cz < model_stats["core_cut_z"] and not any("chest" in s or "sternum" in s or "front" in s or "abdomen" in s or "radiator" in s or "dorsal" in s for s in non_root_segs):
        return "core"
    return "torso"


def patch_ex_a_for_seri_b():
    ex_a.SERI_A_DIR = SERI_B_DIR
    ex_a.SERI_A_TEX_DIR = SERI_B_TEX_DIR

    orig_extract_mats = ex_a.extract_model_materials

    def seri_b_extract_mats(slug, gltf, bin_data, mat_buckets):
        mat_defs = orig_extract_mats(slug, gltf, bin_data, mat_buckets)
        for md in mat_defs.values():
            if md.get("albedoTexPath"):
                md["albedoTexPath"] = md["albedoTexPath"].replace("Assets/Art/Textures/SeriA/", "Assets/Art/Textures/SeriB/")
        return mat_defs

    ex_a.extract_model_materials = seri_b_extract_mats


def process_standalone_right_arm_b17():
    slug = "b17"
    glb_path = os.path.join(SERI_B_DIR, "17_Ruzgar_Kirici_RightArm_Module.glb")
    gltf, bin_data = ex_a.read_glb(glb_path)
    entries, raw_named, mat_defs = ex_a.extract_all_instances(gltf, bin_data, slug)

    # Filter forearm/elbow/gauntlet/blade/fist nodes (exclude shoulder & bicep/humerus so it replaces RightArm cleanly)
    forearm_entries = []
    for path_names, wm, pd in entries:
        pl = "/".join(path_names).lower()
        if any(k in pl for k in ("shoulder", "pauldron", "upperarm", "humerus", "bicep")):
            continue
        forearm_entries.append((path_names, wm, pd))

    # Measure raw elbow & knuckle center before normalization
    elbow_pts = [p for pl, p in raw_named if "elbow" in pl]
    fist_pts = [p for pl, p in raw_named if "knuckle" in pl or "fist" in pl]
    if not elbow_pts:
        elbow_pts = [(-0.78, 2.02, 0.08)]
    if not fist_pts:
        fist_pts = [(-0.47, 2.33, 0.69)]

    ex0 = sum(p[0] for p in elbow_pts) / len(elbow_pts)
    ey0 = sum(p[1] for p in elbow_pts) / len(elbow_pts)
    ez0 = sum(p[2] for p in elbow_pts) / len(elbow_pts)

    slot_tris = ex_a.build_triangles_transformed(forearm_entries, ex_a.mat4_id())
    pts = [v for b in BUCKET_ORDER for verts, _, _, _, _ in slot_tris[b] for v in verts]
    fbb = ex_a.compute_tris_bbox(slot_tris)
    f_mn, f_mx, _ = fbb

    # Shift elbow rear pivot to (0,0,0), aim rear -> front fist along +Z, scale to canonical 0.50m length
    def band_z(frac_lo, frac_hi):
        zs = sorted(v[2] for v in pts)
        z0 = zs[0]
        sp = max(1e-4, zs[-1] - z0)
        sub = [v for v in pts if z0 + sp * frac_lo <= v[2] <= z0 + sp * frac_hi] or pts
        return (sum(v[0] for v in sub) / len(sub), sum(v[1] for v in sub) / len(sub), sum(v[2] for v in sub) / len(sub))

    rear_pt = band_z(0.0, 0.22)
    # Blend with actual elbow drum height/X if close to rear
    rx0, ry0, rz0 = rear_pt
    front_pt = band_z(0.82, 1.0)
    ex_a.apply_transform_fn(slot_tris, lambda p: (p[0] - rx0, p[1] - ry0, p[2] - rz0))
    fwd = (front_pt[0] - rx0, front_pt[1] - ry0, front_pt[2] - rz0)
    flen = max(0.15, math.sqrt(ex_a.vec_dot(fwd, fwd)))
    rot_m = ex_a.rot_from_to_vec(fwd, (0.0, 0.0, 1.0))
    sc = 0.52 / flen
    sc_m = ex_a.trs_to_mat4((0, 0, 0), (0, 0, 0, 1), (sc, sc, sc))
    ex_a.apply_mat4_to_bucket_dict(slot_tris, ex_a.mat4_mul(sc_m, rot_m))

    kinetic_entries = []
    specs = KINETIC_SPECS_B.get(("b17", "rarm"), [])
    for (spec_id, match_pats, pivot_mode, motion_type, obj_axis,
         idle_spd, idle_amp, combat_amp, phase_off, react_trig, clamp_pos) in specs:
        pats_low = [mp.lower() for mp in match_pats]
        kin_tris = {b: [] for b in BUCKET_ORDER}
        rem_tris = {b: [] for b in BUCKET_ORDER}
        for b in BUCKET_ORDER:
            for tri in slot_tris[b]:
                if any(mp in tri[4].lower() for mp in pats_low):
                    kin_tris[b].append(tri)
                else:
                    rem_tris[b].append(tri)
        if compute := ex_a.compute_tris_bbox(kin_tris):
            px, py, pz = ex_a.compute_pivot_from_mode(kin_tris, slot_tris, pivot_mode)
            slot_tris = rem_tris
            ex_a.apply_transform_fn(kin_tris, lambda p, px=px, py=py, pz=pz: (p[0] - px, p[1] - py, p[2] - pz))
            kin_key = f"kin_{slug}_{spec_id}"
            kv, kt, k_mats, k_buckets = ex_a.write_obj(os.path.join(PARTS_DIR, f"{kin_key}.obj"), kin_key, kin_tris, slug)
            kinetic_entries.append({
                "id": kin_key,
                "parentObjKey": "rarm_b17",
                "objKey": kin_key,
                "materialNames": k_mats,
                "buckets": k_buckets,
                "localPosition": [-round(px, 6), round(py, 6), round(pz, 6)],
                "objPivot": [round(px, 6), round(py, 6), round(pz, 6)],
                "motionType": motion_type,
                "localAxis": [-obj_axis[0], obj_axis[1], obj_axis[2]],
                "idleSpeed": idle_spd,
                "idleAmplitude": idle_amp,
                "combatAmplitude": combat_amp,
                "phaseOffset": phase_off,
                "reactTrigger": react_trig,
                "clampPositive": clamp_pos,
                "tris": kt,
            })

    out_p = os.path.join(PARTS_DIR, "rarm_b17.obj")
    vc, tc, sub_mats, sub_buckets = ex_a.write_obj(out_p, "rarm_b17", slot_tris, slug)
    part_entries = [{
        "objKey": "rarm_b17",
        "materialNames": sub_mats,
        "buckets": sub_buckets,
    }]
    print(f"[OK] b17 (17_Ruzgar_Kirici_RightArm) kin={len(kinetic_entries)} -> rarm:{tc} tris ({vc} verts)")
    return mat_defs, part_entries, kinetic_entries


def process_seri_b_full_model(slug, filename):
    glb_path = os.path.join(SERI_B_DIR, filename)
    gltf, bin_data = ex_a.read_glb(glb_path)
    entries, raw_named, mat_defs = ex_a.extract_all_instances(gltf, bin_data, slug)

    w_min = [1e9, 1e9, 1e9]
    w_max = [-1e9, -1e9, -1e9]
    prim_centers = []
    for path_names, wm, pd in entries:
        a, b = pd["mn"], pd["mx"]
        p_min = [1e9, 1e9, 1e9]
        p_max = [-1e9, -1e9, -1e9]
        for cx in (a[0], b[0]):
            for cy in (a[1], b[1]):
                for cz in (a[2], b[2]):
                    wx, wy, wz = ex_a.xform_pt(wm, (cx, cy, cz))
                    for i, val in enumerate((wx, wy, wz)):
                        w_min[i] = min(w_min[i], val); w_max[i] = max(w_max[i], val)
                        p_min[i] = min(p_min[i], val); p_max[i] = max(p_max[i], val)
        prim_centers.append(((p_min[0] + p_max[0]) * 0.5,
                             (p_min[1] + p_max[1]) * 0.5,
                             (p_min[2] + p_max[2]) * 0.5))

    raw_h = max(0.2, w_max[1] - w_min[1])
    norm_s = 2.08 / raw_h  # Seri B agile silhouette slightly sleeker than 2.15m Seri A
    mid_x = (w_min[0] + w_max[0]) * 0.5
    off_y = -w_min[1] * norm_s
    norm_mat = [
        norm_s, 0.0, 0.0, 0.0,
        0.0, norm_s, 0.0, 0.0,
        0.0, 0.0, norm_s, 0.0,
        -mid_x * norm_s, off_y, 0.0, 1.0,
    ]

    norm_named = [(pl, ex_a.xform_pt(norm_mat, pos)) for pl, pos in raw_named]
    norm_centers = [ex_a.xform_pt(norm_mat, c) for c in prim_centers]

    def find_arm_y(side_tag, kind_tag, default_y):
        for pl, pos in norm_named:
            leaf = pl.split("/")[-1]
            if side_tag in pl and kind_tag in leaf:
                return pos[1]
        return default_y

    torso_zs = [c[2] for (p, _, _), c in zip(entries, norm_centers) if "torso" in "/".join(p).lower() and not any(k in "/".join(p).lower() for k in ("head", "arm", "leg"))]
    torso_mid_z = (min(torso_zs) + max(torso_zs)) * 0.5 if torso_zs else 0.0
    model_stats = {
        "l_sh_y": find_arm_y("left", "shoulder", 1.54),
        "l_el_y": find_arm_y("left", "elbow", 1.22),
        "r_sh_y": find_arm_y("right", "shoulder", 1.54),
        "r_el_y": find_arm_y("right", "elbow", 1.22),
        "pelvis_cut_y": 1.00,
        "core_cut_z": torso_mid_z - 0.13,
    }

    slot_entries = {s: [] for s in ("pelvis", "shoulder", "upperarm", "head", "torso", "larm", "rarm", "legs", "core")}
    slot_centers = {s: [] for s in slot_entries}
    for entry, nc in zip(entries, norm_centers):
        slot = classify_seri_b_primitive_slot(entry[0], nc, model_stats)
        if slot is not None:
            slot_entries[slot].append(entry)
            slot_centers[slot].append(nc)

    # Fallbacks for empty skeletal segments (same proven rules as Seri A)
    if not slot_entries["upperarm"] and len(slot_entries["shoulder"]) > 1:
        pairs = sorted(zip(slot_entries["shoulder"], slot_centers["shoulder"]), key=lambda t: t[1][1])
        half = max(1, len(pairs) // 2)
        slot_entries["upperarm"] = [p[0] for p in pairs[:half]]
        slot_centers["upperarm"] = [p[1] for p in pairs[:half]]
        slot_entries["shoulder"] = [p[0] for p in pairs[half:]]
        slot_centers["shoulder"] = [p[1] for p in pairs[half:]]

    if not slot_entries["core"] and len(slot_entries["torso"]) > 2:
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

    slot_tris = {s: ex_a.build_triangles_transformed(slot_entries[s], norm_mat) for s in slot_entries}
    slot_bb = {s: ex_a.compute_tris_bbox(slot_tris[s]) for s in slot_tris}

    def slot_pts(tris):
        return [v for b in BUCKET_ORDER for verts, _, _, _, _ in tris[b] for v in verts]

    def band_centroid_z(pts, frac_lo, frac_hi):
        zs = sorted(v[2] for v in pts)
        z0 = zs[0]
        span = max(1e-4, zs[-1] - z0)
        sub = [v for v in pts if z0 + span * frac_lo <= v[2] <= z0 + span * frac_hi] or pts
        return (sum(v[0] for v in sub) / len(sub), sum(v[1] for v in sub) / len(sub), sum(v[2] for v in sub) / len(sub))

    def band_centroid_y(pts, frac_lo, frac_hi):
        ys = sorted(v[1] for v in pts)
        y0 = ys[0]
        span = max(1e-4, ys[-1] - y0)
        sub = [v for v in pts if y0 + span * frac_lo <= v[1] <= y0 + span * frac_hi] or pts
        return (sum(v[0] for v in sub) / len(sub), sum(v[1] for v in sub) / len(sub), sum(v[2] for v in sub) / len(sub))

    leg_bb = slot_bb["legs"]
    if leg_bb:
        l_mn, l_mx, _ = leg_bb
        l_pts = slot_pts(slot_tris["legs"])
        top_leg = band_centroid_y(l_pts, 0.85, 1.0)
        hx, hy, hz = top_leg[0], l_mx[1] - 0.05, top_leg[2]
        leg_h = max(0.45, hy - l_mn[1])
        ly_scale = 0.94 / leg_h
        ex_a.apply_transform_fn(slot_tris["legs"], lambda p: ((p[0] - hx) * ly_scale, (p[1] - hy) * ly_scale, (p[2] - hz) * ly_scale))

    pel_bb = slot_bb["pelvis"]
    if pel_bb:
        p_mn, p_mx, _ = pel_bb
        px = (p_mn[0] + p_mx[0]) * 0.5
        py = (p_mn[1] + p_mx[1]) * 0.5
        pz = (p_mn[2] + p_mx[2]) * 0.5
        pw = max(0.14, p_mx[0] - p_mn[0])
        ph = max(0.10, p_mx[1] - p_mn[1])
        sx = min(1.0, 0.50 / pw)
        sy = min(1.0, 0.27 / ph)
        ex_a.apply_transform_fn(slot_tris["pelvis"], lambda p: ((p[0] - px) * sx, (p[1] - py) * sy, (p[2] - pz) * sx))

    tor_bb = slot_bb["torso"]
    if tor_bb:
        t_mn, t_mx, _ = tor_bb
        tx = (t_mn[0] + t_mx[0]) * 0.5
        ty0 = t_mn[1]
        tz = (t_mn[2] + t_mx[2]) * 0.5
        th = max(0.25, t_mx[1] - t_mn[1])
        tw = max(0.22, t_mx[0] - t_mn[0])
        sy = 0.68 / th
        sx = min(1.05, 0.80 / tw) if tw > 0.80 else max(0.88, 0.58 / tw)
        ex_a.apply_transform_fn(slot_tris["torso"], lambda p: ((p[0] - tx) * sx, (p[1] - ty0) * sy, (p[2] - tz) * sx))

    hd_bb = slot_bb["head"]
    if hd_bb:
        h_mn, h_mx, _ = hd_bb
        hx = (h_mn[0] + h_mx[0]) * 0.5
        hy0 = h_mn[1]
        hz = (h_mn[2] + h_mx[2]) * 0.5
        hh = max(0.15, h_mx[1] - h_mn[1])
        hs = max(0.28, min(0.40, hh)) / hh
        ex_a.apply_transform_fn(slot_tris["head"], lambda p: ((p[0] - hx) * hs, (p[1] - hy0) * hs - 0.02, (p[2] - hz) * hs))

    cor_bb = slot_bb["core"]
    if cor_bb:
        c_mn, c_mx, _ = cor_bb
        cx = (c_mn[0] + c_mx[0]) * 0.5
        cy = (c_mn[1] + c_mx[1]) * 0.5
        cz1 = c_mx[2]
        cw = max(0.12, c_mx[0] - c_mn[0])
        ch = max(0.12, c_mx[1] - c_mn[1])
        cd = max(0.10, c_mx[2] - c_mn[2])
        cs = min(1.0, 0.72 / cw, 0.76 / ch, 0.56 / cd)
        ex_a.apply_transform_fn(slot_tris["core"], lambda p: ((p[0] - cx) * cs, (p[1] - cy) * cs, (p[2] - cz1) * cs + 0.02))

    if slot_bb["shoulder"]:
        s_mn, s_mx, _ = slot_bb["shoulder"]
        sx0 = (s_mn[0] + s_mx[0]) * 0.5
        sy0 = (s_mn[1] + s_mx[1]) * 0.5
        sz0 = (s_mn[2] + s_mx[2]) * 0.5
        sw = max(0.10, s_mx[0] - s_mn[0])
        sh_scale = min(1.0, 0.32 / sw)
        ex_a.apply_transform_fn(slot_tris["shoulder"], lambda p: ((p[0] - sx0) * sh_scale, (p[1] - sy0) * sh_scale, (p[2] - sz0) * sh_scale))

    if slot_bb["upperarm"]:
        u_pts = slot_pts(slot_tris["upperarm"])
        u_top = band_centroid_y(u_pts, 0.78, 1.0)
        u_bot = band_centroid_y(u_pts, 0.0, 0.22)
        ux0, uy0, uz0 = u_top
        ex_a.apply_transform_fn(slot_tris["upperarm"], lambda p: (p[0] - ux0, p[1] - uy0, p[2] - uz0))
        ua_vec = (u_bot[0] - ux0, u_bot[1] - uy0, u_bot[2] - uz0)
        ua_len = max(0.14, math.sqrt(ex_a.vec_dot(ua_vec, ua_vec)))
        rot_m = ex_a.rot_from_to_vec(ua_vec, (0.0, -1.0, 0.0)) if math.sqrt(ex_a.vec_dot(ua_vec, ua_vec)) >= 0.08 else ex_a.mat4_id()
        us = min(1.6, 0.34 / ua_len)
        sc_m = ex_a.trs_to_mat4((0, 0, 0), (0, 0, 0, 1), (us, us, us))
        ex_a.apply_mat4_to_bucket_dict(slot_tris["upperarm"], ex_a.mat4_mul(sc_m, rot_m))

    def normalize_forearm(slot_key, elbow_kws, side_x):
        fbb = ex_a.compute_tris_bbox(slot_tris[slot_key])
        if not fbb:
            return
        pts = slot_pts(slot_tris[slot_key])
        f_mn, f_mx, _ = fbb
        f_z_span = max(0.05, f_mx[2] - f_mn[2])
        rear_fallback = band_centroid_z(pts, 0.0, 0.22)
        rear_pt = ex_a.find_pivot_in_bb(norm_named, elbow_kws, fbb, side_x=side_x, pad=0.12, fallback=rear_fallback)
        if rear_pt[2] > f_mn[2] + f_z_span * 0.45:
            rear_pt = rear_fallback
        front_pt = band_centroid_z(pts, 0.82, 1.0)
        ex_p, ey_p, ez_p = rear_pt
        ex_a.apply_transform_fn(slot_tris[slot_key], lambda p: (p[0] - ex_p, p[1] - ey_p, p[2] - ez_p))
        fwd_vec = (front_pt[0] - ex_p, front_pt[1] - ey_p, front_pt[2] - ez_p)
        f_len = math.sqrt(ex_a.vec_dot(fwd_vec, fwd_vec))
        if f_len < 0.12 or fwd_vec[2] <= 0.05:
            fwd_vec = (0.0, 0.0, max(0.40, f_z_span))
            f_len = fwd_vec[2]
        rot_m = ex_a.rot_from_to_vec(fwd_vec, (0.0, 0.0, 1.0))
        fs = 0.50 / f_len
        sc_m = ex_a.trs_to_mat4((0, 0, 0), (0, 0, 0, 1), (fs, fs, fs))
        ex_a.apply_mat4_to_bucket_dict(slot_tris[slot_key], ex_a.mat4_mul(sc_m, rot_m))

    normalize_forearm("larm", ("elbow",), +1)
    normalize_forearm("rarm", ("elbow",), -1)

    file_map = {
        "pelvis": f"skel_{slug}_pelvis.obj",
        "shoulder": f"skel_{slug}_shoulder.obj",
        "upperarm": f"skel_{slug}_upperarm.obj",
        "head": f"head_{slug}.obj",
        "torso": f"torso_{slug}.obj",
        "larm": f"larm_{slug}.obj",
        "rarm": f"rarm_{slug}.obj",
        "legs": f"legs_{slug}.obj",
        "core": f"core_{slug}.obj",
    }
    stats = {}
    part_entries = []
    kinetic_entries = []
    for skey, fname in file_map.items():
        obj_key = os.path.splitext(fname)[0]
        specs = KINETIC_SPECS_B.get((slug, skey), [])
        for (spec_id, match_pats, pivot_mode, motion_type, obj_axis,
             idle_spd, idle_amp, combat_amp, phase_off, react_trig, clamp_pos) in specs:
            pats_low = [mp.lower() for mp in match_pats]
            kin_tris = {b: [] for b in BUCKET_ORDER}
            rem_tris = {b: [] for b in BUCKET_ORDER}
            matched_cnt = 0
            for b in BUCKET_ORDER:
                for tri in slot_tris[skey][b]:
                    if any(mp in tri[4].lower() for mp in pats_low):
                        kin_tris[b].append(tri)
                        matched_cnt += 1
                    else:
                        rem_tris[b].append(tri)
            if matched_cnt == 0:
                print(f"[WARN] Kinetic spec ({slug}, {skey}, {spec_id}) matched 0 tris for {match_pats}")
                continue
            px, py, pz = ex_a.compute_pivot_from_mode(kin_tris, slot_tris[skey], pivot_mode)
            slot_tris[skey] = rem_tris
            ex_a.apply_transform_fn(kin_tris, lambda p, px=px, py=py, pz=pz: (p[0] - px, p[1] - py, p[2] - pz))
            kin_key = f"kin_{slug}_{spec_id}"
            kv, kt, k_mats, k_buckets = ex_a.write_obj(os.path.join(PARTS_DIR, f"{kin_key}.obj"), kin_key, kin_tris, slug)
            kinetic_entries.append({
                "id": kin_key,
                "parentObjKey": obj_key,
                "objKey": kin_key,
                "materialNames": k_mats,
                "buckets": k_buckets,
                "localPosition": [-round(px, 6), round(py, 6), round(pz, 6)],
                "objPivot": [round(px, 6), round(py, 6), round(pz, 6)],
                "motionType": motion_type,
                "localAxis": [-obj_axis[0], obj_axis[1], obj_axis[2]],
                "idleSpeed": idle_spd,
                "idleAmplitude": idle_amp,
                "combatAmplitude": combat_amp,
                "phaseOffset": phase_off,
                "reactTrigger": react_trig,
                "clampPositive": clamp_pos,
                "tris": kt,
            })

        out_p = os.path.join(PARTS_DIR, fname)
        v_cnt, t_cnt, sub_mats, sub_buckets = ex_a.write_obj(out_p, f"{skey}_{slug}", slot_tris[skey], slug)
        stats[skey] = (v_cnt, t_cnt)
        part_entries.append({
            "objKey": obj_key,
            "materialNames": sub_mats,
            "buckets": sub_buckets,
        })
    return stats, mat_defs, part_entries, kinetic_entries


def append_seri_b_to_mtl(all_mat_defs):
    mtl_path = os.path.join(PARTS_DIR, "iron_knuckle_parts.mtl")
    marker = "# --- SERI B MATERIALS ---"
    existing = ""
    if os.path.exists(mtl_path):
        with open(mtl_path, "r", encoding="utf-8") as f:
            raw = f.read()
        idx = raw.find(marker)
        existing = raw[:idx].rstrip() + "\n" if idx >= 0 else raw.rstrip() + "\n"
    mtl_lines = [existing.rstrip(), marker]
    for mname in sorted(all_mat_defs.keys()):
        md = all_mat_defs[mname]
        bc = md["baseColor"]
        mtl_lines.append(f"newmtl {mname}")
        mtl_lines.append(f"Kd {bc[0]:.4f} {bc[1]:.4f} {bc[2]:.4f}")
        em = md.get("emissive", [0.0, 0.0, 0.0])
        if max(em) > 0.02:
            mtl_lines.append(f"Ke {em[0]:.4f} {em[1]:.4f} {em[2]:.4f}")
        albedo = md.get("albedoTexPath", "")
        if albedo:
            rel = "../../Textures/SeriB/" + os.path.basename(albedo)
            mtl_lines.append(f"map_Kd {rel}")
        mtl_lines.append("d 1.0")
    with open(mtl_path, "w", encoding="utf-8") as f:
        f.write("\n".join(mtl_lines) + "\n")


def main():
    t0 = time.time()
    patch_ex_a_for_seri_b()
    print(f"Extracting 14 Full Seri B Mechs + b17 RightArm Module from: {SERI_B_DIR}")

    for old_f in os.listdir(PARTS_DIR):
        if old_f.startswith("kin_b") and old_f.endswith(".obj"):
            os.remove(os.path.join(PARTS_DIR, old_f))

    all_ok = True
    all_mat_defs = {}
    all_parts = []
    all_kinetics = []

    for slug, filename in FULL_MODELS_B:
        st, mat_defs, part_entries, kin_entries = process_seri_b_full_model(slug, filename)
        all_mat_defs.update(mat_defs)
        all_parts.extend(part_entries)
        all_kinetics.extend(kin_entries)
        summary = " | ".join(f"{k}:{st[k][1]}" for k in ("pelvis", "shoulder", "upperarm", "head", "torso", "larm", "rarm", "legs", "core"))
        min_t = min(v[1] for v in st.values())
        ok = (min_t > 2)
        if not ok:
            all_ok = False
        print(f"[{'OK' if ok else 'WARN'}] {slug} ({filename[:24]:24s}) kin={len(kin_entries)} -> {summary}")

    # Standalone Black Market Contraband Right Arm (17_Ruzgar_Kirici_RightArm_Module.glb)
    b17_mats, b17_parts, b17_kins = process_standalone_right_arm_b17()
    all_mat_defs.update(b17_mats)
    all_parts.extend(b17_parts)
    all_kinetics.extend(b17_kins)

    manifest = {
        "materials": [all_mat_defs[k] for k in sorted(all_mat_defs.keys())],
        "parts": all_parts,
        "kineticParts": all_kinetics,
    }
    with open(MANIFEST_PATH, "w", encoding="utf-8") as f:
        json.dump(manifest, f, indent=2)
    append_seri_b_to_mtl(all_mat_defs)

    ex_a.MAT_COLOR_MAP.clear()
    ex_a.MAT_EMISSIVE_SET.clear()
    ex_a.KINETIC_QA_MAP.clear()
    for mname, md in all_mat_defs.items():
        ex_a.MAT_COLOR_MAP[mname] = tuple(md["previewRgb"])
        if md["bucket"] == 2:
            ex_a.MAT_EMISSIVE_SET.add(mname)
    for kd in all_kinetics:
        ex_a.KINETIC_QA_MAP.setdefault(kd["parentObjKey"], []).append(kd)

    cases = [
        ("b16 Cakal Cevikligi", ex_a.assemble_bot_tris("b16", "b16", "b16", "b16", "b16", "b16", "b16")),
        ("b18 Akrep Kuyruklu",  ex_a.assemble_bot_tris("b18", "b18", "b18", "b18", "b18", "b18", "b18")),
        ("b22 Bicak Kol",       ex_a.assemble_bot_tris("b22", "b22", "b22", "b22", "b22", "b22", "b22")),
        ("b23 Antenli",         ex_a.assemble_bot_tris("b23", "b23", "b23", "b23", "b23", "b23", "b23")),
        ("b25 Turbo Borulu",    ex_a.assemble_bot_tris("b25", "b25", "b25", "b25", "b25", "b25", "b25")),
        ("b27 V-Kanatli",       ex_a.assemble_bot_tris("b27", "b27", "b27", "b27", "b27", "b27", "b27")),
        ("b28 Cift Lensli",     ex_a.assemble_bot_tris("b28", "b28", "b28", "b28", "b28", "b28", "b28")),
        ("b30+b17 Ruzgar Arm",  ex_a.assemble_bot_tris("b30", "b30", "b30", "b30", "b17", "b30", "b30")),
    ]
    sheet = Image.new("RGBA", (320 * 4, 320 * 2), (14, 12, 10, 255))
    for idx, (lbl, tris) in enumerate(cases):
        tile = ex_a.render_tile(tris, lbl, size=320, yaw_deg=148.0, pitch_deg=-10.0)
        sheet.paste(tile, ((idx % 4) * 320, (idx // 4) * 320))
    sheet.save(QA_SHEET_PATH)
    print(f"\nExported 127 Seri B OBJs + {len(all_kinetics)} kinetic OBJs + QA sheet in {time.time() - t0:.2f}s | ALL_OK={all_ok}")
    print(f"QA Sheet: {QA_SHEET_PATH}")


if __name__ == "__main__":
    main()
