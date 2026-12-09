using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Numerics;
using System.Runtime.CompilerServices;

namespace LuluPet;

internal enum FacialExpression { None, Happy, Surprised, Shy, Sleepy }

internal readonly record struct SpriteFramePlacement(Bitmap Source, float AnchorX, float AnchorY,
    float TargetX, float TargetY, bool Flipped, float ScaleY, float Angle, bool Original,
    float Shear = 0f, string? FrameKey = null, PaintedBlink? Eyelids = null);

/// <summary>Independent, bounded face weights. The body animation keeps its original clock.</summary>
internal readonly record struct FacialFeedback(float Happy, float Surprised, float Shy, float Sleepy, float CueMotion)
{
    public float Weight => Math.Clamp(Happy + Surprised + Shy + Sleepy, 0f, 1f);
    public bool IsActive => Weight > 0.002f;
    public FacialExpression Dominant => !IsActive ? FacialExpression.None :
        Happy >= Surprised && Happy >= Shy && Happy >= Sleepy ? FacialExpression.Happy :
        Surprised >= Shy && Surprised >= Sleepy ? FacialExpression.Surprised :
        Shy >= Sleepy ? FacialExpression.Shy : FacialExpression.Sleepy;

    internal static FacialFeedback From(FacialExpression expression, float weight, float cueMotion = 0f) =>
        expression switch
        {
            FacialExpression.Happy => new(weight, 0, 0, 0, cueMotion),
            FacialExpression.Surprised => new(0, weight, 0, 0, cueMotion),
            FacialExpression.Shy => new(0, 0, weight, 0, cueMotion),
            FacialExpression.Sleepy => new(0, 0, 0, weight, cueMotion),
            _ => default
        };

    internal Pose ApplyToRig(Pose pose)
    {
        if (!IsActive) return pose;
        var live = Live2DParameters.Resolve(pose);
        float keep = 1f - Weight;
        return pose with
        {
            Live = live with
            {
                ParamEyeLOpen = live.ParamEyeLOpen * keep + Happy * .09f + Surprised + Shy * .98f + Sleepy * .04f,
                ParamEyeROpen = live.ParamEyeROpen * keep + Happy * .09f + Surprised + Shy * .98f + Sleepy * .04f,
                ParamEyeLSmile = live.ParamEyeLSmile * keep + Happy * .94f + Shy * .09f,
                ParamEyeRSmile = live.ParamEyeRSmile * keep + Happy * .94f + Shy * .09f,
                ParamEyeBallX = Math.Clamp(live.ParamEyeBallX * keep - Shy * .42f, -1f, 1f),
                ParamEyeBallY = Math.Clamp(live.ParamEyeBallY * keep - Shy * .24f, -1f, 1f),
                ParamMouthForm = live.ParamMouthForm * keep + Happy * .86f - Surprised * .9f + Shy * .44f - Sleepy * .62f,
                ParamMouthOpenY = live.ParamMouthOpenY * keep + Happy * .75f + Surprised * .79f + Shy * .15f + Sleepy * .33f,
                ParamCheek = live.ParamCheek * keep + Happy * .66f + Surprised * .24f + Shy * .94f + Sleepy * .12f
            }
        };
    }
}

/// <summary>A one-shot face layer; interrupting it starts from the weights already on screen.</summary>
internal sealed class FacialFeedbackPlayer
{
    private double start;
    private FacialExpression target;
    private FacialFeedback outgoing;

    public void Trigger(FacialExpression expression, double now)
    {
        if (!double.IsFinite(now)) return;
        outgoing = Sample(now);
        target = expression;
        start = now;
    }

