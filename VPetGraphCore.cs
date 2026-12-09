using System.Drawing.Imaging;

namespace LuluPet;

// VPet GraphCore three-phase animation model: A_Start -> B_Loop -> C_End.
internal enum VPetPhase
{
    A_Start,
    B_Loop,
    C_End
}

internal sealed record VPetFrame(
    Bitmap Image,
    int DurationMs,
    float OffsetX = 0f,
    float OffsetY = 0f,
    bool Flip = false,
    string Label = "");

internal sealed record VPetClip(
    string Action,
    IReadOnlyList<VPetFrame> Start,
    IReadOnlyList<VPetFrame> Loop,
    IReadOnlyList<VPetFrame> End,
    bool SyncToGait = false,
    int CrossfadeMs = 48,
    bool MirrorWithFacing = false,
    bool Breathing = true,
    float OffsetX = 2f,
    float OffsetY = 0f)
{
    public int StartDurationMs => SumDuration(Start);
    public int LoopDurationMs => SumDuration(Loop);
    public int EndDurationMs => SumDuration(End);
    public int FrameCount => Start.Count + Loop.Count + End.Count;
    public bool HasFrames => FrameCount > 0;

    private static int SumDuration(IReadOnlyList<VPetFrame> list)
    {
        int total = 0;
        for (int i = 0; i < list.Count; i++)
            total += Math.Max(16, list[i].DurationMs);
        return total;
    }
}

internal sealed record VPetIdleVariants(
    VPetFrame? Blink = null,
    VPetFrame? LookUp = null,
    VPetFrame? LookSide = null,
    VPetFrame? Tilt = null);

internal sealed class VPetPack : IDisposable
{
    private readonly List<Bitmap> ownedBitmaps;

    public string Id { get; }
    public string Name { get; }
    public string Author { get; }
    public string Version { get; }
    public string Rating { get; }
    public int BaseSize { get; }
    public float AnchorX { get; }
    public float AnchorY { get; }
    public int DefaultFrameMs { get; }
    public int DefaultCrossfadeMs { get; }
    public bool IsBuiltin { get; }
    public bool FallbackToBuiltin { get; }
    public string? SourceDirectory { get; }
    public IReadOnlyDictionary<string, VPetClip> Clips { get; }
    public VPetIdleVariants IdleVariants { get; }

    public int TotalFrames => Clips.Values.Sum(c => c.FrameCount);

    public VPetPack(
        string id,
        string name,
        string author,
        string version,
        string rating,
        int baseSize,
        float anchorX,
        float anchorY,
        int defaultFrameMs,
        int defaultCrossfadeMs,
        bool isBuiltin,
        bool fallbackToBuiltin,
        string? sourceDirectory,
        IReadOnlyDictionary<string, VPetClip> clips,
        VPetIdleVariants idleVariants,
        List<Bitmap> ownedBitmaps)
    {
        Id = id;
        Name = name;
        Author = author;
        Version = version;
        Rating = rating;
        BaseSize = Math.Max(64, baseSize);
        AnchorX = anchorX;
        AnchorY = anchorY;
        DefaultFrameMs = Math.Clamp(defaultFrameMs, 16, 4000);
        DefaultCrossfadeMs = Math.Clamp(defaultCrossfadeMs, 0, 240);
        IsBuiltin = isBuiltin;
        FallbackToBuiltin = fallbackToBuiltin;
        SourceDirectory = sourceDirectory;
        Clips = clips;
        IdleVariants = idleVariants;
        this.ownedBitmaps = ownedBitmaps;
    }

    public bool TryGetClip(string action, out VPetClip clip) =>
        Clips.TryGetValue(action, out clip!);

    public void Dispose()
    {
        foreach (var bmp in ownedBitmaps)
            bmp.Dispose();
        ownedBitmaps.Clear();
    }
}

internal readonly record struct VPetSample(
    VPetFrame Frame,
    VPetPhase Phase,
    int FrameIndex,
    bool Flip,
    float OffsetX,
    float OffsetY,
    float ScaleY,
    int CrossfadeMs,
    VPetPack SourcePack);

// Deterministic A_Start -> B_Loop -> C_End sequencer for VPet clips with gaze anti-flicker hysteresis.
internal sealed class VPetSequencer
{
    private enum GazeMode { Center, Tilt, Side, Up }

    private GazeMode heldGaze = GazeMode.Center;
    private bool heldGazeFlip;
    private double gazeHoldUntil = -10;
    private double lastGazeAge = -1;

