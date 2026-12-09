using System.Drawing.Drawing2D;
using System.Numerics;

namespace LuluPet;

internal sealed partial class PetRig
{
    // New garments are drawn in the 384-unit rig, not baked over the original portraits.
    static readonly Color TeaCream = Color.FromArgb(255, 240, 212);
    static readonly Color TeaSand = Color.FromArgb(199, 161, 136);
    static readonly Color TeaLinen = Color.FromArgb(255, 248, 225);
    static readonly Color TeaWine = Color.FromArgb(155, 66, 90);
    static readonly Color TeaWineDark = Color.FromArgb(72, 29, 56);
    static readonly Color TeaWineLight = Color.FromArgb(202, 114, 129);
    static readonly Color TeaGold = Color.FromArgb(244, 193, 113);
    static readonly Color TeaAmber = Color.FromArgb(164, 92, 48);
    static readonly Color TeaAmberDark = Color.FromArgb(93, 47, 43);

    static void LaurelBlouse(Graphics g)
    {
        using var blouse = new GraphicsPath();
        Curve(blouse, -16, -55, -21, -53, -23, -49, -20.5f, -43);
        Curve(blouse, -20.5f, -43, -18, -37, -15.5f, -24, -15.8f, -19);
        Curve(blouse, -15.8f, -19, -17.5f, -13, -18, -10, -18, -9);
        Curve(blouse, -18, -9, -7, -6, 8, -6, 18, -9);
        Curve(blouse, 18, -9, 18, -10, 17.5f, -13, 15.8f, -19);
        Curve(blouse, 15.8f, -19, 15.5f, -24, 18, -37, 20.5f, -43);
        Curve(blouse, 20.5f, -43, 23, -49, 21, -53, 16, -55);
        Curve(blouse, 16, -55, 9, -52, 4, -48, 0, -47);
        Curve(blouse, 0, -47, -4, -48, -9, -52, -16, -55);
        blouse.CloseFigure();
        Shaded(g, blouse, TeaCream, TeaSand, 34, 1.35f);
        using var seam = Detail(Color.FromArgb(137, 113, 100), .83f);
        using var light = Detail(TeaLinen, 1.05f);
        g.DrawBezier(seam, -10, -31, -8.4f, -27, -8.0f, -23, -9.6f, -19);
        g.DrawBezier(seam, 10.6f, -31, 8.8f, -27, 8.2f, -23, 9.6f, -19);
        g.DrawBezier(light, -5.9f, -32, -4.8f, -29, -4.2f, -25, -4.8f, -19);
        g.DrawBezier(light, 4.8f, -32, 4.0f, -29, 3.4f, -25, 4.2f, -19);
        g.DrawLine(seam, 0, -33, 0, -19);
        using var gold = new SolidBrush(TeaAmber);
        for (int i = 0; i < 3; i++) g.FillEllipse(gold, -1.15f, -32 + 4.3f * i, 2.3f, 2.3f);
    }

    static void LaurelCollar(Graphics g)
    {
        for (int side = -1; side <= 1; side += 2)
        {
            var state = g.Save();
            if (side < 0) g.ScaleTransform(-1, 1);
            using var petal = new GraphicsPath();
            Curve(petal, 4.4f, -54.3f, 7.8f, -53.3f, 10.8f, -54.7f, 14.7f, -55.8f);
            Curve(petal, 14.7f, -55.8f, 24.4f, -55.4f, 26.7f, -47.4f, 20.2f, -42.6f);
            Curve(petal, 20.2f, -42.6f, 15.0f, -38.6f, 7.1f, -38.4f, 1.4f, -43.8f);
            Curve(petal, 1.4f, -43.8f, 1.8f, -47, 3.2f, -50.6f, 4.4f, -54.3f);
            petal.CloseFigure();
            Shaded(g, petal, TeaLinen, TeaSand, 65, 1.1f);
            using var edge = Detail(TeaGold, 1.25f);
            g.DrawBezier(edge, 4.1f, -44.4f, 11.2f, -39.2f, 21.7f, -44.8f, 21.9f, -49.1f);
            LaurelSprig(g, 12.5f, -47.3f, .37f, -5.5f, TeaAmber);
            g.Restore(state);
        }
    }

