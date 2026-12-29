using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Triforge.Editor.Controls;
using Triforge.Editor.Engine;
using Triforge.Modding;

namespace Triforge.Editor.Views;

public sealed partial class MainWindow
{
    internal TilesheetWindow TilesheetDialog { get; private set; }
    internal Button StampTilesheetsButton { get; private set; }
    internal Task TilesheetPending { get; private set; } = Task.CompletedTask;
    private int _stampSheetId;
    private (int Map, int Set, int Count)? _tilesheetBrushMap;

    private bool CanUseStampTilesheet => _open?.Kind == MapKind.Field && CanPaint && !_worldBroken &&
        !EventsOn && !_after && !_typesView && !_mirrorView && !_painting && !_picking &&
        !_committingPaint && Shapes == null && !GeneratorsOpen;

    private Control TilesheetEntry()
    {
        StampTilesheetsButton = new Button
        {
            Content = "Tilesheets · Import / choose…", HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Center,
            IsEnabled = CanUseStampTilesheet,
        };
        ToolTip.SetTip(StampTilesheetsButton, _open?.Kind == MapKind.Field
            ? "Import your PNG, click a tile or drag a group, then stamp it on this field."
            : "Custom image tiles belong to project fields. Open or create a project field to use them.");
        StampTilesheetsButton.Click += (_, _) => TilesheetPending = OpenStampTilesheets();
        return StampTilesheetsButton;
    }

    private async Task OpenStampTilesheets()
    {
        if (!CanUseStampTilesheet || TilesheetDialog != null) return;
        var dialog = new TilesheetWindow(this, _stampSheetId);
        TilesheetDialog = dialog;
        FitGenerator(dialog);
        try { await dialog.ShowDialog(this); }
        finally { TilesheetDialog = null; _map.Focus(); }
    }

    internal List<BookTileset> StampSheets() => (_project.Tilesets ?? new())
        .Where(s => s.Surfaces == null && !string.IsNullOrWhiteSpace(s.Picture)).ToList();

    internal StampTilesheet ReadStampSheet(BookTileset set) => StampTilesheet.Read(TilesetFile(set),
        BlendArt.Is(set.Picture) ? set.Types?.Length : null);

    /// <summary>Take an immutable copy now: moving or editing the original cannot change later Save/Undo.</summary>
    internal int ImportStampTilesheet(string path)
    {
        if (!CanUseStampTilesheet) throw new InvalidOperationException("Open a project field on a visible tile layer first.");
        StampTilesheet.Read(path);
        string source = BlendTemp();
        File.Copy(path, source);
        var step = Begin("Import tilesheet " + Path.GetFileNameWithoutExtension(path), new[] { "world" });
        int id = NewTileset(source, Path.GetFileNameWithoutExtension(path));
        if (id < 0) { Discard(step); throw new InvalidDataException("The tilesheet could not be read."); }
        End(step);
        _stampSheetId = id;
        return id;
    }

