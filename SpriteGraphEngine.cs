using System.Drawing.Drawing2D;

namespace LuluPet;

// VPet-route (LorisYounger/VPet GraphCore + PNGAnimation) authentic 2D sprite sequence engine.
// Runs deterministic A_Start -> B_Loop -> C_End choreography over either the built-in 39-frame
// 2D pack or any hot-loaded external SFW pack under Packs/, supporting arbitrary square artist
// resolutions (384 / 512 / 1000 / 1024px), directional mirroring, and cushioning.
// Additional local interactions choreograph the original built-in sprites at runtime;
// an imported pack and the exported frame collections are not rewritten.
internal sealed class SpriteGraphEngine : IDisposable
{
    private readonly VPetPack builtinPack;
    private readonly VPetPack? builtinMistPack;
    private readonly IReadOnlyDictionary<string, Bitmap> roseFrames;
    private readonly IReadOnlyDictionary<string, Bitmap>? mistFrames;
    private const string StandingReachKey = "standing-reach";
    private readonly Bitmap? roseReach;
    private readonly Bitmap? mistReach;
    private readonly StandingDoll? roseDoll, mistDoll;
    private readonly List<VPetPack> externalPacks = [];
    private readonly VPetSequencer sequencer = new();
    private readonly VPetSequencer previewSequencer = new();
    private VPetPack activePack;

    public bool CanRenderRose => builtinPack.TotalFrames >= 20;
    public bool CanRenderMist => builtinMistPack is { TotalFrames: >= 20 };
    public VPetPack BuiltinPack => builtinPack;
    public VPetPack? BuiltinMistPack => builtinMistPack;
    public VPetPack ActivePack => activePack;
    public bool UsingExternalPack => !activePack.IsBuiltin;
    public VPetPhase CurrentPhase => sequencer.CurrentPhase;
    public string CurrentAction => sequencer.CurrentAction;
    internal PointF? LastRenderedBall { get; private set; }
    internal SpriteFramePlacement? LastFramePlacement { get; private set; }
    internal Bitmap? OriginalClosedEyes(bool mist) =>
        (mist ? mistFrames : roseFrames)?.GetValueOrDefault("idle-2");

    public IReadOnlyList<VPetPack> AvailablePacks
    {
        get
        {
            var list = new List<VPetPack>(2 + externalPacks.Count) { builtinPack };
            if (builtinMistPack is not null) list.Add(builtinMistPack);
            list.AddRange(externalPacks);
            return list;
        }
    }

    public SpriteGraphEngine(
        IReadOnlyDictionary<string, Bitmap> frames,
        bool discoverExternal = true,
        IReadOnlyDictionary<string, Bitmap>? mistFrames = null)
    {
        roseFrames = frames;
        this.mistFrames = mistFrames;
        roseDoll = StandingDoll.Create(frames, mist: false);
        mistDoll = StandingDoll.Create(mistFrames, mist: true);
        // The old cel path is only a compatibility fallback for incomplete local packs.
        roseReach = roseDoll is null ? BuildStandingReach(frames, mist: false) : null;
        mistReach = mistDoll is null && mistFrames is not null ? BuildStandingReach(mistFrames, mist: true) : null;
        builtinPack = VPetPackLoader.BuildBuiltinPack(frames);
        if (mistFrames is { Count: >= 20 })
            builtinMistPack = VPetPackLoader.BuildBuiltinMistPack(mistFrames);
        activePack = builtinPack;
        if (discoverExternal)
            ReloadPacks();
    }

    public int ReloadPacks(IEnumerable<string>? extraRoots = null)
    {
        string wantedId = activePack.Id;
        foreach (var old in externalPacks)
            old.Dispose();
        externalPacks.Clear();

        externalPacks.AddRange(VPetPackLoader.DiscoverExternalPacks(extraRoots));
        if (builtinMistPack is not null && string.Equals(wantedId, builtinMistPack.Id, StringComparison.OrdinalIgnoreCase))
            activePack = builtinMistPack;
        else
            activePack = externalPacks.FirstOrDefault(p => string.Equals(p.Id, wantedId, StringComparison.OrdinalIgnoreCase))
                ?? builtinPack;
        return externalPacks.Count;
    }

