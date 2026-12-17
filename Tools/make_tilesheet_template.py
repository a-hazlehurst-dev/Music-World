"""Generates the environment tilesheet template for Music World.

Outputs (next to --out):
  environment_tilesheet_template.png  actual size guide to paint over (tinted slots, grid, edge hints)
  environment_tilesheet_template.svg  vector version: locked guide and label layers, empty "Your art" layer
  environment_tilesheet_blank.png     same size, fully transparent, ready to paint on
  environment_tilesheet_guide.png     preview with every slot named, to keep open beside you
  tile_list.txt                       every slot as col,row,width,height,name

Usage:  python Tools/make_tilesheet_template.py --out Art/Tilesheets   (--tile 128 is the default)
Needs Pillow (pip install pillow).
"""
import argparse
import os

from PIL import Image, ImageDraw, ImageFont

COLS, ROWS = 16, 16

# Section tints follow the bright pastel art style (the vector-mood-1-pastel mockup).
SECTIONS = [
    ("PAVEMENT", (226, 207, 186), (0, 0), (8, 4)),
    ("GRASS", (92, 186, 132), (8, 0), (8, 4)),
    ("COBBLES (market square)", (255, 208, 128), (0, 4), (8, 4)),
    ("ROAD", (122, 180, 196), (8, 4), (8, 4)),
    ("BUILDINGS", (245, 133, 107), (0, 8), (8, 4)),
    ("PROPS", (187, 171, 208), (8, 8), (8, 4)),
    ("SPARE (your own tiles)", (200, 190, 174), (0, 12), (16, 4)),
]
NAVY = (75, 80, 100)
CREAM = (255, 247, 230)

# Edge hints: the sides of a tile where the surface ends and the neighbour begins.
N, E, S, W = "N", "E", "S", "W"