    public string CurrentAction { get; private set; } = "idle";
    public VPetPhase CurrentPhase { get; private set; } = VPetPhase.B_Loop;
    public int CurrentFrameIndex { get; private set; }

    public static double ExpectedDurationSeconds(string action) => action switch
    {
        "brake" => .46,
        "wave" => 1.24,
        "jump" => .675,
        "land" => .40,
        "yawn" => .73,
        "sit" => .65,
        "wake" => .58,
        "pet" => 1.35,
        "treat" => 1.85,
        "play" => 2.65,
        "dance" => 3.35,
        "stretch" => 2.15,
        "nod" => 1.20,
        "bow" => 1.45,
        "shift" => .75,
        _ => 0.0
    };

    public VPetSample Evaluate(VPetPack primary, VPetPack builtin, Pose pose)
    {
        string action = string.IsNullOrWhiteSpace(pose.Frame) ? "idle" : pose.Frame.ToLowerInvariant();
        VPetPack pack = primary;
        if (!primary.TryGetClip(action, out var clip) || !clip.HasFrames)
        {
            if (primary.FallbackToBuiltin && builtin.TryGetClip(action, out var fallbackClip) && fallbackClip.HasFrames)
            {
                clip = fallbackClip;
                pack = builtin;
            }
            else if (primary.TryGetClip("idle", out var packIdle) && packIdle.HasFrames)
            {
                clip = packIdle;
                pack = primary;
            }
            else
            {
                clip = builtin.Clips["idle"];
                pack = builtin;
            }
        }

        float breathScale = ComputeScaleY(action, clip, pose);

        // Idle supports periodic blinking and cursor gaze variants with hysteresis & 180ms minimum hold
        // so hovering near angle thresholds never flickers rapidly between sprites.
        if (action == "idle" && pose.Age > 0)
        {
            if (pose.Age < lastGazeAge)
            {
                heldGaze = GazeMode.Center;
                heldGazeFlip = false;
                gazeHoldUntil = -10;
            }
            lastGazeAge = pose.Age;

            var variants = pack.IdleVariants;
            var p = pose.Rig;
            if (p.Blink > .45f && variants.Blink is not null)
            {
                CurrentAction = action;
                CurrentPhase = VPetPhase.B_Loop;
                CurrentFrameIndex = 0;
                return new(variants.Blink, VPetPhase.B_Loop, 0, false, p.HipX, 0f, breathScale, clip.CrossfadeMs, pack);
            }

            double ax = Math.Abs(pose.GazeX);
            GazeMode wanted = heldGaze switch
            {
                GazeMode.Up when pose.GazeY < -.26 => GazeMode.Up,
                GazeMode.Side when ax > .28 => GazeMode.Side,
                GazeMode.Tilt when ax > .13 && ax <= .42 => GazeMode.Tilt,
                _ => pose.GazeY < -.38 ? GazeMode.Up
                    : ax > .38 ? GazeMode.Side
                    : ax > .20 ? GazeMode.Tilt
                    : GazeMode.Center
            };
            bool wantedFlip = wanted == GazeMode.Up ? pose.GazeX < -.25 : pose.GazeX < 0;
            if (pose.Age >= gazeHoldUntil && (wanted != heldGaze || (wanted != GazeMode.Center && wantedFlip != heldGazeFlip)))
            {
                heldGaze = wanted;
                heldGazeFlip = wantedFlip;
                gazeHoldUntil = pose.Age + .24;
            }

            VPetFrame? gazeFrame = heldGaze switch
            {
                GazeMode.Up => variants.LookUp,
                GazeMode.Side => variants.LookSide,
                GazeMode.Tilt => variants.Tilt,
                _ => null
            };
            if (gazeFrame is not null)
            {
                CurrentAction = action;
                CurrentPhase = VPetPhase.B_Loop;
                CurrentFrameIndex = 0;
                return new(gazeFrame, VPetPhase.B_Loop, 0, heldGazeFlip, p.HipX, 0f, breathScale, clip.CrossfadeMs, pack);
            }
        }
        else
        {
            heldGaze = GazeMode.Center;
            gazeHoldUntil = -10;
        }

        // Gait-synchronized B_Loop (e.g., side-profile run cycle)
        if (clip.SyncToGait && clip.Loop.Count > 0)
        {
            int count = clip.Loop.Count;
            int idx = ((int)Math.Floor(pose.Gait / (2 * Math.PI) * count) % count + count) % count;
            var frame = clip.Loop[idx];
            bool flip = (clip.MirrorWithFacing && pose.Facing < 0) ^ frame.Flip;
            CurrentAction = action;
            CurrentPhase = VPetPhase.B_Loop;
            CurrentFrameIndex = idx;
            return new(frame, VPetPhase.B_Loop, idx, flip, clip.OffsetX + frame.OffsetX, clip.OffsetY + frame.OffsetY,
                breathScale, clip.CrossfadeMs, pack);
        }

        double elapsedMs = Math.Max(0, (action is "idle" or "sleep" ? pose.Age : pose.Time) * 1000.0);
        double expectedMs = ExpectedDurationSeconds(action) * 1000.0;
        int startMs = clip.StartDurationMs;
        int endMs = clip.EndDurationMs;

        VPetPhase phase;
        IReadOnlyList<VPetFrame> phaseFrames;
        double localMs;

        if (clip.Start.Count > 0 && elapsedMs < startMs)
        {
            phase = VPetPhase.A_Start;
            phaseFrames = clip.Start;
            localMs = elapsedMs;
        }
        else if (clip.End.Count > 0 && expectedMs > 0 && elapsedMs >= Math.Max(startMs, expectedMs - endMs))
        {
            phase = VPetPhase.C_End;
            phaseFrames = clip.End;
            localMs = Math.Max(0, elapsedMs - Math.Max(startMs, expectedMs - endMs));
        }
        else if (clip.Loop.Count > 0)
        {
            phase = VPetPhase.B_Loop;
            phaseFrames = clip.Loop;
            int loopTotal = Math.Max(16, clip.LoopDurationMs);
            localMs = (elapsedMs - startMs) % loopTotal;
            if (localMs < 0) localMs = 0;
        }
        else if (clip.End.Count > 0)
        {
            phase = VPetPhase.C_End;
            phaseFrames = clip.End;
            localMs = Math.Max(0, elapsedMs - startMs);
        }
        else
        {
            phase = VPetPhase.A_Start;
            phaseFrames = clip.Start;
            localMs = Math.Max(0, startMs - 1);
        }

        int frameIndex = PickFrameIndex(phaseFrames, localMs);
        var chosen = phaseFrames[frameIndex];

        bool mirror = chosen.Flip;
        if (clip.MirrorWithFacing && pose.Facing < 0)
            mirror = !mirror;
        else if (action == "drag" && pose.Rig.Lean < -2f)
            mirror = !mirror;
        else if (action == "dance" && phase == VPetPhase.B_Loop)
        {
            int cycleNo = (int)(Math.Max(0, elapsedMs - startMs) / Math.Max(16, clip.LoopDurationMs));
            if (cycleNo % 2 == 1) mirror = !mirror;
        }

        float offsetX = action == "idle" ? pose.Rig.HipX + chosen.OffsetX : clip.OffsetX + chosen.OffsetX;
        float offsetY = clip.OffsetY + chosen.OffsetY;

        CurrentAction = action;
        CurrentPhase = phase;
        CurrentFrameIndex = frameIndex;
        return new(chosen, phase, frameIndex, mirror, offsetX, offsetY, breathScale, clip.CrossfadeMs, pack);
    }

