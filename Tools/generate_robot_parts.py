"""
Generates every modular robot part mesh for Iron Knuckle (Assets/Art/Models/Parts/*.obj).

    python Tools/generate_robot_parts.py

File names match the existing assets, so Unity keeps the same GUIDs and every RobotPartData
reference stays valid. All designs are original "Iron Knuckle" house-style boxer mechs.

Rig layout (metres, Unity space, see RobotBuilder.cs):
  Pelvis pivot  y=0.88 above the feet
  Leg pivot     pelvis + (+-0.21, -0.04, 0)   -> leg mesh spans y 0 .. -0.84 (sole on the floor)
  Torso pivot   pelvis + (0, 0.12, 0)        -> torso mesh spans y 0 .. 0.66
  Head pivot    torso  + (0, 0.70, 0)        -> neck from y -0.10, face slot centred at (0, 0.15, 0.19)
  Shoulder      torso  + (+-0.50, 0.55, 0)    -> upper arm hangs to the elbow at y -0.40
  Elbow pivot   shoulder + (0, -0.40, 0)      -> forearm + fist point along +Z, knuckles at z~0.48
  Core pivot    torso  + (0, 0.40, -0.25)     -> back-pack extends toward -Z
Left-hand parts are authored with their inner side at -X (Unity mirrors X on OBJ import);
the right-hand copies are mirrored by RobotBuilder at runtime.
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from robot_mesh_kit import Mesh, MAT_ARMOR as A, MAT_METAL as G, MAT_GLOW as E  # noqa: E402

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
OUT = os.path.join(ROOT, "Assets", "Art", "Models", "Parts")

FACE_Y, FACE_Z = 0.15, 0.19


def save(mesh, name):
    mesh.write_obj(os.path.join(OUT, name + ".obj"))
    return mesh


# =============================================================================== SHARED PARTS
def make_pelvis():
    m = Mesh()
    m.rbox((0, -0.01, 0), (0.40, 0.17, 0.28), 0.05, G)                     # hip block
    m.rbox((0, 0.0, 0.06), (0.34, 0.15, 0.2), 0.045, A, taper=1.12)         # belt armour
    m.rbox((0, -0.07, 0.15), (0.16, 0.12, 0.05), 0.02, A, rot=(-12, 0, 0))  # cod plate
    m.rbox((0, 0.03, 0.165), (0.12, 0.025, 0.01), 0.006, E)                 # belt light
    for sx in (-1, 1):
        m.sphere((0.21 * sx, -0.04, 0), 0.085, G, u=16, v=10)               # hip ball joints
        m.cyl((0.13 * sx, -0.04, 0), (0.25 * sx, -0.04, 0), 0.06, 0.06, G, segs=16, bevel=0.01)
        m.rbox((0.19 * sx, 0.02, 0.0), (0.09, 0.13, 0.26), 0.03, A, rot=(0, 0, -14 * sx))  # side tassets
    m.cyl((0, 0.04, -0.02), (0, 0.16, -0.02), 0.075, 0.065, G, segs=16, bevel=0.01)      # spine
    for k in range(3):
        m.torus((0, 0.07 + k * 0.035, -0.02), 0.072, 0.008, mat=G, u=20, v=6)
    return save(m, "pelvis_hip")


def make_shoulder_pad():
    """Pauldron mounted on the torso above the shoulder joint (does not rotate with the arm)."""
    m = Mesh()
    m.sphere((0, 0, 0), 0.095, G, u=18, v=12)                                        # ball joint housing
    m.rbox((0.02, 0.1, 0), (0.28, 0.14, 0.34), 0.06, A, rot=(0, 0, -16), bulge=0.08)  # main shell (outer = +X)
    m.rbox((0.1, 0.03, 0), (0.12, 0.16, 0.3), 0.04, A, rot=(0, 0, -38))               # outer drop plate
    m.rbox((0.02, 0.165, 0), (0.18, 0.04, 0.24), 0.015, G, rot=(0, 0, -16))           # top trim
    m.rbox((0.165, 0.02, 0.0), (0.008, 0.07, 0.2), 0.003, E, rot=(0, 0, -38))         # light strip
    m.bolts([(0.08, 0.15, z) for z in (-0.11, 0.11)], (0.3, 1, 0), 0.011)
    return save(m, "shoulder_pad")


def make_upper_arm():
    m = Mesh()
    m.cyl((0, -0.02, 0), (0, -0.33, 0), 0.075, 0.068, G, segs=18, bevel=0.012)      # core strut
    m.rbox((0.01, -0.17, 0.01), (0.15, 0.22, 0.16), 0.05, A, taper=1.1)            # bicep shell
    m.piston((0.05, -0.05, -0.08), (0.04, -0.34, -0.07), 0.022)                    # rear piston
    m.cable([(-0.06, -0.04, -0.04), (-0.09, -0.2, -0.03), (-0.06, -0.36, 0.02)], 0.011)
    m.sphere((0, -0.40, 0), 0.075, G, u=16, v=10)                                  # elbow
    m.cyl((-0.08, -0.40, 0), (0.08, -0.40, 0), 0.055, 0.055, G, segs=16, bevel=0.01)
    return save(m, "upper_arm")


def make_visor_screen():
    m = Mesh()
    w, h = 0.21, 0.085
    a = m._vert((-w / 2, -h / 2, 0), (0, 0, 1)); m.uv[a] = (0, 0)
    b = m._vert((w / 2, -h / 2, 0), (0, 0, 1)); m.uv[b] = (1, 0)
    c = m._vert((w / 2, h / 2, 0), (0, 0, 1)); m.uv[c] = (1, 1)
    d = m._vert((-w / 2, h / 2, 0), (0, 0, 1)); m.uv[d] = (0, 1)
    m._tri(a, b, c, 0)
    m._tri(a, c, d, 0)
    m.write_obj(os.path.join(OUT, "head_visor_screen.obj"), multi_material=False)


# =============================================================================== HEADS
def head_base(m, w=0.30, h=0.30, d=0.32, r=0.07, jaw=True, neck_r=0.06, chin_fwd=0.0, taper=0.92):
    """Common head shell: neck stack, cranium and a recessed face slot for the visor."""
    m.cyl((0, -0.11, -0.01), (0, 0.04, -0.01), neck_r, neck_r * 0.9, G, segs=16, bevel=0.008)
    for k in range(3):
        m.torus((0, -0.08 + k * 0.035, -0.01), neck_r + 0.004, 0.007, mat=G, u=18, v=6)
    m.cable([(-0.05, -0.1, -0.06), (-0.07, -0.02, -0.08), (-0.06, 0.05, -0.1)], 0.01)
    m.cable([(0.05, -0.1, -0.06), (0.07, -0.02, -0.08), (0.06, 0.05, -0.1)], 0.01)
    m.rbox((0, h * 0.5, -0.01), (w, h, d), r, A, taper=taper, bulge=0.04)
    # face slot surround (dark recess) - the emissive visor quad sits just in front of it
    m.rbox((0, FACE_Y, FACE_Z - 0.02), (0.24, 0.11, 0.05), 0.02, G)
    if jaw:
        m.rbox((0, 0.04, 0.12 + chin_fwd), (w * 0.72, 0.09, 0.12), 0.03, A, taper=1.1)
        m.vents((0, 0.045, 0.185 + chin_fwd), w * 0.45, 0.06, 3, mat=G)
    return m


def ear_pods(m, x=0.165, y=0.15, r=0.05, mat=G, glow=True):
    for sx in (-1, 1):
        m.cyl((x * sx - 0.02 * sx, y, -0.01), (x * sx + 0.03 * sx, y, -0.01), r, r * 0.85, mat, segs=16, bevel=0.008)
        if glow:
            m.cyl((x * sx + 0.03 * sx, y, -0.01), (x * sx + 0.036 * sx, y, -0.01), r * 0.55, r * 0.55, E, segs=12, cap0=False)


def make_heads():
    # Scrap Visor - riveted bucket helm, cheek plates
    m = head_base(Mesh(), r=0.05)
    ear_pods(m, glow=False)
    m.rbox((0, 0.29, -0.01), (0.22, 0.04, 0.26), 0.015, G)
    m.bolts([(x, 0.24, 0.155) for x in (-0.11, 0.11)], (0, 0, 1), 0.012)
    m.cyl((0.1, 0.3, -0.08), (0.12, 0.42, -0.1), 0.008, 0.005, G, segs=6)          # bent antenna
    m.sphere((0.12, 0.42, -0.1), 0.014, E, u=8, v=6)
    save(m, "head_classic")

    # Retro CRT-Box - square monitor head
    m = head_base(Mesh(), w=0.34, h=0.30, d=0.30, r=0.03, taper=1.0, jaw=False)
    m.rbox((0, 0.15, 0.135), (0.3, 0.24, 0.04), 0.02, G)
    m.rbox((0, 0.31, -0.03), (0.2, 0.03, 0.18), 0.01, G)
    m.vents((0, 0.15, -0.165), 0.24, 0.16, 6, mat=G)
    for sx in (-1, 1):
        m.cyl((0.13 * sx, 0.04, 0.15), (0.13 * sx, 0.04, 0.17), 0.018, 0.018, E, segs=10)
    save(m, "head_crt_retro")

    # Iron Cage Mask - welded bar grill over the face
    m = head_base(Mesh(), w=0.32, d=0.33)
    for x in (-0.09, -0.03, 0.03, 0.09):
        m.cyl((x, 0.03, 0.2), (x, 0.27, 0.2), 0.011, 0.011, G, segs=8)
    m.cyl((-0.13, 0.22, 0.2), (0.13, 0.22, 0.2), 0.012, 0.012, G, segs=8)
    m.cyl((-0.13, 0.06, 0.2), (0.13, 0.06, 0.2), 0.012, 0.012, G, segs=8)
    ear_pods(m, r=0.055)
    save(m, "head_cage")

    # Cyclops Optic - dome with one big lens above the visor
    m = head_base(Mesh(), w=0.29, r=0.11, taper=0.8)
    m.cyl((0, 0.25, 0.12), (0, 0.25, 0.2), 0.055, 0.06, G, segs=20, bevel=0.01)
    m.cyl((0, 0.25, 0.2), (0, 0.25, 0.205), 0.045, 0.045, E, segs=20, cap0=False)
    m.torus((0, 0.25, 0.195), 0.058, 0.008, axis=(0, 0, 1), mat=A, u=22, v=6)
    ear_pods(m)
    save(m, "head_cyclops")

    # Bullhorn Helm - curved horns
    m = head_base(Mesh(), w=0.32, r=0.06)
    for sx in (-1, 1):
        m.cable([(0.13 * sx, 0.24, 0.0), (0.24 * sx, 0.3, 0.02), (0.27 * sx, 0.42, 0.07), (0.23 * sx, 0.5, 0.12)], 0.028, A, segs=10)
        m.cyl((0.23 * sx, 0.5, 0.12), (0.21 * sx, 0.55, 0.15), 0.02, 0.004, G, segs=10)
    m.rbox((0, 0.3, 0.05), (0.18, 0.05, 0.2), 0.02, G, rot=(10, 0, 0))
    save(m, "head_horned")

    # Spark Mohawk - row of glowing fins
    m = head_base(Mesh(), w=0.29, r=0.08)
    for i in range(6):
        z = 0.12 - i * 0.055
        hgt = 0.08 + 0.02 * math.sin(i * 0.7)
        m.rbox((0, 0.31 + hgt / 2, z), (0.02, hgt, 0.045), 0.006, E, rot=(-18, 0, 0))
    ear_pods(m, r=0.045)
    save(m, "head_mohawk")

    # Ronin Crest - flared helmet brim and crest
    m = head_base(Mesh(), w=0.29, r=0.08)
    m.rbox((0, 0.27, -0.02), (0.44, 0.03, 0.36), 0.012, A, taper=0.8, rot=(-6, 0, 0))
    for sx in (-1, 1):
        m.rbox((0.17 * sx, 0.18, -0.03), (0.06, 0.18, 0.28), 0.02, A, rot=(0, 0, 18 * sx))
        m.rbox((0.08 * sx, 0.4, 0.13), (0.03, 0.17, 0.02), 0.006, G, rot=(0, 0, 28 * sx))
    m.sphere((0, 0.33, 0.14), 0.025, E, u=10, v=8)
    save(m, "head_samurai")

    # Valkyrie Wing - swept aero fins
    m = head_base(Mesh(), w=0.28, r=0.09, taper=0.85)
    for sx in (-1, 1):
        for k in range(3):
            m.rbox((0.16 * sx, 0.2 + k * 0.045, -0.06 - k * 0.04), (0.02, 0.035, 0.22 - k * 0.04), 0.008, A, rot=(-25 - k * 6, 12 * sx, 0))
        m.rbox((0.15 * sx, 0.2, 0.03), (0.012, 0.02, 0.09), 0.005, E, rot=(-20, 0, 0))
    save(m, "head_valkyrie")

    # Tesla Dome - capacitor crown with arc rings
    m = head_base(Mesh(), w=0.3, r=0.1, taper=0.82)
    m.sphere((0, 0.3, -0.02), (0.11, 0.07, 0.11), G, u=18, v=8, cut_bottom=1.0)
    m.cyl((0, 0.34, -0.02), (0, 0.45, -0.02), 0.012, 0.008, G, segs=8)
    m.sphere((0, 0.47, -0.02), 0.03, E, u=12, v=8)
    m.torus((0, 0.38, -0.02), 0.06, 0.007, mat=E, u=22, v=6)
    m.torus((0, 0.42, -0.02), 0.04, 0.006, mat=E, u=18, v=6)
    ear_pods(m, r=0.05)
    save(m, "head_tesla")

    # Arachnid Quad - four optic lenses
    m = head_base(Mesh(), w=0.31, r=0.07, taper=0.86)
    for (x, y) in ((-0.07, 0.27), (0.07, 0.27), (-0.12, 0.22), (0.12, 0.22)):
        m.cyl((x, y, 0.13), (x, y, 0.17), 0.026, 0.028, G, segs=14, bevel=0.005)
        m.cyl((x, y, 0.17), (x, y, 0.174), 0.02, 0.02, E, segs=14, cap0=False)
    m.rbox((0, 0.04, 0.17), (0.18, 0.05, 0.08), 0.02, G)
    for sx in (-1, 1):
        m.rbox((0.06 * sx, -0.0, 0.22), (0.025, 0.07, 0.03), 0.008, A, rot=(25, 0, 10 * sx))  # mandibles
    save(m, "head_arachnid")

    # Dreadnought Helm - massive siege helmet with heavy brow
    m = head_base(Mesh(), w=0.36, h=0.32, d=0.36, r=0.06, taper=0.95)
    m.rbox((0, 0.24, 0.12), (0.38, 0.07, 0.16), 0.025, A, rot=(14, 0, 0))
    for sx in (-1, 1):
        m.rbox((0.19 * sx, 0.14, -0.02), (0.06, 0.26, 0.34), 0.025, A)
        m.bolts([(0.22 * sx, y, z) for y in (0.06, 0.22) for z in (-0.1, 0.06)], (sx, 0, 0), 0.012)
    m.rbox((0, 0.34, -0.05), (0.06, 0.05, 0.3), 0.015, G)
    save(m, "head_overlord")

    # Apex Crown - layered premium plates and a crown fin array
    m = head_base(Mesh(), w=0.3, r=0.09, taper=0.84)
    for i, x in enumerate((-0.08, 0.0, 0.08)):
        hh = 0.13 if i == 1 else 0.09
        m.rbox((x, 0.3 + hh / 2, -0.03), (0.025, hh, 0.16), 0.008, A, rot=(-15, 0, -x * 160))
        m.rbox((x, 0.3 + hh * 0.75, -0.0), (0.01, hh * 0.4, 0.05), 0.004, E, rot=(-15, 0, -x * 160))
    for sx in (-1, 1):
        m.rbox((0.15 * sx, 0.16, 0.03), (0.04, 0.2, 0.24), 0.015, A, rot=(0, 10 * sx, 6 * sx))
        m.rbox((0.172 * sx, 0.16, 0.06), (0.006, 0.12, 0.08), 0.003, E)
    save(m, "head_apex")


# =============================================================================== TORSOS
def torso_base(m, chest_w=0.80, chest_h=0.40, chest_d=0.46, waist_w=0.42, taper=1.25, r=0.08, shear=0.03):
    """Abdomen, sculpted chest shell, collar and shoulder sockets shared by every torso."""
    m.cyl((0, -0.02, -0.02), (0, 0.26, -0.02), 0.105, 0.125, G, segs=20, bevel=0.015)        # abdomen core
    for k in range(2):
        w = 0.26 + k * 0.04
        m.rbox((0, 0.05 + k * 0.085, 0.05), (w, 0.07, 0.2), 0.03, A, bulge=0.08)            # ab plates
    for sx in (-1, 1):
        m.piston((0.12 * sx, 0.0, -0.05), (0.16 * sx, 0.27, -0.06), 0.02)                   # waist pistons
    top = 0.26 + chest_h
    m.rbox((0, 0.26 + chest_h / 2, -0.01), (chest_w / taper, chest_h, chest_d * 0.9), r, A,
           taper=taper, taper_z=1.08, shear_z=shear, bulge=0.06)
    # sculpted pectoral plates and lower rib plate give the chest depth
    for sx in (-1, 1):
        m.rbox((0.15 * sx * chest_w / 0.8, 0.26 + chest_h * 0.62, chest_d * 0.42 + shear * 0.6),
               (chest_w * 0.36, chest_h * 0.42, 0.07), 0.03, A, rot=(-8, 16 * sx, 3 * sx), bulge=0.05)
        m.rbox((chest_w * 0.47 * sx, 0.26 + chest_h * 0.45, 0.0), (0.06, chest_h * 0.6, chest_d * 0.65), 0.025, G)   # side ribs
    m.rbox((0, 0.26 + chest_h * 0.18, chest_d * 0.4), (chest_w * 0.55 / taper, chest_h * 0.22, 0.06), 0.025, G, rot=(10, 0, 0))
    m.cyl((0, top - 0.04, -0.02), (0, top + 0.04, -0.02), 0.09, 0.08, G, segs=18, bevel=0.01)          # collar
    for sx in (-1, 1):
        m.cyl((0.28 * sx, 0.55, 0), (0.44 * sx, 0.55, 0), 0.075, 0.07, G, segs=16, bevel=0.012)        # shoulder axle
        m.rbox((0.24 * sx, top - 0.02, -0.03), (0.2, 0.07, 0.3), 0.03, A, rot=(0, 0, -14 * sx))          # trapezius plates
    # back mount plate for the power core
    m.rbox((0, 0.4, -chest_d * 0.45), (0.34, 0.26, 0.06), 0.02, G)
    return m


def make_torsos():
    # Barrel Chassis - welded drum
    m = Mesh()
    torso_base(m, chest_w=0.74, taper=1.08, r=0.12)
    for y in (0.3, 0.52):
        m.rbox((0, y, 0.0), (0.72, 0.03, 0.48), 0.015, G)
    m.rbox((0, 0.42, 0.24), (0.2, 0.14, 0.03), 0.015, G)
    m.cyl((0, 0.42, 0.25), (0, 0.42, 0.27), 0.045, 0.045, E, segs=16)
    m.bolts([(x, 0.3, 0.245) for x in (-0.25, -0.12, 0.12, 0.25)], (0, 0, 1), 0.012)
    save(m, "torso_scrap")

    # Piston Ribcage - open frame with ribs and a glowing heart
    m = Mesh()
    m.cyl((0, -0.02, -0.02), (0, 0.66, -0.02), 0.08, 0.08, G, segs=16, bevel=0.01)
    torso_base(m, chest_w=0.5, chest_h=0.22, chest_d=0.2, taper=1.3, r=0.05, shear=0.0)
    for k in range(4):
        y = 0.28 + k * 0.08
        for sx in (-1, 1):
            m.cable([(0.02 * sx, y, -0.1), (0.24 * sx, y + 0.01, -0.02), (0.26 * sx, y, 0.12), (0.06 * sx, y - 0.01, 0.2)], 0.018, A, segs=8, steps=6)
    m.sphere((0, 0.42, 0.04), 0.08, E, u=16, v=12)
    for sx in (-1, 1):
        m.piston((0.16 * sx, 0.06, 0.06), (0.24 * sx, 0.52, 0.08), 0.024)
    save(m, "torso_ribcage")

    # Aero Frame - sleek V torso
    m = Mesh()
    torso_base(m, chest_w=0.86, chest_h=0.38, chest_d=0.4, taper=1.55, r=0.07, shear=0.05)
    for sx in (-1, 1):
        m.rbox((0.17 * sx, 0.46, 0.2), (0.22, 0.22, 0.03), 0.02, A, rot=(-10, 18 * sx, -8 * sx))
        m.rbox((0.12 * sx, 0.36, 0.22), (0.02, 0.18, 0.01), 0.004, E, rot=(-10, 0, 20 * sx))
    save(m, "torso_aero")

    # Bulldozer Hull - broad chest with a front bumper
    m = Mesh()
    torso_base(m, chest_w=0.92, chest_h=0.42, chest_d=0.5, taper=1.15, r=0.06)
    m.rbox((0, 0.32, 0.27), (0.62, 0.12, 0.08), 0.03, G)
    for x in (-0.22, 0.0, 0.22):
        m.rbox((x, 0.32, 0.32), (0.14, 0.06, 0.03), 0.012, A)
    m.vents((0, 0.5, 0.26), 0.36, 0.12, 4, mat=G)
    save(m, "torso_dozer")

    # Anvil Plate - ultra thick frontal slab
    m = Mesh()
    torso_base(m, chest_w=0.84, chest_h=0.42, chest_d=0.5, taper=1.18, r=0.05)
    m.rbox((0, 0.44, 0.27), (0.66, 0.36, 0.09), 0.03, A, taper=1.2)
    m.bolts([(x, y, 0.315) for x in (-0.26, 0.26) for y in (0.32, 0.56)], (0, 0, 1), 0.016)
    m.rbox((0, 0.44, 0.32), (0.2, 0.03, 0.01), 0.005, E)
    save(m, "torso_anvil")

    # Twin-Jet Chest - two intake turbines
    m = Mesh()
    torso_base(m, chest_w=0.84, chest_h=0.4, chest_d=0.46, taper=1.3, r=0.08)
    for sx in (-1, 1):
        c = (0.15 * sx, 0.45, 0.22)
        m.cyl(c, (c[0], c[1], 0.27), 0.1, 0.105, G, segs=24, bevel=0.01)
        m.torus((c[0], c[1], 0.27), 0.095, 0.012, axis=(0, 0, 1), mat=A, u=24, v=6)
        for k in range(8):
            a = k * math.pi / 4
            m.rbox((c[0] + math.cos(a) * 0.045, c[1] + math.sin(a) * 0.045, 0.26), (0.07, 0.016, 0.008), 0.003, G, rot=(0, 0, math.degrees(a) + 20))
        m.sphere((c[0], c[1], 0.265), 0.03, E, u=10, v=8)
    save(m, "torso_turbine")

    # Mantis Shell - segmented insect carapace
    m = Mesh()
    torso_base(m, chest_w=0.72, chest_h=0.36, chest_d=0.42, taper=1.5, r=0.09, shear=0.06)
    for k in range(4):
        m.rbox((0, 0.32 + k * 0.075, 0.2 + k * 0.012), (0.42 - k * 0.04, 0.05, 0.05), 0.02, A, rot=(-15, 0, 0))
    for sx in (-1, 1):
        m.rbox((0.22 * sx, 0.5, 0.12), (0.12, 0.24, 0.03), 0.012, A, rot=(-5, 30 * sx, -15 * sx))
        m.rbox((0.25 * sx, 0.44, 0.15), (0.01, 0.12, 0.01), 0.004, E, rot=(0, 30 * sx, -15 * sx))
    save(m, "torso_mantis")

    # Shogun Lamellar - layered horizontal plates
    m = Mesh()
    torso_base(m, chest_w=0.84, chest_h=0.42, chest_d=0.46, taper=1.25, r=0.06)
    for k in range(5):
        m.rbox((0, 0.28 + k * 0.07, 0.235), (0.62 + k * 0.03, 0.06, 0.05), 0.015, A, rot=(-8, 0, 0))
        m.rbox((0, 0.28 + k * 0.07 - 0.03, 0.26), (0.6 + k * 0.03, 0.006, 0.01), 0.002, G)
    m.rbox((0, 0.57, 0.27), (0.1, 0.05, 0.02), 0.01, E)
    save(m, "torso_shogun")

    # Furnace Boiler - riveted boiler with a glowing grate
    m = Mesh()
    torso_base(m, chest_w=0.84, chest_h=0.42, chest_d=0.5, taper=1.12, r=0.12)
    m.rbox((0, 0.4, 0.25), (0.3, 0.2, 0.05), 0.03, G)
    m.vents((0, 0.4, 0.28), 0.24, 0.15, 5, mat=E)
    m.bolts([(0.18 * math.cos(a), 0.4 + 0.13 * math.sin(a), 0.27) for a in [i * math.pi / 5 for i in range(10)]], (0, 0, 1), 0.01)
    for sx in (-1, 1):
        m.cyl((0.3 * sx, 0.6, -0.15), (0.32 * sx, 0.78, -0.18), 0.04, 0.035, G, segs=12, bevel=0.006)
    save(m, "torso_furnace")

    # Bank Vault Door - round vault wheel on the chest
    m = Mesh()
    torso_base(m, chest_w=0.9, chest_h=0.44, chest_d=0.52, taper=1.12, r=0.05)
    m.cyl((0, 0.45, 0.25), (0, 0.45, 0.3), 0.2, 0.19, G, segs=32, bevel=0.012)
    m.cyl((0, 0.45, 0.3), (0, 0.45, 0.33), 0.06, 0.05, A, segs=20, bevel=0.008)
    for k in range(6):
        a = k * math.pi / 3
        m.cyl((0, 0.45, 0.32), (math.cos(a) * 0.16, 0.45 + math.sin(a) * 0.16, 0.32), 0.012, 0.012, A, segs=8)
        m.sphere((math.cos(a) * 0.16, 0.45 + math.sin(a) * 0.16, 0.32), 0.02, A, u=8, v=6)
    m.torus((0, 0.45, 0.3), 0.18, 0.01, axis=(0, 0, 1), mat=E, u=32, v=6)
    save(m, "torso_vault")

    # Quantum Exo - armoured exo-frame with energy channels
    m = Mesh()
    torso_base(m, chest_w=0.84, chest_h=0.4, chest_d=0.44, taper=1.42, r=0.08, shear=0.05)
    for sx in (-1, 1):
        m.rbox((0.15 * sx, 0.46, 0.21), (0.24, 0.26, 0.04), 0.03, A, rot=(-8, 12 * sx, 0))
        m.rbox((0.04 * sx, 0.46, 0.24), (0.012, 0.3, 0.012), 0.005, E)
    m.cyl((0, 0.36, 0.22), (0, 0.36, 0.26), 0.04, 0.035, E, segs=6)
    save(m, "torso_exo")

    # Titan Aegis - championship plate armour with a chest crest
    m = Mesh()
    torso_base(m, chest_w=0.92, chest_h=0.44, chest_d=0.5, taper=1.35, r=0.07, shear=0.04)
    for sx in (-1, 1):
        m.rbox((0.17 * sx, 0.48, 0.24), (0.26, 0.24, 0.05), 0.03, A, rot=(-10, 14 * sx, 4 * sx))
        m.rbox((0.3 * sx, 0.32, 0.17), (0.1, 0.16, 0.04), 0.02, A, rot=(0, 30 * sx, 0))
    m.rbox((0, 0.4, 0.28), (0.1, 0.22, 0.04), 0.02, G, rot=(0, 0, 45))
    m.rbox((0, 0.4, 0.3), (0.05, 0.12, 0.01), 0.005, E, rot=(0, 0, 45))
    save(m, "torso_titan")


# =============================================================================== FISTS / ARMS
def fist(m, z0=0.27, w=0.2, h=0.19, L=0.2, armour=A, knuckle=G, thumb=True, finger_r=0.024):
    """Clenched mechanical fist: palm block, four curled finger rolls, knuckle guard, thumb."""
    cz = z0 + L / 2
    m.rbox((0, 0, cz - 0.01), (w, h, L * 0.9), 0.05, armour)
    fw = w * 0.92 / 4
    for i in range(4):
        x = -w * 0.46 + fw * (i + 0.5)
        m.rbox((x, 0.015, z0 + L * 0.92), (fw * 0.92, h * 0.6, 0.07), finger_r, knuckle)
        m.rbox((x, -0.055, z0 + L * 0.78), (fw * 0.9, 0.06, 0.08), finger_r, knuckle, rot=(35, 0, 0))
    m.rbox((0, 0.06, z0 + L * 0.95), (w * 1.02, 0.05, 0.05), 0.02, armour)                  # knuckle guard
    if thumb:
        m.rbox((-w * 0.52, -0.02, z0 + L * 0.6), (0.06, 0.07, 0.11), 0.025, knuckle, rot=(0, -25, -10))
    return cz


def forearm(m, L=0.27, w=0.17, h=0.17, armour=A, taper=1.0):
    m.sphere((0, 0, 0), 0.07, G, u=14, v=10)
    m.cyl((0, 0, 0.0), (0, 0, L), 0.06, 0.055, G, segs=14)
    m.rbox((0, 0.01, L * 0.55), (w, h, L * 0.8), 0.045, armour, rot=(90, 0, 0), taper=taper)
    m.piston((0.07, -0.05, 0.02), (0.07, -0.05, L * 0.95), 0.018)
    m.cable([(-0.05, -0.06, 0.02), (-0.07, -0.08, L * 0.5), (-0.05, -0.05, L)], 0.009)


def make_gloves():
    # Riveted - classic steel knuckles
    m = Mesh(); forearm(m); fist(m)
    m.bolts([(x, 0.087, 0.44) for x in (-0.06, 0, 0.06)], (0, 1, 0), 0.01)
    m.rbox((0, 0.095, 0.14), (0.1, 0.006, 0.12), 0.003, E)
    save(m, "glove_riveted")

    # Wrecking Ball - iron sphere fist
    m = Mesh(); forearm(m)
    m.sphere((0, 0, 0.4), 0.15, A, u=22, v=16)
    m.torus((0, 0, 0.4), 0.15, 0.015, axis=(1, 0, 0), mat=G, u=26, v=6)
    m.torus((0, 0, 0.4), 0.15, 0.015, axis=(0, 1, 0), mat=G, u=26, v=6)
    m.cyl((0, 0, 0.26), (0, 0, 0.29), 0.07, 0.08, G, segs=16)
    save(m, "glove_wreckball")

    # Buzzguard - round armoured cuff
    m = Mesh(); forearm(m); fist(m)
    m.cyl((0, 0, 0.17), (0, 0, 0.23), 0.15, 0.15, A, segs=28, bevel=0.012)
    m.torus((0, 0, 0.23), 0.13, 0.008, axis=(0, 0, 1), mat=E, u=28, v=6)
    save(m, "glove_buzzguard")

    # Volt Shock - coils wrapped around the forearm
    m = Mesh(); forearm(m, armour=G); fist(m)
    m.coil((0, 0, 0.03), (0, 0, 0.25), 0.1, 0.012, 5, mat=E)
    m.rbox((0, 0.07, 0.45), (0.16, 0.02, 0.03), 0.008, E)
    save(m, "glove_shock")

    # Piledriver - hydraulic ram behind a heavy block fist
    m = Mesh(); forearm(m, w=0.2, h=0.2)
    fist(m, w=0.24, h=0.22, L=0.22)
    for sx in (-1, 1):
        m.piston((0.11 * sx, 0.1, 0.03), (0.11 * sx, 0.1, 0.33), 0.03)
    m.rbox((0, 0, 0.5), (0.26, 0.24, 0.03), 0.01, G)
    save(m, "glove_piledriver")

    # Jackhammer - pneumatic barrel fist
    m = Mesh(); forearm(m)
    m.cyl((0, 0, 0.24), (0, 0, 0.44), 0.11, 0.11, A, segs=24, bevel=0.015)
    for k in range(3):
        m.torus((0, 0, 0.27 + k * 0.06), 0.112, 0.01, axis=(0, 0, 1), mat=G, u=24, v=6)
    m.cyl((0, 0, 0.44), (0, 0, 0.5), 0.07, 0.06, G, segs=16, bevel=0.01)
    for k in range(4):
        a = k * math.pi / 2 + math.pi / 4
        m.cyl((math.cos(a) * 0.035, math.sin(a) * 0.035, 0.5), (math.cos(a) * 0.035, math.sin(a) * 0.035, 0.52), 0.016, 0.014, A, segs=8)
    save(m, "glove_jackhammer")

    # Mantis Blade - slim fast fist with a forearm blade
    m = Mesh(); forearm(m, w=0.13, h=0.14, taper=0.85)
    fist(m, w=0.17, h=0.16, L=0.17)
    m.rbox((0.0, 0.1, 0.22), (0.015, 0.06, 0.4), 0.006, A, rot=(-6, 0, 0))
    m.rbox((0.0, 0.135, 0.22), (0.006, 0.01, 0.34), 0.003, E, rot=(-6, 0, 0))
    save(m, "glove_mantis")

    # Riot Buckler - forearm shield plate
    m = Mesh(); forearm(m); fist(m)
    m.rbox((0.11, 0.0, 0.17), (0.04, 0.3, 0.34), 0.02, A, rot=(0, 0, 0))
    m.rbox((0.135, 0.0, 0.17), (0.006, 0.2, 0.012), 0.003, E)
    m.bolts([(0.13, y, z) for y in (-0.11, 0.11) for z in (0.04, 0.3)], (1, 0, 0), 0.011)
    save(m, "glove_shield")

    # Magma Piston - superheated vents and glowing knuckles
    m = Mesh(); forearm(m, w=0.19, h=0.18)
    fist(m, knuckle=E)
    m.vents((0, 0.105, 0.14), 0.12, 0.003, 1, mat=G)
    for k in range(4):
        m.rbox((0, 0.098, 0.06 + k * 0.05), (0.11, 0.01, 0.02), 0.004, E)
    for sx in (-1, 1):
        m.cyl((0.09 * sx, 0.06, 0.02), (0.1 * sx, 0.12, -0.08), 0.025, 0.03, G, segs=12, bevel=0.005)
    save(m, "glove_magma")

    # Plasma Claw - three glowing claws
    m = Mesh(); forearm(m)
    m.rbox((0, 0, 0.33), (0.19, 0.16, 0.14), 0.04, A)
    for x in (-0.06, 0.0, 0.06):
        m.cyl((x, 0.0, 0.38), (x, -0.01, 0.52), 0.02, 0.006, E, segs=10)
        m.cyl((x, 0.0, 0.38), (x, 0.0, 0.41), 0.026, 0.026, G, segs=10)
    m.rbox((-0.1, -0.03, 0.36), (0.05, 0.05, 0.1), 0.02, G, rot=(0, -25, 0))
    save(m, "glove_plasmaclaw")

    # Gravity Orb - energy sphere caged in the fist
    m = Mesh(); forearm(m)
    m.sphere((0, 0, 0.4), 0.11, E, u=20, v=14)
    for k in range(4):
        a = k * math.pi / 2
        m.cable([(math.cos(a) * 0.06, math.sin(a) * 0.06, 0.26), (math.cos(a) * 0.15, math.sin(a) * 0.15, 0.38), (math.cos(a) * 0.08, math.sin(a) * 0.08, 0.53)], 0.016, A, segs=8, steps=6)
    m.torus((0, 0, 0.27), 0.08, 0.02, axis=(0, 0, 1), mat=G, u=20, v=8)
    save(m, "glove_gravity")

    # Titan Mega - oversized layered gauntlet
    m = Mesh(); forearm(m, w=0.21, h=0.21)
    fist(m, w=0.25, h=0.23, L=0.23)
    m.rbox((0, 0.1, 0.18), (0.24, 0.05, 0.3), 0.02, A, rot=(-4, 0, 0))
    m.rbox((0, 0.13, 0.18), (0.1, 0.01, 0.2), 0.004, E)
    for sx in (-1, 1):
        m.rbox((0.12 * sx, 0.0, 0.1), (0.04, 0.2, 0.16), 0.015, A)
    save(m, "glove_titan")


# =============================================================================== LEGS
def leg_base(m, thigh_w=0.17, shin_w=0.16, foot_w=0.16, foot_l=0.32, armour=A, knee_fwd=0.04, shin_armor=True, thigh_armor=True):
    """Hip joint at origin, knee at y=-0.42, ankle at y=-0.76, sole at y=-0.84."""
    m.cyl((0, -0.02, 0), (0, -0.4, knee_fwd * 0.5), 0.065, 0.055, G, segs=16)               # femur strut
    if thigh_armor:
        m.rbox((0, -0.2, 0.01), (thigh_w, 0.32, thigh_w * 1.15), 0.05, armour, taper=1.15, bulge=0.06)
    m.sphere((0, -0.42, knee_fwd), 0.07, G, u=14, v=10)                                        # knee
    m.rbox((0, -0.42, knee_fwd + 0.06), (0.11, 0.12, 0.06), 0.03, armour)                      # knee cap
    m.cyl((0, -0.44, knee_fwd), (0, -0.74, 0), 0.055, 0.045, G, segs=14)                       # tibia
    if shin_armor:
        m.rbox((0, -0.58, 0.02), (shin_w, 0.3, shin_w * 1.1), 0.045, armour, taper=1.25)
    m.piston((0, -0.35, -0.06), (0, -0.7, -0.05), 0.022)                                       # calf piston
    m.sphere((0, -0.76, 0), 0.05, G, u=12, v=8)                                                # ankle
    m.rbox((0, -0.8, 0.06), (foot_w, 0.08, foot_l), 0.03, armour, taper=0.9)                  # foot
    m.rbox((0, -0.835, 0.06), (foot_w * 1.04, 0.012, foot_l * 1.02), 0.005, G)                 # sole
    m.rbox((0, -0.8, -0.1), (foot_w * 0.8, 0.07, 0.06), 0.02, G)                               # heel


def make_legs():
    # Spring Struts - coil springs around the shins
    m = Mesh(); leg_base(m, shin_armor=False)
    m.coil((0, -0.46, 0.03), (0, -0.72, 0.0), 0.07, 0.012, 6, mat=G)
    m.rbox((0, -0.47, 0.02), (0.16, 0.04, 0.16), 0.015, A)
    save(m, "leg_spring")

    # Roller Skates - motor wheels under the feet
    m = Mesh(); leg_base(m)
    for z in (-0.06, 0.18):
        m.cyl((-0.09, -0.8, z), (0.09, -0.8, z), 0.045, 0.045, G, segs=18, bevel=0.01)
        m.cyl((-0.095, -0.8, z), (-0.09, -0.8, z), 0.02, 0.02, E, segs=10)
    save(m, "leg_wheels")

    # Sumo Pillars - wide heavy legs
    m = Mesh(); leg_base(m, thigh_w=0.23, shin_w=0.22, foot_w=0.22, foot_l=0.34)
    m.rbox((0, -0.66, 0.0), (0.25, 0.18, 0.25), 0.05, A, taper=1.15)
    save(m, "leg_sumo")

    # Hover Thrusters - thruster pods on the calves
    m = Mesh(); leg_base(m)
    m.cyl((0, -0.62, -0.1), (0, -0.72, -0.13), 0.05, 0.06, G, segs=16, bevel=0.008)
    m.cyl((0, -0.72, -0.13), (0, -0.725, -0.132), 0.045, 0.045, E, segs=16, cap0=False)
    m.rbox((0.085, -0.58, 0.02), (0.01, 0.18, 0.02), 0.004, E)
    save(m, "leg_hover")

    # Tread Stompers - tank tread boots
    m = Mesh(); leg_base(m, foot_w=0.2)
    m.rbox((0, -0.78, 0.06), (0.22, 0.12, 0.38), 0.05, G)
    for k in range(7):
        m.rbox((0, -0.84, -0.1 + k * 0.053), (0.23, 0.015, 0.03), 0.005, A)
    save(m, "leg_tread")

    # Raptor Reverse - digitigrade
    m = Mesh()
    m.cyl((0, -0.02, 0), (0, -0.36, 0.14), 0.065, 0.055, G, segs=16)
    m.rbox((0, -0.18, 0.08), (0.16, 0.32, 0.18), 0.05, A, rot=(-22, 0, 0))
    m.sphere((0, -0.38, 0.15), 0.07, G, u=14, v=10)
    m.cyl((0, -0.38, 0.15), (0, -0.66, -0.08), 0.05, 0.04, G, segs=14)
    m.rbox((0, -0.52, 0.03), (0.13, 0.28, 0.12), 0.04, A, rot=(38, 0, 0))
    m.piston((0, -0.3, 0.06), (0, -0.62, -0.12), 0.02)
    m.sphere((0, -0.68, -0.08), 0.05, G, u=12, v=8)
    m.cyl((0, -0.68, -0.08), (0, -0.8, 0.04), 0.04, 0.035, G, segs=12)
    m.rbox((0, -0.81, 0.1), (0.15, 0.06, 0.26), 0.025, A)
    for x in (-0.05, 0.05):
        m.rbox((x, -0.82, 0.25), (0.04, 0.04, 0.07), 0.015, G, rot=(20, 0, 0))
    save(m, "leg_reverse")

    # Aero Striders - slim servo legs
    m = Mesh(); leg_base(m, thigh_w=0.13, shin_w=0.12, foot_w=0.13)
    m.rbox((0.07, -0.58, 0.03), (0.008, 0.24, 0.015), 0.003, E)
    m.rbox((0, -0.2, 0.09), (0.04, 0.26, 0.02), 0.01, G)
    save(m, "leg_strider")

    # Shogun Hakama - armoured skirt plates
    m = Mesh(); leg_base(m)
    for k in range(3):
        m.rbox((0, -0.1 - k * 0.09, 0.0), (0.24 - k * 0.01, 0.1, 0.26), 0.02, A, rot=(0, 0, 0), taper=0.85)
    m.rbox((0, -0.28, 0.135), (0.1, 0.01, 0.01), 0.003, E)
    save(m, "leg_hakama")

    # Hydraulic Pistons - big exposed pistons
    m = Mesh(); leg_base(m, shin_armor=False)
    for x in (-0.07, 0.07):
        m.piston((x, -0.05, 0.05), (x, -0.4, 0.09), 0.03)
        m.piston((x, -0.46, 0.08), (x, -0.74, 0.04), 0.028)
    m.rbox((0, -0.6, 0.0), (0.12, 0.24, 0.1), 0.03, A)
    save(m, "leg_hydraulic")

    # Rocket Jetboots - rear rocket nozzles
    m = Mesh(); leg_base(m)
    m.cyl((0, -0.6, -0.11), (0, -0.78, -0.18), 0.045, 0.065, G, segs=16, bevel=0.008)
    m.cyl((0, -0.78, -0.18), (0, -0.785, -0.182), 0.055, 0.055, E, segs=16, cap0=False)
    m.rbox((0, -0.55, -0.09), (0.1, 0.12, 0.06), 0.02, A)
    save(m, "leg_jetboot")

    # Quantum Struts - energy rings
    m = Mesh(); leg_base(m)
    for y in (-0.2, -0.58):
        m.torus((0, y, 0.01), 0.12, 0.01, mat=E, u=26, v=6)
    m.rbox((0, -0.42, 0.115), (0.04, 0.04, 0.01), 0.005, E)
    save(m, "leg_quantum")

    # Apex Greaves - premium layered greaves
    m = Mesh(); leg_base(m, thigh_w=0.18, shin_w=0.17)
    m.rbox((0, -0.55, 0.08), (0.15, 0.22, 0.04), 0.02, A, rot=(-6, 0, 0))
    m.rbox((0, -0.15, 0.1), (0.15, 0.18, 0.04), 0.02, A, rot=(5, 0, 0))
    m.rbox((0, -0.55, 0.105), (0.01, 0.16, 0.005), 0.002, E, rot=(-6, 0, 0))
    m.rbox((0.095, -0.2, 0.0), (0.01, 0.18, 0.12), 0.004, E)
    save(m, "leg_apex")


# =============================================================================== POWER CORES (back-packs)
def core_mount(m):
    m.rbox((0, 0, 0.02), (0.28, 0.22, 0.05), 0.02, G)


def make_cores():
    # Lead Cell - battery pack
    m = Mesh(); core_mount(m)
    m.rbox((0, 0, -0.08), (0.26, 0.22, 0.14), 0.03, A)
    for x in (-0.07, 0.07):
        m.cyl((x, 0.11, -0.08), (x, 0.14, -0.08), 0.025, 0.02, G, segs=10)
    m.rbox((0, 0, -0.155), (0.14, 0.04, 0.01), 0.005, E)
    m.cable([(-0.1, 0.13, -0.08), (-0.14, 0.18, 0.0), (-0.1, 0.12, 0.05)], 0.012)
    save(m, "core_battery")

    # V8 Exhaust Pack - twin roaring stacks
    m = Mesh(); core_mount(m)
    m.rbox((0, -0.02, -0.07), (0.26, 0.18, 0.12), 0.03, A)
    for x in (-0.08, 0.08):
        m.cyl((x, 0.05, -0.08), (x, 0.32, -0.12), 0.035, 0.04, G, segs=16, bevel=0.006)
        m.cyl((x, 0.32, -0.12), (x, 0.322, -0.12), 0.03, 0.03, E, segs=14, cap0=False)
        m.torus((x, 0.2, -0.1), 0.042, 0.008, mat=A, u=16, v=6)
    save(m, "core_v8pipes")

    # Twin Volt Coils
    m = Mesh(); core_mount(m)
    for x in (-0.07, 0.07):
        m.cyl((x, -0.12, -0.08), (x, 0.16, -0.08), 0.045, 0.045, G, segs=16, bevel=0.008)
        m.coil((x, -0.09, -0.08), (x, 0.13, -0.08), 0.052, 0.008, 6, mat=E)
    m.rbox((0, 0.18, -0.08), (0.24, 0.04, 0.08), 0.015, A)
    save(m, "core_volt")

    # Kinetic Flywheel
    m = Mesh(); core_mount(m)
    m.cyl((0, 0, 0), (0, 0, -0.1), 0.17, 0.17, A, segs=32, bevel=0.012)
    m.torus((0, 0, -0.1), 0.13, 0.012, axis=(0, 0, 1), mat=E, u=30, v=6)
    for k in range(6):
        a = k * math.pi / 3
        m.rbox((math.cos(a) * 0.08, math.sin(a) * 0.08, -0.11), (0.1, 0.02, 0.02), 0.006, G, rot=(0, 0, math.degrees(a)))
    m.cyl((0, 0, -0.1), (0, 0, -0.13), 0.04, 0.035, G, segs=16)
    save(m, "core_flywheel")

    # Twin Thruster
    m = Mesh(); core_mount(m)
    m.rbox((0, 0.02, -0.06), (0.24, 0.2, 0.1), 0.03, A)
    for x in (-0.09, 0.09):
        m.cyl((x, 0.05, -0.1), (x, -0.2, -0.12), 0.05, 0.065, G, segs=18, bevel=0.008)
        m.cyl((x, -0.2, -0.12), (x, -0.205, -0.12), 0.055, 0.055, E, segs=16, cap0=False)
    save(m, "core_jetpack")

    # Tesla Arc Tower
    m = Mesh(); core_mount(m)
    m.rbox((0, -0.02, -0.06), (0.2, 0.18, 0.1), 0.03, A)
    m.cyl((0, 0.06, -0.08), (0, 0.42, -0.1), 0.03, 0.015, G, segs=12)
    for k, y in enumerate((0.16, 0.26, 0.35)):
        m.torus((0, y, -0.09), 0.07 - k * 0.015, 0.009, mat=E, u=20, v=6)
    m.sphere((0, 0.44, -0.1), 0.035, E, u=12, v=8)
    save(m, "core_teslatower")

    # Plasma Heart
    m = Mesh(); core_mount(m)
    m.cyl((0, 0, 0), (0, 0, -0.16), 0.13, 0.11, G, segs=24, bevel=0.012)
    m.sphere((0, 0, -0.16), 0.085, E, u=18, v=12)
    for k in range(4):
        a = k * math.pi / 2 + math.pi / 4
        m.cable([(math.cos(a) * 0.12, math.sin(a) * 0.12, -0.02), (math.cos(a) * 0.12, math.sin(a) * 0.12, -0.14), (math.cos(a) * 0.05, math.sin(a) * 0.05, -0.24)], 0.014, A, segs=8, steps=6)
    save(m, "core_plasma")

    # Shoulder Pods - twin ordnance packs over the shoulders
    m = Mesh(); core_mount(m)
    for x in (-0.22, 0.22):
        m.rbox((x, 0.2, -0.04), (0.16, 0.13, 0.24), 0.03, A, rot=(-12, 0, 0))
        for i in range(2):
            for j in range(2):
                m.cyl((x - 0.035 + i * 0.07, 0.19 + j * 0.05, 0.08), (x - 0.035 + i * 0.07, 0.19 + j * 0.05, 0.09), 0.018, 0.018, E, segs=10)
        m.cyl((x * 0.5, 0.05, -0.02), (x, 0.15, -0.04), 0.025, 0.025, G, segs=10)
    save(m, "core_pods")

    # Fusion Stack
    m = Mesh(); core_mount(m)
    for k in range(4):
        m.cyl((0, -0.12 + k * 0.08, -0.09), (0, -0.06 + k * 0.08, -0.09), 0.1 - k * 0.012, 0.1 - k * 0.012, A if k % 2 == 0 else G, segs=24, bevel=0.01)
        m.torus((0, -0.06 + k * 0.08, -0.09), 0.095 - k * 0.012, 0.006, mat=E, u=24, v=6)
    for x in (-0.12, 0.12):
        m.cyl((x, -0.05, -0.05), (x, 0.28, -0.1), 0.025, 0.03, G, segs=12, bevel=0.005)
    save(m, "core_fusion")

    # Halo Ring Core
    m = Mesh(); core_mount(m)
    m.rbox((0, 0, -0.06), (0.2, 0.2, 0.1), 0.04, A)
    m.cyl((0, 0.1, -0.08), (0, 0.38, -0.12), 0.015, 0.012, G, segs=8)
    m.torus((0, 0.46, -0.12), 0.16, 0.016, axis=(0, 0.3, 1), mat=E, u=36, v=8)
    m.torus((0, 0.46, -0.12), 0.16, 0.022, axis=(0, 0.3, 1), mat=G, u=36, v=8, arc_deg=60, start_deg=240)
    save(m, "core_halo")

    # Quantum Wings
    m = Mesh(); core_mount(m)
    m.rbox((0, 0, -0.06), (0.22, 0.22, 0.1), 0.04, A)
    for sx in (-1, 1):
        for k in range(3):
            m.rbox((0.22 * sx + 0.06 * k * sx, 0.12 - k * 0.07, -0.1), (0.3 - k * 0.06, 0.05, 0.02), 0.012, A, rot=(0, 0, 28 * sx - k * 12 * sx))
            m.rbox((0.22 * sx + 0.06 * k * sx, 0.12 - k * 0.07, -0.112), (0.24 - k * 0.06, 0.01, 0.004), 0.002, E, rot=(0, 0, 28 * sx - k * 12 * sx))
    save(m, "core_quantum")

    # Seraphim Wings - large feathered wing array
    m = Mesh(); core_mount(m)
    m.rbox((0, 0, -0.06), (0.24, 0.24, 0.1), 0.04, A)
    m.sphere((0, 0, -0.12), 0.05, E, u=14, v=10)
    for sx in (-1, 1):
        m.cyl((0.1 * sx, 0.06, -0.1), (0.32 * sx, 0.3, -0.14), 0.02, 0.014, G, segs=10)
        for k in range(5):
            L = 0.44 - k * 0.05
            ang = 70 - k * 22
            base = (0.12 * sx + 0.05 * k * sx, 0.1 + 0.05 * k, -0.12)
            c = (base[0] + math.cos(math.radians(ang)) * L * 0.5 * sx, base[1] + math.sin(math.radians(ang)) * L * 0.5 * 0.6, -0.14)
            m.rbox(c, (L, 0.05, 0.018), 0.012, A, rot=(0, 0, ang * 0.6 * sx))
            m.rbox((c[0], c[1] - 0.012, -0.152), (L * 0.85, 0.008, 0.004), 0.002, E, rot=(0, 0, ang * 0.6 * sx))
    save(m, "core_angelwings")


def main():
    os.makedirs(OUT, exist_ok=True)
    make_pelvis()
    make_shoulder_pad()
    make_upper_arm()
    make_visor_screen()
    make_heads()
    make_torsos()
    make_gloves()
    make_legs()
    make_cores()
    print("Robot part meshes written to", OUT)


if __name__ == "__main__":
    main()