    public bool SelectPack(string? packId)
    {
        if (string.IsNullOrWhiteSpace(packId) ||
            string.Equals(packId, VPetPackLoader.BuiltinPackId, StringComparison.OrdinalIgnoreCase))
        {
            activePack = builtinPack;
            return true;
        }
        if (builtinMistPack is not null &&
            string.Equals(packId, VPetPackLoader.BuiltinMistPackId, StringComparison.OrdinalIgnoreCase))
        {
            activePack = builtinMistPack;
            return true;
        }

        var found = externalPacks.FirstOrDefault(p => string.Equals(p.Id, packId, StringComparison.OrdinalIgnoreCase));
        if (found is null)
        {
            activePack = builtinPack;
            return false;
        }
        activePack = found;
        return true;
    }

    public string ExportTemplate(string? targetDirectory = null, bool useMist = false)
    {
        var source = (useMist && builtinMistPack is not null) ? builtinMistPack : builtinPack;
        string defaultName = (useMist && builtinMistPack is not null) ? "LuluMist_Template" : "LuluRose_Template";
        string dir = targetDirectory ?? Path.Combine(VPetPackLoader.PreferredPacksDirectory(), defaultName);
        return VPetPackLoader.ExportTemplatePack(source, dir);
    }

    public void Render(Graphics g, Pose pose, float factor, bool useMist = false, bool forceBuiltin = false)
    {
        VPetPack primary = useMist && builtinMistPack is not null
            ? builtinMistPack
            : forceBuiltin || activePack.Id == VPetPackLoader.BuiltinMistPackId ? builtinPack : activePack;
        VPetPack fallback = useMist && builtinMistPack is not null ? builtinMistPack : builtinPack;
        // Wardrobe/companion portraits can paint during a live render. Their
        // idle samples must not touch the live action phase or gaze hysteresis.
        var sample = (forceBuiltin ? previewSequencer : sequencer).Evaluate(primary, fallback, pose);
        bool paintedMist = ReferenceEquals(sample.SourcePack, builtinMistPack);
        if (primary.IsBuiltin && sample.SourcePack.IsBuiltin && StandingDoll.Supports(pose.Frame) &&
            (paintedMist ? mistDoll : roseDoll) is { } doll)
        {
            var placement = doll.Draw(g, pose, factor);
            var effectState = g.Save();
            try
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.ScaleTransform(factor, factor);
                var ball = pose.Frame is "nod" or "bow" or "stretch"
                    ? DrawLocalActionEffects(g, pose, paintedMist) : DrawSpriteEffects(g, pose);
                if (!forceBuiltin) { LastRenderedBall = ball; LastFramePlacement = placement; }
            }
            finally { g.Restore(effectState); }
            return;
        }
        var current = sample.Frame.Image;
        string? frameKey = sample.Frame.Label;
        bool flip = sample.Flip;
        float scaleY = sample.ScaleY;
        float angle = 0;
        float shear = 0;
        bool hasLocalAction = sample.SourcePack.IsBuiltin && pose.Frame is ("treat" or "play" or "dance" or "nod" or "stretch" or "bow");
        bool mist = ReferenceEquals(sample.SourcePack, builtinMistPack);
        if (hasLocalAction)
        {
            var drawing = LocalActionFrame(pose);
            var originals = mist ? mistFrames! : roseFrames;
            if (drawing.Key == StandingReachKey && (mist ? mistReach : roseReach) is { } reach)
            {
                current = reach;
                frameKey = StandingReachKey;
            }
            else
            {
                var key = drawing.Key == StandingReachKey ? "brake-1" : drawing.Key;
                if (originals.TryGetValue(key, out var image))
                {
                    current = image;
                    frameKey = key;
                }
            }
            flip = drawing.Flip;
            angle = drawing.Angle;
            shear = drawing.Shear;
            scaleY *= drawing.ScaleY;
        }

        var saved = g.Save();
        try
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.ScaleTransform(factor, factor);

