using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Triforge.Editor.Controls;
using Triforge.Editor.Engine;
using Triforge.Modding;

namespace Triforge.Editor.Views;

/// <summary>Mouse-first Stamp image library, with original sheet coordinates and rectangular selection.</summary>
internal sealed class TilesheetWindow : Window
{
    private readonly MainWindow _owner;
    private List<BookTileset> _sets = new();
    private StampTilesheet _sheet;
    private PixelPoint _start;
    private bool _dragging, _loading;
    private readonly TextBlock _details = new() { TextWrapping = TextWrapping.Wrap, Foreground = Ui.Muted };
    private readonly TextBlock _selection = new() { TextWrapping = TextWrapping.Wrap };
    private readonly TextBlock _message = new() { TextWrapping = TextWrapping.Wrap, Foreground = Ui.Muted };
    private readonly Image _preview = new() { MaxWidth = 240, MaxHeight = 170, Stretch = Stretch.Uniform, HorizontalAlignment = HorizontalAlignment.Left };
    internal readonly PixelGrid SheetGrid = new() { Zoom = 2, ShowGrid = true, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
    internal readonly ComboBox Sheets = new() { HorizontalAlignment = HorizontalAlignment.Stretch };
    internal readonly Button ImportButton = new() { Content = "Import owned PNG…" };
    internal readonly Button UseButton = new() { Content = "Use selection", Classes = { "gold" }, IsEnabled = false, IsDefault = true };
    internal readonly Button ZoomIn = new() { Content = "+", MinWidth = 36 };
    internal readonly Button ZoomOut = new() { Content = "−", MinWidth = 36 };
    internal Task Pending { get; private set; } = Task.CompletedTask;
    internal string ImportPath; // Self-tests supply a path; the same button and import action are exercised.
    internal string Message => _message.Text;
    internal int SelectedId => Sheets.SelectedIndex >= 0 && Sheets.SelectedIndex < _sets.Count ? _sets[Sheets.SelectedIndex].Id : 0;

    internal TilesheetWindow(MainWindow owner, int selected)
    {
        _owner = owner;
        Title = "Stamp · Tilesheets";
        Width = 940; Height = 700; MinWidth = 640; MinHeight = 440;
        WindowStartupLocation = WindowStartupLocation.CenterOwner; ShowInTaskbar = false;
        RenderOptions.SetBitmapInterpolationMode(_preview, Avalonia.Media.Imaging.BitmapInterpolationMode.None);
        var cancel = new Button { Content = "Close", IsCancel = true };
        cancel.Click += (_, _) => Close();
        ImportButton.Click += (_, _) => Pending = Import();
        UseButton.Click += (_, _) => Pending = Use();
        Sheets.SelectionChanged += (_, _) => { if (!_loading) LoadSheet(); };
        var zoom = new TextBlock { Text = "200%", VerticalAlignment = VerticalAlignment.Center };
        void ChangeZoom(int step) { SheetGrid.Zoom += step; zoom.Text = $"{SheetGrid.Zoom * 100}%"; ZoomOut.IsEnabled = SheetGrid.Zoom > 1; ZoomIn.IsEnabled = SheetGrid.Zoom < 8; }
        ZoomIn.Click += (_, _) => ChangeZoom(1);
        ZoomOut.Click += (_, _) => ChangeZoom(-1);
        var grid = new CheckBox { Content = "Grid", IsChecked = true };
        grid.IsCheckedChanged += (_, _) => SheetGrid.ShowGrid = grid.IsChecked == true;
        SheetGrid.CellPressed += (cell, right) =>
        {
            if (right || _sheet == null) return;
            _dragging = true; _start = cell;
            Select(new PixelRect(cell, new PixelSize(1,1)));
        };
        SheetGrid.CellDragged += cell =>
        {
            if (_dragging) Select(new PixelRect(Math.Min(_start.X,cell.X), Math.Min(_start.Y,cell.Y), Math.Abs(_start.X-cell.X)+1, Math.Abs(_start.Y-cell.Y)+1));
        };
        SheetGrid.CellReleased += _ => _dragging = false;
        SheetGrid.PointerCaptureLost += (_, _) => _dragging = false;
        var help = new TextBlock { Text = "Click one tile, or drag a rectangle. Use selection, then click the map to stamp it.", TextWrapping = TextWrapping.Wrap, FontSize = 15 };
        var rightPanel = new StackPanel { Spacing = 12, Margin = new Thickness(16,0,12,0), Children =
        {
            new TextBlock { Text = "Selection", Classes = { "title" }, FontSize = 20 }, _selection, _preview,
            new TextBlock { Text = "16 × 16 pixel tiles. Fully transparent tiles leave the map unchanged. Existing tiles and terrain stay in place.", TextWrapping = TextWrapping.Wrap, Foreground = Ui.Muted },
            new TextBlock { Text = "New tiles are walkable ground. Set their collision types in Database → Tilesets. Choose the lower or upper map layer before opening this picker.", TextWrapping = TextWrapping.Wrap, Foreground = Ui.Muted, FontSize = 12 },
        }};
        var selectionScroll = new ScrollViewer { Content = rightPanel, Width = 270,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        DockPanel.SetDock(selectionScroll, Dock.Right);
        var imageArea = new DockPanel { Children = { selectionScroll, new Border { Background = Ui.MapBack, Child = new ScrollViewer
        {
            Content = SheetGrid, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
        }}}};
        var top = new StackPanel { Spacing = 10, Margin = new Thickness(0,0,0,12), Children =
        {
            new TextBlock { Text = "Your tilesheets", Classes = { "title" }, FontSize = 25 }, help,
            new DockPanel { Children = { DockRight(ImportButton), Sheets } }, _details,
            new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { ZoomOut, zoom, ZoomIn, grid } },
        }};
        DockPanel.SetDock(top, Dock.Top);
        var actions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { UseButton, cancel } };
        var bottom = new DockPanel { Margin = new Thickness(0,12,0,0), LastChildFill = true, Children = { DockRight(actions), _message } };
        DockPanel.SetDock(bottom, Dock.Bottom);
        Content = new DockPanel { Margin = new Thickness(20), Children = { top, bottom, imageArea } };
        Closed += (_, _) => { SheetGrid.Bitmap?.Dispose(); (_preview.Source as IDisposable)?.Dispose(); };
        Refresh(selected);
    }

