using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Triforge.Editor.Controls;
using Triforge.Editor.Engine;

namespace Triforge.Editor.Views;

/// <summary>Whole Link pictures and session-only timing previews, separate from sprite/effect LookModel playback.</summary>
public sealed partial class DatabaseWindow
{
    private static readonly object LinkAnimationOwner = new();
    private readonly Dictionary<LinkPose, LinkAnimationPreview> _anLinkDrafts = new();
    private readonly Stopwatch _anLinkClock = new();
    private readonly PixelCanvas _anLinkCanvas = new() { Zoom = 4, ShowGrid = false, IsHitTestVisible = false };
    private LinkAnimationPreview _anLink;
    private int _anLinkPicture, _anLinkStep, _anLinkStartTick;
    private bool _anLinkLoading, _anLinkFrameOnly;
    private string _anLinkNote = "";
    private Button _anLinkPlay;
    private TextBlock _anLinkStatus;

    private async Task AnOpenLink()
    {
        _anLinkLoading = true;
        _anLinkNote = "";
        AnBuildLink();
        try
        {
            var poses = await _link.CapturePoses();
            if (_anLink == null && poses.FirstOrDefault() is { } first) AnChooseLinkPose(first);
        }
        catch (Exception e) { _anLinkNote = "Could not capture Link's poses: " + e.Message; }
        finally
        {
            _anLinkLoading = false;
            if (ReferenceEquals(_anOwner, LinkAnimationOwner)) AnBuildLink();
        }
    }

    private void AnChooseLinkPose(LinkPose pose)
    {
        AnPauseLink();
        if (!_anLinkDrafts.TryGetValue(pose, out _anLink))
            _anLinkDrafts[pose] = _anLink = new LinkAnimationPreview(pose);
        _anLinkStep = 0;
        _anLinkPicture = _anLink.Steps[0].Picture;
        _anLinkFrameOnly = false;
    }

    private static TextBlock AnLinkText(string text) => new()
    { Text = text, FontSize = 12.5, TextWrapping = TextWrapping.Wrap, Classes = { "muted" } };

    private Button AnLinkButton(string text, string name, Action action, bool enabled = true)
    {
        var button = Act(text, action, text);
        button.Name = name;
        button.IsEnabled = enabled;
        return button;
    }