    public FacialFeedback Sample(double now, bool reducedMotion = false)
    {
        if (!double.IsFinite(now)) return default;
        double age = Math.Max(0d, now - start);
        var (duration, release) = target switch
        {
            FacialExpression.Happy => (2.12d, .48d),
            FacialExpression.Surprised => (1.69d, .47d),
            FacialExpression.Shy => (2.25d, .56d),
            FacialExpression.Sleepy => (2.36d, .62d),
            _ => (0d, 0d)
        };
        float attack = Ease(age / .24d);
        float fresh = age >= duration ? 0f : attack * (1f - Ease((age - duration + release) / release));
        float old = 1f - attack;
        var next = FacialFeedback.From(target, fresh);
        float phase = reducedMotion ? 0f : outgoing.CueMotion * old + Ease(age / .58d) * attack;
        var result = new FacialFeedback(next.Happy + outgoing.Happy * old,
            next.Surprised + outgoing.Surprised * old, next.Shy + outgoing.Shy * old,
            next.Sleepy + outgoing.Sleepy * old, phase);
        return result.IsActive ? result : default;
    }

    private static float Ease(double x)
    {
        x = Math.Clamp(x, 0d, 1d);
        return (float)(x * x * (3d - 2d * x));
    }
}

internal static class FacialFeedbackLayer
{
    private readonly record struct FacePoints(PointF Left, PointF Right, PointF Mouth, bool Closed = false);
    private sealed class LidPatches(Bitmap left, Bitmap right)
    {
        internal Bitmap Left { get; } = left;
        internal Bitmap Right { get; } = right;
    }
    private static readonly ConditionalWeakTable<Bitmap, LidPatches> Lids = new();

    // Register only the front-facing source frames checked against both 39-frame packs.
    // Unregistered poses get a close-to-head cue, never an eye/mouth painted over a hand or fringe.
    private static FacePoints? Landmarks(string? frame, bool mist) => frame switch
    {
        "idle-0" => new(new(189.4f, 107.3f), new(209.7f, 108.1f), new(199.1f, mist ? 115.5f : 118.9f)),
        "idle-1" => new(new(188.8f, 106.9f), new(209.2f, 107.5f), new(mist ? 199.7f : 198.9f, 118.2f)),
        "idle-2" => new(new(189.5f, 110f), new(208.3f, 111f), new(198.4f, 119.6f), true),
        "idle-6" => new(new(188.8f, 116.1f), new(212f, 117f), new(199.5f, 125.5f), true),
        "idle-7" => new(new(187.8f, 106.2f), new(207.3f, 106.4f), new(197.8f, 116.5f)),
        "wave-0" => new(new(188.6f, 105.8f), new(206.8f, 106.5f), new(197.7f, 116.3f)),
        "wave-1" => new(new(190.7f, 107.3f), new(208.4f, 107.4f), new(199.4f, 117.2f)),
        "wave-2" => new(new(188.4f, 105f), new(207.2f, 106f), new(198.3f, 116f)),
        "wave-3" => new(new(188.8f, 107.2f), new(208.5f, 105.8f), new(199.7f, 117.7f)),
        _ => null
    };

    internal static bool UsesSprite(PetRig rig, Outfit outfit) =>
        (outfit == Outfit.Rose && rig.SpriteEngine is { CanRenderRose: true }) ||
        (outfit == Outfit.Mist && rig.SpriteEngine is { CanRenderMist: true });

