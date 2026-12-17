"""Generates the environment tilesheet template for Music World.

Outputs (next to --out):
  environment_tilesheet_template.png  actual size guide to paint over (tinted slots, grid, edge hints)
  environment_tilesheet_blank.png     same size, fully transparent, ready to paint on
  environment_tilesheet_guide.png     4x preview with every slot named, to keep open beside you

Usage:  python make_tilesheet_template.py --tile 32 --out ../Assets/_Project/Sprites/Environment
Needs Pillow (pip install pillow).
"""
import argparse
import os

from PIL import Image, ImageDraw, ImageFont

COLS, ROWS = 16, 16

# Sections: name, tint (RGB), top-left (col,row), size in tiles.
SECTIONS = [
    ("PAVEMENT", (150, 150, 160), (0, 0), (8, 4)),
    ("GRASS", (90, 160, 80), (8, 0), (8, 4)),
    ("COBBLES (market square)", (190, 160, 110), (0, 4), (8, 4)),
    ("ROAD", (70, 70, 80), (8, 4), (8, 4)),
    ("BUILDINGS", (170, 90, 70), (0, 8), (8, 4)),
    ("PROPS", (140, 100, 170), (8, 8), (8, 4)),
    ("SPARE (your own tiles)", (120, 120, 120), (0, 12), (16, 4)),
]

# Edge hints: the sides of a tile where the surface ends and the neighbour begins.
N, E, S, W = "N", "E", "S", "W"


def edge_set(ox, oy, surface):
    """3x3 edge block, 2x2 inner corners and 4 variants for a ground surface."""
    s = surface.lower()
    slots = [
        (f"{s}_edge_top_left", ox + 0, oy + 0, 1, 1, {N, W}),
        (f"{s}_edge_top", ox + 1, oy + 0, 1, 1, {N}),
        (f"{s}_edge_top_right", ox + 2, oy + 0, 1, 1, {N, E}),
        (f"{s}_edge_left", ox + 0, oy + 1, 1, 1, {W}),
        (f"{s}_fill", ox + 1, oy + 1, 1, 1, set()),
        (f"{s}_edge_right", ox + 2, oy + 1, 1, 1, {E}),
        (f"{s}_edge_bottom_left", ox + 0, oy + 2, 1, 1, {S, W}),
        (f"{s}_edge_bottom", ox + 1, oy + 2, 1, 1, {S}),
        (f"{s}_edge_bottom_right", ox + 2, oy + 2, 1, 1, {S, E}),
        # Inner corners: surface everywhere except one corner notch.
        (f"{s}_inner_top_left", ox + 3, oy + 0, 1, 1, {"NW"}),
        (f"{s}_inner_top_right", ox + 4, oy + 0, 1, 1, {"NE"}),
        (f"{s}_inner_bottom_left", ox + 3, oy + 1, 1, 1, {"SW"}),
        (f"{s}_inner_bottom_right", ox + 4, oy + 1, 1, 1, {"SE"}),
        (f"{s}_fill_variant_1", ox + 5, oy + 0, 1, 1, set()),
        (f"{s}_fill_variant_2", ox + 6, oy + 0, 1, 1, set()),
        (f"{s}_fill_variant_3", ox + 5, oy + 1, 1, 1, set()),
        (f"{s}_fill_variant_4", ox + 6, oy + 1, 1, 1, set()),
    ]
    return slots