    static void LaurelWaistTrim(Graphics g)
    {
        using var lip = Detail(TeaGold, 1.08f);
        g.DrawLine(lip, -14, -15.2f, 14, -15.2f);
        g.DrawLine(lip, -15.4f, -8.2f, 15.4f, -8.2f);
        using var buckle = new GraphicsPath();
        buckle.AddPolygon([P(-5.0f, -12), P(0, -16.8f), P(5, -12), P(0, -7.5f)]);
        Fill(g, buckle, TeaGold, TeaWineDark, .7f);
        using var setting = new SolidBrush(TeaWine);
        g.FillEllipse(setting, -1.8f, -13.8f, 3.6f, 3.6f);
    }

    static void LaurelSkirt(Graphics g, float dip, float flare, float sway)
    {
        float sit = Math.Clamp((dip - 18) / 50, 0, 1);
        float spread = 43 + 11 * sit + 10 * flare;
        float length = 74 - 10 * sit - 5 * flare;
        float drift = 7 * sway;
        float edge = 8 + 3 * flare;
        float top = -5.8f; // Tucks into the separate high-waisted sash drawn above it.
        using var shape = new GraphicsPath();
        Curve(shape, -16, top, -28 + drift * .3f, 11, -spread * .75f + drift * .7f, 40, -spread + drift, length - edge);
        Curve(shape, -spread + drift, length - edge, -spread * .55f + drift, length + 1, -spread * .28f + drift, length + 3.2f, drift, length + 1.2f);
        Curve(shape, drift, length + 1.2f, spread * .3f + drift, length + 3.2f, spread * .65f + drift, length + .8f, spread + drift, length - edge - .8f);
        Curve(shape, spread + drift, length - edge - .8f, spread * .78f + drift * .7f, 39, 27 + drift * .3f, 11, 16, top);
        Curve(shape, 16, top, 9, -8.8f, -7, -8, -16, top);
        shape.CloseFigure();

        // A separate opaque scalloped underskirt peeks beneath the bell hem.
        for (int i = 0; i < 8; i++)
        {
            float u = (i + .5f) / 8 * 2 - 1;
            float x = drift + u * (spread - 3) - 7.2f;
            float y = length - 7 - u * u * edge * .75f;
            using var lace = new LinearGradientBrush(new RectangleF(x, y, 14.4f, 11), TeaLinen, TeaSand, 90f);
            using var border = Detail(TeaWineDark, .75f);
            g.FillEllipse(lace, x, y, 14.4f, 11);
            g.DrawEllipse(border, x, y, 14.4f, 11);
        }

        Shaded(g, shape, TeaWineLight, TeaWineDark, 56, 1.52f);
        var clip = g.Save();
        g.SetClip(shape, CombineMode.Intersect);
        using var shadow = Detail(Color.FromArgb(123, TeaWineDark), 1.38f);
        using var sheen = Detail(Color.FromArgb(142, 254, 168, 165), 1.15f);
        for (int i = -2; i <= 2; i++)
        {
            float u = i * .39f;
            float y = length - 3 - Math.Abs(u) * edge * .62f;
            g.DrawBezier(shadow, u * 14, 0, u * 23 + drift * .44f, 21, u * spread * .78f + drift * .81f, length - 19, u * spread + drift, y);
            g.DrawBezier(sheen, 2.6f + u * 14, 6, 2 + u * 22 + drift * .42f, 24, 2 + u * spread * .77f + drift * .81f, length - 17, 2 + u * spread + drift, y - 5.2f);
        }
        using var gold = Detail(TeaGold, 1.25f);
        using var upper = Detail(Color.FromArgb(222, 240, 160, 122), .9f);
        g.DrawBezier(gold, drift - spread, length - edge - 4,
            drift - spread * .33f, length + .6f, drift + spread * .36f, length + .6f, drift + spread, length - edge - 4);
        g.DrawBezier(upper, drift - spread, length - edge - 7.4f,
            drift - spread * .33f, length - 3.3f, drift + spread * .36f, length - 3.3f, drift + spread, length - edge - 7.4f);
        for (int i = -1; i <= 1; i++)
        {
            float x = drift + i * spread * .42f;
            LaurelSprig(g, x, length - 16.2f - 1.8f * Math.Abs(i), .67f, 13 * i, TeaGold);
        }
        g.Restore(clip);
        // A final seam keeps the scalloped layer below the coloured fabric crisp.
        using var edgePen = Detail(TeaWineDark, .92f);
        g.DrawPath(edgePen, shape);
    }