    private void AnBuildLink()
    {
        if (_anLinkCanvas.Parent is Border old) old.Child = null;
        _anCenter.Children.Clear();
        _anRight.Children.Clear();
        _anCenter.Children.Add(new TextBlock { Text = "Link · whole frames", Classes = { "title" }, FontSize = 15 });
        _anCenter.Children.Add(AnLinkText("Paint Link in a complete pose. His body pixels go back into the shared sheet, so other poses using those tiles change too. Sword, shield and item pixels are shown but cannot be painted here."));
        _anCenter.Children.Add(AnLinkText("Sheet edits work in the game after Done and Save. Frame order and timing below are preview experiments for this window only; they are not saved or played in the game."));
        _anCenter.Children.Add(AnLinkButton("Open Link's sheet and colours", "LinkAnimationSheet", () => { _lkPose = null; _lkFrame = null; _lkList.SelectedIndex = 0; ShowCategory("Link's sheet"); }));
        if (_anLinkLoading) { _anCenter.Children.Add(AnLinkText("Capturing standing, walking, sword and spin samples…")); return; }
        if (_anLinkNote.Length > 0) _anCenter.Children.Add(AnLinkText(_anLinkNote));
        if (_anLink == null)
        {
            _anCenter.Children.Add(AnLinkText("No poses were captured. Link's sheet and colours can still be edited on the Link page."));
            return;
        }

        var poses = _link.Poses;
        var choose = new ComboBox { Name = "LinkAnimationPose", ItemsSource = poses.Select(p => p.Name).ToList(),
            SelectedIndex = poses.IndexOf(_anLink.Pose), HorizontalAlignment = HorizontalAlignment.Stretch };
        choose.SelectionChanged += (_, _) =>
        {
            if (choose.SelectedIndex < 0 || poses[choose.SelectedIndex] == _anLink.Pose) return;
            AnChooseLinkPose(poses[choose.SelectedIndex]); AnBuildLink();
        };
        _anCenter.Children.Add(RowOf("Captured pose", choose));
        _anCenter.Children.Add(AnLinkText($"{_anLink.Pose.Frames.Count} whole pictures. Captured samples include transitions and are not guaranteed seamless loops."));
        var strip = new WrapPanel();
        for (int i = 0; i < _anLink.Pose.Frames.Count; i++)
        {
            int picture = i;
            var frame = _anLink.Pose.Frames[i];
            var thumb = Thumb(frame.Draw(_link.Indexes, _ => LkColours()), frame.Width, frame.Height,
                $"Picture {i + 1}", i == _anLinkPicture, null);
            var button = new Button { Name = "LinkAnimationPicture" + i, Content = thumb, Padding = new Thickness(0),
                Margin = new Thickness(0, 0, 4, 4) };
            ToolTip.SetTip(button, "Choose picture " + (i + 1));
            button.Click += (_, _) => { AnPauseLink(); _anLinkPicture = picture; _anLinkFrameOnly = true; AnBuildLink(); };
            strip.Children.Add(button);
        }
        _anCenter.Children.Add(strip);
        var paint = StudioButton("Paint whole frames in the Pixel Studio", () =>
        {
            AnPauseLink();
            // LinkDoc retains this pose, and uses the established sheet undo/save/import/export path.
            _lkPose = _anLink.Pose; _lkFrame = _lkPose.Frames[_anLinkPicture];
            OpenStudio(new LinkDoc(this), _anLinkPicture);
        });
        paint.Name = "LinkAnimationPaint";
        _anCenter.Children.Add(paint);

        _anRight.Children.Add(new TextBlock { Text = "Preview only · not game playback", Classes = { "title" }, FontSize = 14,
            TextWrapping = TextWrapping.Wrap });
        _anRight.Children.Add(AnLinkText("Order and timing reset when this window closes. Use Reset sample to restore the recorded order and durations."));
        _anRight.Children.Add(new Border { Child = _anLinkCanvas, Padding = new Thickness(8),
            Background = new SolidColorBrush(Color.Parse("#150d12")), HorizontalAlignment = HorizontalAlignment.Left });
        _anLinkStatus = AnLinkText("");
        _anLinkStatus.Name = "LinkAnimationStatus";
        _anRight.Children.Add(_anLinkStatus);
        var transport = new WrapPanel();
        _anLinkPlay = AnLinkButton(_anLinkClock.IsRunning ? "Pause" : "Play", "LinkAnimationPlay", AnPlayLink);
        transport.Children.Add(_anLinkPlay);
        transport.Children.Add(AnLinkButton("Previous", "LinkAnimationPrevious", () => AnStepLink(-1)));
        transport.Children.Add(AnLinkButton("Next", "LinkAnimationNext", () => AnStepLink(1)));
        _anRight.Children.Add(transport);

        var steps = new ListBox { Name = "LinkAnimationSteps", MaxHeight = 150, FontSize = 12.5 };
        foreach (var step in _anLink.Steps)
            steps.Items.Add(new ListBoxItem { Content = $"Picture {step.Picture + 1} · {step.Ticks}/60 s" });
        steps.SelectedIndex = _anLinkStep;
        steps.SelectionChanged += (_, _) =>
        {
            if (steps.SelectedIndex < 0 || steps.SelectedIndex == _anLinkStep && !_anLinkFrameOnly) return;
            AnPauseLink(); _anLinkStep = steps.SelectedIndex;
            _anLinkPicture = _anLink.Steps[_anLinkStep].Picture; _anLinkFrameOnly = false; AnBuildLink();
        };
        _anRight.Children.Add(steps);
        var length = AnLinkText("");
        void Length() => length.Text = $"Sample length: {_anLink.TotalTicks}/60 s ({_anLink.TotalTicks / 60.0:0.###} s)";
        Length();
        var time = Num(_anLink.Steps[_anLinkStep].Ticks, 1, 255, value =>
        {
            AnPauseLink(); _anLink.SetTime(_anLinkStep, value);
            var step = _anLink.Steps[_anLinkStep];
            ((ListBoxItem)steps.Items[_anLinkStep]).Content = $"Picture {step.Picture + 1} · {step.Ticks}/60 s";
            Length(); AnDrawLink(_anLinkStep);
        });
        time.Name = "LinkAnimationTime";
        ToolTip.SetTip(time, "Duration of the selected step in 60ths of a second; preview only");
        _anRight.Children.Add(RowOf("Step time (60ths)", time));
        _anRight.Children.Add(length);
        var edit = new WrapPanel();
        edit.Children.Add(AnLinkButton("Add chosen picture", "LinkAnimationAdd", () =>
        { AnPauseLink(); _anLink.Add(_anLinkPicture); _anLinkStep = _anLink.Steps.Count - 1; _anLinkFrameOnly = false; AnBuildLink(); }));
        edit.Children.Add(AnLinkButton("Remove step", "LinkAnimationRemove", () =>
        { AnPauseLink(); _anLink.Remove(_anLinkStep); _anLinkStep = Math.Min(_anLinkStep, _anLink.Steps.Count - 1); AnSelectLinkStep(); }, _anLink.Steps.Count > 1));
        edit.Children.Add(AnLinkButton("Move earlier", "LinkAnimationEarlier", () => AnMoveLink(-1), _anLinkStep > 0));
        edit.Children.Add(AnLinkButton("Move later", "LinkAnimationLater", () => AnMoveLink(1), _anLinkStep < _anLink.Steps.Count - 1));
        edit.Children.Add(AnLinkButton("Reset sample", "LinkAnimationReset", () =>
        { AnPauseLink(); _anLink.Reset(); _anLinkStep = 0; AnSelectLinkStep(); }));
        _anRight.Children.Add(edit);
        AnDrawLink(_anLinkStep);
    }