def build_slots():
    slots = []
    slots += edge_set(0, 0, "Pavement")
    slots += [
        ("pavement_cracked", 3, 2, 1, 1, set()),
        ("pavement_drain_grate", 4, 2, 1, 1, set()),
        ("pavement_manhole", 5, 2, 1, 1, set()),
        ("pavement_tactile_paving", 6, 2, 1, 1, set()),
    ]
    slots += edge_set(8, 0, "Grass")
    slots += [
        ("grass_flowers", 11, 2, 1, 1, set()),
        ("grass_long", 12, 2, 1, 1, set()),
        ("grass_path_dirt", 13, 2, 1, 1, set()),
        ("grass_stones", 14, 2, 1, 1, set()),
    ]
    slots += edge_set(0, 4, "Cobbles")
    slots += [
        ("cobbles_worn", 3, 6, 1, 1, set()),
        ("cobbles_puddle", 4, 6, 1, 1, set()),
        ("cobbles_busking_spot", 5, 6, 1, 1, set()),
        ("cobbles_drain", 6, 6, 1, 1, set()),
    ]
    slots += [
        ("road_fill", 8, 4, 1, 1, set()),
        ("road_fill_variant", 9, 4, 1, 1, set()),
        ("road_kerb_top", 10, 4, 1, 1, {N}),
        ("road_kerb_bottom", 11, 4, 1, 1, {S}),
        ("road_kerb_left", 12, 4, 1, 1, {W}),
        ("road_kerb_right", 13, 4, 1, 1, {E}),
        ("road_centre_line_h", 8, 5, 1, 1, set()),
        ("road_centre_line_v", 9, 5, 1, 1, set()),
        ("road_manhole", 10, 5, 1, 1, set()),
        ("road_pothole", 11, 5, 1, 1, set()),
        ("road_double_yellow_top", 12, 5, 1, 1, {N}),
        ("road_double_yellow_bottom", 13, 5, 1, 1, {S}),
        ("road_zebra_crossing_h", 8, 6, 2, 1, set()),
        ("road_zebra_crossing_v", 10, 6, 1, 2, set()),
        ("road_give_way_lines", 11, 6, 1, 1, set()),
        ("road_drain_kerb", 12, 6, 1, 1, {N}),
    ]
    slots += [
        ("wall_roof_left", 0, 8, 1, 1, {N, W}),
        ("wall_roof_mid", 1, 8, 1, 1, {N}),
        ("wall_roof_right", 2, 8, 1, 1, {N, E}),
        ("wall_left", 0, 9, 1, 1, {W}),
        ("wall_window", 1, 9, 1, 1, set()),
        ("wall_right", 2, 9, 1, 1, {E}),
        ("wall_base_left", 0, 10, 1, 1, {S, W}),
        ("wall_door", 1, 10, 1, 1, {S}),
        ("wall_base_right", 2, 10, 1, 1, {S, E}),
        ("wall_plain", 3, 9, 1, 1, set()),
        ("wall_window_lit", 4, 9, 1, 1, set()),
        ("wall_base", 3, 10, 1, 1, {S}),
        ("wall_drainpipe", 4, 10, 1, 1, {S}),
        ("shopfront_2x2", 5, 8, 2, 2, {S}),
        ("cafe_awning_2x1", 5, 10, 2, 1, set()),
        ("wall_sign", 3, 8, 1, 1, set()),
        ("wall_poster", 4, 8, 1, 1, set()),
        ("wall_roof_chimney", 7, 8, 1, 1, {N}),
    ]
    slots += [
        ("bench_2x1", 8, 8, 2, 1, set()),
        ("lamp_post_1x2", 10, 8, 1, 2, set()),
        ("bin", 11, 8, 1, 1, set()),
        ("bollard", 12, 8, 1, 1, set()),
        ("planter", 13, 8, 1, 1, set()),
        ("market_stall_2x2", 14, 8, 2, 2, set()),
        ("tree_2x2", 8, 9, 2, 2, set()),
        ("phone_box_1x2", 11, 9, 1, 2, set()),
        ("bike_rack", 12, 9, 1, 1, set()),
        ("street_sign", 13, 9, 1, 1, set()),
        ("crate_stack", 12, 10, 1, 1, set()),
        ("flower_bed", 13, 10, 1, 1, set()),
        ("guitar_case_tips", 14, 10, 1, 1, set()),
        ("amp_speaker", 15, 10, 1, 1, set()),
        ("fountain_2x1", 8, 11, 2, 1, set()),
    ]
    return slots


def section_of(col, row):
    for name, tint, (sx, sy), (sw, sh) in SECTIONS:
        if sx <= col < sx + sw and sy <= row < sy + sh:
            return name, tint
    return None, (128, 128, 128)


def shade(rgb, f):
    return tuple(max(0, min(255, int(c * f))) for c in rgb)


