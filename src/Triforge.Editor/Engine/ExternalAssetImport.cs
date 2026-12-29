using System.Buffers.Binary;
using Triforge.Api;
using Triforge.Modding;

namespace Triforge.Editor.Engine;

/// <summary>Frozen, project-independent import plans. Parsing and rendering use the existing Triforge API.</summary>
internal static partial class ExternalAssetImport
{
    internal sealed class Tiles
    {
        public string Name, Summary;
        public BookMap Map;
        public uint[] Pixels, Preview;
        public int Width, Height, PreviewWidth, PreviewHeight;
        public int[] Types;
        public List<string> Notes = new();
    }

    internal sealed class Animation
    {
        public string Name, Summary;
        public LookModel Look;
        public List<string> Notes = new();
    }

    private static string Name(string path) => Path.GetFileNameWithoutExtension(path);
    private static void Extension(string path, params string[] supported)
    {
        if (!supported.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase))
            throw new FormatException("Choose " + string.Join(", ", supported) + ". Other export formats are not supported by this action.");
        if (new FileInfo(path).Length > 64 * 1024 * 1024)
            throw new FormatException("Import files must be at most 64 MB.");
    }

    internal static Tiles ReadMap(string path, IEnumerable<int> upperSolid)
    {
        Extension(path, ".tmx", ".tmj", ".json");
        var validationNotes = InspectTiledMap(path);
        // Check before building the API's cell recipes; malformed references must not become blank tiles.
        var reader = new TiledReader(path);
        reader.Read();
        long pw = (long)reader.Width * reader.TileWidth, ph = (long)reader.Height * reader.TileHeight;
        if (pw <= 0 || ph <= 0 || pw > 2048 || ph > 2048 || pw % 16 != 0 || ph % 16 != 0)
            throw new FormatException("The map must have a nonempty extent, at most 2048 x 2048 pixels, with both dimensions divisible by 16. Resize the map or its infinite-map bounds in Tiled.");
        foreach (var layer in reader.Layers.Where(l => l.IsVisible))
        {
            foreach (uint gid in layer.Gids.Concat(layer.Objects.Select(o => o.Gid)).Where(g => (g & TiledTileset.kNumber) != 0))
            {
                var set = TiledTileset.Find(reader.Tilesets, gid, out int tile);
                if (set == null || !set.Numbers.Contains(tile))
                    throw new FormatException($"Layer '{layer.Name}' refers to missing tile {gid & TiledTileset.kNumber}.");
            }
        }
        foreach (var set in reader.Tilesets)
            foreach (var tile in set.Tiles.Values)
                if (tile.Animation?.Any(f => !set.Numbers.Contains(f.Tile)) == true)
                    throw new FormatException($"Tileset '{set.Name}' has an animation referring to a missing tile.");

        var source = TiledMap.Load(path);
        var cells = source.Cells;
        int width = source.PixelWidth / 16, height = source.PixelHeight / 16;
        var plan = new Tiles { Name = Name(path), PreviewWidth = source.PixelWidth, PreviewHeight = source.PixelHeight };
        plan.Notes.AddRange(validationNotes);
        plan.Notes.AddRange(source.Problems);
        plan.Notes.Add("Visible artwork is baked into editable 16 x 16 custom tiles on Ground and Top. Tiled layer/group names and custom properties are not retained.");
        plan.Notes.Add("Colours use the API's 5-bit colour channels and opaque/transparent pixels, as shown in this preview.");
        if (source.Left != 0 || source.Top != 0) plan.Notes.Add($"Infinite-map origin ({source.Left}, {source.Top}) is moved to (0, 0).");
        foreach (var layer in source.Layers)
        {
            if (!layer.IsVisible) plan.Notes.Add($"Hidden layer '{layer.Name}' is skipped.");
            else if (layer.Kind == TiledLayerKind.Objects)
                plan.Notes.Add($"Object layer '{layer.Name}': supported tile artwork and collision shapes are baked in; objects are not converted to events, entrances or creatures.");
            if (layer.IsVisible && layer.GameLayer is TileLayer.GroundHigh or TileLayer.Upper)
                plan.Notes.Add($"Layer '{layer.Name}': {layer.GameLayer} priority becomes {(layer.GameLayer == TileLayer.Upper ? "Top" : "Ground")}.");
        }
        if (cells.Creatures.Count > 0) plan.Notes.Add($"{cells.Creatures.Count} creature objects are omitted. Add these as editor events after importing.");
        if (source.Tilesets.Any(s => s.Tiles.Values.Any(t => t.Animation?.Length > 0)))
            plan.Notes.Add("Animated tiles are imported at time zero as still tiles; their animation is not retained.");
        if (cells.Behaviors[0].Count > 0) plan.Notes.Add("Upper-layer collision is not imported. Review blocking in the editor after importing.");
        var reserved = (upperSolid ?? Array.Empty<int>()).Where(t => t >= BookMap.OwnBase && t < BookMap.KeptBase).Select(t => t - BookMap.OwnBase).ToHashSet();
        var art = new List<uint[]>();
        var types = new List<int>();
        var known = new Dictionary<string, int>();
        int Keep(uint[] pixels, int behavior)
        {
            string key = behavior + ":" + Convert.ToBase64String(System.Runtime.InteropServices.MemoryMarshal.AsBytes(pixels.AsSpan()));
            if (known.TryGetValue(key, out int existing)) return BookMap.OwnBase + existing;
            // Upper solidity is shared across projects' sheets. Do not reuse an index marked solid elsewhere.
            while (reserved.Contains(art.Count)) { art.Add(new uint[256]); types.Add(0); }
            if (art.Count >= 4096) throw new FormatException("This import needs more than 4096 custom tiles (including reserved upper-layer indices). Split the map into smaller maps.");
            int index = art.Count;
            art.Add(pixels); types.Add(behavior); known.Add(key, index);
            return BookMap.OwnBase + index;
        }
        var ground = new int[width * height];
        var upper = Enumerable.Repeat(-1, width * height).ToArray();
        plan.Preview = new uint[source.PixelWidth * source.PixelHeight];
        for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
                for (int bg = 1; bg >= 0; bg--)
                {
                    var pixels = new uint[256];
                    var behavior = new HashSet<int>();
                    bool shown = false;
                    for (int dy = 0; dy < 2; dy++)
                        for (int dx = 0; dx < 2; dx++)
                        {
                            var at = (x * 2 + dx, y * 2 + dy);
                            if (bg == 1) behavior.Add(cells.Behaviors[bg].GetValueOrDefault(at, (byte)TileBehavior.Floor));
                            if (!cells.Pictures[bg].TryGetValue(at, out var tile)) continue;
                            shown = true;
                            for (int i = 0; i < 64; i++) pixels[(dy * 8 + i / 8) * 16 + dx * 8 + i % 8] = Colour(tile.Pixels[i]);
                        }
                    if (bg == 0 && !shown) continue;
                    if (behavior.Count > 1)
                        throw new FormatException($"Ground cell ({x}, {y}) has different collision behaviors in its 8 x 8 parts. The editor stores one behavior per 16 x 16 tile; align these collision shapes in Tiled before importing.");
                    int id = Keep(pixels, bg == 1 ? behavior.Single() : 0);
                    (bg == 1 ? ground : upper)[y * width + x] = id;
                    for (int i = 0; i < 256; i++)
                        if (pixels[i] != 0) plan.Preview[(y * 16 + i / 16) * source.PixelWidth + x * 16 + i % 16] = pixels[i];
                }
        plan.Map = new BookMap { Width = width, Height = height, Look = 0x2c, Upper = BookUpper.Encode(upper) };
        plan.Map.SetTiles(ground);
        Atlas(plan, art, types);
        plan.Summary = $"New custom map: {width} x {height} cells; {art.Count} custom tiles; {source.Layers.Count} source layers; {source.Files.Count} source files. Existing maps and events stay as they are. Save keeps the imported artwork inside the project.";
        return plan;
    }

    internal static Tiles ReadTileset(string path)
    {
        Extension(path, ".tsx", ".tsj", ".json");
        var reader = new TiledReader(path);
        var set = reader.ReadOneTileset();
        if (set.TileWidth != 16 || set.TileHeight != 16 || set.Numbers.Count is < 1 or > 4096)
            throw new FormatException("A standalone tileset must contain 1–4096 tiles of 16 x 16 pixels. Use the map importer for other grid sizes.");
        var plan = new Tiles { Name = string.IsNullOrWhiteSpace(set.Name) ? Name(path) : set.Name };
        plan.Notes.AddRange(reader.Problems);
        var art = new List<uint[]>(); var types = new List<int>();
        foreach (int number in set.Numbers)
        {
            var image = set.ImageOf(number);
            if (image == null || image.Width != 16 || image.Height != 16)
                throw new FormatException($"Tile {number} is not a 16 x 16 image.");
            var behaviors = new[] { set.BehaviorOf(number, 0, 0), set.BehaviorOf(number, 1, 0), set.BehaviorOf(number, 0, 1), set.BehaviorOf(number, 1, 1) }.Select(b => (int)(b ?? TileBehavior.Floor)).Distinct().ToArray();
            if (behaviors.Length != 1) throw new FormatException($"Tile {number} has partial collision shapes. The editor needs one behavior per 16 x 16 tile.");
            art.Add(image.GetPixels()); types.Add(behaviors[0]);
        }
        if (set.Tiles.Values.Any(t => t.Animation?.Length > 0)) plan.Notes.Add("Animated tiles keep their base picture only; animation is not retained.");
        plan.Notes.Add("Tile IDs are packed in ascending order. Custom properties, terrain rules and tile offsets are not retained. Colours use the API's 5-bit channels and opaque/transparent pixels.");
        Atlas(plan, art, types);
        plan.Preview = plan.Pixels; plan.PreviewWidth = plan.Width; plan.PreviewHeight = plan.Height;
        plan.Summary = $"New custom tileset: {set.Numbers.Count} tiles of 16 x 16 pixels. Choose it in a custom map's properties to paint with it. Existing tilesets stay as they are.";
        return plan;
    }

    private static void Atlas(Tiles plan, List<uint[]> art, List<int> types)
    {
        int columns = Math.Min(16, art.Count), rows = (art.Count + columns - 1) / columns;
        plan.Width = columns * 16; plan.Height = rows * 16;
        plan.Pixels = new uint[plan.Width * plan.Height];
        for (int n = 0; n < art.Count; n++)
            for (int y = 0; y < 16; y++) Array.Copy(art[n], y * 16, plan.Pixels, (n / columns * 16 + y) * plan.Width + n % columns * 16, 16);
        plan.Types = new int[columns * rows]; types.CopyTo(plan.Types);
    }

    private static uint Colour(ushort c)
    {
        if ((c & 0x8000) == 0) return 0;
        uint r = (uint)c & 31, g = (uint)c >> 5 & 31, b = (uint)c >> 10 & 31;
        return 0xff000000 | (r << 3 | r >> 2) | (g << 3 | g >> 2) << 8 | (b << 3 | b >> 2) << 16;
    }

    internal static Animation ReadAnimation(string path)
    {
        Extension(path, ".aseprite", ".ase");
        byte[] bytes = File.ReadAllBytes(path);
        var notes = InspectAseprite(bytes);
        var file = AsepriteReader.Read(bytes);
        var strip = file.Strip(null).GetPixels();
        var look = new LookModel { FrameWidth = file.Width, FrameHeight = file.Height, OriginX = 8 - file.Width / 2, OriginY = 16 - file.Height };
        for (int f = 0; f < file.Durations.Length; f++)
        {
            var pixels = new uint[file.Width * file.Height];
            for (int y = 0; y < file.Height; y++) Array.Copy(strip, y * file.Width * file.Durations.Length + f * file.Width, pixels, y * file.Width, file.Width);
            look.Pictures.Add(pixels);
        }
        int Ticks(int frame) => Math.Max(1, (int)Math.Round(file.Durations[frame] * 60.0 / 1000, MidpointRounding.AwayFromZero));
        foreach (var tag in file.Tags)
        {
            string name = UniqueName(tag.Name, look.Animations.Select(a => a.Name));
            look.Animations.Add(new AnimationModel { Name = name, Frames = tag.Frames.ToList(), Times = tag.Frames.Select(Ticks).ToList() });
            if (tag.Repeat != 0) notes.Add($"Tag '{tag.Name}': finite playback becomes a looping animation.");
        }
        if (look.Animations.Count == 0)
            look.Animations.Add(new AnimationModel { Name = Name(path), Frames = Enumerable.Range(0, file.Durations.Length).ToList(), Times = Enumerable.Range(0, file.Durations.Length).Select(Ticks).ToList() });
        look.Otherwise = look.Animations[0].Name;
        foreach (var layer in file.Layers)
            if (!layer.Shown || layer.IsReference) notes.Add($"Layer '{layer.Name}' is skipped ({(layer.IsReference ? "reference" : "hidden")}).");
        if (file.Slices.Length > 0) notes.Add("Slices, pivots and nine-patch metadata are not imported. New looks are aligned at bottom centre; adjust Sprite's place after import.");
        notes.Add("Visible layers are flattened per frame. Colours use the API's 5-bit channels and opaque/transparent pixels. Frame durations are rounded to the nearest 1/60 second, minimum one tick.");
        return new Animation { Name = Name(path), Look = look, Notes = notes.Distinct().ToList(), Summary = $"{file.Durations.Length} frames of {file.Width} x {file.Height}; {look.Animations.Count} animations. Tag frame order (including reverse and ping-pong) is retained." };
    }

    internal static LookModel Append(LookModel existing, Animation plan)
    {
        if (existing != null && (existing.FrameWidth != plan.Look.FrameWidth || existing.FrameHeight != plan.Look.FrameHeight))
            throw new FormatException($"The selected look uses {existing.FrameWidth} x {existing.FrameHeight} pictures; this file uses {plan.Look.FrameWidth} x {plan.Look.FrameHeight}. Choose a matching look or a sprite with no custom look.");
        if (existing == null) return plan.Look.Clone();
        var result = existing.Clone();
        int first = result.Pictures.Count;
        result.Pictures.AddRange(plan.Look.Pictures.Select(p => p.ToArray()));
        foreach (var animation in plan.Look.Animations)
            result.Animations.Add(new AnimationModel { Name = UniqueName(animation.Name, result.Animations.Select(a => a.Name)), Frames = animation.Frames.Select(f => f + first).ToList(), Times = animation.Times.ToList() });
        return result;
    }

    private static string UniqueName(string name, IEnumerable<string> names)
    {
        name = string.IsNullOrWhiteSpace(name) ? "Imported animation" : name.Trim();
        var taken = names.ToHashSet(StringComparer.OrdinalIgnoreCase);
        string result = name;
        for (int i = 2; taken.Contains(result); i++) result = $"{name} ({i})";
        return result;
    }

    // The API intentionally ignores some chunks. Validate their envelopes and report omissions before it renders.
    private static List<string> InspectAseprite(byte[] data)
    {
        var notes = new List<string>();
        int U16(int p) => BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(p, 2));
        uint U32(int p) => BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(p, 4));
        if (data.Length < 128 || U16(4) != 0xa5e0 || U32(0) != data.Length) throw new FormatException("The Aseprite file is damaged or incomplete.");
        int frames = U16(6), width = U16(8), height = U16(10);
        if (frames is < 1 or > 256 || width is < 1 or > 128 || height is < 1 or > 128)
            throw new FormatException("A sprite import supports 1–256 frames, each 1–128 pixels wide and high.");
        int offset = 128;
        for (int f = 0; f < frames; f++)
        {
            if (offset + 16 > data.Length || U32(offset) < 16 || U32(offset) > data.Length - offset || U16(offset + 4) != 0xf1fa)
                throw new FormatException($"Aseprite frame {f + 1} is damaged.");
            int end = offset + (int)U32(offset), p = offset + 16;
            uint count = U32(offset + 12); if (count == 0) count = (uint)U16(offset + 6);
            for (uint n = 0; n < count; n++)
            {
                if (p + 6 > end || U32(p) < 6 || U32(p) > end - p) throw new FormatException($"Aseprite frame {f + 1} has a damaged chunk.");
                int size = (int)U32(p), type = U16(p + 4), payload = p + 6;
                if (type == 0x2004 && (size < 22 || U16(payload + 2) > 2 || U16(payload + 10) > 18))
                    throw new FormatException("An Aseprite layer type or blend mode is unsupported.");
                if (type == 0x2005 && (size < 22 || U16(payload + 7) > 3)) throw new FormatException("An Aseprite cel type is unsupported.");
                if (type == 0x2018)
                {
                    if (size < 16) throw new FormatException("An Aseprite tag chunk is damaged.");
                    int tagAt = payload + 10;
                    for (int t = 0; t < U16(payload); t++)
                    {
                        if (tagAt + 19 > p + size) throw new FormatException("An Aseprite tag is truncated.");
                        int from = U16(tagAt), to = U16(tagAt + 2), direction = data[tagAt + 4];
                        if (from > to || to >= frames || direction > 3) throw new FormatException("An Aseprite tag has an invalid frame range or unsupported direction.");
                        tagAt += 19 + U16(tagAt + 17);
                        if (tagAt > p + size) throw new FormatException("An Aseprite tag name is truncated.");
                    }
                }
                if (type == 0x2005 && U16(payload + 7) == 1 && (size < 24 || U16(payload + 16) >= f))
                    throw new FormatException("An Aseprite linked cel does not refer to an earlier frame.");
                if (type == 0x2005 && U16(payload + 7) == 3 && (size < 28 || U16(payload + 20) != 32))
                    throw new FormatException("Only 32-bit Aseprite tilemap cels are supported.");
                if (type == 0x2023 && (size < 14 || (U32(payload + 4) & 2) == 0))
                    throw new FormatException("External Aseprite tilesets are unsupported. Embed their pixels in the Aseprite file first.");
                if (type is not (0x0004 or 0x0011 or 0x2004 or 0x2005 or 0x2018 or 0x2019 or 0x2022 or 0x2023))
                    notes.Add($"Aseprite metadata chunk 0x{type:X4} is not imported (for example colour profiles, user data or cel extras).");
                p += size;
            }
            if (p != end) throw new FormatException($"Aseprite frame {f + 1} has inconsistent chunk sizes.");
            offset = end;
        }
        if (offset != data.Length) throw new FormatException("The Aseprite frame count does not match its data.");
        return notes;
    }
}