    static void LaurelSprig(Graphics g, float x, float y, float scale, float turn, Color thread)
    {
        var state = g.Save();
        g.TranslateTransform(x, y);
        g.RotateTransform(turn);
        g.ScaleTransform(scale, scale);
        using var stem = Detail(thread, 1.45f);
        using var fill = new SolidBrush(thread);
        g.DrawBezier(stem, 0, 7.4f, -6.7f, 4.1f, -6.1f, -2.6f, -.8f, -8);
        g.DrawBezier(stem, 0, 7.4f, 6.7f, 4.1f, 6.1f, -2.6f, .8f, -8);
        using var leaf = new GraphicsPath();
        for (int side = -1; side <= 1; side += 2)
        for (int i = 0; i < 3; i++)
        {
            float bx = side * (3.25f + MathF.Sin((i + 1) * .87f) * 1.9f), by = 4.6f - i * 4.8f;
            float tx = bx + side * (6.6f - .8f * i), ty = by - (2.7f + i * .6f);
            leaf.Reset();
            Curve(leaf, bx, by, bx + side * 3, by - 4.2f, tx, ty - 1.4f, tx, ty);
            Curve(leaf, tx, ty, tx - side * .5f, ty + 2, bx + side * 3.4f, by + 2.1f, bx, by);
            leaf.CloseFigure();
            g.FillPath(fill, leaf);
        }
        g.Restore(state);
    }

    static void LaurelBrooch(Graphics g)
    {
        using var tails = new GraphicsPath();
        tails.AddPolygon([P(-3.8f, -42.4f), P(-9, -31.2f), P(-4.2f, -32.9f), P(-2, -30.6f), P(.5f, -40)]);
        tails.AddPolygon([P(3.6f, -42.4f), P(8.7f, -31.9f), P(4.4f, -33.6f), P(2.6f, -30.9f), P(-.4f, -40)]);
        Shaded(g, tails, TeaWine, TeaWineDark, 22, .78f);
        using var gold = new SolidBrush(TeaGold);
        using var cabochon = new LinearGradientBrush(new RectangleF(-4, -49, 8, 10), TeaWineLight, TeaWineDark, 82f);
        using var outline = Detail(TeaWineDark, .95f);
        g.FillEllipse(gold, -5.8f, -50.5f, 11.6f, 12.8f);
        g.DrawEllipse(outline, -5.8f, -50.5f, 11.6f, 12.8f);
        g.FillEllipse(cabochon, -4.1f, -48.8f, 8.2f, 9.4f);
        LaurelSprig(g, 0, -44.55f, .31f, 0, TeaGold);
    }

