using System.Drawing.Drawing2D;
using System.Numerics;

namespace LuluPet;

internal sealed partial class PetRig
{
    static readonly Color Fleece = Color.FromArgb(249, 244, 232), FleeceShadow = Color.FromArgb(180, 192, 204);
    static readonly Color Blue = Color.FromArgb(91, 129, 170), Navy = Color.FromArgb(45, 65, 97);
    static readonly Color BaseCloth = Color.FromArgb(98, 97, 115);
    static readonly Color BaseShade = Color.FromArgb(54, 53, 77), Gold = Color.FromArgb(249, 212, 134);

    static void SailorTop(Graphics g)
    {
        SailorBodice(g);
        SailorCollar(g);
    }

    static void SailorBodice(Graphics g)
    {
        using var bodice = new GraphicsPath();
        Curve(bodice, -15, -55, -21, -55, -21, -46, -19, -36);
        Curve(bodice, -19, -36, -18, -26, -16, -16, -15, -8);
        Curve(bodice, -15, -8, -6, -6, 6, -6, 15, -8);
        Curve(bodice, 15, -8, 16, -16, 18, -26, 19, -36);
        Curve(bodice, 19, -36, 21, -46, 21, -55, 15, -55);
        Curve(bodice, 15, -55, 9, -46, -9, -46, -15, -55);
        bodice.CloseFigure();
        Shaded(g, bodice, Fleece, FleeceShadow, 37);
        using var seam = Detail(Color.FromArgb(141, 154, 175), .8f);
        g.DrawBezier(seam, -10, -29, -9, -23, -10, -18, -10, -13);
        g.DrawBezier(seam, 10, -29, 9, -23, 10, -18, 10, -13);
    }

    static void SailorCollar(Graphics g)
    {
        using var yoke = new GraphicsPath();
        Curve(yoke, -17, -56, -24, -55, -26, -48, -22, -42);
        Curve(yoke, -22, -42, -16, -39, -8, -33, 0, -31);
        Curve(yoke, 0, -31, 8, -33, 16, -39, 22, -42);
        Curve(yoke, 22, -42, 26, -48, 24, -55, 17, -56);
        Curve(yoke, 17, -56, 11, -55, 7, -47, 0, -44);
        Curve(yoke, 0, -44, -7, -47, -11, -55, -17, -56);
        yoke.CloseFigure();
        Shaded(g, yoke, Blue, Navy, 62, 1.4f);
        using var piping = Detail(Fleece, .84f);
        for (int i = 0; i < 2; i++)
        {
            float v = 2.2f * i;
            g.DrawBezier(piping, -21, -46 - v, -14, -43 - v, -7, -36 - v, 0, -34.8f - v);
            g.DrawBezier(piping, 0, -34.8f - v, 7, -36 - v, 14, -43 - v, 21, -46 - v);
        }
    }

    static void SailorSleeve(Graphics g, Vector2 shoulder, Vector2 elbow)
    {
        var dir = elbow - shoulder;
        float len = dir.Length();
        if (len < .5f) return;
        var cuff = Vector2.Lerp(shoulder, elbow, .80f);
        GraphicsPath Shape(float depth)
        {
            var shape = new GraphicsPath();
            Tapered(shape, shoulder, cuff, 7.2f + depth, 6.9f + depth, .4f, .52f, .22f);
            return shape;
        }
        using var outer = Shape(.78f);
        using var inner = Shape(0);
        using var outline = new SolidBrush(Ink);
        using var tone = new LinearGradientBrush(inner.GetBounds(), Fleece, FleeceShadow, 22);
        g.FillPath(outline, outer);
        g.FillPath(tone, inner);
        var s = g.Save();
        g.TranslateTransform(cuff.X, cuff.Y);
        g.RotateTransform(DownRotation(dir));
        using var trim = Detail(Navy, 1.55f);
        g.DrawBezier(trim, -6.3f, -2.5f, -3, -1.0f, 3, -1.0f, 6.3f, -2.5f);
        g.DrawBezier(trim, -6.1f, .0f, -3, 1.5f, 3, 1.5f, 6.1f, .0f);
        g.Restore(s);
    }

