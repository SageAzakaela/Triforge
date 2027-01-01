using System.Text.Json;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;

namespace Triforge.Editor.Views;

/// <summary>
/// First-run reference tour, replayable from Help. The optional practice guide works on the current map.
/// </summary>
public sealed partial class MainWindow
{
    private readonly Dictionary<string, Control> _tourTargets = new();
    private Panel _tourLayer;
    private int _tourStep = -1;

    private static string SettingsFile => Path.Combine(PlayerFiles, "LauncherData", "editor-settings.json");

    private sealed class EditorSettings { public bool TourSeen { get; set; } public string TourStyle { get; set; } = "Mixed"; public string TourChapter { get; set; } public int InterfaceSize { get; set; } = 100; public string Look { get; set; } public bool? Moving { get; set; } }

    private static EditorSettings ReadSettings()
    {
        try { return JsonSerializer.Deserialize<EditorSettings>(File.ReadAllText(SettingsFile)) ?? new(); }
        catch (Exception) { return new(); }
    }

    private static void WriteSettings(EditorSettings s)
    {
        try { Directory.CreateDirectory(Path.GetDirectoryName(SettingsFile)); File.WriteAllText(SettingsFile, JsonSerializer.Serialize(s)); }
        catch (Exception) { }
    }

    /// <summary>The interface's size as it was left (View > Interface size), before the first window opens.</summary>
    internal static void UseInterfaceSize() => UiSize.Choose(ReadSettings().InterfaceSize);

    /// <summary>The look chosen in the editor (View > Look); null: the launcher's.</summary>
    private static string ChosenLook => ReadSettings().Look;

    /// <summary>The look as it was left, else the launcher's; its backgrounds moving as they were left, else as the launcher's do.</summary>
    internal static void UseLook()
    {
        var s = ReadSettings();
        EditorLook.Choose(s.Look ?? EditorLook.Launcher, s.Moving ?? EditorLook.LauncherMoves);
    }

    // shown while the mouse is over its line; nothing kept
    private static void TryLook(string look) => EditorLook.Choose(look ?? EditorLook.Launcher, ReadSettings().Moving ?? EditorLook.LauncherMoves);

    internal void ChooseLook(string look)
    {
        var s = ReadSettings();
        s.Look = look;
        WriteSettings(s);
        UseLook();
        _state.Text = $"Look: {EditorLook.All.First(a => a.Id == EditorLook.Now).Name}.";
    }

    internal void ChooseMoving(bool on)
    {
        var s = ReadSettings();
        s.Moving = on;
        WriteSettings(s);
        UseLook();
        _state.Text = EditorLook.Classic ? "Classic has no moving backgrounds." : on ? "The backgrounds move." : "The backgrounds stand still.";
    }

    /// <summary>The interface's size chosen: every window at once, the map's zoom as it was.</summary>
    internal void SetInterfaceSize(int percent)
    {
        double zoom = MapZoom;
        UiSize.Choose(percent);
        UpdateLayout();
        SetScale(zoom);
        Avalonia.Threading.Dispatcher.UIThread.Post(()=>{RefreshStampLayout();if(StampWorkshopActive&&_stampBottom)FitStampDock();});
        var s = ReadSettings();
        s.InterfaceSize = UiSize.Percent;
        WriteSettings(s);
        _state.Text = $"Interface size: {UiSize.Percent} %.";
    }

    /// <summary>The tour on the first start (never in the self test unless asked).</summary>
    private void TourOnFirstStart()
    {
        if (SelfTesting || ReadSettings().TourSeen) return;
        StartTour();
    }

    private Control TourLayer()
    {
        _tourLayer = new Panel { IsVisible = false, Background = Brushes.Transparent };
        return _tourLayer;
    }

    // ---------------------------------------------------------------- F1: the keys

