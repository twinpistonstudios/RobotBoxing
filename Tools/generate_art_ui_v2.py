import math
import os
import random
from PIL import Image, ImageDraw, ImageFilter

ROOT = r"e:\Programlar\Unity\Projects\RobotBoxing\Assets\Art"
UI_DIR = os.path.join(ROOT, "UI")
TEX_DIR = os.path.join(ROOT, "Textures")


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


def generate_chamfer_panel(filename, fill_top, fill_bot, border_col, highlight_col, corner_brackets=False):
    w, h = 256, 256
    img = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    outer = chamfer_poly(w, h, 24, 10, 24, 10, inset=2)
    paint_vertical_gradient(img, outer, fill_top, fill_bot)

    draw = ImageDraw.Draw(img)
    # Subtle micro-grid scanlines for smart-glass telemetry depth
    for y in range(14, h - 14, 12):
        draw.line([(16, y), (w - 16, y)], fill=(255, 255, 255, 7), width=1)

    draw.polygon(outer, outline=border_col, width=3)
    inner = chamfer_poly(w, h, 22, 9, 22, 9, inset=7)
    draw.polygon(inner, outline=(255, 255, 255, 22), width=1)

    # Top metallic specular hairline along upper chamfer edge
    draw.line([(28, 3), (w - 14, 3)], fill=highlight_col, width=3)

    if corner_brackets:
        # Sharp tech brackets on top-left and bottom-right corners
        draw.line([(4, 48), (4, 24), (26, 4), (62, 4)], fill=highlight_col, width=4)
        draw.line([(w - 62, h - 4), (w - 26, h - 4), (w - 4, h - 24), (w - 4, h - 48)], fill=highlight_col, width=4)

    img.save(os.path.join(UI_DIR, filename))


def generate_chamfer_button(filename, is_primary):
    w, h = 256, 128
    img = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    poly = chamfer_poly(w, h, 20, 8, 20, 8, inset=2)

    if is_primary:
        # Bright neutral white gradient so Unity Button color tinting stays clean & vivid
        paint_vertical_gradient(img, poly, (245, 249, 255, 255), (186, 202, 222, 255))
        d = ImageDraw.Draw(img)
        d.line([(24, 5), (w - 12, 5)], fill=(255, 255, 255, 255), width=4)
        d.polygon(poly, outline=(255, 255, 255, 235), width=3)
        inner = chamfer_poly(w, h, 18, 7, 18, 7, inset=7)
        d.polygon(inner, outline=(255, 255, 255, 90), width=1)
    else:
        # Frosted dark-slate glass with crisp glowing rim for modern secondary buttons
        paint_vertical_gradient(img, poly, (210, 222, 240, 240), (145, 162, 188, 240))
        d = ImageDraw.Draw(img)
        d.polygon(poly, outline=(255, 255, 255, 250), width=4)
        inner = chamfer_poly(w, h, 17, 6, 17, 6, inset=8)
        d.polygon(inner, outline=(255, 255, 255, 110), width=2)
        d.line([(24, 5), (w - 14, 5)], fill=(255, 255, 255, 220), width=3)

    img.save(os.path.join(UI_DIR, filename))


def generate_meters():
    w, h = 256, 64
    bg = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    poly = chamfer_poly(w, h, 10, 4, 10, 4, inset=2)
    paint_vertical_gradient(bg, poly, (14, 20, 34, 240), (22, 30, 48, 245))
    d = ImageDraw.Draw(bg)
    d.polygon(poly, outline=(72, 112, 156, 210), width=2)
    bg.save(os.path.join(UI_DIR, "ui_bar_bg.png"))

    fill = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    fpoly = chamfer_poly(w, h, 8, 3, 8, 3, inset=4)
    paint_vertical_gradient(fill, fpoly, (255, 255, 255, 255), (205, 225, 245, 255))
    fd = ImageDraw.Draw(fill)
    for x in range(28, w - 16, 28):
        fd.line([(x, 8), (x - 6, h - 8)], fill=(255, 255, 255, 55), width=2)
    fd.line([(14, 6), (w - 10, 6)], fill=(255, 255, 255, 255), width=3)
    fill.save(os.path.join(UI_DIR, "ui_bar_fill.png"))


