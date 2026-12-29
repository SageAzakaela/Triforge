# Custom asset imports

All three actions preview converted artwork and list import notes before changing the project. Cancel or closing the preview makes no change. Source files are read only. Save stores the imported artwork with the project's normal custom tilesets or database pictures; it does not require the original files afterward.

- **File → Import Tiled map…** reads `.tmx`, `.tmj`, or Tiled map `.json`. It always creates a new custom map with its own tileset. Existing maps and events are preserved. The entire import is one Undo step, including rollback if committing it fails.
- **Database → Tilesets → New tileset from a PNG… → Import Tiled tileset…** reads `.tsx`, `.tsj`, or Tiled tileset `.json`. It adds a new sheet. Select it in a custom map's properties to paint with it. This action is separate from the Stamp picker.
- **Database → Animations → select a sprite/effect → Import Aseprite…** reads `.aseprite` or `.ase`. The preview can play each tag. It creates a custom look if none exists, otherwise appends pictures and animations of the same size. Existing pictures, origin, default animation and Shows mappings remain unchanged. Duplicate tag names receive numbered suffixes. Assign appended animations in Shows when ready.

Database imports support its Undo/Redo; closing the database without Done rolls them back. They are saved through the existing project Save workflow.

## Tiled support and conversion limits

Parsing, dependencies, tile flips, composition and collision use Triforge's existing `TiledReader`, `TiledMap` and `TiledCells`. PNG decoding uses the editor's existing API decoder.

- Orthogonal maps, finite or infinite; external tilesets and their images; XML/CSV or base64 data (uncompressed, zlib or gzip); JSON tile arrays. Infinite-map bounds are moved to origin zero.
- Map tile dimensions must be multiples of eight, as required by the API. The occupied map extent must be nonempty, divisible by 16 in both dimensions, and at most 2048 × 2048 pixels. The generated sheet is limited to 4096 tiles, including indices reserved by the project's existing upper-solid marks.
- Visible tile/image layers and supported object artwork are baked into two editable 16 × 16 layers. GroundHigh becomes Ground; Upper becomes Top. Groups and layer names are flattened. Hidden layers are omitted and named in the notes.
- Ground collision retains one type per 16 × 16 cell. Conflicting 8 × 8 collision parts are rejected, rather than silently changing collision. Upper collision is not imported and is called out in the preview. Existing project-wide upper-solid marks are preserved, and their indices are avoided in imported sheets.
- Objects are not converted into editor events, creatures, entrances or links. Recognized creature objects are omitted and counted. Object artwork/shapes supported by the API are baked into the map. Image repetition, tint and offsets follow API rendering.
- Animated map tiles become their time-zero picture. Standalone animated tilesets retain each base tile picture. Animation, custom properties, terrain rules and source-layer structure are not retained.
- Standalone tilesets contain 1–4096 images of exactly 16 × 16 pixels. Collections of images are packed in ascending tile-ID order, so sparse source IDs are renumbered. Margins/spacing are removed. Partial collision shapes are rejected.
- Missing dependencies/GIDs, malformed or incomplete tile data, unsupported encoding/compression and non-orthogonal maps are rejected. Other API rendering differences appear in the preview notes. Some source metadata is deliberately not represented by the editor.

## Aseprite support and conversion limits

Frame rendering, layer blending, raw/compressed/linked cels, embedded tilemaps, palettes and tag ordering use the existing `AsepriteReader` and `ModImage` API.

- Up to 256 frames, each 1–128 pixels wide/high. RGB, grayscale and indexed depths are handled by the API. Primary input files are capped at 64 MB for both importers.
- Visible layers are flattened for each frame. Hidden/reference layers are named as skipped. Reverse and ping-pong tag order comes from the API.
- Durations are rounded to the nearest game tick (1/60 second), with a minimum of one tick. Finite playback becomes looping playback and is reported. A file without tags gets one animation containing all frames.
- New looks are aligned at bottom centre. Slices, pivots, nine-patch metadata and other ignored metadata chunks are reported, but not retained. Sprite's place can be adjusted afterward.
- External tilesets, unsupported cel/layer/blend types, invalid tag ranges and truncated chunks are rejected. Embed externally referenced tile pixels before importing.
- API colours use five bits per channel, with binary transparency. The preview uses the same converted pixels as the saved asset.

## Verification

Run on a disposable fixture, never on a user project:

```powershell
$env:DOTNET_PROCESSOR_COUNT = '2'
dotnet build src/Triforge.Editor/Triforge.Editor.csproj -m:1
dotnet src/Triforge.Editor/bin/Debug/net9.0/TriforgeEditor.dll --selftest local/import-test --assets "path/to/fixture.dat" --brushfield --assetimports
```

The suite creates its own Tiled and Aseprite sources, operates on the self-test's copied project, captures preview/reopen screenshots, and checks parsing, invalid input, cancellation, transactional failure, data preservation, Undo/Redo, database Cancel and independent save/reload after moving the source folder. It also runs the existing self-test's map/event/property checks.

Native OS file-picker interaction, a live game playthrough, and exhaustive coverage of every Aseprite blend mode, palette, embedded tilemap or Tiled object/image combination are not covered by this suite. API-supported combinations outside the fixtures should be checked in the import preview before use.
