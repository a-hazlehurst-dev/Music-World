# Environment tilesheet

A template for drawing the street and market-square tiles by hand, in the game's
**clean flat vector** style: bright pastel colours for daytime. Evenings use the same art with a
dusk tint added in Unity (URP 2D lights or a colour overlay), so you only draw one set.

| File | What it is |
| --- | --- |
| `Art/Tilesheets/environment_tilesheet_template.svg` | **Start here for vector apps** (Inkscape, Illustrator, Affinity Designer). Locked *Guide* and *Labels* layers, and an empty *Your art* layer to draw on. |
| `Art/Tilesheets/environment_tilesheet_template.png` | Same guide as a 2048x2048 PNG, for raster apps (Krita, Procreate, Photoshop). Put it on a layer underneath. |
| `Art/Tilesheets/environment_tilesheet_blank.png` | Same size, fully transparent. |
| `Art/Tilesheets/environment_tilesheet_guide.png` | The template with every slot named. Keep it open beside you. |
| `Art/Tilesheets/tile_list.txt` | Every slot as `col,row,width,height,name`, counted in tiles from the top-left. |
| `Tools/make_tilesheet_template.py` | Regenerates all of the above (`python Tools/make_tilesheet_template.py --out Art/Tilesheets`). |

## Size

- **128x128 px per tile**, 16x16 tiles, so the sheet is **2048x2048 px**.
- One tile = **1 Unity world unit**, the same as the busker and passers-by in the prototype.
  So import at **128 Pixels Per Unit**.
- 128 px keeps curves and outlines smooth at 1080p and above. Another size:
  `python Tools/make_tilesheet_template.py --tile 256 --out Art/Tilesheets`, and set Pixels Per Unit to match.

## Reading the template

- **Sections**: pavement, grass, cobbles (market square), road, buildings, props, and four spare rows.
  Their tints come from the pastel palette mockup (cream paving, green grass, warm yellow, sky blue,
  coral and lilac buildings, navy for darks).
- **Dark band on a side**: that edge meets a different surface (kerb, verge, road). Draw the transition there.
- **Dark square in a corner**: inner corner. The other surface only pokes into that corner.
- **3x3 block + inner corners** in each ground section is the standard set for drawing any shape of
  pavement/grass/cobbles patch with Unity's Rule Tile.
- **Dashed lines inside a bigger slot** (bench, tree, market stall, shopfront…): Unity cuts it there,
  but draw the object straight across them.
- Slots you don't need can stay empty; empty tiles are skipped when slicing.

## Drawing tips for the vector style

- Flat fills, no gradients or textures. Soft rounded corners. Navy (`#4B5064`) for doors, posts and outlines.
- Keep shapes inside their 128x128 cell. Ground tiles should fill their cell edge to edge,
  with no anti-aliased fringe on the outer border, or thin seams appear between tiles.
  In Inkscape/Illustrator, snap tile backgrounds to the grid (snap to page/grid, 128 px).
- Fill tiles and variants must tile seamlessly: check by placing four copies side by side.
- Leave lit windows and lamp heads as their own clear shapes: they will get a glow at dusk.
- Hide the *Guide* and *Labels* layers, then export the whole page as a 2048x2048 PNG with
  transparency, e.g. `environment_tiles.png`.

## Importing into Unity

1. Copy the exported PNG to `Assets/_Project/Sprites/Environment/`.
2. Select it and in the Inspector set:
   - Texture Type: **Sprite (2D and UI)**, Sprite Mode: **Multiple**
   - Pixels Per Unit: **128**
   - Mesh Type: **Full Rect** (avoids gaps between tiles)
   - Wrap Mode: **Clamp**, Filter Mode: **Bilinear**
   - Generate Mip Maps: off. Max Size: **2048**. Compression: **High Quality** (or None if you see banding).
   - Click **Apply**.
3. **Sprite Editor** > Slice > Type **Grid By Cell Size**, Pixel Size **128 x 128**, Pivot Center,
   Method *Delete Existing* > **Slice** > **Apply**. Optionally rename sprites using `tile_list.txt`.
4. **Window > 2D > Tile Palette** > Create New Palette (save it in `Assets/_Project/Tilemaps/Palettes`),
   then drag the sliced texture onto it and save the tiles in `Assets/_Project/Tilemaps/Tiles`.
5. In the scene: **GameObject > 2D Object > Tilemap > Rectangular**, and paint. Use one Tilemap for
   ground and another (higher Order in Layer) for buildings and props.
6. If you see thin lines between tiles with bilinear filtering, add a **Sprite Atlas**
   (Assets > Create > 2D > Sprite Atlas) containing the sheet, with Padding 4 and *Allow Rotation*
   and *Tight Packing* off. The atlas pads each tile so neighbours don't bleed.
7. Multi-tile props (2x2 market stall etc.) are painted as their individual tiles, or slice them as
   one sprite instead if you'd rather place them as GameObjects.