            // Preserve the frame's own RGBA rather than fading the entire character.
            DrawSpriteFrame(g, current, sample.SourcePack, flip, sample.OffsetX, sample.OffsetY, scaleY, angle, shear);
            var ballCenter = hasLocalAction ? DrawLocalActionEffects(g, pose, mist) : DrawSpriteEffects(g, pose);
            if (!forceBuiltin)
            {
                LastRenderedBall = ballCenter;
                var source = sample.SourcePack;
                var normalizer = 384f / source.BaseSize;
                LastFramePlacement = new SpriteFramePlacement(current,
                    source.AnchorX * normalizer, source.AnchorY * normalizer,
                    195f + sample.OffsetX, 347f + sample.OffsetY,
                    flip, scaleY, angle, source.IsBuiltin, shear, frameKey);
            }
        }
        finally { g.Restore(saved); }
    }

    private void DrawSpriteFrame(
        Graphics g, Bitmap bmp, VPetPack sourcePack, bool flip,
        float offsetX, float offsetY, float scaleY, float angle, float shear)
    {
        var st = g.Save();
        // Logical canvas is 384x384 with feet baseline at (195, 347); external packs at 512/1000/1024px auto-scale.
        g.TranslateTransform(195f + offsetX, 347f + offsetY);
        if (angle != 0) g.RotateTransform(angle);
        if (flip) g.ScaleTransform(-1f, 1f);
        float scaleX = 1f + (1f - scaleY) * .45f;
        if (MathF.Abs(shear) > .0005f)
        {
            // Lean around the feet instead of swinging the full body on a rotating canvas.
            using var matrix = new Matrix(scaleX, 0, shear, scaleY, 0, 0);
            g.MultiplyTransform(matrix, MatrixOrder.Prepend);
        }
        else if (MathF.Abs(scaleY - 1f) > .0005f) g.ScaleTransform(scaleX, scaleY);

        float normScale = 384f / sourcePack.BaseSize;
        float drawW = bmp.Width * normScale;
        float drawH = bmp.Height * normScale;
        float anchorX = sourcePack.AnchorX * normScale;
        float anchorY = sourcePack.AnchorY * normScale;
        g.TranslateTransform(-anchorX, -anchorY);

        g.DrawImage(bmp, 0f, 0f, drawW, drawH);
        g.Restore(st);
    }

    private readonly record struct ActionDrawing(string Key, bool Flip = false, float Angle = 0, float ScaleY = 1, float Shear = 0);

    private static ActionDrawing LocalActionFrame(Pose pose)
    {
        float t = (float)pose.Time;
        float motion = pose.ReducedMotion ? 0 : 1;
        switch (pose.Frame)
        {
            case "treat":
                // Raise the hand, nibble, then return through a closed-eye smile.
                return new(t < .17f || t > 1.67f ? "idle-0" : t < 1.13f ? "rest-6" : "idle-2",
                    Angle: -1.2f * motion * Pulse(t, .17f, 1.48f),
                    ScaleY: 1f - motion * .007f * Pulse(t, .49f, 1.06f) * (1 + MathF.Sin(t * 24)));
            case "play":
                if (t < .17f || t > 2.51f) return new("idle-0");
                if (pose.ReducedMotion) return new("brake-1");
                return new(t < .50f || t > 1.96f ? "brake-1" : "idle-5",
                    Angle: motion * (2 * Pulse(t, .50f, .81f) + 2 * Pulse(t, 1.14f, 1.55f)));
            case "nod":
            {
                if (t < .09f || t > 1.08f) return new("idle-0");
                if (pose.ReducedMotion) return new("idle-3", ScaleY: .989f);
                float dip = Hold(t, .09f, .26f, .31f, .49f) + .69f * Hold(t, .51f, .67f, .73f, .96f);
                string head = dip > .13f ? "idle-3" : "idle-0";
                return new(head, ScaleY: 1f - dip * .042f, Shear: .007f * dip);
            }
            case "stretch":
            {
                if (t < .14f || t > 1.99f) return new("idle-0");
                if (pose.ReducedMotion) return new("brake-1");
                float reach = Hold(t, .14f, .67f, 1.27f, 1.94f);
                // The held reach combines the existing raised arms and standing feet of this same outfit.
                string stretch = t is >= .64f and <= 1.29f ? StandingReachKey
                    : t < 1.65f ? "brake-1" : "idle-3";
                return new(stretch, ScaleY: 1 + .074f * reach, Shear: -.017f * reach);
            }
            case "bow":
            {
                if (t < .09f || t > 1.32f) return new("idle-0");
                if (pose.ReducedMotion) return new("idle-3", ScaleY: .970f);
                float lean = Hold(t, .09f, .50f, .76f, 1.29f);
                string bow = lean > .12f ? "idle-3" : "idle-0";
                return new(bow, ScaleY: 1 - .099f * lean);
            }
            default: // dance: a step on each side, with the original open-arm pose between beats.
                if (t < .18f || t > 3.16f) return new("idle-0");
                if (t > 2.86f) return new("idle-2");
                if (pose.ReducedMotion) return new("brake-1");
                float beat = (t - .18f) * 2.4f;
                int step = (int)beat;
                float beatPhase = beat - step;
                float rock = (step % 2 == 0 ? 1 : -1) * MathF.Sin(MathF.PI * beatPhase);
                bool wide = beatPhase is > .24f and < .79f;
                return new(wide ? "brake-0" : "brake-1", Flip: wide && step % 2 == 1,
                    Angle: rock * 3f,
                    ScaleY: 1f - .012f * MathF.Abs(rock));
        }
    }

    private static float Ease(float t)
    {
        t = Math.Clamp(t, 0f, 1f);
        return t * t * (3 - 2 * t);
    }

    private static float Pulse(float t, float start, float end) =>
        t <= start || t >= end ? 0f : MathF.Sin(MathF.PI * (t - start) / (end - start));

    private static float Hold(float t, float start, float reach, float leave, float end) =>
        Ease((t - start) / (reach - start)) * (1 - Ease((t - leave) / (end - leave)));

    private static Bitmap? BuildStandingReach(IReadOnlyDictionary<string, Bitmap> frames, bool mist)
    {
        if (!frames.TryGetValue("brake-1", out var standing) || !frames.TryGetValue("jump-2", out var raised) ||
            standing.Width != 384 || standing.Height != 384 || raised.Width != 384 || raised.Height != 384)
            return null;

        // Separate at the existing waistband instead of scaling a jumping lower
        // body into a standing gesture. The upper crop keeps both original hair
        // tails outside the waist; the lower crop excludes the resting arms.
        var merged = new Bitmap(384, 384, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
        const int alignX = -5, alignY = -63;
        using (var g = Graphics.FromImage(merged))
        {
            using var legs = new GraphicsPath();
            legs.AddPolygon([new Point(179, 178), new(216, 178), new(219, 196), new(252, 235),
                new(265, 295), new(245, 384), new(145, 384), new(118, 284), new(130, 231), new(171, 194)]);
            g.SetClip(legs);
            g.DrawImageUnscaled(standing, 0, 0);
            g.ResetClip();
            using var arms = new GraphicsPath();
            Point[] upper = [new(0, 0), new(384, 0), new(384, 274), new(250, 274), new(230, 246),
                new(172, 246), new(150, 247), new(143, 252), new(131, 270), new(0, 274)];
            for (int i = 0; i < upper.Length; i++) upper[i].Offset(alignX, alignY);
            arms.AddPolygon(upper);
            g.SetClip(arms);
            g.DrawImageUnscaled(raised, alignX, alignY);
        }
        // The raised source is a cheering blink. For a held stretch, use the
        // corresponding original eyes from this wardrobe's open-eye frame.
        // A small feather around the oblique eye sockets keeps the surrounding
        // hair, jaw, smile and silhouette exactly where they already were.
        if (mist)
        {
            CopyReachEye(merged, standing, 191, 115, 198 + alignX, 179 + alignY, 11, 11);
            CopyReachEye(merged, standing, 212, 113, 220 + alignX, 176 + alignY, 8, 10);
        }
        else
        {
            CopyReachEye(merged, standing, 191, 110, 198 + alignX, 176 + alignY, 11, 11);
            CopyReachEye(merged, standing, 210, 109, 219 + alignX, 173 + alignY, 8, 10);
        }
        return merged;
    }

    private static void CopyReachEye(Bitmap target, Bitmap donor, int sx, int sy, int tx, int ty, int rx, int ry)
    {
        for (int y = -ry; y <= ry; y++)
        for (int x = -rx; x <= rx; x++)
        {
            float cx = x / (float)rx, cy = y / (float)ry;
            float strength = Math.Clamp((1 - MathF.Sqrt(cx * cx + cy * cy)) * 4, 0, 1);
            if (strength <= 0) continue;
            Color a = target.GetPixel(tx + x, ty + y), b = donor.GetPixel(sx + x, sy + y);
            if (a.A < 245 || b.A < 245) continue;
            int Mix(byte from, byte to) => (int)MathF.Round(from + (to - from) * strength);
            target.SetPixel(tx + x, ty + y, Color.FromArgb(a.A, Mix(a.R, b.R), Mix(a.G, b.G), Mix(a.B, b.B)));
        }
    }

    private static PointF? DrawLocalActionEffects(Graphics g, Pose pose, bool mist)
    {
        float t = (float)pose.Time;
        var accent = mist ? Color.FromArgb(50, 99, 142) : Color.FromArgb(155, 68, 105);
        var light = mist ? Color.FromArgb(224, 242, 255) : Color.FromArgb(255, 229, 240);
        float movement = pose.ReducedMotion ? 0f : 1f;
        if (pose.Frame == "treat")
        {
            float strength = Ease((t - .17f) / .12f) * (1 - Ease((t - .78f) / .20f));
            if (strength > 0)
            {
                float lift = Ease((t - .28f) / .40f) * movement;
                float x = 181 + 9 * lift, y = 128 - 13 * lift;
                using var crust = new SolidBrush(Color.FromArgb((int)(255 * strength), 162, 91, 59));
                using var crumb = new SolidBrush(Color.FromArgb((int)(255 * strength), 250, 185, 112));
                using var chip = new SolidBrush(Color.FromArgb((int)(255 * strength), 93, 46, 40));
                g.FillEllipse(crust, x - 8, y - 8, 16, 16);
                g.FillEllipse(crumb, x - 6, y - 6, 12, 12);
                g.FillEllipse(chip, x - 4, y - 3, 3, 3);
                g.FillEllipse(chip, x + 2, y - 3, 2.5f, 2.5f);
                g.FillEllipse(chip, x - 1, y + 2, 3, 3);
            }
            // The prop vanishes at the bite; a warm small star marks the reaction.
            float joy = Pulse(t, .86f, 1.48f);
            if (joy > 0) DrawStar(g, 240 + 3 * joy * movement, 106 - 10 * joy * movement, 6, accent, joy);
        }
        else if (pose.Frame == "play")
        {
            float strength = Ease((t - .17f) / .14f) * (1 - Ease((t - 2.29f) / .22f));
            if (strength <= 0) return null;
            float x = 259, y = 197, compression = 0;
            if (!pose.ReducedMotion)
            {
                if (t < .71f)
                {
                    float q = Math.Clamp((t - .25f) / .46f, 0f, 1f);
                    x += 37 * q;
                    y += 139 * q * q;
                }
                else if (t < 1.48f)
                {
                    float q = (t - .71f) / .77f;
                    x = 296 + 16 * q;
                    y = 336 - 108 * 4 * q * (1 - q);
                }
                else
                {
                    float q = Math.Clamp((t - 1.48f) / .79f, 0f, 1f);
                    x = 312 - 53 * q;
                    y = 336 - 139 * (1 - (1 - q) * (1 - q));
                }
                compression = .23f * Math.Max(0, 1 - Math.Min(MathF.Abs(t - .71f), MathF.Abs(t - 1.48f)) / .085f);
                y += 10 * compression; // Squash around the contact point rather than lifting off the floor.
                float shadow = Math.Clamp((y - 230) / 106, 0f, 1f);
                using var ground = new SolidBrush(Color.FromArgb((int)(53 * strength * shadow), 50, 42, 60));
                g.FillEllipse(ground, x - 14, 343, 28, 5);
            }
            int alpha = (int)(strength * 255);
            float w = 10 * (1 + compression), h = 10 * (1 - compression);
            using var ball = new SolidBrush(Color.FromArgb(alpha, accent));
            using var highlight = new Pen(Color.FromArgb(alpha, light), 1.8f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            g.FillEllipse(ball, x - w, y - h, 2 * w, 2 * h);
            g.DrawArc(highlight, x - w * .62f, y - h * .68f, 1.24f * w, .95f * h, 213, 110);
            return alpha >= 48 ? new PointF(x, y) : null;
        }
        else if (pose.Frame == "dance")
        {
            for (int beat = 0; beat < 6; beat++)
            {
                float age = (t - .23f - beat * .43f) / .60f;
                if (age <= 0 || age >= 1) continue;
                float opacity = MathF.Sin(age * MathF.PI);
                float dir = beat % 2 == 0 ? 1f : -1f;
                float x = 196 + dir * (94 + 13 * age * movement);
                float y = 132 - 31 * age * movement;
                using var ink = new Pen(Color.FromArgb((int)(225 * opacity), accent), 2.5f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
                using var fill = new SolidBrush(ink.Color);
                g.FillEllipse(fill, x - 6, y + 7, 9, 6);
                g.DrawLines(ink, [new PointF(x + 2, y + 9), new PointF(x + 2, y - 4), new PointF(x + 9, y - 1)]);
            }
        }
        else
        {
            DrawGroundGestureCue(g, pose, mist);
        }
        return null;
    }

    // Used by both the built-in gesture route and the articulated wardrobe renderer.
    // Cues keep a fixed position when reduced motion is selected; there is no audio.
    internal static void DrawGroundGestureCue(Graphics g, Pose pose, bool mist)
    {
        float t = (float)pose.Time;
        float movement = pose.ReducedMotion ? 0 : 1;
        float opacity = pose.Frame switch
        {
            "nod" => Hold(t, .20f, .34f, .82f, 1.10f),
            "stretch" => Hold(t, .45f, .64f, 1.35f, 1.79f),
            "bow" => Hold(t, .30f, .49f, .86f, 1.33f),
            _ => 0
        };
        if (opacity <= 0) return;
        if (pose.ReducedMotion) opacity = 1;
        var accent = mist ? Color.FromArgb(62, 105, 154) : Color.FromArgb(155, 68, 105);
        int alpha = (int)(opacity * 245);
        if (pose.Frame == "nod")
        {
            float x = 262, y = 97 - 4 * opacity * movement;
            using var badge = new SolidBrush(Color.FromArgb(alpha, mist ? Color.FromArgb(238, 248, 255) : Color.FromArgb(255, 239, 247)));
            using var edge = new Pen(Color.FromArgb(alpha, accent), 1.8f);
            using var stroke = new Pen(Color.FromArgb(alpha, accent), 2.4f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
            g.FillEllipse(badge, x - 10, y - 10, 20, 20);
            g.DrawEllipse(edge, x - 10, y - 10, 20, 20);
            g.DrawLines(stroke, [new PointF(x - 4, y), new PointF(x - 1, y + 3), new PointF(x + 4.5f, y - 3.5f)]);
        }
        else if (pose.Frame == "stretch")
        {
            using var shimmer = new Pen(Color.FromArgb(alpha, accent), 2.15f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            float accentY = 80 - 8 * opacity * movement;
            for (int direction = -1; direction <= 1; direction += 2)
            {
                float x = 195 + direction * 97;
                g.DrawArc(shimmer, x - 7, accentY - 9, 14, 26, direction > 0 ? -65 : 110, 90);
                DrawStar(g, x + direction * 11, accentY - 5, 5, accent, opacity);
            }
        }
        else
        {
            float x = 260 + 9 * t * movement, y = 130 - 5 * opacity * movement;
            var gold = mist ? Color.FromArgb(100, 128, 163) : Color.FromArgb(173, 114, 74);
            DrawStar(g, x, y, 7, gold, opacity);
            DrawStar(g, x + 12, y + 9, 3.8f, accent, opacity * .78f);
        }
    }

    private static void DrawStar(Graphics g, float x, float y, float radius, Color color, float opacity)
    {
        using var fill = new SolidBrush(Color.FromArgb((int)(225 * opacity), color));
        g.FillPolygon(fill, [
            new PointF(x, y - radius), new PointF(x + 1.6f, y - 1.6f), new PointF(x + radius, y),
            new PointF(x + 1.6f, y + 1.6f), new PointF(x, y + radius), new PointF(x - 1.6f, y + 1.6f),
            new PointF(x - radius, y), new PointF(x - 1.6f, y - 1.6f)
        ]);
    }

    private static PointF? DrawSpriteEffects(Graphics g, Pose pose)
    {
        float t = (float)pose.Time;
        if (pose.Frame == "treat" && t < 1.15f)
        {
            using var chocolate = new SolidBrush(Color.FromArgb(151, 82, 62));
            using var highlight = new SolidBrush(Color.FromArgb(253, 196, 151));
            g.FillEllipse(chocolate, 176, 114, 12, 12);
            g.FillEllipse(highlight, 180, 117, 3, 3);
        }
        if (pose.Frame == "play")
        {
            var ballAt = PetRig.BallAt(t);
            float x = pose.ReducedMotion ? 250 : ballAt.X;
            float y = pose.ReducedMotion ? 259 : ballAt.Y;
            using var ball = new SolidBrush(Color.FromArgb(220, 115, 144));
            using var border = new Pen(Color.FromArgb(255, 48, 34, 43), 1.45f);
            using var stripe = new Pen(Color.FromArgb(255, 184, 205), 2f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            g.FillEllipse(ball, x - 9, y - 9, 18, 18);
            g.DrawEllipse(border, x - 9, y - 9, 18, 18);
            g.DrawArc(stripe, x - 5, y - 7, 10, 9, 195, 128);
            return new PointF(x, y);
        }
        if (pose.Frame is "pet" or "bow" or "dance")
        {
            for (int i = 0; i < 3; i++)
            {
                float q = t - i * .14f;
                if (q < 0 || q > 1.4f) continue;
                float x = 248 + i * 13 + (pose.ReducedMotion ? 0 : MathF.Sin(t * 4 + i) * 5);
                float y = 122 - (pose.ReducedMotion ? 0 : q * 30) + i * 5;
                using var heart = new GraphicsPath();
                heart.AddBezier(x, y + 8, x - 12, y + 1, x - 5, y - 7, x, y - 1);
                heart.AddBezier(x, y - 1, x + 7, y - 7, x + 12, y + 1, x, y + 8);
                heart.CloseFigure();
                using var brush = new SolidBrush(Color.FromArgb((int)(194 * (1 - q / 1.4f)), 211, 110, 143));
                g.FillPath(brush, heart);
            }
        }
        if (pose.Frame == "sleep")
        {
            using var z = new Pen(Color.FromArgb(153, 115, 83, 132), 2f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            for (int i = 0; i < 2; i++)
            {
                float x = 232 + i * 13;
                float y = 130 - i * 12 - (pose.ReducedMotion ? 0 : 2 * MathF.Sin(2 * t + i));
                g.DrawLines(z, [new PointF(x, y), new PointF(x + 8, y), new PointF(x, y + 8), new PointF(x + 8, y + 8)]);
            }
        }
        return null;
    }

    public void Dispose()
    {
        foreach (var pack in externalPacks)
            pack.Dispose();
        externalPacks.Clear();
        roseDoll?.Dispose();
        mistDoll?.Dispose();
        roseReach?.Dispose();
        mistReach?.Dispose();
        builtinMistPack?.Dispose();
        builtinPack.Dispose();
    }
}
