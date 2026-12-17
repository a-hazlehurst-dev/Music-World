# Environment tilesheet

A template for painting the street and market-square tiles by hand.

| File | What it is |
| --- | --- |
| `Art/Tilesheets/environment_tilesheet_template.png` | Actual-size guide (512x512). Tinted slots, grid lines and edge hints. Put it on a layer underneath and paint above it. |
| `Art/Tilesheets/environment_tilesheet_blank.png` | Same size, fully transparent. Paint on this if your art program has no layers. |
| `Art/Tilesheets/environment_tilesheet_guide.png` | 4x preview with every slot named. Keep it open beside you. |
| `Art/Tilesheets/tile_list.txt` | Every slot as `col,row,width,height,name`, counted in tiles from the top-left. |
| `Tools/make_tilesheet_template.py` | Regenerates all of the above, e.g. at a different tile size. |

## Size

- **32x32 px per tile**, 16x16 tiles, so the sheet is **512x512 px**.
- One tile = **1 Unity world unit**, which matches the prototype (the busker and
  passers-by are about one unit across). So import at **32 Pixels Per Unit**.
- Want chunkier or finer pixels? `python Tools/make_tilesheet_template.py --tile 16 --out Art/Tilesheets`
  (or 48, 64…) and set Pixels Per Unit to the same number.

## Reading the template

- **Sections**: pavement, grass, cobbles (market square), road, buildings, props, and four spare rows.
- **Dark band on a side**: that edge meets a different surface (kerb, verge, road). Paint the transition there.
- **Dark square in a corner**: inner corner. The other surface only pokes into that corner.
- **3x3 block + inner corners** in each ground section is the standard set for drawing any shape of
  pavement/grass/cobbles patch with Unity's Rule Tile.
- **Dashed lines inside a bigger slot** (bench, tree, market stall, shopfront…): Unity cuts it there,
  but draw the object straight across them.
- Spare slots and any slot you don't need can stay empty; empty tiles are skipped when slicing.

## Painting tips

- Work at 100% size with nearest-neighbour / pencil tools, no anti-aliasing, so the tile edges stay crisp.
- Fill tiles (and variants) should tile seamlessly: check by placing four copies side by side.
- Keep every pixel inside its 32x32 cell. Hide the template layer before exporting.
- Export as PNG with transparency, e.g. `environment_tiles.png`.

## Importing into Unity

1. Copy your painted PNG to `Assets/_Project/Sprites/Environment/`.
2. Select it and in the Inspector set:
   - Texture Type: **Sprite (2D and UI)**, Sprite Mode: **Multiple**
   - Pixels Per Unit: **32**
   - Filter Mode: **Point (no filter)**, Compression: **None**
   - Click **Apply**.
3. **Sprite Editor** > Slice > Type **Grid By Cell Size**, Pixel Size **32 x 32**, Pivot Center,
   Method *Delete Existing* > **Slice** > **Apply**. Optionally rename sprites using `tile_list.txt`.
4. **Window > 2D > Tile Palette** > Create New Palette (save it in `Assets/_Project/Tilemaps/Palettes`),
   then drag the sliced texture onto it and save the tiles in `Assets/_Project/Tilemaps/Tiles`.
5. In the scene: **GameObject > 2D Object > Tilemap > Rectangular**, and paint. Use one Tilemap for
   ground and another (higher Order in Layer) for buildings and props.
6. Multi-tile props (2x2 market stall etc.) are painted as their individual tiles, or slice them as
   one sprite instead if you'd rather place them as GameObjects.
