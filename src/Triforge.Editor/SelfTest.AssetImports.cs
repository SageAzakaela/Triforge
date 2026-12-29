using System.Text;
using System.Text.Json;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using Triforge.Api;
using Triforge.Editor.Controls;
using Triforge.Editor.Engine;
using Triforge.Editor.Views;
using Triforge.Modding;

namespace Triforge.Editor;

/// <summary>--assetimports --brushfield: synthetic custom assets, on the self-test's disposable project only.</summary>
internal static partial class SelfTest
{
    private static void AssetImportsTest(MainWindow w, string folder, string assets, Action<string> log)
    {
        int passed = 0;
        void Check(string name, bool good)
        {
            log("assetimports: " + (good ? "OK " : "FAILED ") + name);
            if (!good) throw new InvalidOperationException(name);
            passed++;
        }
        T Run<T>(Task<T> task) { Pump(task); if (!task.IsCompleted) throw new TimeoutException("Import task did not finish."); return task.GetAwaiter().GetResult(); }
        void Settle() { for (int i = 0; i < 20; i++) Pump(Task.Delay(15)); }
        void Reject(string name, Action action, string expected)
        {
            try { action(); Check(name, false); }
            catch (Exception e) when (e is FormatException or FileNotFoundException or InvalidDataException) { Check(name, e.Message.Contains(expected, StringComparison.OrdinalIgnoreCase)); }
        }
        string source = Path.Combine(folder, "import-sources"); Directory.CreateDirectory(source);
        string Put(string name, string text) { string p = Path.Combine(source, name); File.WriteAllText(p, text); return p; }
        var pixels = new uint[32 * 16];
        for (int y = 0; y < 16; y++) for (int x = 0; x < 32; x++) pixels[y * 32 + x] = x < 8 ? 0xff0000ff : x < 16 ? 0xff00ff00 : 0xffff0000;
        Png.Write(Path.Combine(source, "tiles.png"), pixels, 32, 16);
        string tsx = Put("custom.tsx", """
            <tileset name="Custom tiles" tilewidth="16" tileheight="16" tilecount="2" columns="2">
              <image source="tiles.png" width="32" height="16"/>
              <tile id="1" class="Solid"/>
            </tileset>
            """);
        string xml = """
            <map orientation="orthogonal" width="4" height="2" tilewidth="16" tileheight="16">
              <tileset firstgid="1" source="custom.tsx"/>
              <layer name="Ground" width="4" height="2"><data encoding="csv">1,2,2147483649,536870913,1,1,1,1</data></layer>
              <layer name="Canopy" class="Top" width="4" height="2"><data encoding="csv">0,0,0,0,0,2,0,0</data></layer>
              <layer name="Hidden sketch" visible="0" width="4" height="2"><data encoding="csv">2,2,2,2,2,2,2,2</data></layer>
              <objectgroup name="Entrances"><object id="1" name="Arrival" x="16" y="16"><point/></object></objectgroup>
            </map>
            """;
        string tmx = Put("custom.tmx", xml);
        ExternalAssetImport.Tiles Read(string p) => Run(GameEngine.Run(() => ExternalAssetImport.ReadMap(p, new[] { BookMap.OwnBase })));
        var plan = Read(tmx);
        Check("TMX external tileset, Ground and Top, preserved flips", plan.Map.Width == 4 && plan.Map.Height == 2 && plan.Preview[0] == 0xff0000ff && plan.Preview[32] == 0xff00ff00 && plan.Preview[48] == 0xff0000ff && plan.Preview[64 * 12 + 48] == 0xff00ff00);
        Check("ground collision and upper indices avoid existing solid marks", plan.Types[plan.Map.GetTiles()[1] - BookMap.OwnBase] == (int)TileBehavior.Solid && !BookUpper.Decode(plan.Map.Upper, 8).Contains(BookMap.OwnBase));
        Check("hidden and object layers explicitly reported", plan.Notes.Any(n => n.Contains("Hidden sketch")) && plan.Notes.Any(n => n.Contains("Entrances") && n.Contains("events")));
        string tmj = Put("map.tmj", """
            {"type":"map","orientation":"orthogonal","width":2,"height":1,"tilewidth":16,"tileheight":16,
             "tilesets":[{"firstgid":1,"source":"custom.tsx"}],
             "layers":[{"type":"tilelayer","name":"Ground","width":2,"height":1,"data":[1,2]}]}
            """);
        Check("TMJ JSON map via existing API", Read(tmj).Map.GetTiles().Length == 2);
        string infinite = Put("infinite.tmx", """
            <map orientation="orthogonal" infinite="1" width="0" height="0" tilewidth="16" tileheight="16">
              <tileset firstgid="1" source="custom.tsx"/>
              <layer name="Ground"><data encoding="csv"><chunk x="-2" y="-1" width="2" height="1">1,2</chunk></data></layer>
            </map>
            """);
        Check("infinite map origin normalized and reported", Read(infinite).Notes.Any(n => n.Contains("(-2, -1)")));
        Reject("isometric rejected", () => Read(Put("isometric.tmx", xml.Replace("orthogonal", "isometric"))), "orthogonal");
        Reject("missing image rejected", () => Read(Put("missing.tmx", xml.Replace("custom.tsx", "absent.tsx"))), "not there");
        Reject("unknown GID rejected", () => Read(Put("missing-tile.tmx", xml.Replace("1,2,2147483649", "999,2,2147483649"))), "missing tile");
        Reject("unsupported file extension rejected", () => Read(Put("map.world", xml)), "Choose");
        Reject("malformed XML rejected", () => Read(Put("bad.tmx", "<map")), "damaged");
        Reject("truncated CSV rejected rather than padded blank", () => Read(Put("short.tmx", xml.Replace("1,2,2147483649,536870913,1,1,1,1", "1,2"))), "incomplete");
        Reject("truncated JSON array rejected", () => Read(Put("short.tmj", File.ReadAllText(tmj).Replace("[1,2]", "[1]"))), "incomplete");
        byte[] raw = new byte[8 * 4];
        for (int n = 0; n < 8; n++) BitConverter.TryWriteBytes(raw.AsSpan(n * 4), (uint)(n % 2 + 1));
        foreach (string compression in new[] { "", "zlib", "gzip" })
        {
            using var packed = new MemoryStream();
            if (compression.Length == 0) packed.Write(raw);
            else
            {
                using Stream z = compression == "gzip" ? new System.IO.Compression.GZipStream(packed, System.IO.Compression.CompressionLevel.Optimal, true) : new System.IO.Compression.ZLibStream(packed, System.IO.Compression.CompressionLevel.Optimal, true);
                z.Write(raw);
            }
            string encoded = xml.Replace("<data encoding=\"csv\">1,2,2147483649,536870913,1,1,1,1</data>", $"<data encoding=\"base64\" compression=\"{compression}\">{Convert.ToBase64String(packed.ToArray())}</data>");
            Check("base64 " + (compression.Length == 0 ? "uncompressed" : compression) + " map", Read(Put("packed-" + compression + ".tmx", encoded)).Map.Width == 4);
        }
        var set = Run(GameEngine.Run(() => ExternalAssetImport.ReadTileset(tsx)));
        Check("TSX custom tileset carries tile types", set.Types.SequenceEqual(new[] { 0, (int)TileBehavior.Solid }));
        string tsj = Put("custom.tsj", """
            {"type":"tileset","name":"JSON tiles","tilewidth":16,"tileheight":16,"tilecount":2,"columns":2,"image":"tiles.png","imagewidth":32,"imageheight":16}
            """);
        Check("TSJ custom tileset via existing API", Run(GameEngine.Run(() => ExternalAssetImport.ReadTileset(tsj))).Types.Length == 2);
        string partial = Put("partial.tsx", File.ReadAllText(tsx).Replace("<tile id=\"1\" class=\"Solid\"/>", "<tile id=\"1\"><objectgroup><object id=\"1\" x=\"0\" y=\"0\" width=\"8\" height=\"8\"/></objectgroup></tile>"));
        Reject("partial tile collision rejected", () => Run(GameEngine.Run(() => ExternalAssetImport.ReadTileset(partial))), "partial collision");

        string ase = Path.Combine(source, "sprite.aseprite"); File.WriteAllBytes(ase, ImportAseFixture());
        var animation = ExternalAssetImport.ReadAnimation(ase);
        Check("Aseprite raw, compressed and linked cels", animation.Look.Pictures.Count == 3 && animation.Look.Pictures[0][0] == 0xff0000ff && animation.Look.Pictures[1][0] == 0xff00ff00 && animation.Look.Pictures[2].SequenceEqual(animation.Look.Pictures[0]));
        Check("ping-pong tags and durations converted to game ticks", animation.Look.Animations[0].Frames.SequenceEqual(new[] { 0, 1, 2, 1, 0 }) && animation.Look.Animations[0].Times.SequenceEqual(new[] { 5, 8, 3, 8, 5 }));
        Check("hidden layers and finite repeats reported", animation.Notes.Any(n => n.Contains("Hidden art")) && animation.Notes.Any(n => n.Contains("finite playback")));
        var original = new LookModel { FrameWidth = 16, FrameHeight = 16, OriginX = 3, OriginY = -4, Pictures = { new uint[256] }, Animations = { new AnimationModel { Name = "walk", Frames = { 0 }, Times = { 7 } } }, Otherwise = "walk", Shows = { ["0:0"] = "walk" } };
        string before = original.Key();
        var appended = ExternalAssetImport.Append(original, animation);
        Check("append retains old artwork, mapping and origin; names are unique", original.Key() == before && appended.Pictures.Count == 4 && appended.Animations[1].Name == "walk (2)" && appended.Animations[1].Frames[0] == 1 && appended.Otherwise == "walk" && appended.Shows["0:0"] == "walk" && appended.OriginX == 3 && appended.OriginY == -4);
        Reject("size mismatch rejects without touching look", () => ExternalAssetImport.Append(new LookModel { FrameWidth = 32 }, animation), "selected look");
        string shortAse = Path.Combine(source, "truncated.ase"); File.WriteAllBytes(shortAse, ImportAseFixture()[..150]);
        Reject("truncated Aseprite rejected", () => ExternalAssetImport.ReadAnimation(shortAse), "incomplete");
        string external = Path.Combine(source, "external.ase"); File.WriteAllBytes(external, ImportAseFixture(external: true));
        Reject("external Aseprite tileset rejected, not silently dropped", () => ExternalAssetImport.ReadAnimation(external), "External Aseprite tilesets");

        Check("disposable baseline saved", w.Save());
        string worldBefore = w.World.ToJson(); int journal = w.JournalCount, maps = w.World.Maps.Count;
        w.TestTiledImportPath = tmx;
        ExternalImportPreview.TestDecision = preview => { Snap(preview, Path.Combine(folder, "imports-tiled-preview.png")); return false; };
        string message = Run(w.ImportTiledMapFile()); Settle();
        Check("Tiled preview Cancel preserves world and journal", message.Contains("cancelled") && w.World.ToJson() == worldBefore && w.JournalCount == journal);
        ExternalImportPreview.TestDecision = _ => true;
        w.TestTiledBeforeCommit = () => throw new IOException("simulated import failure");
        Check("failure during commit rolls back map, tileset and journal", Run(w.ImportTiledMapFile()).Contains("simulated import failure") && w.World.ToJson() == worldBefore && w.JournalCount == journal);
        w.TestTiledBeforeCommit = null;
        message = Run(w.ImportTiledMapFile()); Settle();
        Check("Tiled action creates a new map with its own tileset", w.World.Maps.Count == maps + 1 && w.World.Maps[^1].Tileset > 0 && message.Contains("map of your own"));
        string successfulWorld = w.World.ToJson(); int successfulJournal = w.JournalCount;
        w.TestTiledImportPath = Path.Combine(source, "short.tmx");
        Check("invalid Tiled action preserves project and journal", Run(w.ImportTiledMapFile()).Contains("could not complete") && w.World.ToJson() == successfulWorld && w.JournalCount == successfulJournal);
        w.TestTiledImportPath = tmx;
        var imported = w.World.Maps[^1]; int importedId = imported.Id;
        Check("existing map data remains unchanged", JsonSerializer.Serialize(w.World.Maps[0]) == JsonSerializer.Serialize(WorldBook.FromJson(worldBefore).Maps[0]));
        w.Undo(); Settle();
        Check("one Undo restores world before Tiled import", w.World.ToJson() == worldBefore);
        w.Redo(); Settle();
        Check("Redo restores imported map", w.World.Map(importedId)?.Tileset > 0);
        Snap(w, Path.Combine(folder, "imports-tiled-map.png"));

        string savedLook = null;
        w.TestDatabaseWindow = win =>
        {
            win.Show(); Settle();
            var owner = win.SpritesModel.All.First(s => s.Id == 0x08 && s.Variant == 0);
            Pump(win.TestLookOf(owner)); win.ShowCategory("Animations"); Pump(win.TestLookOf(owner)); Settle();
            Check("Aseprite action shown without an existing custom look", win.GetLogicalDescendants().OfType<Button>().Any(b => b.Content?.ToString() == "Import Aseprite..."));
            string old = win.LookShown?.Key(); int steps = win.UndoSteps;
            win.TestAsepriteImportPath = ase;
            ExternalImportPreview.TestDecision = preview => { Snap(preview, Path.Combine(folder, "imports-aseprite-preview.png")); return false; };
            Check("Aseprite preview Cancel preserves look and undo", Run(win.ImportAseprite()).Contains("cancelled") && win.LookShown?.Key() == old && win.UndoSteps == steps);
            ExternalImportPreview.TestDecision = _ => true;
            Check("Aseprite action creates look from frames and tags", Run(win.ImportAseprite()).StartsWith("Imported") && win.LookShown.Pictures.Count == 3);
            savedLook = win.LookShown.Key();
            win.TestAsepriteImportPath = shortAse;
            Check("invalid Aseprite action preserves imported look", Run(win.ImportAseprite()).Contains("could not complete") && win.LookShown.Key() == savedLook);
            win.TestAsepriteImportPath = ase;
            Pump(win.Undo()); Settle(); Check("Aseprite Undo restores original look", win.LookShown?.Key() == old);
            Pump(win.Redo()); Settle(); Check("Aseprite Redo restores exact look", win.LookShown.Key() == savedLook);
            Run(win.ImportAseprite()); Settle();
            Check("repeat Aseprite import appends with unique names", win.LookShown.Pictures.Count == 6 && win.LookShown.Animations[1].Name == "walk (2)" && win.LookShown.Otherwise == "walk");
            savedLook = win.LookShown.Key();
            int tileCount = w.World.Tilesets.Count;
            win.TestTiledTilesetPath = tsx;
            ExternalImportPreview.TestDecision = _ => false;
            Check("tileset preview Cancel preserves existing sets", Run(win.ImportTiledTileset()).Contains("cancelled") && w.World.Tilesets.Count == tileCount);
            ExternalImportPreview.TestDecision = _ => true;
            Check("Tiled tileset action appends one set", Run(win.ImportTiledTileset()).StartsWith("Imported") && w.World.Tilesets.Count == tileCount + 1);
            Pump(win.Undo()); Settle(); Check("tileset Undo preserves earlier imported map", w.World.Tilesets.Count == tileCount && w.World.Map(importedId) != null);
            Pump(win.Redo()); Settle(); Check("tileset Redo restores its types", w.World.Tilesets[^1].Types[1] == (int)TileBehavior.Solid);
            win.Accept();
        };
        Pump(w.EditDatabase()); w.TestDatabaseWindow = null; Settle();
        // Closing the database without Done must undo imports as a group, while retaining prior accepted work.
        string acceptedWorld = w.World.ToJson();
        w.TestDatabaseWindow = win =>
        {
            win.Show(); Settle();
            var owner = win.SpritesModel.All.First(s => s.Id == 0x08 && s.Variant == 0);
            Pump(win.TestLookOf(owner)); win.TestAsepriteImportPath = ase; Run(win.ImportAseprite());
            win.TestTiledTilesetPath = tsx; Run(win.ImportTiledTileset());
            win.Close();
        };
        Pump(w.EditDatabase()); w.TestDatabaseWindow = null; Settle();
        Check("database Cancel rolls back both imports", w.World.ToJson() == acceptedWorld);
        Directory.Move(source, source + "-moved");
        Check("save works after original source folder is moved", w.Save());
        var loaded = Run(GameSprites.Load(assets));
        Check("saved Aseprite pictures and mappings reload independently", loaded.All.First(s => s.Id == 0x08 && s.Variant == 0).Look.Key() == savedLook);
        var book = WorldBook.FromJson(File.ReadAllText(Path.Combine(Path.GetDirectoryName(assets), WorldBook.FileName)));
        Check("saved map and custom tilesets reload independently", book.Map(importedId) != null && book.Tilesets.All(t => File.Exists(Path.Combine(Path.GetDirectoryName(assets), t.Picture))));
        var again = new MainWindow(new GameDataChoice("Imported assets test", "", assets)) { Width = 1400, Height = 860 };
        again.Show(); Pump(again.Ready); Pump(again.Open(again.Find(MapKind.Field, importedId))); Settle();
        Check("saved map opens in a new editor", again.World.Map(importedId).GetTiles().SequenceEqual(w.World.Map(importedId).GetTiles()) && again.MapGrid.Bitmap != null);
        Snap(again, Path.Combine(folder, "imports-reopened.png")); again.Close();
        ExternalImportPreview.TestDecision = null;
        log($"assetimports: {passed} checks passed");
    }