def generate_joystick():
    s = 256
    ring = Image.new("RGBA", (s, s), (0, 0, 0, 0))
    d = ImageDraw.Draw(ring)
    c = s // 2
    d.ellipse([10, 10, s - 10, s - 10], fill=(12, 19, 34, 175), outline=(45, 215, 255, 230), width=5)
    d.ellipse([26, 26, s - 26, s - 26], outline=(45, 215, 255, 95), width=2)
    d.ellipse([76, 76, s - 76, s - 76], outline=(255, 255, 255, 55), width=2)
    # 4 directional tactical chevrons
    d.polygon([(c, 18), (c - 12, 34), (c + 12, 34)], fill=(45, 215, 255, 210))
    d.polygon([(c, s - 18), (c - 12, s - 34), (c + 12, s - 34)], fill=(45, 215, 255, 210))
    d.polygon([(18, c), (34, c - 12), (34, c + 12)], fill=(45, 215, 255, 210))
    d.polygon([(s - 18, c), (s - 34, c - 12), (s - 34, c + 12)], fill=(45, 215, 255, 210))
    ring.save(os.path.join(UI_DIR, "ui_joystick_ring.png"))

    ks = 128
    knob = Image.new("RGBA", (ks, ks), (0, 0, 0, 0))
    kd = ImageDraw.Draw(knob)
    kd.ellipse([6, 6, ks - 6, ks - 6], fill=(220, 236, 252, 240), outline=(45, 215, 255, 255), width=6)
    kd.ellipse([22, 22, ks - 22, ks - 22], fill=(28, 44, 72, 255), outline=(140, 235, 255, 235), width=3)
    kd.ellipse([44, 44, ks - 44, ks - 44], fill=(60, 225, 255, 255))
    knob.save(os.path.join(UI_DIR, "ui_joystick_knob.png"))