    static void StarTie(Graphics g)
    {
        using var tie = new GraphicsPath();
        Curve(tie, -4, -42, -5, -38, -8, -30, -9.5f, -26);
        Curve(tie, -9.5f, -26, -3, -25, 0, -28, 0, -32);
        Curve(tie, 0, -32, 0, -28, 3, -25, 9.5f, -26);
        Curve(tie, 9.5f, -26, 8, -30, 5, -38, 4, -42);
        tie.CloseFigure();
        Shaded(g, tie, Blue, Navy, 15, 1);
        using var star = new GraphicsPath();
        var points = new PointF[10];
        for (int i = 0; i < 10; i++)
        {
            float angle = -MathF.PI / 2 + i * MathF.PI / 5, len = i % 2 == 0 ? 5.3f : 2.4f;
            points[i] = P(MathF.Cos(angle) * len, -40 + MathF.Sin(angle) * len);
        }
        star.AddPolygon(points);
        Fill(g, star, Gold, Navy, .86f);
    }

    static void BaseTop(Graphics g)
    {
        using var top = new GraphicsPath();
        Curve(top, -15.5f, -53.5f, -12.5f, -55, -9.5f, -55, -7.5f, -51.5f);
        Curve(top, -7.5f, -51.5f, -4.5f, -46.5f, 4.5f, -46.5f, 7.5f, -51.5f);
        Curve(top, 7.5f, -51.5f, 9.5f, -55, 12.5f, -55, 15.5f, -53.5f);
        Curve(top, 15.5f, -53.5f, 14.2f, -45, 16.5f, -36, 17.2f, -31);
        Curve(top, 17.2f, -31, 17.2f, -24, 16, -14, 15.5f, -7);
        Curve(top, 15.5f, -7, 6, -5, -6, -5, -15.5f, -7);
        Curve(top, -15.5f, -7, -16, -14, -17.2f, -24, -17.2f, -31);
        Curve(top, -17.2f, -31, -16.5f, -36, -14.2f, -45, -15.5f, -53.5f);
        top.CloseFigure();
        Shaded(g, top, BaseCloth, BaseShade, 38);
        using var edge = Detail(Color.FromArgb(163, 159, 180), 1.04f);
        g.DrawBezier(edge, -7.5f, -48.5f, -3.5f, -43.5f, 3.5f, -43.5f, 7.5f, -48.5f);
        g.DrawBezier(edge, -14.2f, -30, -13.2f, -23, -12.2f, -16, -12.2f, -12);
    }

    static void Shorts(Graphics g, RigGeometry b)
    {
        var legL = Vector2.Lerp(b.HipL, b.KneeL, .45f);
        var legR = Vector2.Lerp(b.HipR, b.KneeR, .45f);
        using var outerL = new GraphicsPath();
        using var outerR = new GraphicsPath();
        using var outerW = new GraphicsPath();
        using var innerL = new GraphicsPath();
        using var innerR = new GraphicsPath();
        using var innerW = new GraphicsPath();
        Tapered(outerL, b.HipL, legL, 10.6f + .82f, 9.6f + .82f, .3f, .65f, .25f);
        Tapered(outerR, b.HipR, legR, 10.6f + .82f, 9.6f + .82f, .3f, .65f, .25f);
        Tapered(innerL, b.HipL, legL, 10.6f, 9.6f, .3f, .65f, .25f);
        Tapered(innerR, b.HipR, legR, 10.6f, 9.6f, .3f, .65f, .25f);

        void BuildWaist(GraphicsPath waist, float depth)
        {
            Curve(waist, -16.2f - depth, -14 - depth, -13.5f, -16 - depth, 13.5f, -16 - depth, 16.2f + depth, -14 - depth);
            Curve(waist, 16.2f + depth, -14 - depth, 18.2f + depth, -4, 19.2f + depth, 8, 17.8f + depth, 14 + depth);
            Curve(waist, 17.8f + depth, 14 + depth, 12, 18 + depth, -12, 18 + depth, -17.8f - depth, 14 + depth);
            Curve(waist, -17.8f - depth, 14 + depth, -19.2f - depth, 8, -18.2f - depth, -4, -16.2f - depth, -14 - depth);
            waist.CloseFigure();
            using var xf = new Matrix();
            xf.Translate(b.Hip.X, b.Hip.Y);
            xf.Rotate(DownRotation(b.Hip - b.Neck));
            waist.Transform(xf);
        }
        BuildWaist(outerW, .82f);
        BuildWaist(innerW, 0);

        var bounds = RectangleF.Union(RectangleF.Union(innerL.GetBounds(), innerR.GetBounds()), innerW.GetBounds());
        using var outline = new SolidBrush(Ink);
        using var tone = new LinearGradientBrush(bounds, BaseCloth, BaseShade, 25);
        g.FillPath(outline, outerL);
        g.FillPath(outline, outerR);
        g.FillPath(outline, outerW);
        g.FillPath(tone, innerL);
        g.FillPath(tone, innerR);
        g.FillPath(tone, innerW);
    }

