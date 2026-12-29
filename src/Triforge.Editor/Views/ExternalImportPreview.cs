using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Triforge.Editor.Controls;
using Triforge.Editor.Engine;

namespace Triforge.Editor.Views;

/// <summary>A review of frozen artwork and conversion notes; closing or Escape never imports.</summary>
internal sealed class ExternalImportPreview : Window
{
    private readonly Image _image = new() { Stretch = Stretch.Uniform, MinHeight = 180, MaxHeight = 320 };
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(1.0 / 60) };
    private WriteableBitmap _bitmap;
    private bool _accepted;
    internal static Func<ExternalImportPreview, bool> TestDecision;
    internal Button ImportButton { get; }
    internal Button CancelButton { get; }
    internal string Report { get; }

    internal ExternalImportPreview(string title, string summary, uint[] pixels, int width, int height, IEnumerable<string> notes, LookModel animation = null)
    {
        Title = title; Width = 760; Height = 710; MinWidth = 520; MinHeight = 480;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        ShowInTaskbar = false;
        Report = summary + "\n\n" + string.Join("\n", notes.Distinct().Select(n => "• " + n));
        ImportButton = new Button { Content = "Import", Classes = { "gold" }, MinWidth = 100 };
        CancelButton = new Button { Content = "Cancel", IsCancel = true, MinWidth = 100 };
        ImportButton.Click += (_, _) => { _accepted = true; Close(); };
        CancelButton.Click += (_, _) => Close();
        var body = new StackPanel { Spacing = 12 };
        body.Children.Add(new TextBlock { Text = summary, TextWrapping = TextWrapping.Wrap });
        RenderOptions.SetBitmapInterpolationMode(_image, BitmapInterpolationMode.None);
        body.Children.Add(new Border { Background = new SolidColorBrush(Color.Parse("#38313d")), Padding = new Thickness(8), Child = _image });
        ShowPixels(pixels, width, height);
        if (animation != null)
        {
            int tick = 0;
            bool playing = true;
            var tags = new ComboBox { ItemsSource = animation.Animations.Select(a => a.Name).ToArray(), SelectedIndex = 0, MinWidth = 220 };
            var play = new Button { Content = "Pause" };
            play.Click += (_, _) => { playing = !playing; play.Content = playing ? "Pause" : "Play"; };
            tags.SelectionChanged += (_, _) => { tick = 0; DrawFrame(); };
            body.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, Children = { tags, play } });
            void DrawFrame()
            {
                var a = animation.Animations[Math.Max(0, tags.SelectedIndex)];
                int remaining = tick % Math.Max(1, a.Times.Sum()), step = 0;
                while (step < a.Times.Count - 1 && remaining >= a.Times[step]) remaining -= a.Times[step++];
                ShowPixels(animation.Pictures[a.Frames[step]], animation.FrameWidth, animation.FrameHeight);
            }
            _timer.Tick += (_, _) => { if (playing) { tick++; DrawFrame(); } };
            Opened += (_, _) => _timer.Start();
        }
        body.Children.Add(new TextBlock { Text = "Import notes", FontWeight = FontWeight.SemiBold, FontSize = 16 });
        body.Children.Add(new TextBlock { Text = string.Join("\n\n", notes.Distinct()), TextWrapping = TextWrapping.Wrap });
        var panel = new DockPanel { Margin = new Thickness(20), LastChildFill = true };
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Spacing = 10, Margin = new Thickness(0, 16, 0, 0), Children = { CancelButton, ImportButton } };
        DockPanel.SetDock(buttons, Dock.Bottom); panel.Children.Add(buttons);
        panel.Children.Add(new ScrollViewer { Content = body, HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled });
        Content = panel;
        Closed += (_, _) => { _timer.Stop(); _image.Source = null; _bitmap?.Dispose(); _bitmap = null; };
        TitleChrome.Dialog(this);
    }

    internal async Task<bool> Confirm(Window owner)
    {
        if (MainWindow.SelfTesting && TestDecision != null)
        {
            Show();
            (TestDecision(this) ? ImportButton : CancelButton).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            return _accepted;
        }
        await ShowDialog(owner);
        return _accepted;
    }

    private void ShowPixels(uint[] pixels, int width, int height)
    {
        var previous = _bitmap;
        _image.Source = _bitmap = Bitmap(pixels, width, height);
        previous?.Dispose();
    }

    private static WriteableBitmap Bitmap(uint[] pixels, int width, int height)
    {
        var bgra = new byte[pixels.Length * 4];
        for (int i = 0; i < pixels.Length; i++)
        {
            uint c = pixels[i];
            bgra[i * 4] = (byte)(c >> 16); bgra[i * 4 + 1] = (byte)(c >> 8); bgra[i * 4 + 2] = (byte)c; bgra[i * 4 + 3] = (byte)(c >> 24);
        }
        return Bitmaps.From(bgra, width, height);
    }

    internal static byte[] PngBytes(ExternalAssetImport.Tiles plan)
    {
        using var bitmap = Bitmap(plan.Pixels, plan.Width, plan.Height);
        using var stream = new MemoryStream(); bitmap.Save(stream, PngBitmapEncoderOptions.Default); return stream.ToArray();
    }
}