    // This method accepts both production Graphics (DIB) and a Graphics from an isolated preview.
    internal static void Draw(Graphics g, float factor, Pose pose, FacialFeedback face,
        SpriteFramePlacement? placement, Bitmap? closedEyeSource = null, bool mist = false)
    {
        if (!face.IsActive || factor <= 0f) return;
        var saved = g.Save();
        try
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.ScaleTransform(factor, factor);
            if (placement is { Original: false }) return; // No assumptions about a third-party sprite's anatomy.
            if (placement is { Original: true } step)
            {
                g.TranslateTransform(step.TargetX, step.TargetY);
                if (step.Angle != 0f) g.RotateTransform(step.Angle);
                if (step.Flipped) g.ScaleTransform(-1f, 1f);
                float scaleX = 1f + (1f - step.ScaleY) * .45f;
                using (var transform = new Matrix(scaleX, 0f, step.Shear, step.ScaleY, 0f, 0f))
                    g.MultiplyTransform(transform, MatrixOrder.Prepend);
                g.TranslateTransform(-step.AnchorX, -step.AnchorY);
                if (Landmarks(step.FrameKey, mist) is { } p)
                {
                    DrawPaintedFace(g, p, SampleSkin(step.Source, p.Mouth), face, closedEyeSource, step.Eyelids, pose.Rig.Blink);
                    DrawCue(g, new((p.Left.X + p.Right.X) / 2, (p.Left.Y + p.Right.Y) / 2), face, step.Flipped);
                }
                else
                {
                    // Sitting/sleeping art has a different anchor; avoid floating effects.
                    if (pose.Frame is not ("sit" or "sleep" or "wake"))
                        DrawCue(g, new(197, 105), face, step.Flipped);
                }
                return;
            }

            // Articulated clothing uses actual face parameters, not copied overlay coordinates.
            if (pose.Frame is "sit" or "sleep") return;
            var neck = RigBones.Solve(pose.Rig).Neck;
            var live = Live2DParameters.Resolve(pose);
            g.TranslateTransform(neck.X, neck.Y);
            g.RotateTransform(live.ParamAngleZ);
            DrawCue(g, new(6, -16), face, mirrored: false);
        }
        finally { g.Restore(saved); }
    }

    private static Color SampleSkin(Bitmap art, PointF mouth)
    {
        int x = (int)Math.Round(mouth.X), y = (int)Math.Round(mouth.Y);
        if (x < 8 || y < 8 || x >= art.Width - 8 || y >= art.Height - 8)
            return Color.FromArgb(248, 203, 184);
        // Sample cheek/nose rather than flattening the painted face with an unrelated palette.
        int r = 248 * 2, g = 203 * 2, b = 184 * 2, count = 2;
        foreach (var (dx, dy) in new[] { (-6, -3), (6, -3), (-3, -5), (3, -5) })
        {
            var c = art.GetPixel(x + dx, y + dy);
            if (c.A < 220 || c.R < 195 || c.G < 130 || c.R <= c.B) continue;
            r += c.R;
            g += c.G;
            b += c.B;
            count++;
        }
        return Color.FromArgb(r / count, g / count, b / count);
    }

    private static void DrawPaintedFace(Graphics g, FacePoints p, Color skin, FacialFeedback face, Bitmap? closedEyeSource,
        PaintedBlink? eyelids, float baseClosure)
    {
        float joy = face.Happy, shock = face.Surprised, shy = face.Shy, doze = face.Sleepy;
        float closure = Math.Clamp(joy + doze * .96f, 0f, 1f);
        if (!p.Closed && closure > .025f && eyelids is not null)
            eyelids.Draw(g, Math.Max(baseClosure, closure));
        else if (!p.Closed && closure > .025f && closedEyeSource is not null)
        {
            // Transfer only the original painted eyelid and surrounding skin from Lulu's own
            // closed-eye cel. No flat blocks, replacement pupils, or synthetic face colors.
            DrawOriginalLid(g, closedEyeSource, p.Left, right: false, closure);
            DrawOriginalLid(g, closedEyeSource, p.Right, right: true, closure);
        }

        // A glance catches a tiny extra point of light without repainting Lulu's iris.
        if (!p.Closed && shock > .025f)
        {
            using var glint = new SolidBrush(Alpha(Color.FromArgb(255, 248, 238), 200 * shock));
            g.FillEllipse(glint, p.Left.X - 1.5f, p.Left.Y - 3.1f, 2, 1.8f);
            g.FillEllipse(glint, p.Right.X - 1.4f, p.Right.Y - 3.1f, 2, 1.8f);
        }

        float blush = Math.Clamp(shy * .9f + joy * .43f + shock * .13f, 0f, 1f);
        if (blush > .02f)
        {
            DrawBlush(g, new(p.Left.X - .3f, p.Left.Y + 5.1f), blush);
            DrawBlush(g, new(p.Right.X + .3f, p.Right.Y + 5.0f), blush);
        }

        if (face.Weight < .02f) return;
        var m = p.Mouth;
        float cover = Math.Clamp(joy + shock + shy * .78f + doze, 0f, 1f);
        using var patch = new SolidBrush(Alpha(skin, 245 * cover));
        g.FillEllipse(patch, m.X - 4.7f, m.Y - 1.9f, 9.4f, 5.8f);
        using var cavity = new SolidBrush(Alpha(Color.FromArgb(128, 69, 79), 240 * cover));
        using var lip = MakePen(Color.FromArgb(110, 53, 66), 230 * cover, .95f);
        float openness = joy * .75f + shock * .79f + doze * .34f;
        if (openness < .18f)
        {
            g.DrawBezier(lip, m.X - 2.8f, m.Y, m.X - 1.4f, m.Y + 1.7f,
                m.X + 1.3f, m.Y + 1.6f, m.X + 2.7f, m.Y - .1f);
            return;
        }

        float smile = joy / Math.Max(.01f, joy + shock + doze);
        float halfWidth = (3f + 2.7f * openness + 2.5f * joy) * (.37f + .13f * smile);
        float height = 1.5f + 4.5f * openness;
        float mid = m.Y + (1.45f - 1.45f * smile) * openness;
        float top = mid - height * (.46f - .49f * smile);
        using var mouth = new GraphicsPath();
        mouth.AddBezier(m.X - halfWidth, mid, m.X - halfWidth * .94f, top,
            m.X + halfWidth * .94f, top, m.X + halfWidth, mid);
        mouth.AddBezier(m.X + halfWidth, mid, m.X + halfWidth * .91f, mid + height,
            m.X - halfWidth * .91f, mid + height, m.X - halfWidth, mid);
        mouth.CloseFigure();
        g.FillPath(cavity, mouth);
        g.DrawPath(lip, mouth);
    }

    internal static void DrawOriginalLid(Graphics g, Bitmap source, PointF center, bool right, float strength)
    {
        if (source.Width != 384 || source.Height != 384 || strength <= .48f) return;
        // The eye silhouette changes across a short blink rather than remaining half
        // transparent while the facial layer fades (which could show two lash lines).
        float blink = Math.Clamp((strength - .48f) / .15f, 0f, 1f);
        blink *= blink * (3f - 2f * blink);
        var patches = Lids.GetValue(source, static painted =>
            new LidPatches(MakeEyePatch(painted, 189, 110), MakeEyePatch(painted, 209, 111)));
        var patch = right ? patches.Right : patches.Left;
        using var blend = new ImageAttributes();
        blend.SetColorMatrix(new ColorMatrix { Matrix33 = blink });
        float x = center.X - (patch.Width - 1) / 2f - .5f;
        float y = center.Y - (patch.Height - 1) / 2f + .45f;
        PointF[] destination = [new(x, y), new(x + patch.Width, y), new(x, y + patch.Height)];
        g.DrawImage(patch, destination, new RectangleF(0, 0, patch.Width, patch.Height), GraphicsUnit.Pixel, blend);
    }

    private static Bitmap MakeEyePatch(Bitmap source, int x, int y)
    {
        const int width = 17, height = 14;
        var patch = new Bitmap(width, height, PixelFormat.Format32bppArgb);
        for (int row = 0; row < height; row++)
        for (int col = 0; col < width; col++)
        {
            float border = Math.Min(Math.Min(col, width - 1 - col), Math.Min(row, height - 1 - row));
            float opacity = Math.Clamp(border / 2f, 0f, 1f);
            opacity *= opacity * (3f - 2f * opacity);
            var c = source.GetPixel(x - width / 2 + col, y - height / 2 + row);
            patch.SetPixel(col, row, Alpha(c, c.A * opacity));
        }
        return patch;
    }

    private static void DrawBlush(Graphics g, PointF center, float strength)
    {
        using var softEdge = new GraphicsPath();
        softEdge.AddEllipse(center.X - 4.3f, center.Y - 1.7f, 8.6f, 3.4f);
        using var blush = new PathGradientBrush(softEdge)
        {
            CenterColor = Alpha(Color.FromArgb(219, 104, 127), 152 * strength),
            SurroundColors = [Color.Transparent],
        };
        g.FillPath(blush, softEdge);
        if (strength < .4f) return;
        using var slash = MakePen(Color.FromArgb(201, 109, 126), 106 * strength, .75f);
        for (int i = -1; i <= 1; i++)
            g.DrawLine(slash, center.X + i * 1.9f - .5f, center.Y + .9f, center.X + i * 1.9f + .5f, center.Y - .7f);
    }

    private static void DrawCue(Graphics g, PointF from, FacialFeedback face, bool mirrored)
    {
        float rise = face.CueMotion * 3f;
        float x = from.X + 33f, y = from.Y - 28f - rise;
        if (face.Happy > .018f)
        {
            using var warm = new SolidBrush(Alpha(Color.FromArgb(255, 216, 146), 244 * face.Happy));
            using var stroke = MakePen(Color.FromArgb(146, 69, 84), 239 * face.Happy, 1f);
            var points = Star(x, y, 6f);
            g.FillPolygon(warm, points);
            g.DrawPolygon(stroke, points);
            g.FillPolygon(warm, Star(x + 10, y + 7, 2.7f));
        }
        if (face.Surprised > .018f)
        {
            using var dark = MakePen(Color.FromArgb(137, 73, 75), 244 * face.Surprised, 3.25f);
            using var sun = MakePen(Color.FromArgb(255, 224, 163), 252 * face.Surprised, 1.75f);
            foreach (var pen in new[] { dark, sun })
            {
                g.DrawLine(pen, x - 3f, y + 2f, x - 4f, y - 6f);
                g.DrawLine(pen, x + 3f, y + 3f, x + 7f, y - 2f);
            }
        }
        if (face.Shy > .018f)
        {
            using var tint = new SolidBrush(Alpha(Color.FromArgb(239, 153, 177), 242 * face.Shy));
            using var trim = MakePen(Color.FromArgb(116, 62, 94), 218 * face.Shy, 1.05f);
            x += 1f;
            y += 2f;
            using var heart = new GraphicsPath();
            heart.AddBezier(x, y + 5, x - 9, y, x - 4.8f, y - 6, x, y - 2.8f);
            heart.AddBezier(x, y - 2.8f, x + 4.8f, y - 6, x + 9, y, x, y + 5);
            heart.CloseFigure();
            g.FillPath(tint, heart);
            g.DrawPath(trim, heart);
        }
        if (face.Sleepy > .018f)
        {
            using var outline = MakePen(Color.FromArgb(248, 234, 248), 226 * face.Sleepy, 3.8f);
            using var ink = MakePen(Color.FromArgb(105, 74, 132), 250 * face.Sleepy, 1.9f);
            foreach (var pen in new[] { outline, ink })
            {
                Z(g, pen, x, y, 7.5f, mirrored);
                Z(g, pen, x + 9f, y - 6f, 4.1f, mirrored);
            }
        }
    }

    private static PointF[] Star(float x, float y, float radius)
    {
        float a = radius * .22f;
        return [new(x, y - radius), new(x + a, y - a), new(x + radius, y),
            new(x + a, y + a), new(x, y + radius), new(x - a, y + a), new(x - radius, y), new(x - a, y - a)];
    }

    private static void Z(Graphics g, Pen pen, float x, float y, float s, bool mirrored)
    {
        float side = mirrored ? -s : s;
        PointF[] points = [new(x - side / 2, y - s / 2), new(x + side / 2, y - s / 2),
            new(x - side / 2, y + s / 2), new(x + side / 2, y + s / 2)];
        g.DrawLines(pen, points);
    }

    private static Color Alpha(Color color, float opacity) =>
        Color.FromArgb((int)Math.Clamp(opacity, 0f, 255f), color);

    private static Pen MakePen(Color color, float alpha, float width) =>
        new(Alpha(color, alpha), width) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
}
