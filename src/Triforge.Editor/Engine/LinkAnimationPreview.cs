namespace Triforge.Editor.Engine;

public sealed partial class LinkFrame
{
    // The body's world position relative to this cropped picture. All frames share this anchor in the preview.
    public int OriginX { get; init; }
    public int OriginY { get; init; }
}

public sealed record LinkAnimationStep(int Picture, int Ticks);

public sealed partial class LinkPose
{
    /// <summary>The recorded sample in order, with consecutive equal pictures held for their actual 60ths.</summary>
    public List<LinkAnimationStep> CapturedSteps { get; } = new();

    internal void Record(LinkFrame frame)
    {
        int picture = Frames.FindIndex(f => f.Width == frame.Width && f.Height == frame.Height &&
            f.OriginX == frame.OriginX && f.OriginY == frame.OriginY &&
            f.Pieces.SequenceEqual(frame.Pieces) && f.SheetTiles.Count == frame.SheetTiles.Count &&
            f.SheetTiles.All(kv => frame.SheetTiles.TryGetValue(kv.Key, out int t) && t == kv.Value) &&
            f.Pixels.AsSpan().SequenceEqual(frame.Pixels));
        if (picture < 0) { picture = Frames.Count; Frames.Add(frame); }
        if (CapturedSteps.Count > 0 && CapturedSteps[^1].Picture == picture)
            CapturedSteps[^1] = CapturedSteps[^1] with { Ticks = CapturedSteps[^1].Ticks + 1 };
        else CapturedSteps.Add(new LinkAnimationStep(picture, 1));
    }
}

/// <summary>
/// Session-only animation experiments. Never serialized to GameDatabase or written to Link's graphics.
/// Link's runtime still chooses its own poses and timing; only sheet painting uses the existing save path.
/// </summary>
internal sealed class LinkAnimationPreview
{
    public LinkPose Pose { get; }
    public List<LinkAnimationStep> Steps { get; private set; }
    public int TotalTicks => Steps.Sum(s => s.Ticks);
    public int OriginX { get; }
    public int OriginY { get; }
    public int Width { get; }
    public int Height { get; }
    public LinkAnimationPreview(LinkPose pose)
    {
        Pose = pose;
        OriginX = pose.Frames.Max(f => f.OriginX);
        OriginY = pose.Frames.Max(f => f.OriginY);
        Width = OriginX + pose.Frames.Max(f => f.Width - f.OriginX);
        Height = OriginY + pose.Frames.Max(f => f.Height - f.OriginY);
        Reset();
    }
    public void Reset() => Steps = Pose.CapturedSteps.Count > 0 ? Pose.CapturedSteps.ToList()
        : Pose.Frames.Select((_, i) => new LinkAnimationStep(i, 8)).ToList();
    public int StepAt(long tick)
    {
        if (Steps.Count == 0) return -1;
        long at = Math.Max(0, tick) % TotalTicks;
        for (int i = 0; i < Steps.Count; i++) { if (at < Steps[i].Ticks) return i; at -= Steps[i].Ticks; }
        return 0;
    }
    public void SetTime(int step, int ticks) => Steps[step] = Steps[step] with { Ticks = Math.Clamp(ticks, 1, 255) };
    public void Add(int picture) { if ((uint)picture < (uint)Pose.Frames.Count) Steps.Add(new LinkAnimationStep(picture, 8)); }
    public void Remove(int step) { if (Steps.Count > 1) Steps.RemoveAt(step); }
    public int Move(int step, int direction)
    {
        int to = Math.Clamp(step + direction, 0, Steps.Count - 1);
        (Steps[step], Steps[to]) = (Steps[to], Steps[step]);
        return to;
    }
    public uint[] Draw(int step, byte[] sheet, Func<int, uint[]> colours)
    {
        return DrawPicture(Steps[step].Picture, sheet, colours);
    }
    public uint[] DrawPicture(int picture, byte[] sheet, Func<int, uint[]> colours)
    {
        var frame = Pose.Frames[picture];
        var src = frame.Draw(sheet, colours);
        var dst = new uint[Width * Height];
        for (int y = 0; y < frame.Height; y++)
            Array.Copy(src, y * frame.Width, dst, (OriginY - frame.OriginY + y) * Width + OriginX - frame.OriginX, frame.Width);
        return dst;
    }
}