    static void LaurelSleeve(Graphics g, Vector2 shoulder, Vector2 elbow, Vector2 wrist, Vector2 shoulderLine,
        bool right, float reach, float fist)
    {
        var inward = Vector2.Normalize(shoulderLine - shoulder);
        var arm = Vector2.Normalize(elbow - shoulder);
        var fore = Vector2.Normalize(wrist - elbow);
        var root = shoulder + inward * 2.0f;
        var cuff = wrist - fore * 1.75f;
        using var upper = new GraphicsPath();
        using var middle = new GraphicsPath();
        using var lower = new GraphicsPath();
        using var upperOutline = new GraphicsPath();
        using var lowerOutline = new GraphicsPath();
        using var middleOutline = new GraphicsPath();
        Tapered(upper, root, elbow + fore * 1.8f, 8.35f, 6.07f, 1.4f, .86f, .75f);
        Tapered(lower, elbow - arm * 1.45f, cuff, 5.92f, 3.48f, .84f, .75f, .62f);
        Tapered(upperOutline, root, elbow + fore * 1.8f, 9.1f, 6.82f, 1.4f, .86f, .75f);
        Tapered(lowerOutline, elbow - arm * 1.45f, cuff, 6.66f, 4.22f, .84f, .75f, .62f);
        middle.AddEllipse(elbow.X - 5.85f, elbow.Y - 5.85f, 11.7f, 11.7f);
        middleOutline.AddEllipse(elbow.X - 6.62f, elbow.Y - 6.62f, 13.24f, 13.24f);

        using var hand = BuildHandPath(reach, fist);
        using var handOutline = BuildHandPath(reach, fist, .65f);
        using var pose = new Matrix();
        pose.Translate(wrist.X, wrist.Y);
        pose.Rotate(DownRotation(fore));
        if (right) pose.Scale(-1, 1);
        hand.Transform(pose);
        handOutline.Transform(pose);

        var bounds = RectangleF.Union(upper.GetBounds(), lower.GetBounds());
        using var cream = new LinearGradientBrush(bounds, TeaCream, TeaSand, 39);
        using var skinTone = new LinearGradientBrush(hand.GetBounds(), Skin, SkinDark, 27);
        using var outside = new SolidBrush(Color.FromArgb(101, 67, 57));

        // Ink the joined shape before any fills. No stroke is drawn across the elbow or wrist.
        // The inner shoulder cap is behind the blouse: keeping its line would draw a doll socket.
        var seam = g.Save();
        var hidden = root + inward * 6f;
        using (var underBodice = new GraphicsPath())
        {
            underBodice.AddEllipse(hidden.X - 7.0f, hidden.Y - 7.8f, 14.0f, 15.6f);
            g.SetClip(underBodice, CombineMode.Exclude);
            g.FillPath(outside, upperOutline);
        }
        g.Restore(seam);
        g.FillPath(outside, middleOutline);
        g.FillPath(outside, lowerOutline);
        g.FillPath(outside, handOutline);
        g.FillPath(cream, upper);
        g.FillPath(cream, middle);
        g.FillPath(cream, lower);
        g.FillPath(skinTone, hand);

        using var sleeveClip = new Region(upper);
        sleeveClip.Union(middle);
        sleeveClip.Union(lower);
        var clip = g.Save();
        g.SetClip(sleeveClip, CombineMode.Intersect);
        var state = g.Save();
        g.TranslateTransform(root.X, root.Y);
        g.RotateTransform(DownRotation(elbow - root));
        using var dart = Detail(Color.FromArgb(195, TeaLinen), 1.45f);
        using var crease = Detail(Color.FromArgb(113, TeaAmberDark), .82f);
        g.DrawBezier(dart, -3.8f, -.5f, -7.1f, 6, -7.7f, 15, -5.25f, 19.1f);
        g.DrawBezier(crease, 4.3f, 3.5f, 7.45f, 8.0f, 7.4f, 13.9f, 5.1f, 18.0f);
        g.Restore(state);
        state = g.Save();
        g.TranslateTransform(wrist.X, wrist.Y);
        g.RotateTransform(DownRotation(fore));
        g.DrawBezier(crease, 1.6f, -12.1f, 2.9f, -9.4f, 2.9f, -7.15f, 2.6f, -5.2f);
        g.Restore(state);
        g.Restore(clip);

        state = g.Save();
        g.TranslateTransform(wrist.X, wrist.Y);
        g.RotateTransform(DownRotation(fore));
        LaurelCuff(g);
        if (right) g.ScaleTransform(-1, 1);
        DrawHandDetails(g, reach, fist);
        g.Restore(state);
    }

    static void LaurelCuff(Graphics g)
    {
        using var cuff = new GraphicsPath();
        Curve(cuff, -4.0f, -5.9f, -2.9f, -5.4f, 2.6f, -4.4f, 3.74f, -5.7f);
        Curve(cuff, 3.74f, -5.7f, 3.88f, -4.1f, 3.47f, -2.2f, 3.24f, -1.15f);
        Curve(cuff, 3.24f, -1.15f, 1.9f, -.06f, -1.9f, -.01f, -3.15f, -1.2f);
        Curve(cuff, -3.15f, -1.2f, -3.62f, -2.74f, -3.73f, -4.1f, -4.0f, -5.9f);
        cuff.CloseFigure();
        using var ribbon = new LinearGradientBrush(cuff.GetBounds(), TeaWineLight, TeaWineDark, 48);
        g.FillPath(ribbon, cuff);
        using var rim = Detail(TeaGold, .8f);
        g.DrawBezier(rim, -3.03f, -2.6f, -1.6f, -1.75f, 1.99f, -1.65f, 2.97f, -2.65f);
    }