    static void Skirt(Graphics g, float dip, float flare = 0, float sway = 0)
    {
        float sit = Math.Clamp((dip - 18) / 50, 0, 1);
        float hem = 38 + 14 * sit + 9.5f * flare;
        float lower = 76 - 12 * sit - 5.5f * flare;
        float drift = sway * 5.5f;
        using var p = new GraphicsPath();
        Curve(p, -16, -2, -23 + drift * .35f, 18, -31 + drift * .75f, 48, -hem + drift, lower - 4 - flare * 3.5f);
        Curve(p, -hem + drift, lower - 4 - flare * 3.5f, -29 + drift, lower + 4, -9 + drift, lower + 6, drift, lower + 4);
        Curve(p, drift, lower + 4, 11 + drift, lower + 6, 26 + drift, lower + 4, hem + drift, lower - 5 - flare * 3.5f);
        Curve(p, hem + drift, lower - 5 - flare * 3.5f, 29 + drift * .75f, 44, 24 + drift * .35f, 16, 16, -2);
        Curve(p, 16, -2, 8, 1, -8, 1, -16, -2);
        p.CloseFigure();
        Shaded(g, p, Blue, Navy, 23);
        using var low = Detail(Color.FromArgb(33, 54, 88), 1.16f);
        using var light = Detail(Color.FromArgb(119, 148, 181), .98f);
        foreach (float v in new float[] { -.78f, -.42f, 0, .36f, .75f })
        {
            float hemY = lower + 1 - Math.Abs(v) * (5 + flare * 3.2f);
            g.DrawBezier(low, v * 15, 3, v * 21 + drift * .35f, 28, v * hem * .72f + drift * .75f, lower - 18, v * hem + drift, hemY);
            g.DrawBezier(light, v * 15 + 2, 6, v * 24 + 2 + drift * .35f, 33, v * hem * .80f + 2 + drift * .75f, lower - 13, v * hem + 2 + drift, hemY - 3);
        }
        using var trim = Detail(Fleece, 1.25f);
        for (int i = 0; i < 2; i++)
        {
            float offset = i * 3.8f;
            g.DrawBezier(trim, -hem + 4 + drift, lower - 6 - offset - flare * 3.2f, -hem * .35f + drift, lower + 3 - offset,
                hem * .42f + drift, lower + 3 - offset, hem - 4 + drift, lower - 7 - offset - flare * 3.2f);
        }
    }

    static GraphicsPath BuildFootPath(float expand = 0)
    {
        var foot = new GraphicsPath();
        float wL = 4.4f + expand, wR = 4.2f + expand;
        Curve(foot, -wL, -2.5f - expand, -5.0f - expand, 3, -5.6f - expand, 9, -5.6f - expand, 15);
        Curve(foot, -5.6f - expand, 15, -6.5f - expand, 22, -5.5f - expand, 27 + expand, -.5f, 27.6f + expand);
        Curve(foot, -.5f, 27.6f + expand, 5.2f + expand, 28.4f + expand, 11.2f + expand, 26.8f + expand, 11.6f + expand, 22.0f);
        Curve(foot, 11.6f + expand, 22.0f, 11.4f + expand, 17, 6.8f + expand, 13.5f, 5.2f + expand, 9);
        Curve(foot, 5.2f + expand, 9, 4.4f + expand, 5.5f, wR, 2, wR, -2.5f - expand);
        Curve(foot, wR, -2.5f - expand, 1.8f, -5.2f - expand, -1.8f, -5.2f - expand, -wL, -2.5f - expand);
        foot.CloseFigure();
        return foot;
    }

