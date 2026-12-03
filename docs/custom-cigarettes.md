# Making your own cigarettes

How to give a cigarette variant its own pack artwork and its own cigarette, with exactly the images this mod reads.
Everything here was checked against the actual meshes and materials: the game's pack bundles, Smoker's
`smoker.bundle`, and the code that dresses them (`PackArt.cs`, `PackLayout.cs`, `ToolLook.ApplyBrand`,
`CigaretteLook.cs`, `CigaretteBurn.cs`). How to add the variant entry itself (ids, rarity, effects) is in
[variants.md](variants.md). This page covers only how it looks.

Three levels, from easiest to hardest:

| You want | What you make | Unity needed? |
|---|---|---|
| [A. New pack artwork](#a-pack-artwork-only) | one PNG (plus an optional normal map) | no |
| [B. A different-looking cigarette](#b-a-cigarette-appearance-variant) | up to three PNGs and a colour | no |
| [C. A different shape](#c-a-different-mesh-or-uv-layout) | a mesh, plus code or a bundle | yes, or C# changes |

Templates are in [templates/](templates/). Rebuild them with
`dotnet run -c Release --project tools/art -- ART` followed by
`python -I tools/art/packtemplates.py --art ART --out docs/templates --spt <SPT folder>`.
`--spt` also writes starters cut from your own game install into `docs/templates/game/`. That folder is git-ignored
because it is the game's art: use it to paint over, never ship it.

## What the materials actually use

| Map | Pack (`p0/Reflective/Bumped Specular`, the game's) | Cigarette (the same shader, from the game's matchbox; `Standard` until that has loaded) |
|---|---|---|
| Base colour / albedo | **yes**: `_MainTex` RGB, sRGB | **yes**: `_MainTex` RGB, sRGB |
| Normal map | **yes**: `_BumpMap` (`look.packNormal`) | **no map of yours**: the paper and tipping get the mod's own handling relief |
| Roughness / smoothness | **yes**: `_MainTex` **alpha** = gloss and reflection strength | **no map**: one smoothness number per part, set in code |
| Metallic / specular mask | the gloss alpha above; `_SpecColor` and `_Shininess` are fixed on the shared material | **no map**: metallic is 0 (the golden cigarette sets it in code) |
| Ambient occlusion | no | no (Standard could sample `_OcclusionMap`, but nothing feeds it) |
| Emission map / mask | no | only the coal and ash (procedural, shared by every variant) |
| Opacity / alpha mask | no: alpha means gloss, not transparency | no: every part is opaque, and alpha is ignored |

Your maps are drawn with the mod's own light wear (creases, smudges, a slightly turned print) on top, one of eight per cigarette
(`CigaretteArt.Wear.cs`). The ash and the coal, and everything until the matchbox has loaded, use the bundle's plain Standard and
Standard with `_EMISSION`: only those two compiled variants ship, so a normal map or a cut-out there would need the bundle rebuilt in
Unity 2022.3 (see [C](#c-a-different-mesh-or-uv-layout)).

How the pack's channels were established: the vanilla packs' material is `scrap_d` with
`p0/Reflective/Bumped Specular`. Its properties are `_MainTex`, `_BumpMap`, `_Cube`, `_Color`, `_SpecColor`,
`_Shininess` and `_ReflectColor`. That is the property set of Unity's legacy "Reflective/Bumped Specular", whose
`_MainTex` is "Base (RGB) RefStrGloss (A)". The atlas's alpha is a greyscale map that follows the artwork (mean 46/255).
The shader binary itself wasn't decompiled, so "alpha = gloss and reflection strength" rests on that property set and
that data. `scrap_n` stores X in alpha and Y in green, with red fixed at 255: a DXT5nm-style layout, and
`_DXT1_NM` is 0. See [templates/channels.png](templates/channels.png).

## A. Pack artwork only

Your variant keeps a vanilla pack's model, and only its printed surface changes. Do this with config and a PNG, no
rebuild.

**The model.** All four vanilla packs are the same 24-vertex box: 60.6 mm wide (x), 27.3 mm thick (y, lying on y = 0)
and 94.8 mm tall (z), with the lid toward −z. Only their UVs differ. Each one draws from the game's shared 2048 × 2048
`scrap_d` atlas, which other barter items use too.

There are two ways to map your art onto it (`look.packLayout`).

### A1. `"faces"` layout (recommended)

Smoker swaps that variant's box mesh for an identical box with its own UVs (`PackLayout.cs`), so your art gets a whole
texture to itself:

![faces layout](templates/pack_faces_guide.png)

| Face | Real size | On the 1024 px template |
|---|---|---|
| Front (−Y, the icon's side) | 60.6 × 94.8 mm | 334 × 523 px |
| Back (+Y, up when it lies on the ground) | 60.6 × 94.8 mm | 334 × 523 px |
| Sides (left and right of the front) | 27.3 × 94.8 mm | 151 × 523 px |
| Top / lid (−Z), Bottom (+Z) | 60.6 × 27.3 mm | 334 × 151 px |

The vanilla atlas gives the front only about 76 × 118 px, so this is about 4.4× sharper in each direction.

- **Orientation:** every face is drawn as you'd see it from outside with the lid at the top, and the sides fold onto the
  front. The red `^` labels mark which edge is the lid (or, on the top and bottom faces, which edge meets the front or back).
- **Start from the game's pack:** `docs/templates/game/<pack>_faces_start.png` is that pack's own artwork moved onto
  this layout, with its gloss in alpha and with `_faces_start_n.png` as its normal map. Paint over it, or trace it.
  It is upscaled from about 76 px, so it's a guide, not finished art.
- **Size:** 1024 × 1024. Any square size works (2048 for very fine print); the layout is proportional.
- **Gutters:** the grey gaps between faces are never sampled, but mipmaps blend into them. Extend each face's edge
  colour 4–8 px outward (the starters already do).
- **Alpha = gloss.** Printed card is about 40–60 (0.15–0.25); the vanilla packs average 46 (0.18). Cellophane-shiny
  is about 150. 255 looks wet. A PNG or JPG without alpha gets 0.18. `look.packGloss` replaces the alpha everywhere.
- **Normal map (optional):** `look.packNormal`, painted or baked in the same layout as an ordinary tangent-space map
  (RGB = XYZ, green up, the Unity/OpenGL convention). Smoker converts it to the game's layout and keeps it linear.
  Without one, a faces-layout pack is drawn flat. That is deliberate: the shared atlas's normal map would put other
  items' bumps on it.

### A2. `"atlas"` layout (the default)

Your PNG replaces the **whole** `scrap_d` atlas for this variant. Start from a full copy
(`docs/templates/game/scrap_d.png`, 2048 × 2048) and repaint only your base pack's patch. Its rectangles are in
`docs/templates/game/atlas_regions.txt`, and `<pack>_atlas_guide.png` shows them enlarged and named. The patches are
small (the front is 74–82 × 118–129 px), the rest of the atlas is ignored, and the shared `scrap_n` normal map stays,
so the original print's relief shows through new art. Use this layout only for small edits such as recolours, and use
`packTint` for plain tints.

### Pack settings

```json
"look": {
  "cigarette": "Wilston",
  "packLayout": "faces",
  "packTexture": "blue_pack.png",
  "packNormal": "blue_pack_n.png",
  "packGloss": 0.2,
  "packTint": "#FFFFFF"
}
```

| Field | Meaning |
|---|---|
| `packTexture` | PNG or JPG file name in `BepInEx/plugins/Smoker/art/` (no folders, no `..`) |
| `packLayout` | `"atlas"` (default) or `"faces"`; `"faces"` needs `packTexture` |
| `packNormal` | optional normal map, same layout as `packTexture`; linear |
| `packGloss` | optional 0–1, replaces the art's alpha |
| `packTint` | optional `#RRGGBB` multiplied over everything (works without art) |
| `textureProperty` | leave as `_MainTex` |

Import: Smoker loads the file itself, with no Unity import step. It reads colour art as sRGB and normal maps as linear,
builds mipmaps, uses 4× anisotropic filtering and clamps at the edges. Changes need a game restart, and the icon cache
picks up the new file (its size and date are part of the icon key).

## B. A cigarette appearance variant

The same cigarette mesh, with your own paper, tipping, mouth end and band colour. Do this with config and PNGs, no rebuild.

**The cigarette** is built in code (`CigaretteLook.BuildCigarette`), along its axis from the mouth end, in mm:

| Part (object) | Length | From the mouth | Texture | UVs |
|---|---|---|---|---|
| Filter end (`FilterStain`) | 4 | 0–4 | `filterEndTexture`, 256 × 64 | side: u 0–0.75 round, v 0 at the lips; end face: disc in u 0.75–1 |
| Tipping (`Filter`) | 23 | 4–27 | `filterTexture`, 256 × 256 | u round, v 0 at 4 mm, v 1 at the band |
| Band (`Band`) | 1.2 | 27–28.2 | colour only: `bandColor` | — |
| Paper (`Paper`) | 49 | 28.2–77.2 | `paperTexture`, 256 × 512 | u round, v 0 at the band, v 1 at the lit end |

All of them are 3.9 mm in radius, so 24.5 mm round. u = 0 faces the cigarette's local +X, and u runs round toward +Y.
Keep texels square: the paper's 24.5 × 49 mm is 1:2 (256 × 512) and the tipping is about 1:1. You can double the
resolution freely.

![paper guide](templates/cigarette_paper_guide.png)

- **Paper:** the top of the image is the lit end. It burns from the top, and Smoker **crops** the texture as it burns
  rather than squashing it, so print keeps its size. The bottom 7.4 mm (15%) never burns, so put a brand mark there.
  The default paper's glued seam is the strip at u 0–0.034.
- **Tipping:** the fingers and lips cover its lower half most of the time, so marks go near the top (the band end). See
  [templates/cigarette_filter_guide.png](templates/cigarette_filter_guide.png).
- **Mouth end:** the side strip's bottom edge touches the lips, so darken it slightly. The end face is the 64 × 64
  square on the right; only the disc inside it shows. See
  [templates/cigarette_filter_end_guide.png](templates/cigarette_filter_end_guide.png).
- **Starters:** `templates/starters/paper.png`, `filter_<brand>.png` and `filter_end_<brand>.png` are Smoker's own
  defaults for every brand.
- **Tobacco:** `tobaccoTexture` is the cut tobacco in the unlit open end, a square (128 × 128); the disc inside it shows.
- **Format:** PNG or JPG, sRGB, opaque. No normal map is read. Alpha is ignored unless `"cigaretteGloss": true`, which
  reads it as gloss in the paper, tipping and mouth end (matte paper about 8, foil about 100 of 255; anything over 120
  is held to 120).

```json
"look": {
  "cigarette": "Wilston",
  "paperTexture": "blue_paper.png",
  "filterTexture": "blue_tipping.png",
  "filterEndTexture": "blue_filter_end.png",
  "bandColor": "#2E7D5B"
}
```

Any you leave out fall back to the `cigarette` brand's own (Generic, Apollo, Malboro, Wilston or Strike), and a missing
file is reported once in the BepInEx log and falls back the same way. Materials are made once per file and shared; a
variant never changes another variant's look.

Each brand's own paper has its own tone and one small print in the first 7 mm past the band (the part that never
burns), and its own cut tobacco at the open end; a variant with no `paperTexture` gets its brand's.

**What stays shared:** the ash, coal (ember), char line, smoke and flames are procedural (`CigaretteArt.cs`) and the
same for every variant; the cut tobacco follows the `cigarette` brand. The coal has a base map (charcoal) and an emission map (glow
colour). Its brightness is set every frame (`EmberResponse`) and scaled by F12 Visuals → Ember brightness. Changing any
of these means editing `CigaretteArt.cs` and rebuilding the DLL. Preview it offline with
`python -I tools/art/view.py ART`.

## C. A different mesh or UV layout

Neither the pack box nor the cigarette is loaded from a model file you can swap:

- **Pack:** the vanilla box lives in the game's bundles and isn't readable at runtime. The faces layout replaces it with a
  box Smoker builds (`PackLayout.Box`). A different pack shape (a soft pack, a tin, a flip-top with a lid) needs one of these:
  - **Code:** build the mesh in `PackLayout` (or a new class) and add a layout name. It's swapped in the same way as
    `"faces"` (`PackArt.SetLayout`, put back on vanilla packs by `PackArtMarker`). You also need a `packtemplates.py`
    template from the same table. The game's colliders and shadow mesh stay the vanilla box.
  - **A new item model:** a Unity 2022.3.43 project (EFT's version) with the model on a prefab using an EFT shader,
    built into a bundle that the server item's `Prefab.path` points at. That's a different kind of mod: Smoker clones
    items with the base pack's prefab and has no route for a new one.
- **Cigarette:** the meshes are generated (`CigaretteArt.Cylinder`, `AshColumn`, `EmberRing`). The burn-down, the
  grip, the flame-to-tip contact and the smoke all assume this layout (part names and sizes in `PropLayout.cs`:
  `PaperStart` 28.2 mm, 49 mm of paper, 3.9 mm radius; `tools/clips/proplayout.py` mirrors it). A thinner, longer or
  unfiltered shape means changing both together, rechecking the clips' grip (`tools/clips`, `author.py --check --contact`),
  and rebuilding. A cigarette normal or gloss map additionally needs the bundle rebuilt in Unity with a Standard material
  that uses `_NORMALMAP` / `_METALLICGLOSSMAP`, so those variants ship. The source project for `smoker.bundle` isn't in
  this repo: `unity/Source/smoker.base.bundle` is edited by script (`tools/clips/author.py`, then `bundle_clean.py`: only
  clips, shaders and three carrier materials ship), and there are no Unity scenes or `.mat` files to open.

## From artwork to the game: checklist

1. Pick the base pack (`cloneFrom`) and the brand look (`look.cigarette`).
2. Pack: copy `templates/pack_faces_guide.png` (or `game/<pack>_faces_start.png`) and paint the six faces upright, lid
   at the top, extending the edges into the gutters. Put gloss in alpha (about 46) or set `packGloss`. Export as PNG.
3. Optional: paint or bake a normal map in the same layout (green up) and export it as PNG.
4. Cigarette: paint over `templates/starters/paper.png` (top = lit end; put marks in the bottom 7 mm) and
   `filter_<brand>.png`, keeping the 1:2 and 1:1 aspects and wrapping the left and right edges. Pick a band colour.
5. Copy the files into `BepInEx/plugins/Smoker/art/` (file names only, no subfolders).
6. Add the variant to `SPT_Runtime/user/mods/Smoker/config.json` ([variants.md](variants.md)) with the `look` fields
   above.
7. Start the server. A mistake prints `[Smoker] Variant '<id>' skipped: look.<field> ...`; fix it and restart.
8. Start the game. The BepInEx log shows `Smoker: art <file> loaded (W x H, with alpha)` the first time each file is
   used, or `art file ... not found` if a name is wrong.
9. Spawn it (`spt give <itemId> 1`). Check the inventory icon, the inspect view (turn it to see every face, the lid
   and the bottom), the pack lying in the world, and a smoke: the paper, the tipping in the fingers, the band, and
   the mouth end on the light-up.
10. Edit the PNG and restart the game to see changes. The icon refreshes because the file's size and date are part of
    its key.