def generate_logo_badge():
    s = 256
    img = Image.new("RGBA", (s, s), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    cx, cy = s // 2, s // 2
    hex_pts = [
        (cx + int(112 * math.cos(math.radians(60 * i - 90))), cy + int(112 * math.sin(math.radians(60 * i - 90))))
        for i in range(6)
    ]
    d.polygon(hex_pts, fill=(14, 22, 38, 255), outline=(255, 192, 42, 255), width=8)
    inner_pts = [
        (cx + int(94 * math.cos(math.radians(60 * i - 90))), cy + int(94 * math.sin(math.radians(60 * i - 90))))
        for i in range(6)
    ]
    d.polygon(inner_pts, outline=(36, 215, 255, 220), width=3)
    # Angular metallic fist core
    d.rounded_rectangle([cx - 48, cy - 30, cx + 48, cy + 44], radius=14, fill=(232, 240, 252, 255), outline=(24, 34, 52, 255), width=5)
    for kx in (-32, -11, 11, 32):
        d.rounded_rectangle([cx + kx - 9, cy - 58, cx + kx + 9, cy - 22], radius=4, fill=(255, 196, 48, 255), outline=(20, 28, 44, 255), width=4)
    d.rectangle([cx - 32, cy + 40, cx + 32, cy + 68], fill=(36, 215, 255, 255), outline=(20, 28, 44, 255), width=4)
    img.save(os.path.join(UI_DIR, "ui_logo_badge.png"))


def generate_environment_textures():
    # 1. Tactical Championship Ring Canvas (with Sweet-Spot concentric telemetry lines!)
    w = 1024
    rc = Image.new("RGBA", (w, w), (19, 28, 46, 255))
    d = ImageDraw.Draw(rc)
    random.seed(42)
    for i in range(0, w, 32):
        tone = 23 + (i // 32) % 2 * 4
        d.line([(i, 0), (i, w)], fill=(tone, 34, 56, 255), width=1)
        d.line([(0, i), (w, i)], fill=(tone, 34, 56, 255), width=1)

    d.rectangle([24, 24, w - 24, w - 24], outline=(235, 242, 255, 255), width=14)
    d.rectangle([56, 56, w - 56, w - 56], outline=(42, 195, 250, 220), width=5)
    # Corner red & cyan team corners
    d.polygon([(24, 24), (220, 24), (24, 220)], fill=(215, 48, 52, 255))
    d.polygon([(w - 24, w - 24), (w - 220, w - 24), (w - 24, w - 220)], fill=(32, 148, 245, 255))
    cx, cy = w // 2, w // 2
    # Subtle Sweet-Spot ring cues
    d.ellipse([cx - 350, cy - 350, cx + 350, cy + 350], outline=(45, 195, 245, 95), width=4)
    d.ellipse([cx - 235, cy - 235, cx + 235, cy + 235], fill=(15, 23, 40, 255), outline=(250, 190, 48, 255), width=12)
    d.ellipse([cx - 196, cy - 196, cx + 196, cy + 196], outline=(45, 215, 255, 240), width=5)
    d.rounded_rectangle([cx - 58, cy - 44, cx + 58, cy + 44], radius=18, fill=(250, 190, 48, 255), outline=(14, 18, 28, 255), width=6)
    for kx in (-38, -13, 13, 38):
        d.rounded_rectangle([cx + kx - 9, cy - 70, cx + kx + 9, cy - 30], radius=4, fill=(255, 225, 105, 255), outline=(14, 18, 28, 255), width=4)
    rc.save(os.path.join(TEX_DIR, "ring_canvas.png"))

    # 2. High-Tech Garage Foundry Floor
    gf = Image.new("RGBA", (w, w), (14, 19, 30, 255))
    gfd = ImageDraw.Draw(gf)
    for g in range(0, w, 64):
        col = (30, 44, 68, 255) if (g % 128 == 0) else (22, 32, 50, 255)
        gfd.line([(g, 0), (g, w)], fill=col, width=2)
        gfd.line([(0, g), (w, g)], fill=col, width=2)
    gfd.ellipse([220, 220, w - 220, w - 220], outline=(32, 208, 255, 255), width=10)
    gfd.ellipse([268, 268, w - 268, w - 268], outline=(255, 180, 40, 230), width=6)
    gfd.ellipse([340, 340, w - 340, w - 340], outline=(80, 160, 225, 120), width=3)
    gf.save(os.path.join(TEX_DIR, "garage_floor_grid.png"))

    # 3. Esports Stadium Jumbotron Billboard Texture
    bw, bh = 1024, 256
    bb = Image.new("RGBA", (bw, bh), (10, 16, 30, 255))
    bd = ImageDraw.Draw(bb)
    for y in range(0, bh, 8):
        bd.line([(0, y), (bw, y)], fill=(18, 32, 56, 255), width=2)
    bd.rectangle([8, 8, bw - 8, bh - 8], outline=(40, 215, 255, 255), width=6)
    bd.rectangle([18, 18, bw - 18, bh - 18], outline=(255, 178, 42, 220), width=3)
    # Stylized geometric sound/hype equalizer bars across the LED screen
    for idx, x in enumerate(range(48, bw - 48, 36)):
        bar_h = 34 + int(76 * abs(math.sin(idx * 0.45)))
        col = (40, 215, 255, 210) if idx % 3 != 0 else (255, 175, 42, 230)
        bd.rectangle([x, bh // 2 - bar_h // 2, x + 20, bh // 2 + bar_h // 2], fill=col)
    bd.polygon([(120, 44), (904, 44), (884, 78), (140, 78)], fill=(14, 24, 44, 235), outline=(40, 215, 255, 255), width=2)
    bd.polygon([(140, bh - 78), (884, bh - 78), (904, bh - 44), (120, bh - 44)], fill=(14, 24, 44, 235), outline=(255, 178, 42, 255), width=2)
    bb.save(os.path.join(TEX_DIR, "arena_billboard.png"))


if __name__ == "__main__":
    os.makedirs(UI_DIR, exist_ok=True)
    os.makedirs(TEX_DIR, exist_ok=True)
    generate_chamfer_panel("ui_panel_rounded.png", (18, 26, 44, 242), (10, 15, 26, 246), (72, 118, 168, 225), (45, 215, 255, 220), corner_brackets=False)
    generate_chamfer_panel("ui_panel_accent.png", (20, 32, 54, 245), (10, 16, 28, 248), (52, 205, 255, 245), (255, 192, 48, 255), corner_brackets=True)
    generate_chamfer_button("ui_button_primary.png", is_primary=True)
    generate_chamfer_button("ui_button_secondary.png", is_primary=False)
    generate_meters()
    generate_joystick()
    generate_logo_badge()
    generate_environment_textures()
    print("Generated modern chamfered esports UI kit & upgraded arena/garage art textures.")
