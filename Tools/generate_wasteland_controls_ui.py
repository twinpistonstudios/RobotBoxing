import math
import os
import random
from PIL import Image, ImageDraw, ImageFilter

ROOT = r"e:\Programlar\Unity\Projects\RobotBoxing\Assets\Art"
UI_DIR = os.path.join(ROOT, "UI")
QA_PATH = r"e:\Programlar\Unity\Projects\RobotBoxing\Tools\ui_controls_qa.png"


def chamfer_poly(w, h, c_tl, c_tr, c_br, c_bl, inset=0):
    x0, y0 = inset, inset
    x1, y1 = w - 1 - inset, h - 1 - inset
    return [
        (x0 + c_tl, y0),
        (x1 - c_tr, y0),
        (x1, y0 + c_tr),
        (x1, y1 - c_br),
        (x1 - c_br, y1),
        (x0 + c_bl, y1),
        (x0, y1 - c_bl),
        (x0, y0 + c_tl),
    ]


def paint_vertical_gradient(img, poly, top_rgba, bot_rgba):
    w, h = img.size
    mask = Image.new("L", (w, h), 0)
    ImageDraw.Draw(mask).polygon(poly, fill=255)
    grad = Image.new("RGBA", (w, h))
    gd = ImageDraw.Draw(grad)
    for y in range(h):
        t = y / max(1, h - 1)
        col = tuple(int(top_rgba[i] * (1 - t) + bot_rgba[i] * t) for i in range(4))
        gd.line([(0, y), (w, y)], fill=col)
    img.paste(grad, (0, 0), mask)


def draw_rivet(draw, cx, cy, r=5, col=(185, 168, 148, 220)):
    draw.ellipse([cx - r - 1, cy - r - 1, cx + r + 1, cy + r + 1], fill=(12, 10, 8, 220))
    draw.ellipse([cx - r, cy - r, cx + r, cy + r], fill=col, outline=(70, 58, 48, 220), width=1)
    draw.line([(cx - r + 2, cy - r + 2), (cx + r - 2, cy - r + 2)], fill=(255, 244, 226, 200), width=1)