    static void KneeSock(Graphics g, Vector2 knee, Vector2 ankle, Vector2? footTip = null, float footAngle = 0, bool right = false,
        Region? legInnerClip = null, bool laurel = false, bool extendFoot = true)
    {
        var top = Vector2.Lerp(knee, ankle, laurel ? .62f : .20f);
        var bottom = footTip ?? ankle;
        var saved = g.Save();
        if (legInnerClip is not null) g.SetClip(legInnerClip, CombineMode.Intersect);
        using (var sockTube = new GraphicsPath())
        {
            Tapered(sockTube, top, bottom, laurel ? 5.65f : 7.6f, 6.6f, .45f, .25f, .45f);
            using var foot = footTip is not null && extendFoot ? BuildFootPath(.2f) : null;
            if (foot is not null)
            {
                using var xf = new Matrix();
                xf.Translate(ankle.X, ankle.Y);
                xf.Rotate(footAngle);
                if (!right) xf.Scale(-1, 1);
                foot.Transform(xf);
            }
            var bounds = foot is not null ? RectangleF.Union(sockTube.GetBounds(), foot.GetBounds()) : sockTube.GetBounds();
            using var tone = new LinearGradientBrush(bounds, laurel ? TeaCream : Fleece, laurel ? TeaSand : FleeceShadow, 22);
            g.FillPath(tone, sockTube);
            if (foot is not null) g.FillPath(tone, foot);
        }
        g.Restore(saved);

        var s = g.Save();
        g.TranslateTransform(top.X, top.Y);
        g.RotateTransform(DownRotation(ankle - knee));
        if (laurel)
        {
            using var rim = Detail(TeaGold, 1.65f);
            using var stitch = Detail(TeaWine, .76f);
            g.DrawBezier(rim, -5.4f, .1f, -3.4f, 2, 3.4f, 2, 5.4f, .1f);
            g.DrawBezier(stitch, -5.1f, 3.4f, -3.0f, 4.5f, 3.0f, 4.5f, 5.1f, 3.4f);
        }
        else
        {
            using var rim = Detail(Blue, 1.2f);
            g.DrawBezier(rim, -6.1f, -1.0f, -3.2f, .3f, 3.2f, .3f, 6.1f, -1.0f);
            g.DrawBezier(rim, -6.2f, 1.5f, -3.2f, 2.8f, 3.2f, 2.8f, 6.2f, 1.5f);
        }
        g.Restore(s);
    }

    static void Footwear(Graphics g, Vector2 ankle, float angle, bool right, Garment shoes, Garment socks)
    {
        if (shoes == Garment.Removed) return;
        if (shoes == Garment.Laurel) { LaurelShoes(g, ankle, angle, right); return; }
        bool loafer = shoes == Garment.Mist;
        var s = g.Save(); g.TranslateTransform(ankle.X, ankle.Y); g.RotateTransform(angle);
        if (!right) g.ScaleTransform(-1, 1);
        using var shoe = new GraphicsPath();
        // Low-cut Mary Jane loafer starting softly below the ankle bone so it never cuts across the shin
        Curve(shoe, -4.8f, 7.5f, -5.8f, 12.5f, -6.1f, 18f, -5.8f, 23.5f);
        Curve(shoe, -5.8f, 23.5f, -5.6f, 27.6f, -3.2f, 28.4f, .2f, 28.5f);
        Curve(shoe, .2f, 28.5f, 5.5f, 29.0f, 12.0f, 27.2f, 12.4f, 22.6f);
        Curve(shoe, 12.4f, 22.6f, 12.2f, 17.5f, 8.2f, 14.5f, 5.2f, 12.5f);
        Curve(shoe, 5.2f, 12.5f, 3.5f, 15.8f, -1.5f, 15.8f, -4.8f, 7.5f);
        shoe.CloseFigure();
        (Color light, Color dark) = loafer ? (Blue, Navy) : socks switch
        {
            Garment.Mist => (Fleece, FleeceShadow),
            Garment.Rose => (Tights, TightsDark),
            _ => (Skin, SkinDark)
        };
        Shaded(g, shoe, light, dark, 39, 1.3f);
        if (loafer)
        {
            using var sole = Detail(Navy, 1.75f);
            g.DrawBezier(sole, -4.7f, 23.5f, 0, 26.5f, 7.2f, 26.0f, 10.8f, 23.4f);
            using var strap = Detail(Navy, 2.8f);
            g.DrawBezier(strap, -4.2f, 11.8f, -.5f, 14.2f, 3.5f, 14.9f, 6.8f, 15.2f);
            using var buckle = new SolidBrush(Gold); g.FillEllipse(buckle, 2.2f, 12.6f, 3.4f, 2.8f);
        }
        g.Restore(s);
    }
}