    private static byte[] ImportAseFixture(bool external = false)
    {
        byte[] Chunk(ushort kind, Action<BinaryWriter> write)
        {
            using var s = new MemoryStream(); using var b = new BinaryWriter(s);
            b.Write(0); b.Write(kind); write(b); b.Flush();
            s.Position = 0; b.Write((uint)s.Length); return s.ToArray();
        }
        void Text(BinaryWriter b, string text) { byte[] s = Encoding.UTF8.GetBytes(text); b.Write((ushort)s.Length); b.Write(s); }
        byte[] Layer(string name, bool visible) => Chunk(0x2004, b => { b.Write((ushort)(visible ? 1 : 0)); b.Write((ushort)0); b.Write((ushort)0); b.Write(new byte[4]); b.Write((ushort)0); b.Write((byte)255); b.Write(new byte[3]); Text(b, name); });
        byte[] Cel(int frame) => Chunk(0x2005, b =>
        {
            b.Write((ushort)0); b.Write((short)0); b.Write((short)0); b.Write((byte)255); b.Write((ushort)(frame == 2 ? 1 : frame == 1 ? 2 : 0)); b.Write((short)0); b.Write(new byte[5]);
            if (frame == 2) { b.Write((ushort)0); return; }
            b.Write((ushort)16); b.Write((ushort)16);
            byte[] rgba = Enumerable.Range(0, 256).SelectMany(_ => frame == 0 ? new byte[] { 255, 0, 0, 255 } : new byte[] { 0, 255, 0, 255 }).ToArray();
            if (frame == 0) b.Write(rgba);
            else { using var packed = new MemoryStream(); using (var z = new System.IO.Compression.ZLibStream(packed, System.IO.Compression.CompressionLevel.Optimal, true)) z.Write(rgba); b.Write(packed.ToArray()); }
        });
        using var all = new MemoryStream(); using var writer = new BinaryWriter(all);
        writer.Write(new byte[128]);
        for (int f = 0; f < 3; f++)
        {
            var chunks = new List<byte[]>();
            if (f == 0)
            {
                chunks.Add(Layer("Visible art", true)); chunks.Add(Layer("Hidden art", false));
                chunks.Add(Chunk(0x2018, b => { b.Write((ushort)1); b.Write(new byte[8]); b.Write((ushort)0); b.Write((ushort)2); b.Write((byte)2); b.Write((ushort)2); b.Write(new byte[10]); Text(b, "walk"); }));
                if (external) chunks.Add(Chunk(0x2023, b => { b.Write(0); b.Write(1); b.Write(new byte[30]); }));
            }
            chunks.Add(Cel(f));
            writer.Write((uint)(16 + chunks.Sum(c => c.Length))); writer.Write((ushort)0xf1fa); writer.Write((ushort)chunks.Count); writer.Write((ushort)(f == 0 ? 75 : f == 1 ? 125 : 50)); writer.Write((ushort)0); writer.Write(0);
            foreach (var c in chunks) writer.Write(c);
        }
        long length = all.Length; all.Position = 0;
        writer.Write((uint)length); writer.Write((ushort)0xa5e0); writer.Write((ushort)3); writer.Write((ushort)16); writer.Write((ushort)16); writer.Write((ushort)32); writer.Write(1); writer.Write((ushort)100);
        return all.ToArray();
    }
}