    private static readonly (string Group, (string Keys, string What)[] Rows)[] kKeys =
    {
        ("The layers (RPG Maker's)", new[]
        {
            ("F5 / 1", "The lower layer: the ground, painted with the chipset"), ("F6 / 2", "The upper layer: tiles drawn over Link (a room: its layer 3)"),
            ("F7 / 3", "The events: people, doors, chests, events with commands"),
        }),
        ("Drawing (the lower and upper layers)", new[]
        {
            ("B / P", "The pencil"), ("R / O / G / E", "Rectangle, ellipse, fill, eraser"), ("S / V / A", "Inspect a tile or object. Drag to select a region."),
            ("Right-drag", "Take the tiles under the mouse as the brush"), ("Shift + click", "A straight line"),
            ("Right-click", "The menu: what can be done on this tile"), ("Alt + click", "Use a room piece as the brush"),
        }),
        ("The events (F7)", new[]
        {
            ("Click / drag", "Choose an event, move it"), ("Double click", "Open the event, or a new event on an empty tile"), ("Right click", "The menu: new, quick event, cut, copy, paste, Link's start, test play"),
            ("Enter", "Open the event chosen"), ("Ctrl + click / Ctrl+Enter", "Go where it leads (an entrance, a door...)"), ("Arrows (Shift: 4 times)", "Move what is chosen"),
            ("Delete", "Take away what is chosen"), ("Escape", "Choose nothing"), ("Ctrl+C / X / V / D", "Copy, cut, paste, duplicate"), ("Ctrl+A", "Choose everything"),
        }),
        ("Seeing", new[]
        {
            ("F / Ctrl+0", "The whole map in the window"), ("+ / - / Ctrl+1...4", "Zoom"), ("Ctrl+G", "The grid"), ("Middle drag / Space + drag", "Move the view"), ("H", "Hide or show the marks"), ("K", "Where the doors lead (the links)"),
            ("C", "An area's tile types / a room's walls and floors"), ("L", "A room's layers"), ("N", "The maps around, whole: click one to paint on it"), ("Ctrl + arrows", "The map beside, in that way"), ("Alt + Left", "Back to the map before"),
        }),
        ("Windows", new[] { ("F4", "Show or hide the inspector"), ("M", "The map's details"), ("Ctrl+O", "Go to a map"), ("Tab", "Only the map, the panels hidden / in a dungeon's room: the Dungeon Overview") }),
        ("Everything", new[]
        {
            ("Ctrl+Z / Ctrl+Y", "Undo, redo (Ctrl+Shift+Z too)"), ("Ctrl+S / Ctrl+Shift+S", "Save, save as a new game data"), ("F9", "Test play: a new game, Link on his start tile"), ("F8", "The database"),
            ("Ctrl+P", "The map's properties"), ("Ctrl+M", "The game's texts"), ("Ctrl+F", "Find on the maps"), ("F1", "These keys"),
        }),
    };

    private Window _keysWindow;

    internal void ShowKeys()
    {
        if (_keysWindow is { IsVisible: true }) { _keysWindow.Activate(); return; }
        var list = new StackPanel { Spacing = 4, Margin = new Thickness(20, 8, 20, 20) };
        foreach (var (group, rows) in kKeys)
        {
            list.Children.Add(new TextBlock { Text = group, Classes = { "title" }, FontSize = 14, Margin = new Thickness(0, 10, 0, 2) });
            foreach (var (keys, what) in rows)
            {
                var g = new Grid { ColumnDefinitions = new ColumnDefinitions("190,*"), ColumnSpacing = 12 };
                g.Children.Add(new Border { Background = Ui.Island, CornerRadius = new CornerRadius(6), Padding = new Thickness(8, 3), HorizontalAlignment = HorizontalAlignment.Left, Child = new TextBlock { Text = keys, FontSize = 12.5 } });
                var t = new TextBlock { Text = what, FontSize = 13, VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap };
                Grid.SetColumn(t, 1);
                g.Children.Add(t);
                list.Children.Add(g);
            }
        }
        var tour = new Button { Content = "Show the guided tour again", Margin = new Thickness(20, 10, 20, 16), HorizontalAlignment = HorizontalAlignment.Left };
        var d = new DockPanel();
        d.Children.Add(Docked(tour, Dock.Bottom));
        d.Children.Add(new ScrollViewer { Content = list });
        _keysWindow = new Window { Title = "Keys", Width = 600, Height = 680, MinWidth = 420, MinHeight = 360, WindowStartupLocation = WindowStartupLocation.CenterOwner, ShowInTaskbar = false, Content = d };
        tour.IsVisible = Shapes == null && !GeneratorsOpen && _overview == null && _storyView == null;
        tour.Click += (_, _) => { _keysWindow.Close(); StartTour(); };
        TitleChrome.Dialog(_keysWindow);
        _keysWindow.KeyDown += (_, e) => { if (e.Key is Key.Escape or Key.F1) { _keysWindow.Close(); e.Handled = true; } };
        _keysWindow.Show(this);
    }

    internal Window KeysWindow => _keysWindow;

    // ---- the self test's hands (--finish10)
    private Border _tourBubble;
    internal Rect TestTourBubble() => _tourBubble?.TranslatePoint(default, _tourLayer) is { } p ? new Rect(p, _tourBubble.Bounds.Size) : default;
    internal bool TestTourSeen => ReadSettings().TourSeen;
    internal void TestShowTab(int k) => ShowTab((SideTab)k);
}
