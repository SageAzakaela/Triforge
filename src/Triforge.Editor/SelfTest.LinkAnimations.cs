using Triforge.Api;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.VisualTree;
using Triforge.Editor.Engine;
using Triforge.Editor.Views;

namespace Triforge.Editor;

/// <summary>--linkanimations: capture, timing, actual pointer controls, sheet undo/cancel/save, and owner switching.</summary>
internal static partial class SelfTest
{
    private static void LinkAnimations(MainWindow w, string folder, string assets, Action<string> log)
    {
        int passed = 0, failed = 0;
        void Check(string name, bool value)
        { log($"linkanimations: {(value ? "OK" : "FAILED")} {name}"); if (value) passed++; else failed++; }
        void Settle() { for (int i = 0; i < 5; i++) Pump(Task.Delay(20)); }
        T Named<T>(Window window, string name) where T : Control => window.GetVisualDescendants().OfType<T>().Single(c => c.Name == name);
        void ClickControl(Window window, Control control)
        {
            control.BringIntoView(); Settle();
            var p = control.TranslatePoint(new Point(control.Bounds.Width / 2, control.Bounds.Height / 2), window);
            if (p == null || !control.IsEffectivelyVisible || !control.IsEffectivelyEnabled) throw new Exception("Unreachable control: " + control.Name);
            window.MouseDown(p.Value, MouseButton.Left); window.MouseUp(p.Value, MouseButton.Left); Settle();
        }
        void Click(Window window, string name) => ClickControl(window, Named<Button>(window, name));

        // Independently check repeated frames, exact boundaries, positive durations and stable body anchoring.
        var small = new LinkFrame { Width = 8, Height = 8, Pixels = new uint[64], OriginX = 0, OriginY = 0,
            Pieces = new[] { new SpriteFrame.Piece(0, 0, 0, 0, false, false, 8) }, SheetTiles = new() { [0] = 0 } };
        var wide = new LinkFrame { Width = 16, Height = 8, Pixels = new uint[128], OriginX = 8, OriginY = 0,
            Pieces = new[] { new SpriteFrame.Piece(8, 0, 0, 0, false, false, 8) }, SheetTiles = new() { [0] = 0 } };
        var pose = new LinkPose { Name = "Synthetic" };
        pose.Record(small); pose.Record(small); pose.Record(wide); pose.Record(small);
        var preview = new LinkAnimationPreview(pose);
        Check("capture preserves A,A,B,A as A(2),B(1),A(1)", pose.Frames.Count == 2 && preview.Steps.SequenceEqual(new[] {
            new LinkAnimationStep(0, 2), new LinkAnimationStep(1, 1), new LinkAnimationStep(0, 1) }));
        Check("60ths boundaries and loop wrap", preview.StepAt(0) == 0 && preview.StepAt(1) == 0 && preview.StepAt(2) == 1 && preview.StepAt(3) == 2 && preview.StepAt(4) == 0);
        var sheet = Enumerable.Repeat((byte)1, LinkModel.Width * LinkModel.Height).ToArray();
        uint[] Colours(int _) => new uint[] { 0, 0xff123456 };
        Check("different cropped sizes retain the same body anchor", preview.Width == 16 && preview.Draw(0, sheet, Colours).SequenceEqual(preview.Draw(1, sheet, Colours)));
        preview.SetTime(0, 0); preview.SetTime(1, 999);
        Check("duration bounds are 1..255", preview.Steps[0].Ticks == 1 && preview.Steps[1].Ticks == 255);
        preview.Reset(); preview.Remove(2); preview.Remove(1); preview.Remove(0);
        Check("last step cannot be removed", preview.Steps.Count == 1);
        preview.Add(1); int moved = preview.Move(1, -1);
        Check("reorder keeps picture and time together", moved == 0 && preview.Steps[0] == new LinkAnimationStep(1, 8));
        preview.Reset(); Check("reset does not mutate captured timing", preview.TotalTicks == 4 && pose.CapturedSteps[0].Ticks == 2);

        LinkModel link = null;
        byte[] original = null;
        byte[] edited = null;
        w.TestDatabaseWindow = win =>
        {
            win.Show(); Settle();
            link = win.LinkData; original = link.Indexes.ToArray();
            win.ShowCategory("Own looks"); Settle();
            var owners = win.GetVisualDescendants().OfType<ListBox>().Single(l => l.Items.OfType<ListBoxItem>().Any(i => (i.Content as string)?.EndsWith("whole frames") == true));
            var owner = owners.Items.OfType<ListBoxItem>().Single(i => (i.Content as string)?.EndsWith("whole frames") == true);
            owners.ScrollIntoView(owner); Settle(); ClickControl(win, owner);
            Pump(link.CapturePoses()); Settle();
            Check("Link selectable with the mouse", win.LinkAnimationShown != null && win.LookShown == null);
            win.MakeLook(); Check("Link cannot acquire a sprite/effect look", win.LookShown == null && win.LinkAnimationShown != null);
            Check("standing, walking, sword and spin captured", link.Poses.Count == 13 && link.Poses.All(p => p.CapturedSteps.Count > 0));
            Check("capture records all 428 sample ticks", link.Poses.Sum(p => p.CapturedSteps.Sum(s => s.Ticks)) == 428);
            Check("capture leaves the editable sheet unchanged", link.Indexes.SequenceEqual(original));
            var pick = Named<ComboBox>(win, "LinkAnimationPose");
            pick.SelectedIndex = link.Poses.FindIndex(p => p.Name == "Walking down"); Settle();
            var draft = win.LinkAnimationShown;
            Check("walking has repeated timed steps", draft.Steps.Count > draft.Pose.Frames.Count && draft.TotalTicks == 40);
            Snap(win, Path.Combine(folder, "linkanimations_walk.png"));
            var num = Named<NumericUpDown>(win, "LinkAnimationTime");
            num.Value = 13; Settle();
            Check("duration editing retains the input control", ReferenceEquals(num, Named<NumericUpDown>(win, "LinkAnimationTime")));
            var spinner = num.GetVisualDescendants().OfType<Button>().First(b => b.Name == "PART_IncreaseButton");
            ClickControl(win, spinner);
            Check("mouse spinner increases duration", draft.Steps[0].Ticks == 14);
            num.Value = 13; Settle();
            Check("step time changes the preview only", draft.Steps[0].Ticks == 13 && link.Indexes.SequenceEqual(original));
            Click(win, "LinkAnimationPicture1");
            int before = draft.Steps.Count;
            Click(win, "LinkAnimationAdd");
            Check("mouse adds the chosen whole picture", draft.Steps.Count == before + 1 && draft.Steps[^1].Picture == 1);
            Click(win, "LinkAnimationEarlier");
            Check("mouse reorders the step", draft.Steps[^2] == new LinkAnimationStep(1, 8));
            Click(win, "LinkAnimationRemove");
            Check("mouse removes the selected step", draft.Steps.Count == before);
            Click(win, "LinkAnimationReset");
            Check("mouse resets captured timing", draft.Steps.SequenceEqual(draft.Pose.CapturedSteps));
            Click(win, "LinkAnimationNext");
            Check("next steps while paused", Named<ListBox>(win, "LinkAnimationSteps").SelectedIndex == 1 && !win.LinkAnimationPlaying);
            Click(win, "LinkAnimationPrevious");
            Check("previous steps while paused", Named<ListBox>(win, "LinkAnimationSteps").SelectedIndex == 0);
            Click(win, "LinkAnimationPlay"); Check("mouse starts playback", win.LinkAnimationPlaying);
            Pump(Task.Delay(120)); Settle();
            Check("playback advances the visible sample", !Named<TextBlock>(win, "LinkAnimationStatus").Text.StartsWith("Step 1/"));
            Click(win, "LinkAnimationPlay"); Check("mouse pauses playback", !win.LinkAnimationPlaying);
            Click(win, "LinkAnimationPlay"); win.ShowCategory("Link"); Settle();
            Check("leaving Animations pauses playback", !win.LinkAnimationPlaying);
            win.ShowCategory("Own looks"); Settle(); Click(win, "LinkAnimationReset");
            Check("returning does not autoplay", !win.LinkAnimationPlaying);
            Click(win, "LinkAnimationPicture0"); Click(win, "LinkAnimationPaint");
            Check("whole-frame studio opens by mouse", win.StudioShown != null);
            var frame = draft.Pose.Frames[0];
            var at = Enumerable.Range(0, frame.Width * frame.Height).First(i => frame.Pixels[i] != 0 && frame.Source(i % frame.Width, i / frame.Width) is { SheetX: >= 0 });
            var source = frame.Source(at % frame.Width, at / frame.Width).Value;
            int index = source.SheetY * LinkModel.Width + source.SheetX;
            var studio = win.StudioShown;
            studio.TestTool(0); studio.TestColour(link.Indexes[index] == 2 ? 3 : 2);
            studio.Canvas.TestPress(new PixelPoint(at % frame.Width, at / frame.Width)); studio.Canvas.TestRelease(); Settle();
            Pump(studio.TestFinish(true)); Settle(); win.Checkpoint();
            edited = link.Indexes.ToArray();
            Check("whole-frame painting maps to Link's sheet", !edited.SequenceEqual(original) && edited[index] != original[index]);
            Pump(win.Undo()); Settle(); Check("sheet painting undoes", link.Indexes.SequenceEqual(original));
            Pump(win.Redo()); Settle(); Check("sheet painting redoes", link.Indexes.SequenceEqual(edited));
            // Verify the same bytes that saving the editor writes, in a separate disposable copy.
            string copy = Path.Combine(folder, "linkanimations_saved.dat"); File.Copy(assets, copy, true);
            var data = new GameDataFile(copy); link.WriteTo(data, copy: true); data.Save(copy);
            Check("edited sheet round-trips through game data", LinkModel.Load(new GameDataFile(copy), null).Indexes.SequenceEqual(edited));
            var octo = win.SpritesData.All.First(s => s.Id == 8);
            Pump(win.OpenLook(octo)); Settle(); win.MakeLook(); Settle();
            Check("sprite own-look animations still work after Link", win.LookShown != null && win.LookShown.Animations.Count > 0);
            Pump(win.TestOpenLinkAnimation()); Settle();
            Check("returning to Link preserves session draft", ReferenceEquals(win.LinkAnimationShown, draft));
            Snap(win, Path.Combine(folder, "linkanimations_edited.png"));
            win.Width = 1100; win.Height = 720; Settle();
            Click(win, "LinkAnimationReset");
            Check("controls remain reachable in a smaller window", draft.Steps.SequenceEqual(draft.Pose.CapturedSteps));
            Snap(win, Path.Combine(folder, "linkanimations_small.png"));
            Click(win, "LinkAnimationPaint");
            Check("whole-frame painting remains mouse accessible in a smaller window", win.StudioShown != null);
            Pump(win.StudioShown.TestFinish(false)); Settle();
            Click(win, "LinkAnimationPlay"); win.Close(); Settle();
            Check("closing stops animation timers", !win.TimersRunning && !win.LinkAnimationPlaying);
        };
        Pump(w.EditDatabase()); w.TestDatabaseWindow = null;
        Check("database Cancel restores original Link sheet", link.Indexes.SequenceEqual(original));
        w.TestDatabaseWindow = win =>
        {
            win.Show(); Settle(); win.ShowCategory("Own looks"); Pump(win.TestOpenLinkAnimation()); Settle();
            Check("reopened window starts with captured timing", win.LinkAnimationShown.Steps.SequenceEqual(win.LinkAnimationShown.Pose.CapturedSteps));
            Check("no Link own-look was placed in game database", win.LookShown == null);
            win.Close(); Settle();
        };
        Pump(w.EditDatabase()); w.TestDatabaseWindow = null;
        log($"linkanimations: {passed} OK, {failed} FAILED");
        if (failed > 0) throw new Exception($"Link animation checks failed: {failed}");
    }
}