    static void LaurelLeg(Graphics g, Vector2 hip, Vector2 knee, Vector2 ankle, Vector2 shinUnit,
        Texture boot, Vector2 original, float footAngle, bool right, Outfit outfit)
    {
        bool bare = outfit.Shoes == Garment.Removed;
        var end = bare ? ankle : ankle + shinUnit * (outfit.Shoes == Garment.Rose ? 4.65f : 9.45f);
        var shin = new GraphicsPath[2] { new(), new() };
        var thigh = new GraphicsPath[2] { new(), new() };
        using var footOutside = bare ? BuildFootPath(.81f) : null;
        using var footInside = bare ? BuildFootPath(0) : null;
        using var placement = new Matrix();
        placement.Translate(ankle.X, ankle.Y);
        placement.Rotate(footAngle);
        if (!right) placement.Scale(-1, 1);
        footOutside?.Transform(placement);
        footInside?.Transform(placement);
        try
        {
            // One gradation for the whole leg, with the inner knee painted over both
            // volume caps. Smoothing stops the corner at a bent knee from becoming a hinge.
            for (int i = 0; i < 2; i++)
            {
                float e = i == 0 ? .77f : 0;
                Tapered(thigh[i], hip, knee + shinUnit * 1.9f, 9.2f + e, 6.47f + e, .63f, .66f, .86f);
                Tapered(shin[i], knee - shinUnit * 1.8f, end, 6.54f + e, 4.54f + e, .96f, .83f, .54f);
            }
            var b = RectangleF.Union(thigh[1].GetBounds(), shin[1].GetBounds());
            if (footInside is not null) b = RectangleF.Union(b, footInside.GetBounds());
            bool tights = outfit.Legwear == Garment.Rose;
            using var fill = new LinearGradientBrush(b, tights ? Tights : Skin,
                tights ? TightsDark : Color.FromArgb(236, 177, 157), 14f);
            using var line = new SolidBrush(tights ? Ink : Color.FromArgb(118, 71, 68));
            const float kneeOuter = 7.35f, kneeInner = 6.61f;
            g.FillPath(line, thigh[0]);
            g.FillPath(line, shin[0]);
            g.FillEllipse(line, knee.X - kneeOuter, knee.Y - kneeOuter, kneeOuter * 2, kneeOuter * 2);
            if (footOutside is not null) g.FillPath(line, footOutside);
            g.FillPath(fill, thigh[1]);
            g.FillPath(fill, shin[1]);
            g.FillEllipse(fill, knee.X - kneeInner, knee.Y - kneeInner, kneeInner * 2, kneeInner * 2);
            if (footInside is not null) g.FillPath(fill, footInside);

            if (outfit.Legwear is Garment.Laurel or Garment.Mist)
            {
                using var clip = new Region(thigh[1]);
                clip.Union(shin[1]);
                if (footInside is not null) clip.Union(footInside);
                var sockEnd = bare ? ankle + shinUnit * 4.6f : end;
                KneeSock(g, knee, ankle, sockEnd, footAngle, right, clip, laurel: outfit.Legwear == Garment.Laurel, extendFoot: bare);
            }
            if (outfit.Shoes == Garment.Rose) DrawTexture(g, boot, ankle, original, footAngle);
            else if (!bare) Footwear(g, ankle, footAngle, right, outfit.Shoes, outfit.Legwear);
        }
        finally
        {
            foreach (var p in thigh) p.Dispose();
            foreach (var p in shin) p.Dispose();
        }
    }

    static void LaurelShoes(Graphics g, Vector2 ankle, float angle, bool right)
    {
        var state = g.Save();
        g.TranslateTransform(ankle.X, ankle.Y);
        g.RotateTransform(angle);
        if (!right) g.ScaleTransform(-1, 1);
        using var shoe = new GraphicsPath();
        Curve(shoe, -4.35f, 6.1f, -6.1f, 12.5f, -6.1f, 19.1f, -5.1f, 23.8f);
        Curve(shoe, -5.1f, 23.8f, -4.3f, 27.4f, -1.1f, 28.5f, 3.25f, 28.25f);
        Curve(shoe, 3.25f, 28.25f, 8.7f, 28.6f, 13.1f, 26.4f, 13, 22.15f);
        Curve(shoe, 13, 22.15f, 12.3f, 17.1f, 8.3f, 15.4f, 5.45f, 13.3f);
        Curve(shoe, 5.45f, 13.3f, 2, 15.9f, -1.2f, 14.6f, -4.35f, 6.1f);
        shoe.CloseFigure();
        Shaded(g, shoe, TeaAmber, TeaAmberDark, 54, 1.25f);
        using var sole = Detail(TeaWineDark, 1.25f);
        using var glaze = Detail(TeaGold, 1.03f);
        g.DrawBezier(sole, -4.5f, 23.4f, -.8f, 26.7f, 7.8f, 26.8f, 11.6f, 23.5f);
        g.DrawBezier(glaze, 3.3f, 19.7f, 6.4f, 18.4f, 9.4f, 19.1f, 10.7f, 21.1f);
        using var strap = Detail(TeaWineDark, 3.5f);
        g.DrawBezier(strap, -4.2f, 10.6f, -.85f, 12.3f, 2.2f, 12.9f, 5.6f, 13.7f);
        using var buckle = new SolidBrush(TeaGold);
        g.FillEllipse(buckle, .9f, 10.65f, 4.9f, 4.2f);
        using var inset = new SolidBrush(TeaAmberDark);
        g.FillEllipse(inset, 2.05f, 11.8f, 2.6f, 1.9f);
        g.Restore(state);
    }
}
