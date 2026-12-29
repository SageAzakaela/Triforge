# Map selection clipboard

Copy, Cut and Paste in Edit, the map context menu, the selection inspector and Ctrl/Cmd+C/X/V use Avalonia's system clipboard. Paste is offered in a fresh window without a local copy. Duplicate keeps using a window-local snapshot and does not replace the system clipboard. Text-entry controls keep their normal keyboard behavior.

The private `Triforge.MapSelection` string format carries version 1 JSON: bounded tile IDs, positions, supported event values, room-piece records and compatibility digests. It contains no bitmaps, tile pixels, game assets or source filesystem paths. It does not read ordinary text or fall back to an older local copy. Payloads are limited to 4 MiB of text, 512 by 512 tiles and 4,096 things, with bounded nesting, strict types and duplicate-field rejection.

Compatibility is deliberately conservative. Ordinary game tiles require matching loaded game data, tile definitions and appearance state. Custom tiles additionally require the same project path, tileset ID and unchanged tileset definition/content digest; no tilesets or artwork are imported. Events and room pieces require the same project and matching reference data. Unsupported map markers, incompatible layers, off-map origins, whole tile rectangles crossing map edges and hidden/locked room layers are refused before editing. Lower and upper layers are distinct, and upper transparency is preserved. Wall doors retain their original wall positions. Existing event links retain their original meaning; this feature does not relink entrances or rewrite script references.

Copy freezes its values before awaiting the OS. Cut writes and flushes the clipboard before deleting, cancels if the selection changes, and records one reversible transaction. Paste validates before opening a transaction and rolls back storage, refresh or room-capacity failures. Rapid keyboard operations are queued without redirecting a queued Cut or Paste to a later selection/map. Windows flushes the custom format so another process can paste after the source exits.

## Local verification

Build `src/Triforge.Editor/Triforge.Editor.csproj` with `DOTNET_PROCESSOR_COUNT=2` and `-m:1`.

Run the editor with `--selftest <disposable-folder> --assets <local-test-data> --clipboard`. The runner always copies data to `<disposable-folder>/roms/TEST` first. The suite creates two independent editor windows and injects only the clipboard transport; production serialization, compatibility checks, command routing, commit and undo are exercised. It also uses a synthetic solid-color tileset. The suite never changes the user's real clipboard.

The existing `--mouse` suite exercises the headless Avalonia clipboard and legacy editing gestures. Native Windows cross-process clipboard ownership/flush, interactive menu appearance and macOS/Linux platform behavior still need a live check. Suggested Windows check: open two separate editor processes on disposable copies with matching data; copy tiles in one, close it, paste in the other via Edit and right-click, then undo/redo. Verify unrelated clipboard content and a different custom tileset are refused. Same-project custom/event checks require both windows to address the same disposable project path.