    private static int PickFrameIndex(IReadOnlyList<VPetFrame> frames, double localMs)
    {
        if (frames.Count <= 1) return 0;
        double acc = 0;
        for (int i = 0; i < frames.Count; i++)
        {
            acc += Math.Max(16, frames[i].DurationMs);
            if (localMs < acc) return i;
        }
        return frames.Count - 1;
    }

    private static float ComputeScaleY(string action, VPetClip clip, Pose pose)
    {
        if (pose.Age <= 0) return 1f;
        if (action == "land")
            return 1f - .020f * MathF.Sin((float)Math.Clamp(pose.Time / .34, 0, 1) * MathF.PI);
        return 1f;
    }

    public static Bitmap ToPremultipliedBitmap(Bitmap raw)
    {
        if (raw.PixelFormat == PixelFormat.Format32bppPArgb)
            return raw.Clone(new Rectangle(0, 0, raw.Width, raw.Height), PixelFormat.Format32bppPArgb);
        var pargb = new Bitmap(raw.Width, raw.Height, PixelFormat.Format32bppPArgb);
        using var g = Graphics.FromImage(pargb);
        g.CompositingMode = System.Drawing.Drawing2D.CompositingMode.SourceCopy;
        g.DrawImage(raw, 0, 0, raw.Width, raw.Height);
        return pargb;
    }
}