def edge_set(ox, oy, surface):
    """3x3 edge block, 2x2 inner corners and 4 variants for a ground surface."""
    s = surface.lower()
    return [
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


def edge_rects(edges, x0, y0, sw, sh, band):
    """Rectangles (x, y, w, h) for the edge hints of one slot."""
    rects = []
    if N in edges:
        rects.append((x0, y0, sw, band))
    if S in edges:
        rects.append((x0, y0 + sh - band, sw, band))
    if W in edges:
        rects.append((x0, y0, band, sh))
    if E in edges:
        rects.append((x0 + sw - band, y0, band, sh))
    for corner in edges & {"NW", "NE", "SW", "SE"}:
        rects.append((x0 if "W" in corner else x0 + sw - band,
                      y0 if "N" in corner else y0 + sh - band, band, band))
    return rects


def draw_template(t, slots):
    img = Image.new("RGBA", (COLS * t, ROWS * t), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    band = max(2, t // 8)
    dash = max(4, t // 16)
    used = set()
    for name, c, r, w, h, edges in slots:
        _, tint = section_of(c, r)
        x0, y0, sw, sh = c * t, r * t, w * t, h * t
        x1, y1 = x0 + sw - 1, y0 + sh - 1
        d.rectangle([x0, y0, x1, y1], fill=tint + (150,))
        for x, y, rw, rh in edge_rects(edges, x0, y0, sw, sh, band):
            d.rectangle([x, y, x + rw - 1, y + rh - 1], fill=shade(tint, 0.6) + (230,))
        # Multi-tile slots: dashed inner lines show the tile cuts.
        for i in range(1, w):
            for y in range(y0, y1, dash * 2):
                d.line([(x0 + i * t, y), (x0 + i * t, y + dash - 1)], fill=NAVY + (160,))
        for j in range(1, h):
            for x in range(x0, x1, dash * 2):
                d.line([(x, y0 + j * t), (x + dash - 1, y0 + j * t)], fill=NAVY + (160,))
        d.rectangle([x0, y0, x1, y1], outline=NAVY + (200,), width=max(1, t // 64))
        used |= {(c + i, r + j) for i in range(w) for j in range(h)}
    # Spare cells: faint grid only.
    for c in range(COLS):
        for r in range(ROWS):
            if (c, r) not in used:
                d.rectangle([c * t, r * t, (c + 1) * t - 1, (r + 1) * t - 1], outline=NAVY + (70,))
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


def draw_guide(template, t, slots, scale=1):
    big = template.resize((template.width * scale, template.height * scale), Image.NEAREST)
    head = 90
    img = Image.new("RGBA", (big.width, big.height + head + 220), CREAM + (255,))
    img.alpha_composite(big, (0, head))
    d = ImageDraw.Draw(img)
    font_dir = "/usr/share/fonts/truetype/dejavu/"
    try:
        f_small = ImageFont.truetype(font_dir + "DejaVuSans.ttf", 19)
        f_sec = ImageFont.truetype(font_dir + "DejaVuSans-Bold.ttf", 24)
        f_title = ImageFont.truetype(font_dir + "DejaVuSans-Bold.ttf", 40)
    except OSError:
        f_small = f_sec = f_title = ImageFont.load_default()
    T = t * scale
    d.text((16, 18), f"Music World: environment tilesheet  ({COLS}x{ROWS} tiles of {t}x{t} px = "
                     f"{COLS * t}x{ROWS * t} px, Pixels Per Unit {t})", font=f_title, fill=NAVY)
    for name, c, r, w, h, _ in slots:
        x0, y0 = c * T, r * T + head
        lines = wrap(name, f_small, w * T - 12, d)
        ty = y0 + (h * T - len(lines) * 23) / 2
        if any((c, r) == origin for _, _, origin, _ in SECTIONS):
            ty += 18  # clear the section heading
        for ln in lines:
            x = x0 + (w * T - d.textlength(ln, font=f_small)) / 2
            d.text((x, ty), ln, font=f_small, fill=NAVY, stroke_width=2, stroke_fill=CREAM)
            ty += 23
    for name, tint, (sx, sy), _ in SECTIONS:
        x, y = sx * T + 6, sy * T + head + 6
        tw = d.textlength(name, font=f_sec)
        d.rectangle([x, y, x + tw + 10, y + 32], fill=NAVY)
        d.text((x + 5, y + 2), name, font=f_sec, fill=CREAM)
    ly = big.height + head + 16
    legend = [
        "Dark band on a side = that edge meets a different surface (kerb, grass verge, road). Draw the transition there.",
        "Small dark square in a corner = inner corner: the other surface only pokes into that corner.",
        "Dashed lines inside a big slot = where Unity cuts it into tiles. Draw the object straight across them.",
        "Grey grid with no tint = spare slots for anything else. Names match tile_list.txt and docs/Tilesheet.md.",
        "Draw on the 'Your art' layer of the SVG (or a layer above the PNG template), keep shapes inside their slot.",
        "Clean flat vector style: flat pastel fills, soft rounded shapes, navy for darks. Dusk is a tint in Unity, not new art.",
    ]
    for ln in legend:
        d.text((16, ly), "\u2022 " + ln, font=f_small, fill=NAVY)
        ly += 30
    return img


def esc(text):
    return text.replace("&", "&amp;").replace("<", "&lt;").replace(">", "&gt;")


def hexc(rgb):
    return "#%02x%02x%02x" % rgb


def draw_svg(t, slots):
    """Vector template for Inkscape / Illustrator / Affinity: guide and label layers plus an empty art layer."""
    W, H = COLS * t, ROWS * t
    band = max(2, t // 8)
    navy = hexc(NAVY)
    out = [
        f'<svg xmlns="http://www.w3.org/2000/svg" '
        f'xmlns:inkscape="http://www.inkscape.org/namespaces/inkscape" '
        f'xmlns:sodipodi="http://sodipodi.sourceforge.net/DTD/sodipodi-0.dtd" '
        f'width="{W}" height="{H}" viewBox="0 0 {W} {H}">',
        '<g id="guide" inkscape:groupmode="layer" inkscape:label="Guide (hide before export)" '
        'sodipodi:insensitive="true" opacity="0.6">',
    ]
    used = set()
    for name, c, r, w, h, edges in slots:
        _, tint = section_of(c, r)
        x0, y0, sw, sh = c * t, r * t, w * t, h * t
        out.append(f'<rect x="{x0}" y="{y0}" width="{sw}" height="{sh}" fill="{hexc(tint)}" '
                   f'stroke="{navy}" stroke-width="{max(1, t // 64)}"/>')
        for x, y, rw, rh in edge_rects(edges, x0, y0, sw, sh, band):
            out.append(f'<rect x="{x}" y="{y}" width="{rw}" height="{rh}" fill="{hexc(shade(tint, 0.6))}"/>')
        dash = f'stroke="{navy}" stroke-width="2" stroke-dasharray="{max(4, t // 16)}"'
        for i in range(1, w):
            out.append(f'<line x1="{x0 + i * t}" y1="{y0}" x2="{x0 + i * t}" y2="{y0 + sh}" {dash}/>')
        for j in range(1, h):
            out.append(f'<line x1="{x0}" y1="{y0 + j * t}" x2="{x0 + sw}" y2="{y0 + j * t}" {dash}/>')
        used |= {(c + i, r + j) for i in range(w) for j in range(h)}
    for c in range(COLS):
        for r in range(ROWS):
            if (c, r) not in used:
                out.append(f'<rect x="{c * t}" y="{r * t}" width="{t}" height="{t}" fill="none" '
                           f'stroke="{navy}" stroke-opacity="0.3"/>')
    out.append('</g>')
    out.append(f'<g id="labels" inkscape:groupmode="layer" inkscape:label="Labels (hide before export)" '
               f'sodipodi:insensitive="true" font-family="DejaVu Sans, Arial, sans-serif" fill="{navy}" '
               f'text-anchor="middle" font-size="{max(6, t // 10)}">')
    for name, c, r, w, h, _ in slots:
        out.append(f'<text x="{(c + w / 2) * t}" y="{(r + h / 2) * t}">{esc(name.replace("_", " "))}</text>')
    for name, _, (sx, sy), _ in SECTIONS:
        out.append(f'<text x="{sx * t + 6}" y="{sy * t + t // 6}" text-anchor="start" font-weight="bold" '
                   f'font-size="{max(7, t // 7)}">{esc(name)}</text>')
    out.append('</g>')
    out.append('<g id="art" inkscape:groupmode="layer" inkscape:label="Your art"></g>')
    out.append('</svg>')
    return "\n".join(out) + "\n"


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--tile", type=int, default=128, help="tile size in pixels (128 for the vector style)")
    ap.add_argument("--out", default=".", help="output folder")
    a = ap.parse_args()
    os.makedirs(a.out, exist_ok=True)
    slots = build_slots()
    tpl = draw_template(a.tile, slots)
    tpl.save(os.path.join(a.out, "environment_tilesheet_template.png"))
    with open(os.path.join(a.out, "environment_tilesheet_template.svg"), "w", encoding="utf-8") as f:
        f.write(draw_svg(a.tile, slots))
    Image.new("RGBA", tpl.size, (0, 0, 0, 0)).save(os.path.join(a.out, "environment_tilesheet_blank.png"))
    draw_guide(tpl, a.tile, slots, scale=max(1, 128 // a.tile)).save(
        os.path.join(a.out, "environment_tilesheet_guide.png"))
    with open(os.path.join(a.out, "tile_list.txt"), "w", encoding="utf-8") as f:
        f.write("col,row,width,height,name   (col/row count from the top-left, in tiles)\n")
        for name, c, r, w, h, _ in slots:
            f.write(f"{c},{r},{w},{h},{name}\n")
    print(f"Wrote {len(slots)} slots at {a.tile}px to {a.out}")


if __name__ == "__main__":
    main()
