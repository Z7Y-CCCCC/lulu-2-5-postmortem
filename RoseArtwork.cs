using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Numerics;

namespace LuluPet;

internal sealed partial class PetRig
{
    // These layers come from the same canonical illustration as the head and hair.
    // They stay separate so a skirt or neck accessory can still be swapped alone.
    private readonly Texture roseShirt, roseShirtPlain, roseCollar, roseBow, roseSkirt;
    private readonly Bitmap roseSleeve;
    private static readonly Vector2 OutfitSource = new(193, 188);
    private static readonly Vector2 SkirtSource = new(193, 178);

    private static (Texture Shirt, Texture Plain, Texture Collar, Texture Bow, Texture Skirt, Bitmap Sleeve) BuildRoseArtwork(Bitmap canonical)
    {
        var shirt = BuildRoseBodice(canonical);
        var plain = BuildRoseBodice(canonical);
        var collar = BuildRoseCollar(canonical);
        var bow = BuildRoseBow(canonical);
        return (shirt, plain, collar, bow, CollectSkirt(canonical), CollectSleeve(canonical));
    }

    private static Texture BuildRoseBodice(Bitmap canonical)
    {
        var origin = new Point(172, 130);
        var bitmap = new Bitmap(46, 56, PixelFormat.Format32bppPArgb);
        using (var g = Graphics.FromImage(bitmap))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TranslateTransform(-origin.X, -origin.Y);
            using var body = new GraphicsPath();
            Curve(body, 178, 140, 176.5f, 152, 177.5f, 165, 179.5f, 178);
            Curve(body, 179.5f, 178, 188, 179, 202, 179, 210.5f, 178);
            Curve(body, 210.5f, 178, 212.5f, 165, 213.5f, 152, 211, 140);
            Curve(body, 211, 140, 203, 132, 186, 132, 178, 140);
            body.CloseFigure();
            using var fill = new LinearGradientBrush(new RectangleF(176, 132, 40, 50),
                Pink, Color.FromArgb(148, 72, 85), 18);
            g.FillPath(fill, body);

            // Overlay genuine chest fabric & buttons from the unobstructed center panel (y=133..169)
            using var centerClip = new GraphicsPath();
            centerClip.AddPolygon([
                P(182, 133), P(208, 133), P(209, 150), P(207, 168),
                P(183, 168), P(181, 150)
            ]);
            var saved = g.Save();
            g.SetClip(centerClip, CombineMode.Intersect);
            g.DrawImage(canonical, 0, 0);
            g.Restore(saved);

            // Cleanly paint over the bow area on the underlying bodice so Accessory=Removed stays crisp
            using var placket = new GraphicsPath();
            placket.AddPolygon([
                P(185, 138), P(210, 138), P(210, 158), P(185, 158)
            ]);
            using var rosePatch = new LinearGradientBrush(new RectangleF(184, 136, 28, 24),
                Color.FromArgb(214, 132, 140), Color.FromArgb(170, 88, 100), 22);
            g.FillPath(rosePatch, placket);
            using var seam = Detail(Color.FromArgb(118, 56, 70), 1.15f);
            g.DrawLine(seam, 198, 142, 196.5f, 177);
            using var btn = new SolidBrush(Color.FromArgb(72, 42, 52));
            g.FillEllipse(btn, 195.8f, 153f, 2.7f, 2.7f);
            g.FillEllipse(btn, 195.4f, 162.8f, 2.7f, 2.7f);

            using var edge = new Pen(Ink, 1.55f) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round };
            g.DrawBezier(edge, 178, 140, 176.5f, 152, 177.5f, 165, 179.5f, 178);
            g.DrawBezier(edge, 211, 140, 213.5f, 152, 212.5f, 165, 210.5f, 178);
        }
        return new(bitmap, origin);
    }

    private static Texture BuildRoseCollar(Bitmap canonical)
    {
        Point[] collarOutline =
        [
            new(182, 128), new(190, 131), new(197, 133), new(204, 131), new(211, 127),
            new(219, 133), new(223, 141), new(220, 147), new(213, 150),
            new(206, 147), new(198, 143), new(189, 147), new(181, 150),
            new(172, 148), new(169, 142), new(174, 134)
        ];
        var collar = Cut(canonical, collarOutline);
        using var g = Graphics.FromImage(collar.Image);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TranslateTransform(-collar.Origin.X, -collar.Origin.Y);
        // Cleanly replace the dark bow overlap at center V-collar with pale collar & neckline V
        using var patch = new GraphicsPath();
        Curve(patch, 185, 134, 192, 136, 203, 136, 210, 135);
        Curve(patch, 210, 135, 212, 141, 209, 146, 202, 146);
        Curve(patch, 202, 146, 198, 142, 194, 142, 189, 147);
        Curve(patch, 189, 147, 184, 144, 184, 138, 185, 134);
        patch.CloseFigure();
        using var collarPink = new LinearGradientBrush(new RectangleF(183, 133, 30, 16),
            Color.FromArgb(241, 196, 188), Color.FromArgb(215, 156, 152), 75);
        g.FillPath(collarPink, patch);
        using var vNeck = new GraphicsPath();
        vNeck.AddPolygon([P(191, 134), P(204, 134), P(198, 143)]);
        using var skinNeck = new SolidBrush(SkinDark);
        g.FillPath(skinNeck, vNeck);
        using var rim = Detail(Ink, 1.3f);
        g.DrawBezier(rim, 188, 134, 192, 139, 195, 142, 198, 143);
        g.DrawBezier(rim, 207, 133, 203, 138, 200, 142, 198, 143);
        g.DrawBezier(rim, 185, 146, 190, 148, 194, 146, 198, 143);
        g.DrawBezier(rim, 198, 143, 202, 146, 206, 148, 211, 146);
        return collar;
    }

    private static Texture BuildRoseBow(Bitmap canonical)
    {
        var origin = new Point(183, 134);
        var bitmap = new Bitmap(32, 28, PixelFormat.Format32bppPArgb);
        for (int y = 135; y < 161; y++)
        {
            for (int x = 184; x < 214; x++)
            {
                var p = canonical.GetPixel(x, y);
                if (p.A < 120) continue;
                bool insideTail = y >= 149 && x >= 188 && x <= 209;
                bool darkBow = p.R < 118 && p.G < 95 && p.B < 95;
                if (darkBow && (y >= 137 || insideTail))
                {
                    bitmap.SetPixel(x - origin.X, y - origin.Y, p);
                }
            }
        }
        return new(bitmap, origin);
    }

    private static readonly (int Y, float Left, float Right)[] SkirtEdges =
    [
        (177, 180, 211), (182, 176, 215), (194, 171, 220), (208, 166, 222),
        (217, 163, 225), (228, 159, 230), (240, 153, 235), (247, 150, 237), (251, 153, 231),
        (255, 162, 226), (259, 175, 218), (262, 191, 205)
    ];

    private static readonly (int Y, float Left, float Right)[] SleeveEdges =
    [
        (141, 170.6f, 179.9f), (148, 172, 183.8f), (156, 174, 186.8f), (165, 175.7f, 190),
        (174, 177.6f, 194), (183, 179.5f, 196.1f), (190, 184, 198.5f), (198, 192, 201.4f)
    ];

    private static (float Left, float Right) Edges((int Y, float Left, float Right)[] rows, int y)
    {
        if (y <= rows[0].Y) return (rows[0].Left, rows[0].Right);
        for (int i = 1; i < rows.Length; i++)
        {
            var a = rows[i - 1]; var b = rows[i];
            if (y > b.Y) continue;
            float t = (y - a.Y) / (float)(b.Y - a.Y);
            return (a.Left + (b.Left - a.Left) * t, a.Right + (b.Right - a.Right) * t);
        }
        return (rows[^1].Left, rows[^1].Right);
    }

    private static Color MergeColor(Color a, Color b, float weight)
    {
        int Mix(int x, int y) => (int)MathF.Round(x + (y - x) * weight);
        return Color.FromArgb(Mix(a.A, b.A), Mix(a.R, b.R), Mix(a.G, b.G), Mix(a.B, b.B));
    }

    private static Texture CollectSkirt(Bitmap canonical)
    {
        var origin = new Point(145, 175);
        var bitmap = new Bitmap(102, 92, PixelFormat.Format32bppPArgb);
        for (int y = 177; y < 263; y++)
        {
            var (left, right) = Edges(SkirtEdges, y);
            for (int x = (int)MathF.Floor(left) - 1; x <= right + 1; x++)
            {
                var pixel = canonical.GetPixel(x, y);
                if (y < 224)
                {
                    // The clasped hands and cuffs cover the top of the original skirt.
                    // Extend the existing pleat colors cleanly into that hidden area.
                    float u = Math.Clamp((x - left) / (right - left), 0, 1);
                    var sample = canonical.GetPixel((int)(162 + u * 64), 229);
                    if (sample.A < 210) sample = Color.FromArgb(54, 42, 48);
                    float shadow = Math.Clamp((215 - y) / 118f, 0, .34f) + (y < 184 ? .16f : 0);
                    var shade = MergeColor(sample, Color.FromArgb(37, 28, 33), shadow);
                    float fade = Math.Clamp((y - 218) / 6f, 0, 1);
                    bool handOrSleeve = pixel.R > 95 || pixel.A < 210;
                    var rgb = handOrSleeve ? shade : MergeColor(shade, pixel, fade);
                    float edge = Math.Clamp(Math.Min(x - left + .7f, right - x + .7f), 0, 1);
                    pixel = Color.FromArgb((int)(255 * edge), rgb);
                }
                else if (x < left + .8f || x > right - .8f)
                {
                    float edge = Math.Clamp(Math.Min(x - left + .65f, right - x + .65f), 0, 1);
                    pixel = Color.FromArgb((int)(pixel.A * edge), pixel);
                }
                if (pixel.A > 0) bitmap.SetPixel(x - origin.X, y - origin.Y, pixel);
            }
        }
        using (var g = Graphics.FromImage(bitmap))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TranslateTransform(-origin.X, -origin.Y);
            using var sidePen = new Pen(Ink, 1.45f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            g.DrawBezier(sidePen, 180, 178, 174, 198, 162, 226, 150.5f, 247);
            g.DrawBezier(sidePen, 211, 178, 218, 198, 229, 226, 236.5f, 247);
        }
        return new(bitmap, origin);
    }

    private static Bitmap CollectSleeve(Bitmap canonical)
    {
        var material = new Bitmap(26, 64, PixelFormat.Format32bppArgb);
        for (int y = 0; y < material.Height; y++)
        {
            int sourceY = 141 + (int)MathF.Round(y * 57f / (material.Height - 1));
            var (left, right) = Edges(SleeveEdges, sourceY);
            for (int x = 0; x < material.Width; x++)
            {
                float u = x / (float)(material.Width - 1);
                var pixel = canonical.GetPixel((int)MathF.Round(left + (right - left) * u), sourceY);
                var shade = MergeColor(Color.FromArgb(208, 124, 132), Color.FromArgb(132, 61, 78), u * .85f);
                if (pixel.A < 220 || pixel.R - pixel.G < 21 || pixel.R - pixel.G > 124)
                    pixel = shade;
                var fabric = MergeColor(shade, pixel, .72f);
                material.SetPixel(x, y, Color.FromArgb((int)(195 * Math.Clamp(Math.Min(u, 1 - u) * 7, .42f, 1)), fabric));
            }
        }
        return material;
    }

    private void OriginalSkirt(Graphics g, RigGeometry b, RigPose p, Live2DParameters live, double time)
    {
        var waist = b.Hip + RigBones.Rotate(new(0, -10), p.Lean);
        float seated = Math.Clamp((p.Dip - 18f) / 50f, 0f, 1f);
        float sway = live.ParamSkirtSway;
        float flare = live.ParamSkirtFlare;

        // Fast exact identity path when completely neutral (keeps canonical pleats 100% crisp)
        if (MathF.Abs(p.Lean) < .05f && MathF.Abs(sway) < .015f && flare < .015f && seated < .015f)
        {
            var state = g.Save();
            g.TranslateTransform(waist.X, waist.Y);
            g.DrawImage(roseSkirt.Image, roseSkirt.Origin.X - SkirtSource.X, roseSkirt.Origin.Y - SkirtSource.Y,
                roseSkirt.Image.Width, roseSkirt.Image.Height);
            g.Restore(state);
            return;
        }

        const int cols = 6, rows = 6;
        var grid = new Vector2[cols + 1, rows + 1];
        var kneeLLocal = RigBones.Rotate(b.KneeL - waist, -p.Lean);
        var kneeRLocal = RigBones.Rotate(b.KneeR - waist, -p.Lean);

        for (int r = 0; r <= rows; r++)
        {
            float v = r / (float)rows;
            float v2 = v * v;
            float srcY = meshRoseSkirt.Origin.Y + v * (meshRoseSkirt.Height - 1);
            float ly = srcY - SkirtSource.Y;
            float widthScale = 1f + flare * .24f * MathF.Pow(v, 1.3f) + seated * .24f * v;
            float heightScale = 1f - seated * .09f * v - flare * .05f * v;
            float rowAngle = p.Lean + sway * 11.5f * v;
            float sitShiftX = seated * 8.5f * v;

            for (int c = 0; c <= cols; c++)
            {
                float u = c / (float)cols;
                float uNorm = u * 2f - 1f;
                float srcX = meshRoseSkirt.Origin.X + u * (meshRoseSkirt.Width - 1);
                float lx = (srcX - SkirtSource.X) * widthScale + sitShiftX;
                float lyDeformed = ly * heightScale;

                // Hem billow & gentle wind ripple on jumps/runs
                float ripple = MathF.Sin((float)time * 9.5f + uNorm * 3.1f) * flare * 1.4f * v2;
                lyDeformed += -flare * 7.5f * v2 * MathF.Abs(uNorm) + ripple;

                // Soft cloth push when a knee drives outward past the lower skirt border
                if (v > .42f)
                {
                    float pushWeight = (v - .42f) / .58f;
                    if (uNorm < -.15f && kneeLLocal.X < lx + 6f)
                    {
                        float push = Math.Clamp((lx + 6f) - kneeLLocal.X, 0f, 9f);
                        lx -= push * .52f * pushWeight;
                    }
                    if (uNorm > .15f && kneeRLocal.X > lx - 6f)
                    {
                        float push = Math.Clamp(kneeRLocal.X - (lx - 6f), 0f, 9f);
                        lx += push * .52f * pushWeight;
                    }
                }

                grid[c, r] = waist + RigBones.Rotate(new Vector2(lx, lyDeformed), rowAngle);
            }
        }
        deformer.DrawQuadGrid(g, meshRoseSkirt, grid, cols, rows);
    }

    private void OriginalBlouse(Graphics g, bool originalBow)
    {
        var layer = originalBow ? roseShirt : roseShirtPlain;
        g.DrawImage(layer.Image, layer.Origin.X - OutfitSource.X, layer.Origin.Y - OutfitSource.Y, layer.Image.Width, layer.Image.Height);
    }

    private void OriginalCollar(Graphics g, bool originalBow)
    {
        g.DrawImage(roseCollar.Image, roseCollar.Origin.X - OutfitSource.X, roseCollar.Origin.Y - OutfitSource.Y,
            roseCollar.Image.Width, roseCollar.Image.Height);
        if (originalBow)
        {
            g.DrawImage(roseBow.Image, roseBow.Origin.X - OutfitSource.X, roseBow.Origin.Y - OutfitSource.Y,
                roseBow.Image.Width, roseBow.Image.Height);
        }
    }

    private static void RoseShirtHem(Graphics g)
    {
        using var hem = new GraphicsPath();
        hem.AddPolygon([P(-14, -30), P(14, -30), P(14, -8), P(-14, -8)]);
        Shaded(g, hem, Color.FromArgb(175, 93, 102), BlouseShadow, 20, 1);
    }
}