def draw_template(t, slots):
    img = Image.new("RGBA", (COLS * t, ROWS * t), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    used = set()
    for name, c, r, w, h, edges in slots:
        _, tint = section_of(c, r)
        x0, y0, x1, y1 = c * t, r * t, (c + w) * t - 1, (r + h) * t - 1
        d.rectangle([x0, y0, x1, y1], fill=tint + (110,))
        band = max(2, t // 8)
        dark = shade(tint, 0.45) + (200,)
        if N in edges:
            d.rectangle([x0, y0, x1, y0 + band - 1], fill=dark)
        if S in edges:
            d.rectangle([x0, y1 - band + 1, x1, y1], fill=dark)
        if W in edges:
            d.rectangle([x0, y0, x0 + band - 1, y1], fill=dark)
        if E in edges:
            d.rectangle([x1 - band + 1, y0, x1, y1], fill=dark)
        for corner in edges & {"NW", "NE", "SW", "SE"}:
            cx = x0 if "W" in corner else x1 - band + 1
            cy = y0 if "N" in corner else y1 - band + 1
            d.rectangle([cx, cy, cx + band - 1, cy + band - 1], fill=dark)
        # Multi-tile slots: dashed inner lines show the tile cuts.
        for i in range(1, w):
            for y in range(y0, y1, 4):
                d.point((x0 + i * t, y), fill=(255, 255, 255, 140))
        for j in range(1, h):
            for x in range(x0, x1, 4):
                d.point((x, y0 + j * t), fill=(255, 255, 255, 140))
        d.rectangle([x0, y0, x1, y1], outline=(255, 255, 255, 200))
        for i in range(w):
            for j in range(h):
                used.add((c + i, r + j))
    # Spare cells: faint grid only.
    for c in range(COLS):
        for r in range(ROWS):
            if (c, r) not in used:
                d.rectangle([c * t, r * t, (c + 1) * t - 1, (r + 1) * t - 1], outline=(200, 200, 200, 70))
    return img


def wrap(text, font, width, d):
    words, lines, cur = text.replace("_", " ").split(), [], ""
    for wd in words:
        trial = (cur + " " + wd).strip()
        if d.textlength(trial, font=font) <= width or not cur:
            cur = trial
        else:
            lines.append(cur)
            cur = wd
    if cur:
        lines.append(cur)
    return lines


def draw_guide(template, t, slots, scale=4):
    big = template.resize((template.width * scale, template.height * scale), Image.NEAREST)
    head = 70
    img = Image.new("RGBA", (big.width, big.height + head + 170), (32, 32, 38, 255))
    img.alpha_composite(big, (0, head))
    d = ImageDraw.Draw(img)
    font_dir = "/usr/share/fonts/truetype/dejavu/"
    try:
        f_small = ImageFont.truetype(font_dir + "DejaVuSans.ttf", 15)
        f_sec = ImageFont.truetype(font_dir + "DejaVuSans-Bold.ttf", 18)
        f_title = ImageFont.truetype(font_dir + "DejaVuSans-Bold.ttf", 30)
    except OSError:
        f_small = f_sec = f_title = ImageFont.load_default()
    T = t * scale
    d.text((16, 18), f"Music World: environment tilesheet  ({COLS}x{ROWS} tiles of {t}x{t} px = {COLS*t}x{ROWS*t} px)",
           font=f_title, fill=(240, 240, 240))
    for name, c, r, w, h, _ in slots:
        x0, y0 = c * T, r * T + head
        lines = wrap(name, f_small, w * T - 10, d)
        ty = y0 + (h * T - len(lines) * 18) / 2
        for ln in lines:
            tw = d.textlength(ln, font=f_small)
            x = x0 + (w * T - tw) / 2
            d.text((x + 1, ty + 1), ln, font=f_small, fill=(0, 0, 0))
            d.text((x, ty), ln, font=f_small, fill=(255, 255, 255))
            ty += 18
    for name, tint, (sx, sy), (sw, sh) in SECTIONS:
        x, y = sx * T + 4, sy * T + head + 4
        tw = d.textlength(name, font=f_sec)
        d.rectangle([x, y, x + tw + 10, y + 24], fill=shade(tint, 0.5) + (255,))
        d.text((x + 5, y + 2), name, font=f_sec, fill=(255, 255, 255))
    ly = big.height + head + 16
    legend = [
        "Dark band on a side = that edge meets a different surface (kerb, grass verge, road). Paint the transition there.",
        "Small dark square in a corner = inner corner: the other surface only pokes into that corner.",
        "Dashed lines inside a big slot = where Unity cuts it into tiles. Draw the object across them.",
        "Grey grid with no tint = spare slots for anything else. Names here match the tile list in docs/Tilesheet.md.",
        "Paint on the blank PNG (or a new layer over the template), keep pixels inside their slot, export as PNG.",
    ]
    for ln in legend:
        d.text((16, ly), "\u2022 " + ln, font=f_small, fill=(220, 220, 220))
        ly += 28
    return img


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--tile", type=int, default=32, help="tile size in pixels (16, 32, 48, 64...)")
    ap.add_argument("--out", default=".", help="output folder")
    a = ap.parse_args()
    os.makedirs(a.out, exist_ok=True)
    slots = build_slots()
    tpl = draw_template(a.tile, slots)
    tpl.save(os.path.join(a.out, "environment_tilesheet_template.png"))
    Image.new("RGBA", tpl.size, (0, 0, 0, 0)).save(os.path.join(a.out, "environment_tilesheet_blank.png"))
    draw_guide(tpl, a.tile, slots, scale=max(1, 128 // a.tile)).save(
        os.path.join(a.out, "environment_tilesheet_guide.png"))
    with open(os.path.join(a.out, "tile_list.txt"), "w") as f:
        f.write("col,row,width,height,name   (col/row count from the top-left, in tiles)\n")
        for name, c, r, w, h, _ in slots:
            f.write(f"{c},{r},{w},{h},{name}\n")
    print(f"Wrote {len(slots)} slots at {a.tile}px to {a.out}")


if __name__ == "__main__":
    main()