    private void AnSelectLinkStep()
    {
        _anLinkPicture = _anLink.Steps[_anLinkStep].Picture;
        _anLinkFrameOnly = false;
        AnBuildLink();
    }
    private void AnMoveLink(int direction)
    { AnPauseLink(); _anLinkStep = _anLink.Move(_anLinkStep, direction); AnSelectLinkStep(); }
    private void AnStepLink(int direction)
    {
        if (_anLinkClock.IsRunning) _anLinkStep = _anLink.StepAt(AnLinkTickNow);
        AnPauseLink();
        _anLinkStep = (_anLinkStep + direction + _anLink.Steps.Count) % _anLink.Steps.Count;
        AnSelectLinkStep();
    }
    private long AnLinkTickNow => _anLinkStartTick + (long)(_anLinkClock.Elapsed.TotalSeconds * 60);
    private void AnPlayLink()
    {
        if (_anLinkClock.IsRunning)
        {
            _anLinkStep = _anLink.StepAt(AnLinkTickNow); AnPauseLink(); AnSelectLinkStep(); return;
        }
        _anLinkFrameOnly = false;
        _anLinkStartTick = _anLink.Steps.Take(_anLinkStep).Sum(s => s.Ticks);
        _anLinkClock.Restart(); _anTimer.Start();
        _anLinkPlay.Content = "Pause";
        AnTickLink();
    }
    private void AnPauseLink()
    {
        _anLinkClock.Stop();
        if (ReferenceEquals(_anOwner, LinkAnimationOwner)) _anTimer.Stop();
        if (_anLinkPlay != null) _anLinkPlay.Content = "Play";
    }
    private void AnTickLink()
    {
        if (_tab != "Animations" || _studio != null) { AnPauseLink(); return; }
        if (_anLinkClock.IsRunning && _anLink != null) AnDrawLink(_anLink.StepAt(AnLinkTickNow));
    }
    private void AnDrawLink(int step)
    {
        int picture = _anLinkFrameOnly ? _anLinkPicture : _anLink.Steps[step].Picture;
        _anLinkCanvas.Zoom = Math.Clamp(240 / Math.Max(_anLink.Width, _anLink.Height), 1, 6);
        _anLinkCanvas.ShowColours(_anLink.DrawPicture(picture, _link.Indexes, _ => LkColours()), _anLink.Width, _anLink.Height);
        _anLinkStatus.Text = _anLinkFrameOnly ? $"Chosen picture {picture + 1} · preview only"
            : $"Step {step + 1}/{_anLink.Steps.Count} · picture {picture + 1} · {_anLink.Steps[step].Ticks}/60 s";
    }

    internal LinkAnimationPreview LinkAnimationShown => _anLink;
    internal bool LinkAnimationPlaying => _anLinkClock.IsRunning;
    internal Task TestOpenLinkAnimation() => OpenLook(LinkAnimationOwner);
}