    /// <summary>Prepare the selected art in this field's sheet, retaining all existing IDs and collision types.</summary>
    internal async Task UseStampTilesheet(int sourceId, PixelRect selection)
    {
        if (!CanUseStampTilesheet) throw new InvalidOperationException("Return to Stamp on a project field's lower or upper tile layer first.");
        var source = _project.Tilesets?.FirstOrDefault(s => s.Id == sourceId)
            ?? throw new InvalidDataException("This tilesheet was removed. Choose another one.");
        var sheet = ReadStampSheet(source);
        var chosen = sheet.Selection(selection);
        var used = chosen.Cast<int>().Where(i => i >= 0 && sheet.Tiles[i].Any(c => c >> 24 >= 128)).Distinct().ToArray();
        if (used.Length == 0) throw new InvalidDataException("The selection is fully transparent. Choose at least one visible tile.");
        var map = _project.Map(_open.Id);
        var numbers = new Dictionary<int,int>();
        if (map.Tileset == 0 || map.Tileset == sourceId)
        {
            foreach (int i in used) numbers[i] = BookMap.OwnBase + i;
            if (map.Tileset == 0)
            {
                var step = Begin("Use tilesheet " + source.Name, new[] { "world" });
                map.Tileset = sourceId;
                End(step);
                await Redraw();
            }
        }
        else
        {
            var current = _project.Tilesets?.FirstOrDefault(s => s.Id == map.Tileset);
            var existing = OwnOf(map.Id)?.Pictures.ToList() ?? new();
            if (existing.Count == 0 || (current?.Types?.Length ?? 0) > existing.Count)
                throw new InvalidDataException("This field's existing tilesheet is missing or incomplete. Restore it before adding tiles.");
            static string Key(uint[] pixels, int type) => type + ":" +
                Convert.ToBase64String(System.Runtime.InteropServices.MemoryMarshal.AsBytes(pixels.AsSpan()));
            var index = new Dictionary<string,int>();
            for (int i = 0; i < existing.Count; i++) index.TryAdd(Key(existing[i], current?.Types?.ElementAtOrDefault(i) ?? 0), i);
            var extra = new List<uint[]>();
            var types = new Dictionary<int,int>();
            foreach (int i in used)
            {
                int type = source.Types?.ElementAtOrDefault(i) ?? 0;
                string key = Key(sheet.Tiles[i], type);
                if (!index.TryGetValue(key, out int n))
                {
                    n = existing.Count + extra.Count;
                    if (n >= StampTilesheet.MaxTiles) throw new InvalidDataException("This field's tilesheet is full. Choose a smaller selection or another field.");
                    index[key] = n;
                    types[n] = type;
                    extra.Add(sheet.Tiles[i]);
                }
                numbers[i] = BookMap.OwnBase + n;
            }
            if (extra.Count > 0)
            {
                var change = PrepareBlend(map.Id, existing, extra, types);
                if (change.Before.Sheet == null) change.After.Sheet.Name = "Map tiles · " + map.Name;
                var step = Begin("Add tiles from " + source.Name, Array.Empty<string>(), session: false);
                step.Before["blends"] = change.Before;
                step.After["blends"] = change.After;
                RestoreSheet(change.After);
                Push(step);
                await Redraw();
            }
        }
        var brush = new int[chosen.GetLength(0), chosen.GetLength(1)];
        for (int y = 0; y < brush.GetLength(0); y++) for (int x = 0; x < brush.GetLength(1); x++)
            brush[y,x] = numbers.GetValueOrDefault(chosen[y,x], -1);
        ClearChoice();
        _placing = null;
        GrowEdges = false;
        SetBrush(brush);
        SetTool(PaintTool.Pencil);
        _tilesheetBrushMap = (map.Id, map.Tileset, _project.Tilesets.First(s => s.Id == map.Tileset).Types?.Length ?? 0);
        _stampSheetId = sourceId;
        ShowTab(SideTab.Place);
        UpdateBrushHint();
        _state.Text = $"{brush.GetLength(1)} × {brush.GetLength(0)} tiles selected. Click or drag on the map to stamp; Ctrl+Z undoes a stroke.";
    }

    // A brush prepared for one field must never silently use unrelated own IDs on a different field or after Undo.
    private void ValidateTilesheetBrush()
    {
        if (_tilesheetBrushMap is not { } from) return;
        var map = _open?.Kind == MapKind.Field ? _project.Map(_open.Id) : null;
        int count = _project.Tilesets?.FirstOrDefault(s => s.Id == map?.Tileset)?.Types?.Length ?? 0;
        if (map?.Id == from.Map && map.Tileset == from.Set && count >= from.Count) return;
        SetBrush(new[,] { { _openPicture?.PaletteIds.FirstOrDefault(t => t >= 0 && t < BookMap.OwnBase) ?? 0 } });
    }
}