    private static Control DockRight(Control c) { DockPanel.SetDock(c, Dock.Right); c.Margin = new Thickness(10,0,0,0); return c; }

    private void Refresh(int selected)
    {
        _loading = true;
        _sets = _owner.StampSheets();
        Sheets.ItemsSource = _sets.Select(s => s.Name).ToArray();
        Sheets.SelectedIndex = _sets.Count == 0 ? -1 : Math.Max(0, _sets.FindIndex(s => s.Id == selected));
        _loading = false;
        LoadSheet();
    }

    private void LoadSheet()
    {
        _sheet = null; _dragging = false; SheetGrid.Chosen = null;
        SheetGrid.Bitmap?.Dispose(); SheetGrid.Bitmap = null;
        (_preview.Source as IDisposable)?.Dispose(); _preview.Source = null;
        UseButton.IsEnabled = false; _selection.Text = "Nothing selected";
        _details.Text = "No tilesheets yet. Import a PNG you own to start.";
        _message.Text = "PNG only · 16 × 16 tiles · no spacing or margins";
        if (SelectedId == 0) return;
        try
        {
            var set = _sets[Sheets.SelectedIndex];
            _sheet = _owner.ReadStampSheet(set);
            SheetGrid.Bitmap = Bitmaps.From(_sheet.Preview());
            _details.Text = $"{set.Name} · {_sheet.Columns} columns × {_sheet.Rows} rows · {_sheet.Tiles.Count} tiles";
        }
        catch (Exception e) { _message.Text = "Cannot open tilesheet: " + e.Message; _details.Text = "Choose another sheet or restore the missing image."; }
    }

    private void Select(PixelRect rect)
    {
        rect = _sheet.Clip(rect);
        if (rect.Width <= 0 || rect.Height <= 0) return;
        SheetGrid.Chosen = rect;
        var old = _preview.Source as IDisposable;
        _preview.Source = Bitmaps.From(_sheet.Preview(rect));
        old?.Dispose();
        _selection.Text = $"{rect.Width} × {rect.Height} tiles\nColumn {rect.X+1}, row {rect.Y+1}";
        UseButton.IsEnabled = rect.Y * _sheet.Columns + rect.X < _sheet.Tiles.Count &&
            _sheet.Selection(rect).Cast<int>().Any(i => i >= 0 && _sheet.Tiles[i].Any(c => c >> 24 >= 128));
        _message.Text = UseButton.IsEnabled ? "Ready to use on the map." : "This selection is fully transparent. Choose a visible tile.";
    }

    private async Task Import()
    {
        ImportButton.IsEnabled = false;
        try
        {
            string path = ImportPath;
            if (path == null)
            {
                var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
                {
                    Title = "Import a tilesheet image you own", AllowMultiple = false,
                    FileTypeFilter = new[] { new FilePickerFileType("PNG tilesheet") { Patterns = new[] { "*.png" } } },
                });
                if (files.Count == 0) return;
                path = files[0].TryGetLocalPath();
            }
            int id = _owner.ImportStampTilesheet(path);
            Refresh(id);
            _message.Text = "Imported. Click a tile or drag a group, then use the selection.";
        }
        catch (Exception e) { _message.Text = "Could not import: " + e.Message; }
        finally { ImportButton.IsEnabled = true; }
    }

    private async Task Use()
    {
        if (SheetGrid.Chosen is not { } rect || !UseButton.IsEnabled) return;
        UseButton.IsEnabled = ImportButton.IsEnabled = Sheets.IsEnabled = false;
        try { await _owner.UseStampTilesheet(SelectedId, rect); Close(); }
        catch (Exception e) { _message.Text = "Could not use selection: " + e.Message; }
        finally { UseButton.IsEnabled = ImportButton.IsEnabled = Sheets.IsEnabled = true; }
    }
}
