using System.Text.Json.Nodes;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Triforge.Api;
using Triforge.Editor.Controls;
using Triforge.Editor.Engine;
using Triforge.Editor.Views;
using Triforge.Modding;

namespace Triforge.Editor;

internal static partial class SelfTest
{
    /// <summary>--selftest FOLDER --assets FILE --clipboard. The runner copies data into FOLDER/roms/TEST first.
    /// Two independent windows share only the serialized clipboard transport. No real clipboard or user data is changed.</summary>
    private static void ClipboardTests(MainWindow source, string folder, string assets, Action<string> log)
    {
        int checks = 0;
        void Check(string name, bool okay, string detail = "")
        {
            log($"{(okay ? "PASS" : "FAIL")} clipboard: {name} {detail}");
            if (!okay) throw new InvalidOperationException(name + ": " + detail);
            checks++;
        }
        void Done(Task task) { Pump(task); Check("command completed", task.IsCompletedSuccessfully); }
        void Settle() { for (int i = 0; i < 10; i++) Pump(Task.Delay(10)); }
        bool Same(int[,] a, int[,] b) => a.GetLength(0) == b.GetLength(0) && a.GetLength(1) == b.GetLength(1) && a.Cast<int>().SequenceEqual(b.Cast<int>());
        void Open(MainWindow w, MapKind kind, int id)
        {
            Done(w.Open(Find(w.Maps, kind, id) ?? new MapNode { Id = id, Kind = kind, Name = "Clipboard test field" }));
            w.SetLayer(EditLayer.Lower); w.SetTool(PaintTool.Select); Settle();
        }
        string clipboard = null;
        source.TestClipboardWrite = value => { clipboard = value; return Task.CompletedTask; };
        source.TestClipboardRead = () => Task.FromResult(clipboard);
        Open(source, MapKind.Area, 0x2c);
        source.TestChooseTiles(new PixelRect(0, 0, 3, 2));
        var copied = source.OpenTiles.Cast<int>().ToArray();
        var copyMenu = source.ContextItems(new PixelPoint(0, 0)).OfType<MenuItem>().Single(m => (string)m.Header == "Copy");
        copyMenu.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent)); Done(source.ClipboardCommand);
        string valid = clipboard;
        Check("mouse copy creates a versioned reference-only payload", JsonNode.Parse(valid)?["Version"]?.GetValue<int>() == 1 &&
            !valid.Contains("Bgra") && !valid.Contains("Pictures") && !valid.Contains("data:image") && !valid.Contains(Path.GetDirectoryName(assets)), source.ClipboardStatus);

        var target = new MainWindow(new GameDataChoice("Clipboard receiver", "", assets)) { Width = 1200, Height = 800 };
        target.Show(); Done(target.Ready); Settle();
        target.TestClipboardRead = () => Task.FromResult(clipboard);
        target.TestClipboardWrite = source.TestClipboardWrite;
        Open(target, MapKind.Area, 0x2c);
        Check("receiver has no window-local clip", !target.HasClip);
        var before = (int[,])target.OpenTiles.Clone();
        int journal = target.JournalAt;
        var pasteMenu = target.ContextItems(new PixelPoint(20, 20)).OfType<MenuItem>().Single(m => (string)m.Header == "Paste");
        Check("mouse paste is enabled without local copy", pasteMenu.IsEnabled);
        pasteMenu.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent)); Done(target.ClipboardCommand);
        Check("second window pastes the complete rectangle in one step", target.JournalAt == journal + 1 &&
            Enumerable.Range(0, 2).All(y => Enumerable.Range(0, 3).All(x => target.OpenTiles[20 + y, 20 + x] == before[y, x])), target.ClipboardStatus);
        var pasted = (int[,])target.OpenTiles.Clone();
        Done(target.UndoStep(true)); Check("undo restores every tile", Same(before, target.OpenTiles));
        Done(target.UndoStep(false)); Check("redo restores every tile", Same(pasted, target.OpenTiles));
        Done(target.PasteSelectionFromClipboard(new PixelPoint(24, 20)));
        Check("a clip can be pasted repeatedly", target.OpenTiles[20, 24] == before[0, 0] && !target.ClipboardStatus.StartsWith("Cannot"), target.ClipboardStatus);

        void Rejected(string name, string text, PixelPoint? at = null)
        {
            clipboard = text;
            var old = (int[,])target.OpenTiles.Clone(); var upper = (int[,])target.OpenUpper.Clone();
            long position = target.JournalPosition; var selection = target.SelectedTiles;
            Done(target.PasteSelectionFromClipboard(at ?? new PixelPoint(8, 8)));
            Check(name, Same(old, target.OpenTiles) && Same(upper, target.OpenUpper) && target.JournalPosition == position &&
                target.SelectedTiles == selection && target.ClipboardStatus.StartsWith("Cannot paste:"), target.ClipboardStatus);
        }
        string Change(string property, JsonNode value) { var p = JsonNode.Parse(valid); p[property] = value; return p.ToJsonString(); }
        target.TestChooseTiles(new PixelRect(1, 1, 2, 2)); target.CopySelection();
        Rejected("empty OS clipboard cannot fall back to stale local data", null);
        Rejected("ordinary text cannot be pasted", "hello");
        Rejected("truncated JSON rejected", valid[..(valid.Length / 2)]);
        Rejected("unsupported version rejected", Change("Version", JsonValue.Create(999)));
        var noVersion = JsonNode.Parse(valid); noVersion.AsObject().Remove("Version");
        Rejected("missing version rejected", noVersion.ToJsonString());
        Rejected("duplicate fields rejected", valid.Insert(1, "\"Version\":1,"));
        Rejected("unknown fields rejected", Change("Picture", JsonValue.Create("no pictures allowed")));
        Rejected("oversize payload rejected", new string('x', 4 * 1024 * 1024 + 1));
        Rejected("overflow dimensions rejected", Change("Width", JsonValue.Create(int.MaxValue)));
        Rejected("invalid tile references rejected", Change("Tiles", new JsonArray(Enumerable.Repeat(int.MaxValue, 6).Select(x => (JsonNode)JsonValue.Create(x)).ToArray())));
        Rejected("different game data rejected", Change("Game", JsonValue.Create(new string('0', 64))));
        Rejected("whole rectangle must fit", valid, new PixelPoint(31, 31));
        Rejected("negative target rejected", valid, new PixelPoint(-1, 1));
        target.TestClipboardRead = () => throw new IOException("Clipboard busy (test).");
        Rejected("clipboard access failure is harmless", valid);
        target.TestClipboardRead = () => Task.FromResult(clipboard);

        // Failure after tile mutation must roll back the full journal transaction.
        clipboard = valid; var rollback = (int[,])target.OpenTiles.Clone(); journal = target.JournalAt;
        target.TestClipboardBeforeStore = () => throw new InvalidOperationException("Injected storage failure.");
        Done(target.PasteSelectionFromClipboard(new PixelPoint(10, 10)));
        Check("failed commit rolls back tiles and journal", Same(rollback, target.OpenTiles) && journal == target.JournalAt && target.OpenSessions.Length == 0, target.ClipboardStatus);
        target.TestClipboardBeforeStore = null;

        // Target changes while a clipboard read is pending must not redirect the paste.
        var read = new TaskCompletionSource<string>(); target.TestClipboardRead = () => read.Task;
        var readPaste = target.PasteSelectionFromClipboard(new PixelPoint(4, 4));
        target.SetLayer(EditLayer.Upper); read.SetResult(valid); Done(readPaste);
        Check("late layer change cancels paste", target.ClipboardStatus.Contains("target map or layer changed"));
        target.TestClipboardRead = () => Task.FromResult(clipboard); target.SetLayer(EditLayer.Lower);
        read = new TaskCompletionSource<string>(); target.TestClipboardRead = () => read.Task;
        readPaste = target.PasteSelectionFromClipboard(new PixelPoint(8, 8));
        target.SetTool(PaintTool.Pencil); target.TestSetBrush(new[,] { { 7 } });
        target.MapGrid.TestPress(new PixelPoint(4, 4), false);
        int unchanged = target.OpenTiles[8, 8]; journal = target.JournalAt;
        read.SetResult(valid); Done(readPaste);
        Check("painting begun during clipboard read cancels paste", target.OpenTiles[8, 8] == unchanged && target.JournalAt == journal && target.ClipboardStatus.Contains("Finish the current edit"), target.ClipboardStatus);
        target.MapGrid.TestRelease(new PixelPoint(4, 4)); Settle(); target.SetTool(PaintTool.Select);
        target.TestClipboardRead = () => Task.FromResult(clipboard);

        source.TestChooseTiles(new PixelRect(0, 0, 3, 2));
        var sourceBefore = (int[,])source.OpenTiles.Clone(); journal = source.JournalAt;
        source.TestClipboardWrite = _ => throw new IOException("Clipboard busy (test).");
        var failed = source.CopySelectionToClipboard(cut: true); Done(failed);
        Check("failed clipboard write never cuts", !failed.Result && Same(sourceBefore, source.OpenTiles) && source.JournalAt == journal);
        var pending = new TaskCompletionSource();
        source.TestClipboardWrite = value => { clipboard = value; return pending.Task; };
        var cut = source.CopySelectionToClipboard(cut: true);
        source.TestChooseTiles(new PixelRect(10, 10, 2, 2)); pending.SetResult(); Done(cut);
        Check("changed selection cancels delayed Cut", Same(sourceBefore, source.OpenTiles) && source.JournalAt == journal && source.ClipboardStatus.Contains("cancelled"));
        source.TestClipboardWrite = value => { clipboard = value; return Task.CompletedTask; };
        source.TestChooseTiles(new PixelRect(0, 0, 3, 2));
        source.TestClipboardBeforeStore = () => throw new InvalidOperationException("Injected Cut storage failure.");
        var cutFailure = source.CopySelectionToClipboard(cut: true); Done(cutFailure);
        Check("failed Cut commit restores source and leaves no journal session", !cutFailure.Result && Same(sourceBefore, source.OpenTiles) && source.JournalAt == journal && source.OpenSessions.Length == 0);
        source.TestClipboardBeforeStore = null;
        Done(source.CopySelectionToClipboard(cut: true));
        Check("successful Cut creates one undo step", source.JournalAt == journal + 1 && !Same(sourceBefore, source.OpenTiles), source.ClipboardStatus);
        Done(source.UndoStep(true)); Check("Cut undo restores source", Same(sourceBefore, source.OpenTiles));

        // Rapid keyboard copy/paste waits for the clipboard write, while a queued Cut keeps its original selection.
        pending = new TaskCompletionSource();
        source.TestClipboardWrite = value => { clipboard = value; return pending.Task; };
        source.TestChooseTiles(new PixelRect(0, 0, 3, 2));
        source.TestKey(Avalonia.Input.Key.C, KeyModifiers.Control); source.MapGrid.TestMove(new PixelPoint(20, 20));
        source.TestKey(Avalonia.Input.Key.V, KeyModifiers.Control); pending.SetResult(); Done(source.ClipboardCommand);
        Check("rapid keyboard copy then paste waits for OS completion", source.OpenTiles[20, 20] == sourceBefore[0, 0] && !source.ClipboardStatus.StartsWith("Cannot"), source.ClipboardStatus);
        Done(source.UndoStep(true));
        pending = new TaskCompletionSource(); source.TestChooseTiles(new PixelRect(0, 0, 3, 2));
        source.TestKey(Avalonia.Input.Key.C, KeyModifiers.Control); source.TestKey(Avalonia.Input.Key.X, KeyModifiers.Control);
        source.TestChooseTiles(new PixelRect(10, 10, 2, 2)); pending.SetResult(); Done(source.ClipboardCommand);
        Check("queued Cut never cuts a later selection", Same(sourceBefore, source.OpenTiles) && source.ClipboardStatus.Contains("selection changed"));
        source.TestClipboardWrite = value => { clipboard = value; return Task.CompletedTask; };

        // Upper tiles, including transparency, must not read or overwrite the lower layer.
        source.SetLayer(EditLayer.Upper); source.OpenUpper[2, 2] = 7; source.OpenUpper[2, 3] = -1;
        source.TestChooseTiles(new PixelRect(2, 2, 2, 1)); Done(source.CopySelectionToClipboard());
        string upperPayload = clipboard;
        Check("upper copy captures transparency and upper tiles", JsonNode.Parse(clipboard)["Tiles"].AsArray().Select(n => n.GetValue<int>()).SequenceEqual(new[] { 7, -1 }));
        target.SetLayer(EditLayer.Lower); Rejected("upper clip refuses lower layer", upperPayload);
        target.SetLayer(EditLayer.Upper); target.OpenUpper[10, 11] = 8;
        var lowerBefore = (int[,])target.OpenTiles.Clone(); var upperBefore = (int[,])target.OpenUpper.Clone(); journal = target.JournalAt;
        Done(target.PasteSelectionFromClipboard(new PixelPoint(10, 10)));
        Check("upper paste includes transparent cells and one undo step", target.OpenUpper[10, 10] == 7 && target.OpenUpper[10, 11] == -1 && Same(lowerBefore, target.OpenTiles) && target.JournalAt == journal + 1, target.ClipboardStatus);
        Done(target.UndoStep(true)); Check("upper undo restores only upper tiles", Same(upperBefore, target.OpenUpper) && Same(lowerBefore, target.OpenTiles));
        source.TestChooseTiles(new PixelRect(2, 2, 2, 1)); journal = source.JournalAt; Done(source.CopySelectionToClipboard(cut: true));
        Check("upper Cut clears upper tiles only", source.OpenUpper[2, 2] == -1 && Same(sourceBefore, source.OpenTiles) && source.JournalAt == journal + 1);
        Done(source.UndoStep(true)); Check("upper Cut can be undone", source.OpenUpper[2, 2] == 7);

        // Native sprites and scripts survive serialization without crossing project identity boundaries.
        Open(target, MapKind.Area, 0x2c); target.SetLayer(EditLayer.Events);
        var sprite = target.OpenEvents.First(e => e.Source is OverworldSprite);
        target.TestClipboardChooseEvent(sprite); Done(target.CopySelectionToClipboard());
        int count = target.OpenEvents.Count(e => e.Source is OverworldSprite); journal = target.JournalAt;
        Done(target.PasteSelectionFromClipboard(new PixelPoint(12, 12)));
        Check("sprite paste adds one event and one undo step", target.OpenEvents.Count(e => e.Source is OverworldSprite) == count + 1 && target.JournalAt == journal + 1, target.ClipboardStatus);
        Done(target.UndoStep(true)); Check("sprite undo restores event count", target.OpenEvents.Count(e => e.Source is OverworldSprite) == count);
        target.TestNewScript(6, 6); Settle();
        var script = target.BookModel.Events.Last(); script.Name = "Clipboard event";
        script.Pages[0].Commands.Add(EventCommand.Say("Clipboard test"));
        target.TestClipboardChooseEvent(new MapEvent(EventKind.Script, 6, 6, "Clipboard event", "") { Source = new ScriptRef(script.Id) });
        Done(target.CopySelectionToClipboard()); string scriptPayload = clipboard;
        count = target.BookModel.Events.Count; journal = target.JournalAt;
        Done(target.PasteSelectionFromClipboard(new PixelPoint(14, 14)));
        Check("script copied with a fresh ID and its commands", target.BookModel.Events.Count == count + 1 && target.BookModel.Events.Last().Id != script.Id && target.BookModel.Events.Last().Pages[0].Commands[0].T == "Clipboard test", target.ClipboardStatus);
        Done(target.PasteSelectionFromClipboard(new PixelPoint(15, 15)));
        Check("script clip can be pasted repeatedly", target.BookModel.Events.Count == count + 2, target.ClipboardStatus);
        var foreign = JsonNode.Parse(scriptPayload); foreign["Project"] = new string('F', 64); clipboard = foreign.ToJsonString(); count = target.BookModel.Events.Count; journal = target.JournalAt;
        Done(target.PasteSelectionFromClipboard(new PixelPoint(16, 16)));
        Check("project-bound events rejected across projects", target.BookModel.Events.Count == count && journal == target.JournalAt && target.ClipboardStatus.StartsWith("Cannot"), target.ClipboardStatus);

        // Room pieces round-trip, obey locks, and fail atomically when a room's tables are full.
        Open(target, MapKind.Room, 0x104);
        var item = target.RoomItems.First(i => i.Kind == RoomItemKind.Object);
        target.TestGroupSelection(new() { item }); Done(target.CopySelectionToClipboard());
        string roomPayload = clipboard;
        int Objects() => target.RoomModel.Get(0x104).Objects.Sum(l => l.Count);
        int objectsBefore = Objects(); journal = target.JournalAt;
        Done(target.PasteSelectionFromClipboard(new PixelPoint(10, 10)));
        Check("room object paste is one undo step", Objects() == objectsBefore + 1 && target.JournalAt == journal + 1, target.ClipboardStatus);
        Done(target.UndoStep(true)); Check("room object undo restores count", Objects() == objectsBefore);
        target.SetLayerLocked(item.Layer, true); clipboard = roomPayload; journal = target.JournalAt;
        Done(target.PasteSelectionFromClipboard(new PixelPoint(10, 10)));
        Check("locked room layer rejects paste", Objects() == objectsBefore && journal == target.JournalAt && target.ClipboardStatus.StartsWith("Cannot"), target.ClipboardStatus);
        target.SetLayerLocked(item.Layer, false);
        var tooMany = JsonNode.Parse(roomPayload); var chest = RoomObject.Chest(10, 10);
        tooMany["Objects"] = new JsonArray(Enumerable.Range(0, 32).Select(i => (JsonNode)new JsonObject
        {
            ["B0"] = (int)chest.B0, ["B1"] = (int)chest.B1, ["B2"] = (int)chest.B2,
            ["Chest"] = null, ["Pot"] = null, ["Layer"] = 0, ["X"] = 0, ["Y"] = 0,
        }).ToArray());
        tooMany["Events"] = new JsonArray(new JsonObject
        {
            ["Type"] = "room-sprite", ["Kind"] = (int)EventKind.Sprite, ["X"] = 0, ["Y"] = 0,
            ["Value"] = "{\"B0\":0,\"B1\":0,\"Type\":65,\"Variant\":0}",
        });
        clipboard = tooMany.ToJsonString(); int spritesBefore = target.RoomEventsModel.Sprites(0x104).Count;
        Done(target.PasteSelectionFromClipboard(new PixelPoint(10, 10)));
        Check("room capacity rejection rolls back earlier event insertions", Objects() == objectsBefore &&
            target.RoomEventsModel.Sprites(0x104).Count == spritesBefore && journal == target.JournalAt && target.OpenSessions.Length == 0 &&
            target.ClipboardStatus.StartsWith("Cannot"), target.ClipboardStatus);

        // Custom tile IDs are local to a project AND a particular unchanged tileset.
        Open(target, MapKind.Area, 0x2c);
        string png = Path.Combine(folder, "synthetic-tiles.png");
        Png.Write(png, Enumerable.Repeat(0xff2277aau, 16 * 16).ToArray(), 16, 16);
        int set = target.NewTileset(png, "Synthetic test tile");
        var field = new BookMap { Id = 1, Name = "Clipboard test field", Width = 16, Height = 16, Look = 44, Tileset = set };
        field.SetTiles(Enumerable.Repeat(BookMap.OwnBase, 256).ToArray()); target.World.Maps.Add(field);
        Open(target, MapKind.Field, 1); target.TestChooseTiles(new PixelRect(0, 0, 2, 2)); Done(target.CopySelectionToClipboard());
        string ownPayload = clipboard;
        target.OpenTiles[8, 8] = 0; journal = target.JournalAt;
        Done(target.PasteSelectionFromClipboard(new PixelPoint(8, 8)));
        Check("matching local custom tile references paste", target.OpenTiles[8, 8] == BookMap.OwnBase && target.JournalAt == journal + 1, target.ClipboardStatus);
        foreign = JsonNode.Parse(ownPayload); foreign["Project"] = new string('F', 64);
        Rejected("same numeric tileset in another project rejected", foreign.ToJsonString());
        target.SetTilesetType(set, 0, 1); Settle();
        Rejected("changed tileset definition rejected", ownPayload);
        target.SetTilesetType(set, 0, 0); Settle();
        Png.Write(png, Enumerable.Repeat(0xffaa7722u, 256).ToArray(), 16, 16);
        Rejected("changed tileset artwork rejected using only its digest", ownPayload);

        Check("no pending journal sessions remain", source.OpenSessions.Length == 0 && target.OpenSessions.Length == 0);
        log($"PASS clipboard: {checks} checks. Injected transport; native OS interoperability is a separate manual check.");
        target.Close();
    }
}