def add_brushed_noise(img, seed=7, strength=10):
    rng = random.Random(seed)
    w, h = img.size
    px = img.load()
    for y in range(h):
        row_delta = rng.randint(-strength, strength)
        for x in range(w):
            r, g, b, a = px[x, y]
            if a < 10:
                continue
            d = row_delta + rng.randint(-strength // 2, strength // 2)
            px[x, y] = (
                max(0, min(255, r + d)),
                max(0, min(255, g + d)),
                max(0, min(255, b + d)),
                a,
            )


def generate_industrial_panel(filename, top_col, bot_col, border_col, highlight_col, accent_brackets=False):
    w, h = 256, 256
    img = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    outer = chamfer_poly(w, h, 22, 12, 22, 12, inset=3)
    paint_vertical_gradient(img, outer, top_col, bot_col)
    add_brushed_noise(img, seed=19 if not accent_brackets else 31, strength=6)

    d = ImageDraw.Draw(img)
    # Subtle steel plate seam lines
    for y in range(20, h - 20, 24):
        d.line([(18, y), (w - 18, y)], fill=(255, 220, 175, 10), width=1)

    d.polygon(outer, outline=border_col, width=4)
    inner = chamfer_poly(w, h, 18, 9, 18, 9, inset=9)
    d.polygon(inner, outline=(255, 228, 190, 34), width=2)
    d.line([(28, 4), (w - 16, 4)], fill=highlight_col, width=3)

    # Rivets at 4 steel plate corners
    for rx, ry in [(22, 22), (w - 22, 22), (22, h - 22), (w - 22, h - 22)]:
        draw_rivet(d, rx, ry, r=4, col=(165, 148, 130, 210))

    if accent_brackets:
        # Welded hazard corner plates
        d.line([(5, 54), (5, 24), (27, 5), (68, 5)], fill=highlight_col, width=5)
        d.line([(w - 68, h - 5), (w - 27, h - 5), (w - 5, h - 24), (w - 5, h - 54)], fill=highlight_col, width=5)

    img.save(os.path.join(UI_DIR, filename))


def generate_industrial_button(filename, is_primary):
    w, h = 256, 128
    img = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    poly = chamfer_poly(w, h, 18, 10, 18, 10, inset=2)

    if is_primary:
        # Neutral bright hammered steel so Unity Button color tinting pops vividly in orange, gold, red, cyan
        paint_vertical_gradient(img, poly, (248, 244, 238, 255), (178, 170, 162, 255))
        add_brushed_noise(img, seed=42, strength=7)
        d = ImageDraw.Draw(img)
        d.polygon(poly, outline=(255, 252, 246, 245), width=4)
        inner = chamfer_poly(w, h, 14, 7, 14, 7, inset=8)
        d.polygon(inner, outline=(60, 48, 40, 125), width=2)
        d.line([(22, 5), (w - 14, 5)], fill=(255, 255, 255, 255), width=4)
        # Subtle industrial hazard ticks along bottom edge
        for x in range(28, w - 28, 22):
            d.polygon([(x, h - 10), (x + 10, h - 10), (x + 6, h - 4), (x - 4, h - 4)], fill=(45, 36, 30, 90))
        for rx, ry in [(16, 16), (w - 16, 16), (16, h - 16), (w - 16, h - 16)]:
            draw_rivet(d, rx, ry, r=4, col=(235, 228, 220, 240))
    else:
        paint_vertical_gradient(img, poly, (196, 190, 184, 246), (126, 120, 114, 248))
        add_brushed_noise(img, seed=55, strength=6)
        d = ImageDraw.Draw(img)
        d.polygon(poly, outline=(245, 236, 224, 235), width=4)
        inner = chamfer_poly(w, h, 13, 6, 13, 6, inset=9)
        d.polygon(inner, outline=(255, 248, 235, 95), width=2)
        for rx, ry in [(16, 16), (w - 16, 16), (16, h - 16), (w - 16, h - 16)]:
            draw_rivet(d, rx, ry, r=3, col=(205, 198, 190, 220))

    img.save(os.path.join(UI_DIR, filename))


def generate_combat_keycap():
    """Octagonal riveted heavy industrial steel combat keycap (256x256)."""
    s = 256
    img = Image.new("RGBA", (s, s), (0, 0, 0, 0))
    outer = chamfer_poly(s, s, 44, 44, 44, 44, inset=6)
    paint_vertical_gradient(img, outer, (238, 232, 224, 255), (156, 148, 140, 255))
    add_brushed_noise(img, seed=91, strength=7)
    d = ImageDraw.Draw(img)
    d.polygon(outer, outline=(255, 248, 238, 250), width=6)

    inner = chamfer_poly(s, s, 38, 38, 38, 38, inset=18)
    paint_vertical_gradient(img, inner, (186, 180, 174, 255), (124, 118, 112, 255))
    d.polygon(inner, outline=(36, 28, 24, 190), width=4)
    d.line([(54, 10), (s - 54, 10)], fill=(255, 255, 255, 230), width=4)

    # 8 flange bolts
    for deg in range(22, 360, 45):
        rad = math.radians(deg)
        bx = int(s * 0.5 + math.cos(rad) * 106)
        by = int(s * 0.5 + math.sin(rad) * 106)
        draw_rivet(d, bx, by, r=5, col=(236, 224, 206, 245))

    img.save(os.path.join(UI_DIR, "ui_btn_combat_round.png"))


def generate_meters():
    w, h = 256, 64
    bg = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    poly = chamfer_poly(w, h, 10, 5, 10, 5, inset=2)
    paint_vertical_gradient(bg, poly, (22, 17, 14, 245), (34, 26, 22, 248))
    d = ImageDraw.Draw(bg)
    d.polygon(poly, outline=(120, 96, 76, 235), width=3)
    for x in range(20, w - 16, 16):
        d.line([(x, 8), (x, 15)], fill=(220, 190, 150, 75), width=1)
    bg.save(os.path.join(UI_DIR, "ui_bar_bg.png"))

    fill = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    fpoly = chamfer_poly(w, h, 8, 4, 8, 4, inset=4)
    paint_vertical_gradient(fill, fpoly, (255, 255, 255, 255), (206, 198, 188, 255))
    fd = ImageDraw.Draw(fill)
    for x in range(24, w - 16, 24):
        fd.line([(x, 8), (x - 8, h - 8)], fill=(255, 255, 255, 58), width=3)
    fd.line([(12, 7), (w - 10, 7)], fill=(255, 255, 255, 255), width=4)
    fill.save(os.path.join(UI_DIR, "ui_bar_fill.png"))


def generate_joystick():
    s = 512
    c = s // 2
    ring = Image.new("RGBA", (s, s), (0, 0, 0, 0))
    d = ImageDraw.Draw(ring)

    # Outer notched steel flange
    d.ellipse([10, 10, s - 10, s - 10], fill=(24, 19, 16, 232), outline=(180, 142, 92, 245), width=8)
    for deg in range(0, 360, 15):
        rad = math.radians(deg)
        r0 = 232 if deg % 45 == 0 else 238
        r1 = 248
        d.line([
            (c + math.cos(rad) * r0, c + math.sin(rad) * r0),
            (c + math.cos(rad) * r1, c + math.sin(rad) * r1),
        ], fill=(255, 165, 48, 235) if deg % 90 == 0 else (150, 130, 110, 160), width=6 if deg % 90 == 0 else 3)

    # Inner recessed steel track
    d.ellipse([44, 44, s - 44, s - 44], fill=(16, 13, 11, 210), outline=(92, 76, 62, 220), width=4)
    d.ellipse([108, 108, s - 108, s - 108], outline=(255, 142, 34, 90), width=3)
    d.ellipse([178, 178, s - 178, s - 178], outline=(255, 210, 150, 55), width=2)

    # 8 flange hex rivets around outer bezel
    for deg in range(22, 360, 45):
        rad = math.radians(deg)
        draw_rivet(d, int(c + math.cos(rad) * 218), int(c + math.sin(rad) * 218), r=7, col=(185, 168, 145, 235))

    # 4 directional furnace-amber chevrons
    d.polygon([(c, 56), (c - 22, 86), (c + 22, 86)], fill=(255, 148, 32, 240))
    d.polygon([(c, s - 56), (c - 22, s - 86), (c + 22, s - 86)], fill=(255, 148, 32, 240))
    d.polygon([(56, c), (86, c - 22), (86, c + 22)], fill=(255, 148, 32, 240))
    d.polygon([(s - 56, c), (s - 86, c - 22), (s - 86, c + 22)], fill=(255, 148, 32, 240))

    ring.save(os.path.join(UI_DIR, "ui_joystick_ring.png"))

    # Knurled heavy industrial joystick grip cap (256x256)
    ks = 256
    kc = ks // 2
    knob = Image.new("RGBA", (ks, ks), (0, 0, 0, 0))
    kd = ImageDraw.Draw(knob)
    kd.ellipse([8, 8, ks - 8, ks - 8], fill=(64, 56, 50, 250), outline=(235, 198, 138, 255), width=8)
    kd.ellipse([26, 26, ks - 26, ks - 26], fill=(38, 32, 28, 255), outline=(145, 126, 108, 220), width=4)

    # Subtle knurled diamond grip inside collar
    grip_mask = Image.new("L", (ks, ks), 0)
    ImageDraw.Draw(grip_mask).ellipse([32, 32, ks - 32, ks - 32], fill=255)
    grip_layer = Image.new("RGBA", (ks, ks), (0, 0, 0, 0))
    gd = ImageDraw.Draw(grip_layer)
    for off in range(-ks, ks * 2, 16):
        gd.line([(off, 0), (off + ks, ks)], fill=(255, 225, 185, 28), width=2)
        gd.line([(off + ks, 0), (off, ks)], fill=(0, 0, 0, 55), width=2)
    knob.paste(grip_layer, (0, 0), grip_mask)

    kd = ImageDraw.Draw(knob)
    for deg in range(0, 360, 60):
        rad = math.radians(deg)
        draw_rivet(kd, int(kc + math.cos(rad) * 86), int(kc + math.sin(rad) * 86), r=5, col=(210, 195, 175, 245))
    kd.ellipse([78, 78, ks - 78, ks - 78], fill=(42, 34, 28, 255), outline=(255, 148, 32, 255), width=6)
    kd.ellipse([98, 98, ks - 98, ks - 98], fill=(255, 148, 32, 255), outline=(255, 232, 180, 240), width=3)
    knob.save(os.path.join(UI_DIR, "ui_joystick_knob.png"))

    # Directional tilt glow wedge pointing Up (+Y) so rotating Z points along stick tilt
    gs = 256
    gc = gs // 2
    glow = Image.new("RGBA", (gs, gs), (0, 0, 0, 0))
    gd = ImageDraw.Draw(glow)
    gd.pieslice([14, 14, gs - 14, gs - 14], start=232, end=308, fill=(255, 152, 38, 175))
    gd.pieslice([34, 34, gs - 34, gs - 34], start=244, end=296, fill=(255, 212, 110, 210))
    glow = glow.filter(ImageFilter.GaussianBlur(radius=6))
    # Punch out center so only outer ring glows
    cut = Image.new("L", (gs, gs), 255)
    ImageDraw.Draw(cut).ellipse([gc - 56, gc - 56, gc + 56, gc + 56], fill=0)
    r, g, b, a = glow.split()
    px_a = a.load()
    px_c = cut.load()
    for y in range(gs):
        for x in range(gs):
            px_a[x, y] = (px_a[x, y] * px_c[x, y]) // 255
    glow = Image.merge("RGBA", (r, g, b, a))
    glow.save(os.path.join(UI_DIR, "ui_joystick_glow.png"))


def _new_icon():
    return Image.new("RGBA", (128, 128), (0, 0, 0, 0))


def generate_combat_icons():
    W = (255, 255, 255, 255)
    DIM = (255, 255, 255, 165)

    # 1. JAB: Fast straight mechanical knuckle fist + speed streaks
    im = _new_icon(); d = ImageDraw.Draw(im)
    d.line([(12, 46), (38, 46)], fill=DIM, width=6)
    d.line([(8, 64), (42, 64)], fill=W, width=7)
    d.line([(14, 82), (38, 82)], fill=DIM, width=6)
    d.rounded_rectangle([46, 38, 110, 90], radius=14, fill=W)
    d.polygon([(92, 32), (118, 48), (118, 80), (92, 96)], fill=W)
    d.rectangle([52, 46, 70, 82], fill=(30, 30, 30, 120))
    im.save(os.path.join(UI_DIR, "ui_icon_jab.png"))

    # 2. HOOK: Sweeping curved arc + fist head
    im = _new_icon(); d = ImageDraw.Draw(im)
    d.arc([14, 24, 110, 114], start=175, end=330, fill=W, width=14)
    d.rounded_rectangle([76, 40, 114, 78], radius=10, fill=W)
    d.polygon([(18, 84), (38, 70), (42, 96)], fill=DIM)
    im.save(os.path.join(UI_DIR, "ui_icon_hook.png"))

    # 3. UPPERCUT: Rising fist + upward shock arrow
    im = _new_icon(); d = ImageDraw.Draw(im)
    d.line([(64, 112), (64, 48)], fill=DIM, width=14)
    d.polygon([(64, 12), (32, 48), (96, 48)], fill=W)
    d.rounded_rectangle([42, 48, 86, 86], radius=10, fill=W)
    im.save(os.path.join(UI_DIR, "ui_icon_upper.png"))

    # 4. GUARD: Heavy riveted iron shield
    im = _new_icon(); d = ImageDraw.Draw(im)
    shield = [(64, 14), (108, 28), (104, 74), (64, 116), (24, 74), (20, 28)]
    d.polygon(shield, fill=W)
    inner_s = [(64, 28), (94, 38), (90, 70), (64, 98), (38, 70), (34, 38)]
    d.polygon(inner_s, fill=(255, 255, 255, 0), outline=(25, 25, 25, 165), width=6)
    d.line([(64, 32), (64, 94)], fill=(25, 25, 25, 140), width=5)
    im.save(os.path.join(UI_DIR, "ui_icon_guard.png"))

    # 5. SLIP LEFT: Double left weave chevrons
    im = _new_icon(); d = ImageDraw.Draw(im)
    d.polygon([(20, 64), (58, 26), (72, 26), (36, 64), (72, 102), (58, 102)], fill=W)
    d.polygon([(58, 64), (92, 32), (108, 32), (74, 64), (108, 96), (92, 96)], fill=DIM)
    im.save(os.path.join(UI_DIR, "ui_icon_slip_l.png"))

    # 6. SLIP RIGHT: Double right weave chevrons
    im = _new_icon(); d = ImageDraw.Draw(im)
    d.polygon([(108, 64), (70, 26), (56, 26), (92, 64), (56, 102), (70, 102)], fill=W)
    d.polygon([(70, 64), (36, 32), (20, 32), (54, 64), (20, 96), (36, 96)], fill=DIM)
    im.save(os.path.join(UI_DIR, "ui_icon_slip_r.png"))

    # 7. DASH: Thruster lightning bolt / forward surge
    im = _new_icon(); d = ImageDraw.Draw(im)
    d.polygon([(74, 14), (30, 68), (62, 68), (50, 114), (98, 56), (66, 56)], fill=W)
    d.line([(14, 48), (34, 48)], fill=DIM, width=6)
    d.line([(10, 82), (36, 82)], fill=DIM, width=6)
    im.save(os.path.join(UI_DIR, "ui_icon_dash.png"))

    # 8. PART SKILL: Industrial grappling meat-hook + gear spark
    im = _new_icon(); d = ImageDraw.Draw(im)
    d.arc([24, 24, 104, 104], start=35, end=275, fill=W, width=14)
    d.polygon([(64, 10), (96, 32), (62, 46)], fill=W)
    d.line([(20, 108), (52, 76)], fill=W, width=12)
    d.ellipse([48, 52, 76, 80], fill=DIM)
    im.save(os.path.join(UI_DIR, "ui_icon_partskill.png"))

    # 9. LOCK-ON: Precision iron crosshair reticle
    im = _new_icon(); d = ImageDraw.Draw(im)
    d.ellipse([24, 24, 104, 104], outline=W, width=8)
    d.ellipse([54, 54, 74, 74], fill=W)
    d.line([(64, 8), (64, 34)], fill=W, width=8)
    d.line([(64, 94), (64, 120)], fill=W, width=8)
    d.line([(8, 64), (34, 64)], fill=W, width=8)
    d.line([(94, 64), (120, 64)], fill=W, width=8)
    im.save(os.path.join(UI_DIR, "ui_icon_lockon.png"))

    # 10. SKILL TREE: Interlocked industrial gears / node network
    im = _new_icon(); d = ImageDraw.Draw(im)
    d.line([(64, 24), (30, 96)], fill=DIM, width=8)
    d.line([(64, 24), (98, 96)], fill=DIM, width=8)
    d.line([(30, 96), (98, 96)], fill=DIM, width=6)
    for nx, ny, rr in [(64, 26, 18), (30, 96, 16), (98, 96, 16), (64, 68, 13)]:
        d.ellipse([nx - rr, ny - rr, nx + rr, ny + rr], fill=W)
        d.ellipse([nx - rr // 2, ny - rr // 2, nx + rr // 2, ny + rr // 2], fill=(20, 20, 20, 180))
    im.save(os.path.join(UI_DIR, "ui_icon_skilltree.png"))


def build_qa_sheet():
    names = [
        "ui_panel_rounded.png", "ui_panel_accent.png", "ui_button_primary.png", "ui_button_secondary.png",
        "ui_btn_combat_round.png", "ui_joystick_ring.png", "ui_joystick_knob.png", "ui_joystick_glow.png",
        "ui_icon_jab.png", "ui_icon_hook.png", "ui_icon_upper.png", "ui_icon_guard.png",
        "ui_icon_slip_l.png", "ui_icon_slip_r.png", "ui_icon_dash.png", "ui_icon_partskill.png",
    ]
    cols = 4
    rows = 4
    cell = 160
    sheet = Image.new("RGBA", (cols * cell, rows * cell), (28, 22, 18, 255))
    for i, nm in enumerate(names):
        p = os.path.join(UI_DIR, nm)
        if not os.path.exists(p):
            continue
        src = Image.open(p).convert("RGBA")
        src.thumbnail((cell - 20, cell - 20), Image.Resampling.LANCZOS)
        r = i // cols
        c = i % cols
        ox = c * cell + (cell - src.width) // 2
        oy = r * cell + (cell - src.height) // 2
        sheet.paste(src, (ox, oy), src)
    sheet.save(QA_PATH)


if __name__ == "__main__":
    os.makedirs(UI_DIR, exist_ok=True)
    generate_industrial_panel("ui_panel_rounded.png", (30, 23, 19, 245), (16, 12, 10, 250), (140, 108, 78, 235), (255, 162, 52, 230), accent_brackets=False)
    generate_industrial_panel("ui_panel_accent.png", (36, 26, 20, 248), (18, 13, 10, 252), (225, 162, 58, 248), (255, 140, 32, 255), accent_brackets=True)
    generate_industrial_button("ui_button_primary.png", is_primary=True)
    generate_industrial_button("ui_button_secondary.png", is_primary=False)
    generate_combat_keycap()
    generate_meters()
    generate_joystick()
    generate_combat_icons()
    build_qa_sheet()
    print("Generated Wasteland-Industrial UI kit, combat icons, and QA sheet:", QA_PATH)
