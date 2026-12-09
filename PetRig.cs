using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Numerics;

namespace LuluPet;

// Textured face, hair and boots from the reference sprite; one fixed skeleton driven by
// Live2D-style soft-body triangle meshes (multi-segment hair waves, cloth skirt warp,
// 2.5D head perspective deformer, and dynamic eye/mouth expressions).
internal sealed partial class PetRig : IPetRenderer
{
    private readonly Texture head, backL, backR, bootL, bootR, neutralCrown;
    private readonly MeshTexture meshHead, meshBackL, meshBackR, meshRoseSkirt;
    private readonly MeshDeformer deformer = new();
    private readonly SpriteGraphEngine? spriteEngine;
    private readonly Bitmap? closedEyeSource;
    static readonly Color Ink = Color.FromArgb(255, 48, 34, 43), DarkRose = Color.FromArgb(123, 59, 76);
    static readonly Color Pink = Color.FromArgb(214, 129, 138), BlouseShadow = Color.FromArgb(112, 55, 71), Black = Color.FromArgb(64, 49, 59);
    static readonly Color Tights = Color.FromArgb(74, 57, 61), TightsDark = Color.FromArgb(43, 32, 37);
    static readonly Color Skin = Color.FromArgb(249, 207, 185), SkinDark = Color.FromArgb(220, 155, 143);
    static readonly Vector2 NeckSource = new(193, 123);
    static readonly Vector2 BowSourceL = new(165, 81), BowSourceR = new(224, 80);

    internal SpriteGraphEngine? SpriteEngine => spriteEngine;

    public PetRig(SpriteBank sprites, bool discoverExternal = true) : this(sprites.Canonical)
    {
        spriteEngine = new SpriteGraphEngine(sprites.Frames, discoverExternal, mistFrames: sprites.MistFrames);
        closedEyeSource = sprites.Frames.GetValueOrDefault("idle-2");
    }

    public PetRig(Bitmap canonical)
    {
        // Head keeps both hair bows intact and terminates strictly at the jawline so
        // tilting never splits the bows or drags neck/collar pixels.
        head = CutFull(canonical, [
            new(166, 59), new(226, 59), new(243, 70), new(243, 88), new(234, 93),
            new(221, 95), new(219, 108), new(214, 118), new(205, 124), new(193, 124),
            new(181, 122), new(173, 116), new(170, 108), new(169, 97), new(154, 97),
            new(146, 90), new(146, 70)
        ]);
        // Twin tails start tucked behind the bows and strictly outside the ears and collar.
        backL = CutFull(canonical, [
            new(151, 90), new(172, 90), new(172, 111), new(169, 124), new(167, 134),
            new(162, 146), new(158, 158), new(156, 170), new(156, 176), new(171, 180),
            new(169, 185), new(166, 192), new(161, 200), new(157, 208), new(154, 218),
            new(148, 242), new(115, 248), new(115, 169), new(135, 126), new(144, 96)
        ]);
        backR = CutFull(canonical, [
            new(217, 88), new(241, 88), new(245, 103), new(259, 143), new(273, 161),
            new(273, 251), new(240, 251), new(239, 231), new(235, 216), new(231, 204),
            new(227, 195), new(225, 185), new(223, 175), new(226, 164), new(225, 154),
            new(223, 144), new(221, 134), new(220, 124), new(218, 111), new(217, 95)
        ]);
        // Unsplit head + upper hair above the shoulders so neutral Mist/Rose previews have zero anti-alias seam differences
        neutralCrown = CutFull(canonical, [
            new(112, 50), new(276, 50), new(276, 116), new(218, 116),
            new(214, 118), new(205, 124), new(193, 124), new(181, 122),
            new(173, 116), new(112, 116)
        ]);
        // Separate both boots strictly along the inter-boot gap (x=189..192) so bootL never captures bootR's edge.
        bootL = Cut(canonical, [
            new(169, 308), new(189, 308), new(190, 321), new(194, 330),
            new(195, 339), new(191, 347), new(163, 347), new(163, 325)
        ]);
        bootR = Cut(canonical, [
            new(193, 307), new(210, 308), new(217, 323), new(226, 338),
            new(224, 348), new(198, 348), new(193, 339), new(193, 324)
        ]);
        using (var br = Graphics.FromImage(bootR.Image))
        {
            br.SmoothingMode = SmoothingMode.AntiAlias;
            br.TranslateTransform(-bootR.Origin.X, -bootR.Origin.Y);
            using var heelEdge = new Pen(Ink, 1.35f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            br.DrawBezier(heelEdge, 194, 325, 193.5f, 332, 194, 339, 196.5f, 345);
        }
        (roseShirt, roseShirtPlain, roseCollar, roseBow, roseSkirt, roseSleeve) = BuildRoseArtwork(canonical);
        using var headCrop = Cut(canonical, [
            new(166, 59), new(226, 59), new(243, 70), new(243, 88), new(234, 93),
            new(221, 95), new(219, 108), new(214, 118), new(205, 124), new(193, 124),
            new(181, 122), new(173, 116), new(170, 108), new(169, 97), new(154, 97),
            new(146, 90), new(146, 70)
        ]);
        using var backLCrop = Cut(canonical, [
            new(151, 90), new(172, 90), new(172, 111), new(169, 124), new(167, 134),
            new(162, 146), new(158, 158), new(156, 170), new(156, 176), new(171, 180),
            new(169, 185), new(166, 192), new(161, 200), new(157, 208), new(154, 218),
            new(148, 242), new(115, 248), new(115, 169), new(135, 126), new(144, 96)
        ]);
        using var backRCrop = Cut(canonical, [
            new(217, 88), new(241, 88), new(245, 103), new(259, 143), new(273, 161),
            new(273, 251), new(240, 251), new(239, 231), new(235, 216), new(231, 204),
            new(227, 195), new(225, 185), new(223, 175), new(226, 164), new(225, 154),
            new(223, 144), new(221, 134), new(220, 124), new(218, 111), new(217, 95)
        ]);
        meshHead = new MeshTexture(headCrop.Image, headCrop.Origin);
        meshBackL = new MeshTexture(backLCrop.Image, backLCrop.Origin);
        meshBackR = new MeshTexture(backRCrop.Image, backRCrop.Origin);
        meshRoseSkirt = new MeshTexture(roseSkirt.Image, roseSkirt.Origin);
    }

    private sealed record Texture(Bitmap Image, Point Origin) : IDisposable
    {
        public void Dispose() => Image.Dispose();
    }

    static Texture CutFull(Bitmap src, Point[] outline)
    {
        var b = new Bitmap(src.Width, src.Height, PixelFormat.Format32bppPArgb);
        using var g = Graphics.FromImage(b);
        using var path = new GraphicsPath();
        path.AddPolygon(outline);
        g.SetClip(path);
        g.CompositingMode = CompositingMode.SourceCopy;
        g.DrawImage(src, 0, 0, src.Width, src.Height);
        return new(b, Point.Empty);
    }

    static Texture Cut(Bitmap src, Point[] outline)
    {
        const int pad = 3;
        var crop = Rectangle.FromLTRB(outline.Min(p => p.X) - pad, outline.Min(p => p.Y) - pad,
            outline.Max(p => p.X) + pad, outline.Max(p => p.Y) + pad);
        var b = new Bitmap(crop.Width, crop.Height, PixelFormat.Format32bppPArgb);
        using var g = Graphics.FromImage(b);
        using var path = new GraphicsPath();
        path.AddPolygon(outline.Select(p => new Point(p.X - crop.X, p.Y - crop.Y)).ToArray());
        g.SetClip(path); g.CompositingMode = CompositingMode.SourceCopy;
        g.DrawImage(src, new Rectangle(0, 0, crop.Width, crop.Height), crop, GraphicsUnit.Pixel);
        return new(b, crop.Location);
    }

    public void Render(Graphics g, Pose frame, Outfit outfit, float factor) =>
        Render(g, frame, outfit, factor, forceBuiltin: false);

    public void Render(Graphics g, Pose frame, Outfit outfit, float factor, bool forceBuiltin)
    {
        // Priority 1 (VPet Route): Authentic A_Start -> B_Loop -> C_End 2D PNG sequence engine
        // Renders both signature presets (Rose & Mist) with genuine 39-frame 2D anime artwork,
        // plus any hot-loaded external SFW pack under Packs/.
        if (outfit == Outfit.Rose && spriteEngine is { CanRenderRose: true })
        {
            spriteEngine.Render(g, frame, factor, useMist: false, forceBuiltin: forceBuiltin);
            return;
        }
        if (outfit == Outfit.Mist && spriteEngine is { CanRenderMist: true })
        {
            spriteEngine.Render(g, frame, factor, useMist: true, forceBuiltin: forceBuiltin);
            return;
        }
        // Fall back to the built-in articulated wardrobe rig for custom outfits.
        var p = frame.Rig;
        var live = Live2DParameters.Resolve(frame);
        var b = RigBones.Solve(p);
        var saved = g.Save();
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.ScaleTransform(factor, factor);

        float headAngle = live.ParamAngleZ;
        float yaw = live.ParamAngleX / 30f;
        float pitch = live.ParamAngleY / 30f;
        // Shift bow attachment knots subtly in opposite yaw direction to match 2.5D head parallax
        var bowLocalL = BowSourceL - NeckSource + new Vector2(-yaw * 1.8f, pitch * 1.0f);
        var bowLocalR = BowSourceR - NeckSource + new Vector2(-yaw * 1.8f, pitch * 1.0f);
        var bowAnchorL = b.Neck + RigBones.Rotate(bowLocalL, headAngle);
        var bowAnchorR = b.Neck + RigBones.Rotate(bowLocalR, headAngle);

        bool staticHead = MathF.Abs(headAngle) < .05f && MathF.Abs(yaw) < .015f && MathF.Abs(pitch) < .015f &&
            MathF.Abs(live.ParamHairBackL1) + MathF.Abs(live.ParamHairBackL2) + MathF.Abs(live.ParamHairBackL3) +
            MathF.Abs(live.ParamHairBackR1) + MathF.Abs(live.ParamHairBackR2) + MathF.Abs(live.ParamHairBackR3) +
            live.ParamHairFlare < .05f && MathF.Abs(live.ParamBreath - .5f) < .01f && b.Neck.Y < 160f;

        if (staticHead)
        {
            var clipBelow = g.Save();
            g.SetClip(new RectangleF(0, 115, 384, 270), CombineMode.Intersect);
            DrawTexture(g, backL, bowAnchorL, BowSourceL, 0f);
            DrawTexture(g, backR, bowAnchorR, BowSourceR, 0f);
            g.Restore(clipBelow);
        }
        else
        {
            RenderHairMesh(g, meshBackL, bowAnchorL, BowSourceL, 152f, headAngle,
                live.ParamHairBackL1, live.ParamHairBackL2, live.ParamHairBackL3, live.ParamHairFlare, left: true);
            RenderHairMesh(g, meshBackR, bowAnchorR, BowSourceR, 236f, headAngle,
                live.ParamHairBackR1, live.ParamHairBackR2, live.ParamHairBackR3, live.ParamHairFlare, left: false);
        }

        if (p.Look >= 0)
        {
            Leg(g, b.HipL, b.KneeL, b.AnkleL, bootL, new(180, 311), p.FootL - 1f, false, outfit);
            Leg(g, b.HipR, b.KneeR, b.AnkleR, bootR, new(201, 311), p.FootR + 1f, true, outfit);
        }
        else
        {
            Leg(g, b.HipR, b.KneeR, b.AnkleR, bootR, new(201, 311), p.FootR + 1f, true, outfit);
            Leg(g, b.HipL, b.KneeL, b.AnkleL, bootL, new(180, 311), p.FootL - 1f, false, outfit);
        }

        if (outfit.Bottom == Garment.Removed) Shorts(g, b);
        else if (outfit.Bottom == Garment.Rose) OriginalSkirt(g, b, p, live, frame.Time);
        else
        {
            var waist = b.Hip + RigBones.Rotate(new(0, -10), p.Lean);
            var skirt = g.Save();
            g.TranslateTransform(waist.X, waist.Y);
            g.RotateTransform(p.Lean + live.ParamSkirtSway * 8.5f);
            if (outfit.Bottom == Garment.Laurel)
                LaurelSkirt(g, p.Dip, live.ParamSkirtFlare, live.ParamSkirtSway);
            else
                Skirt(g, p.Dip, live.ParamSkirtFlare, live.ParamSkirtSway);
            g.Restore(skirt);
        }

        bool backLeftArm = p.Look > .35f && p.LeftArm < -8f;
        bool backRightArm = p.Look < -.35f && p.RightArm > 8f;
        float fist = frame.Frame == "run" ? .88f : 0f;
        var shoulderLine = Vector2.Lerp(b.ShoulderL, b.ShoulderR, .5f);
        if (backLeftArm) Arm(g, b.ShoulderL, b.ElbowL, b.WristL, shoulderLine, false, Math.Abs(p.LeftArm), outfit.Top, fist);
        if (backRightArm) Arm(g, b.ShoulderR, b.ElbowR, b.WristR, shoulderLine, true, Math.Abs(p.RightArm), outfit.Top, fist);

        float breathScaleY = (1f + (live.ParamBreath - .5f) * .018f) * RigBones.TorsoScaleY(p);
        var s = g.Save(); g.TranslateTransform(b.Hip.X, b.Hip.Y); g.RotateTransform(p.Lean); g.ScaleTransform(1f, breathScaleY);
        Torso(g, outfit);
        g.Restore(s);

        if (!backLeftArm) Arm(g, b.ShoulderL, b.ElbowL, b.WristL, shoulderLine, false, Math.Abs(p.LeftArm), outfit.Top, fist);
        if (!backRightArm) Arm(g, b.ShoulderR, b.ElbowR, b.WristR, shoulderLine, true, Math.Abs(p.RightArm), outfit.Top, fist);

        s = g.Save(); g.TranslateTransform(b.Hip.X, b.Hip.Y); g.RotateTransform(p.Lean); g.ScaleTransform(1f, breathScaleY);
        TorsoOverlay(g, outfit);
        g.Restore(s);

        // When a hand reaches up near the mouth/cheek (Treat/Yawn/Wake), keep its cuff and palm in front of the collar.
        bool raisedOverCollarL = b.WristL.Y < b.ShoulderL.Y + 8 && Math.Abs(b.WristL.X - b.Neck.X) < 20;
        bool raisedOverCollarR = b.WristR.Y < b.ShoulderR.Y + 8 && Math.Abs(b.WristR.X - b.Neck.X) < 20;
        if (raisedOverCollarL && !backLeftArm) ArmHandOverlay(g, b.ElbowL, b.WristL, false, Math.Abs(p.LeftArm), outfit.Top, fist);
        if (raisedOverCollarR && !backRightArm) ArmHandOverlay(g, b.ElbowR, b.WristR, true, Math.Abs(p.RightArm), outfit.Top, fist);

        if (staticHead) DrawTexture(g, neutralCrown, b.Neck, NeckSource, 0f);
        else RenderHeadMesh(g, b.Neck, headAngle, live);

        s = g.Save();
        g.TranslateTransform(b.Neck.X, b.Neck.Y);
        g.RotateTransform(headAngle);
        // Keep all facial expressions locked to the 2.5D head warp displacement
        float faceDx = yaw * 4.6f;
        float faceDy = -pitch * 3.6f - (live.ParamBreath - .5f) * .45f;
        g.TranslateTransform(faceDx, faceDy);
        RenderFaceExpressions(g, live);
        g.Restore(s);

        DrawEffects(g, b, frame);
        SpriteGraphEngine.DrawGroundGestureCue(g, frame, mist: false);
        g.Restore(saved);
    }

    private void RenderHairMesh(
        Graphics g, MeshTexture src, Vector2 bowAnchor, Vector2 bowSource, float centerX,
        float headAngle, float a1, float a2, float a3, float flare, bool left)
    {
        if (MathF.Abs(headAngle) < .05f && MathF.Abs(a1) + MathF.Abs(a2) + MathF.Abs(a3) + flare < .05f && bowAnchor.Y < 160f)
        {
            DrawTexture(g, left ? backL : backR, bowAnchor, bowSource, 0f);
            return;
        }

        const int cols = 3, rows = 10;
        var grid = new Vector2[cols + 1, rows + 1];
        float flareAngle = (left ? 1f : -1f) * flare * 22f;
        float baseAngle = headAngle * .58f + flareAngle;
        float stepDy = (src.Height - 1) / (float)rows;

        float AngleAt(float v)
        {
            if (v < .36f)
            {
                float t = v / .36f;
                return baseAngle + a1 * t;
            }
            if (v < .72f)
            {
                float t = (v - .36f) / .36f;
                return baseAngle + a1 + (a2 - a1) * t;
            }
            float t2 = (v - .72f) / .28f;
            return baseAngle + a2 + (a3 - a2) * t2;
        }

        var spine = bowAnchor + RigBones.Rotate(new Vector2(centerX - bowSource.X, src.Origin.Y - bowSource.Y), AngleAt(0));
        for (int r = 0; r <= rows; r++)
        {
            float v = r / (float)rows;
            float segAngle = AngleAt(v);
            if (r > 0)
            {
                spine += RigBones.Rotate(new Vector2(0, stepDy), segAngle);
            }
            var normal = RigBones.Rotate(new Vector2(1, 0), segAngle);
            // Gentle tip flutter expansion when flared/flying
            float tipSpread = 1f + flare * .08f * v;
            for (int c = 0; c <= cols; c++)
            {
                float srcX = src.Origin.X + c / (float)cols * (src.Width - 1);
                float localX = (srcX - centerX) * tipSpread;
                var pt = spine + normal * localX;

                // Soft Live2D floor-drape constraint: when sitting, curly hair tips pool gently on the ground
                if (pt.Y > 331f)
                {
                    float excess = pt.Y - 331f;
                    pt.Y = 331f + 13.5f * MathF.Tanh(excess / 18f);
                    pt.X += (left ? -1f : 1f) * excess * .74f;
                }
                grid[c, r] = pt;
            }
        }
        deformer.DrawQuadGrid(g, src, grid, cols, rows);
    }

    private void RenderHeadMesh(Graphics g, Vector2 neck, float headAngle, Live2DParameters live)
    {
        float yaw = live.ParamAngleX / 30f;
        float pitch = live.ParamAngleY / 30f;
        float breathLift = -(live.ParamBreath - .5f) * .45f;

        // Exact identity draw when no 2.5D turn is active (keeps neutral pixel-identical)
        if (MathF.Abs(yaw) < .015f && MathF.Abs(pitch) < .015f && MathF.Abs(breathLift) < .05f)
        {
            DrawTexture(g, head, neck, NeckSource, headAngle);
            return;
        }

        const int cols = 6, rows = 6;
        var grid = new Vector2[cols + 1, rows + 1];
        for (int r = 0; r <= rows; r++)
        {
            float v = r / (float)rows;
            float srcY = meshHead.Origin.Y + v * (meshHead.Height - 1);
            float ly = srcY - NeckSource.Y;
            float fy = MathF.Exp(-MathF.Pow((v - .68f) / .31f, 2f));
            for (int c = 0; c <= cols; c++)
            {
                float u = c / (float)cols;
                float srcX = meshHead.Origin.X + u * (meshHead.Width - 1);
                float lx = srcX - NeckSource.X;
                float fx = MathF.Exp(-MathF.Pow((u - .52f) / .28f, 2f));
                float faceWeight = fx * fy;
                float backWeight = 1f - Math.Clamp(faceWeight * 1.45f, 0f, 1f);

                // 2.5D parallax: facial features shift with turn, bows/back hair shift oppositely
                float dx = yaw * 4.6f * faceWeight - yaw * 1.8f * backWeight;
                float dy = -pitch * 3.6f * faceWeight + pitch * 1.1f * backWeight + breathLift;
                float lxForeshortened = lx * (1f + yaw * .045f * (u - .52f));
                grid[c, r] = neck + RigBones.Rotate(new Vector2(lxForeshortened + dx, ly + dy), headAngle);
            }
        }
        deformer.DrawQuadGrid(g, meshHead, grid, cols, rows);
    }

    private void RenderFaceExpressions(Graphics g, Live2DParameters live)
    {
        float closed = 1f - Math.Clamp(live.ParamEyeLOpen, 0f, 1f);
        float smile = Math.Clamp(live.ParamEyeLSmile, 0f, 1f);

        // Verified canonical eye centers relative to NeckSource(193, 123): L=(-4.0, -15.5), R=(+16.8, -15.0)
        float lidWeight = Math.Clamp(Math.Max(smile, closed) * 1.15f, 0f, 1f);
        if (lidWeight > .045f && closedEyeSource is not null)
        {
            FacialFeedbackLayer.DrawOriginalLid(g, closedEyeSource, new(-3.6f, -15.7f), right: false, lidWeight);
            FacialFeedbackLayer.DrawOriginalLid(g, closedEyeSource, new(16.7f, -14.9f), right: true, lidWeight);
        }
        else if (MathF.Abs(live.ParamEyeBallX) + MathF.Abs(live.ParamEyeBallY) > .15f)
        {
            // Subtle iris catchlight shift following cursor gaze
            float gx = live.ParamEyeBallX * 1.7f;
            float gy = live.ParamEyeBallY * 1.0f;
            using var glint = new SolidBrush(Color.FromArgb(165, 255, 245, 248));
            g.FillEllipse(glint, -5.2f + gx, -17.2f + gy, 2.3f, 2.1f);
            g.FillEllipse(glint, 15.6f + gx, -16.8f + gy, 2.2f, 2.0f);
        }

        if (live.ParamCheek > .02f)
        {
            using var blush = new SolidBrush(Color.FromArgb((int)(62 * live.ParamCheek), 226, 102, 118));
            g.FillEllipse(blush, -11.5f, -10.8f, 8.8f, 4.2f);
            g.FillEllipse(blush, 15.2f, -11.0f, 8.8f, 4.2f);
        }

        if (live.ParamMouthOpenY > .08f)
        {
            DrawMouth(g, 7.5f, -4.5f, live.ParamMouthOpenY, live.ParamMouthForm);
        }
    }

    static void DrawTexture(Graphics g, Texture img, Vector2 anchor, Vector2 origin, float angle)
    {
        var s = g.Save(); g.TranslateTransform(anchor.X, anchor.Y); g.RotateTransform(angle);
        g.DrawImage(img.Image, img.Origin.X - origin.X, img.Origin.Y - origin.Y, img.Image.Width, img.Image.Height);
        g.Restore(s);
    }

    static void DrawMouth(Graphics g, float x, float y, float open, float form)
    {
        float o = Math.Clamp(open, 0f, 1f);
        // Softly cover the static resting smile dot before drawing the animated mouth
        using (var skinPatch = new SolidBrush(Color.FromArgb((int)(240 * Math.Clamp(o * 2.5f, 0f, 1f)), 249, 205, 184)))
            g.FillEllipse(skinPatch, x - 3.6f, y - 1.5f, 7.2f, 4.2f);

        using var mouth = new GraphicsPath();
        if (form >= 0f)
        {
            // Joyful open anime D-smile (Jump / Wave / Dance / Play / Treat)
            float hw = 2.6f + 1.4f * o;
            float hh = 1.6f + 3.4f * o;
            Curve(mouth, x - hw, y - .3f, x - hw * .35f, y + .2f, x + hw * .35f, y + .2f, x + hw, y - .3f);
            Curve(mouth, x + hw, y - .3f, x + hw * .92f, y + hh, x - hw * .92f, y + hh, x - hw, y - .3f);
            mouth.CloseFigure();
        }
        else
        {
            // Cute round 'o' mouth (Yawn / Brake / Shift)
            float hw = 1.8f + 1.2f * o;
            float hh = 2.0f + 3.2f * o;
            mouth.AddEllipse(x - hw, y - .4f, hw * 2f, hh);
        }

        using var cavity = new LinearGradientBrush(mouth.GetBounds(),
            Color.FromArgb(172, 74, 86), Color.FromArgb(234, 140, 148), 90);
        g.FillPath(cavity, mouth);
        using var lip = new Pen(Color.FromArgb(98, 52, 60), .92f) { LineJoin = LineJoin.Round };
        g.DrawPath(lip, mouth);
    }

    static PointF P(float x, float y) => new(x, y);
    static void Curve(GraphicsPath p, float ax, float ay, float bx, float by, float cx, float cy, float dx, float dy) => p.AddBezier(ax, ay, bx, by, cx, cy, dx, dy);
    static void Fill(Graphics g, GraphicsPath p, Color fill, Color? edge = null, float width = 1.65f)
    {
        using var b = new SolidBrush(fill); g.FillPath(b, p);
        if (edge is { } c) { using var pen = new Pen(c, width) { LineJoin = LineJoin.Round }; g.DrawPath(pen, p); }
    }
    static void Shaded(Graphics g, GraphicsPath path, Color hi, Color lo, float angle = 14, float width = 1.65f)
    {
        using var b = new LinearGradientBrush(path.GetBounds(), hi, lo, angle); g.FillPath(b, path);
        using var pen = new Pen(Ink, width) { LineJoin = LineJoin.Round }; g.DrawPath(pen, path);
    }
    static Pen Detail(Color color, float width = 1.05f) => new(color, width) { StartCap = LineCap.Round, EndCap = LineCap.Round };

    void Torso(Graphics g, Outfit outfit)
    {
        // Slim anatomical neck tucked cleanly behind the collar / neckline with no bottom oval ring
        using (var neck = new GraphicsPath())
        {
            Curve(neck, -5.2f, -68, -5.4f, -60, -6.0f, -54, -8.5f, -48);
            Curve(neck, -8.5f, -48, -3, -44, 3, -44, 8.5f, -48);
            Curve(neck, 8.5f, -48, 6.0f, -54, 5.4f, -60, 5.2f, -68);
            neck.CloseFigure();
            using var fill = new LinearGradientBrush(new RectangleF(-9, -69, 18, 25), SkinDark, Skin, 90);
            g.FillPath(fill, neck);
            using var chinShadow = new SolidBrush(Color.FromArgb(140, SkinDark.R, SkinDark.G, SkinDark.B));
            g.FillEllipse(chinShadow, -5.5f, -67.5f, 11f, 5.5f);
            using var neckEdge = Detail(Ink, 1.35f);
            g.DrawBezier(neckEdge, -5.2f, -66, -5.4f, -60, -5.8f, -55, -7.2f, -52);
            g.DrawBezier(neckEdge, 5.2f, -66, 5.4f, -60, 5.8f, -55, 7.2f, -52);
        }

        if (outfit.Top == Garment.Removed)
        {
            // Continuous collarbone-to-shoulder skin base so bare arms merge seamlessly without shoulder rings
            using var shoulders = new GraphicsPath();
            Curve(shoulders, -6.5f, -54, -10.5f, -51, -15.5f, -48.5f, -20f, -46);
            Curve(shoulders, -20f, -46, -22f, -40, -18f, -35, -13f, -36);
            Curve(shoulders, -13f, -36, -6, -34, 6, -34, 13f, -36);
            Curve(shoulders, 13f, -36, 18f, -35, 22f, -40, 20f, -46);
            Curve(shoulders, 20f, -46, 15.5f, -48.5f, 10.5f, -51, 6.5f, -54);
            Curve(shoulders, 6.5f, -54, 3, -51, -3, -51, -6.5f, -54);
            shoulders.CloseFigure();
            using var sFill = new LinearGradientBrush(new RectangleF(-22, -55, 44, 22), Skin, SkinDark, 35);
            g.FillPath(sFill, shoulders);
            using var sEdge = Detail(Ink, 1.45f);
            g.DrawBezier(sEdge, -7.2f, -52, -10.5f, -50, -15.5f, -48.5f, -19.2f, -46.5f);
            g.DrawBezier(sEdge, 7.2f, -52, 10.5f, -50, 15.5f, -48.5f, 19.2f, -46.5f);
        }

        if (outfit.Top == Garment.Mist) SailorBodice(g);
        else if (outfit.Top == Garment.Laurel) LaurelBlouse(g);
        else if (outfit.Top == Garment.Removed) BaseTop(g);
        else
        {
            if (outfit.Bottom != Garment.Rose) RoseShirtHem(g);
            OriginalBlouse(g, outfit.Accessory == Garment.Rose);
        }

        if (outfit.Top == Garment.Removed && outfit.Bottom == Garment.Removed) return;

        using var belt = new GraphicsPath();
        if (outfit.Bottom == Garment.Rose)
            belt.AddPolygon([P(-13.8f, -18), P(17.2f, -18), P(18.2f, -6), P(-14.6f, -6)]);
        else
            belt.AddPolygon([P(-15.8f, -18), P(15.8f, -18), P(17.5f, -6), P(-17.2f, -6)]);
        Color waist = outfit.Bottom switch { Garment.Mist => Navy, Garment.Laurel => TeaWineDark, Garment.Removed => BaseCloth, _ => Black };
        Fill(g, belt, waist, Ink, 1.45f);
        if (outfit.Bottom == Garment.Mist)
        {
            using var stitch = Detail(Fleece, 1.1f);
            g.DrawLine(stitch, -13, -12f, 13, -12f);
        }
        else if (outfit.Bottom == Garment.Laurel) LaurelWaistTrim(g);
    }

    void TorsoOverlay(Graphics g, Outfit outfit)
    {
        // Collars and neckwear render after shoulder joints so collars naturally cover the sleeve-to-torso seam
        if (outfit.Top == Garment.Rose)
        {
            OriginalCollar(g, outfit.Accessory == Garment.Rose);
        }
        else if (outfit.Top == Garment.Mist)
        {
            SailorCollar(g);
        }
        else if (outfit.Top == Garment.Laurel) LaurelCollar(g);
        else if (outfit.Top == Garment.Removed)
        {
            // Softly blend the bare inner deltoid curve into the collarbone without hard strap seams
            using var blendL = new SolidBrush(Skin);
            g.FillEllipse(blendL, -20.5f, -48.5f, 6.5f, 7.5f);
            g.FillEllipse(blendL, 14.0f, -48.5f, 6.5f, 7.5f);
            using var strapFill = new SolidBrush(BaseCloth);
            using var strapEdge = Detail(Ink, 1.25f);
            using var strapL = new GraphicsPath();
            Curve(strapL, -15.2f, -53.2f, -12.5f, -54.8f, -9.8f, -54.8f, -8.2f, -51.5f);
            Curve(strapL, -8.2f, -51.5f, -10.5f, -47, -12.5f, -44.5f, -14.8f, -44.5f);
            Curve(strapL, -14.8f, -44.5f, -15.0f, -48, -15.1f, -50.5f, -15.2f, -53.2f);
            strapL.CloseFigure();
            g.FillPath(strapFill, strapL);
            g.DrawBezier(strapEdge, -15.2f, -53.2f, -12.5f, -54.8f, -9.8f, -54.8f, -8.2f, -51.5f);
            g.DrawBezier(strapEdge, -15.2f, -53.2f, -15.0f, -49f, -14.8f, -46.5f, -14.5f, -44.5f);

            using var strapR = new GraphicsPath();
            Curve(strapR, 15.2f, -53.2f, 12.5f, -54.8f, 9.8f, -54.8f, 8.2f, -51.5f);
            Curve(strapR, 8.2f, -51.5f, 10.5f, -47, 12.5f, -44.5f, 14.8f, -44.5f);
            Curve(strapR, 14.8f, -44.5f, 15.0f, -48, 15.1f, -50.5f, 15.2f, -53.2f);
            strapR.CloseFigure();
            g.FillPath(strapFill, strapR);
            g.DrawBezier(strapEdge, 15.2f, -53.2f, 12.5f, -54.8f, 9.8f, -54.8f, 8.2f, -51.5f);
            g.DrawBezier(strapEdge, 15.2f, -53.2f, 15.0f, -49f, 14.8f, -46.5f, 14.5f, -44.5f);
        }

        if (outfit.Accessory == Garment.Rose && outfit.Top != Garment.Rose) RoseBow(g);
        else if (outfit.Accessory == Garment.Mist) StarTie(g);
        else if (outfit.Accessory == Garment.Laurel) LaurelBrooch(g);
    }

    static void RoseBow(Graphics g)
    {
        using var bow = new GraphicsPath();
        bow.AddPolygon([P(-2, -47), P(-13, -50), P(-15, -43), P(-9, -37), P(-2, -42), P(-5, -31), P(-1, -35), P(1, -42), P(6, -31), P(8, -34), P(5, -42), P(14, -37), P(17, -44), P(13, -49), P(3, -46)]);
        Fill(g, bow, Black, Ink, 1.05f);
        using (var knot = new SolidBrush(Color.FromArgb(117, 75, 85))) g.FillEllipse(knot, -3.5f, -47.5f, 7, 6);
    }

    static float DownRotation(Vector2 diff) => MathF.Atan2(-diff.X, diff.Y) * 180 / MathF.PI;

    static void Leg(Graphics g, Vector2 hip, Vector2 knee, Vector2 ankle, Texture boot, Vector2 original, float footPitch, bool right, Outfit outfit)
    {
        bool roseTights = outfit.Legwear == Garment.Rose;
        var hi = roseTights ? Tights : Skin;
        var lo = roseTights ? TightsDark : SkinDark;

        var shinDir = ankle - knee;
        float shinLen = shinDir.Length();
        var shinUnit = shinLen > .05f ? shinDir / shinLen : Vector2.UnitY;
        float shinAngle = DownRotation(shinDir);
        float footAngle = shinAngle + footPitch;

        if (outfit.Legwear == Garment.Laurel || outfit.Shoes == Garment.Laurel)
        {
            LaurelLeg(g, hip, knee, ankle, shinUnit, boot, original, footAngle, right, outfit);
            return;
        }

        if (outfit.Shoes == Garment.Removed)
        {
            // Two-pass continuous leg + bare foot (ink first, fill second): zero ankle/knee seam and zero winding holes
            using var outerThigh = new GraphicsPath();
            using var outerShin = new GraphicsPath();
            using var innerThigh = new GraphicsPath();
            using var innerShin = new GraphicsPath();
            Tapered(outerThigh, hip, knee, 9.2f + .84f, 6.7f + .84f, .72f);
            Tapered(outerShin, knee, ankle, 6.7f + .84f, 4.9f + .84f, .38f, .78f, .45f);
            Tapered(innerThigh, hip, knee, 9.2f, 6.7f, .72f);
            Tapered(innerShin, knee, ankle, 6.7f, 4.9f, .38f, .78f, .45f);

            using var xf = new Matrix();
            xf.Translate(ankle.X, ankle.Y);
            xf.Rotate(footAngle);
            if (!right) xf.Scale(-1, 1);

            using var outerFoot = BuildFootPath(.84f);
            using var innerFoot = BuildFootPath(0);
            outerFoot.Transform(xf);
            innerFoot.Transform(xf);

            var bounds = RectangleF.Union(RectangleF.Union(innerThigh.GetBounds(), innerShin.GetBounds()), innerFoot.GetBounds());
            using var outline = new SolidBrush(Ink);
            using var tone = new LinearGradientBrush(bounds, hi, lo, 21);
            g.FillPath(outline, outerThigh);
            g.FillPath(outline, outerShin);
            g.FillPath(outline, outerFoot);
            g.FillPath(tone, innerThigh);
            g.FillPath(tone, innerShin);
            g.FillPath(tone, innerFoot);

            if (outfit.Legwear == Garment.Mist)
            {
                using var clip = new Region(innerThigh);
                clip.Union(innerShin);
                clip.Union(innerFoot);
                KneeSock(g, knee, ankle, ankle + shinUnit * 3f, footAngle, right, clip);
            }
            return;
        }

        // Extend lower shin neatly inside the shoe/boot shaft so ankles never separate
        var legEnd = ankle + shinUnit * (outfit.Shoes == Garment.Rose ? 4.8f : 11.5f);
        using var legOuterThigh = new GraphicsPath();
        using var legOuterShin = new GraphicsPath();
        using var legInnerThigh = new GraphicsPath();
        using var legInnerShin = new GraphicsPath();
        Tapered(legOuterThigh, hip, knee, 9.2f + .84f, 6.7f + .84f, .72f);
        Tapered(legOuterShin, knee, legEnd, 6.7f + .84f, 5.0f + .84f, .38f, .78f, .30f);
        Tapered(legInnerThigh, hip, knee, 9.2f, 6.7f, .72f);
        Tapered(legInnerShin, knee, legEnd, 6.7f, 5.0f, .38f, .78f, .30f);

        var legBounds = RectangleF.Union(legInnerThigh.GetBounds(), legInnerShin.GetBounds());
        using var legOutline = new SolidBrush(Ink);
        using var legTone = new LinearGradientBrush(legBounds, hi, lo, 21);
        g.FillPath(legOutline, legOuterThigh);
        g.FillPath(legOutline, legOuterShin);
        g.FillPath(legTone, legInnerThigh);
        g.FillPath(legTone, legInnerShin);

        if (outfit.Legwear == Garment.Mist)
        {
            using var legClip = new Region(legInnerThigh);
            legClip.Union(legInnerShin);
            KneeSock(g, knee, legEnd, null, footAngle, right, legClip);
        }

        if (outfit.Shoes == Garment.Rose)
        {
            DrawTexture(g, boot, ankle, original, footAngle);
        }
        else
        {
            Footwear(g, ankle, footAngle, right, outfit.Shoes, outfit.Legwear);
        }
    }

    void Arm(Graphics g, Vector2 shoulder, Vector2 elbow, Vector2 wrist, Vector2 shoulderLine, bool right, float reach, Garment top, float fist = 0)
    {
        if (top == Garment.Rose)
        {
            var st = g.Save(); g.TranslateTransform(wrist.X, wrist.Y); g.RotateTransform(DownRotation(wrist - elbow));
            Palm(g, reach, right, fist);
            g.Restore(st);

            BishopSleeve(g, shoulder, elbow, wrist, roseSleeve);

            st = g.Save(); g.TranslateTransform(wrist.X, wrist.Y); g.RotateTransform(DownRotation(wrist - elbow));
            RoseCuff(g);
            g.Restore(st);
        }
        else if (top == Garment.Laurel)
        {
            LaurelSleeve(g, shoulder, elbow, wrist, shoulderLine, right, reach, fist);
        }
        else
        {
            ContinuousArm(g, shoulder, elbow, wrist, 5.75f, 5.15f, 3.35f, reach, right, fist);
            if (top == Garment.Mist) SailorSleeve(g, shoulder, elbow);
        }
    }

    static void ArmHandOverlay(Graphics g, Vector2 elbow, Vector2 wrist, bool right, float reach, Garment top, float fist)
    {
        var st = g.Save();
        g.TranslateTransform(wrist.X, wrist.Y);
        g.RotateTransform(DownRotation(wrist - elbow));
        Palm(g, reach, right, fist);
        if (top == Garment.Rose) RoseCuff(g);
        else if (top == Garment.Laurel) LaurelCuff(g);
        g.Restore(st);
    }

    internal static Vector2 BallAt(double time)
    {
        float t = (float)time, phase = (t * 1.23f) % 1;
        return new(237 + 22 * MathF.Cos(t * 2.4f), 331 - 95 * (4 * phase * (1 - phase)));
    }

    internal Vector2? BallForHit(Pose pose, Outfit outfit)
    {
        if (pose.Frame != "play") return null;
        if ((outfit == Outfit.Rose && spriteEngine is { CanRenderRose: true }) ||
            (outfit == Outfit.Mist && spriteEngine is { CanRenderMist: true }))
            return spriteEngine!.LastRenderedBall is { } point ? new Vector2(point.X, point.Y) : null;
        return BallAt(pose.ReducedMotion ? 0 : pose.Time);
    }

    static void DrawEffects(Graphics g, RigGeometry b, Pose pose)
    {
        float t = (float)pose.Time;
        if (pose.Frame == "treat" && t < 1.15)
        {
            var handDir = b.WristR - b.ElbowR;
            var unit = handDir.LengthSquared() > .01f ? Vector2.Normalize(handDir) : -Vector2.UnitY;
            var snack = b.WristR + unit * 10.5f;
            using var chocolate = new SolidBrush(Color.FromArgb(151, 82, 62)); using var highlight = new SolidBrush(Color.FromArgb(253, 196, 151));
            g.FillEllipse(chocolate, snack.X - 6, snack.Y - 6, 12, 12); g.FillEllipse(highlight, snack.X - 2, snack.Y - 2, 3, 3);
        }
        if (pose.Frame == "play")
        {
            var ballAt = BallAt(pose.ReducedMotion ? 0 : t); float x = ballAt.X, y = ballAt.Y;
            using var ball = new SolidBrush(Color.FromArgb(220, 115, 144)); using var border = Detail(Ink, 1.45f); using var stripe = Detail(Color.FromArgb(255, 184, 205), 2);
            g.FillEllipse(ball, x - 9, y - 9, 18, 18); g.DrawEllipse(border, x - 9, y - 9, 18, 18); g.DrawArc(stripe, x - 5, y - 7, 10, 9, 195, 128);
        }
        if (pose.Frame is "pet" or "bow" or "dance")
        {
            for (int i = 0; i < 3; i++)
            {
                float q = t - i * .14f; if (q < 0 || q > 1.4) continue;
                float x = b.Neck.X + 56 + i * 13 + MathF.Sin(t * 4 + i) * 5, y = b.Neck.Y - q * 30 + i * 5;
                using var heart = new GraphicsPath();
                Curve(heart, x, y + 8, x - 12, y + 1, x - 5, y - 7, x, y - 1); Curve(heart, x, y - 1, x + 7, y - 7, x + 12, y + 1, x, y + 8); heart.CloseFigure();
                Fill(g, heart, Color.FromArgb((int)(194 * (1 - q / 1.4f)), 211, 110, 143));
            }
        }
        if (pose.Frame == "sleep")
        {
            using var z = Detail(Color.FromArgb(153, 115, 83, 132), 2f);
            for (int i = 0; i < 2; i++) { float x = b.Neck.X + 36 + i * 13, y = b.Neck.Y - 65 - i * 12 - 2 * MathF.Sin(2 * t + i); g.DrawLines(z, [P(x, y), P(x + 8, y), P(x, y + 8), P(x + 8, y + 8)]); }
        }
    }

    public void Dispose()
    {
        spriteEngine?.Dispose();
        deformer.Dispose();
        head.Dispose(); backL.Dispose(); backR.Dispose(); bootL.Dispose(); bootR.Dispose(); neutralCrown.Dispose();
        roseShirt.Dispose(); roseShirtPlain.Dispose(); roseCollar.Dispose(); roseBow.Dispose(); roseSkirt.Dispose(); roseSleeve.Dispose();
    }
}
