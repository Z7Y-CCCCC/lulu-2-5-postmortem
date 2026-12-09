using System.Drawing.Drawing2D;
using System.Numerics;

namespace LuluPet;

internal sealed partial class PetRig
{
    // Build one silhouette per limb. Rounded overlapping volumes are drawn in two passes
    // (ink silhouettes first, interior fills second), so neither winding cancellation
    // under mirroring nor joint outlines across elbows/wrists/ankles can ever appear.
    private static void Limb(Graphics g, Vector2 root, Vector2 joint, Vector2 tip, float upper, float middle, float lower, Color light, Color dark, Bitmap? fabric = null)
    {
        using var outerUpper = new GraphicsPath();
        using var outerLower = new GraphicsPath();
        using var innerUpper = new GraphicsPath();
        using var innerLower = new GraphicsPath();
        Tapered(outerUpper, root, joint, upper + .84f, middle + .84f, .7f);
        Tapered(outerLower, joint, tip, middle + .84f, lower + .84f, .36f);
        Tapered(innerUpper, root, joint, upper, middle, .7f);
        Tapered(innerLower, joint, tip, middle, lower, .36f);
        var bounds = RectangleF.Union(innerUpper.GetBounds(), innerLower.GetBounds());
        using var outline = new SolidBrush(Ink);
        using var tone = new LinearGradientBrush(bounds, light, dark, 21);
        g.FillPath(outline, outerUpper);
        g.FillPath(outline, outerLower);
        g.FillPath(tone, innerUpper);
        g.FillPath(tone, innerLower);
        if (fabric is not null)
        {
            using var clip = new Region(innerUpper);
            clip.Union(innerLower);
            var saved = g.Save(); g.SetClip(clip, CombineMode.Intersect);
            PaintMaterial(g, fabric, root, joint, upper + 1, 0, 35);
            PaintMaterial(g, fabric, joint, tip, middle + 1, 32, 32);
            g.Restore(saved);
        }
    }

    // Authentic bishop / lantern sleeve for Lulu's rose blouse:
    // fitted at the shoulder under the lace collar, gently bloused toward the cuff,
    // and tucked cleanly inside the dusty-rose cuff without overhanging past the wrist.
    private static void BishopSleeve(Graphics g, Vector2 shoulder, Vector2 elbow, Vector2 wrist, Bitmap? fabric = null)
    {
        var foreDir = wrist - elbow;
        float foreLen = foreDir.Length();
        var cuffAnchor = foreLen > 3f ? wrist - (foreDir / foreLen) * 2.2f : wrist;

        using var outerUpper = new GraphicsPath();
        using var outerFore = new GraphicsPath();
        using var innerUpper = new GraphicsPath();
        using var innerFore = new GraphicsPath();
        Tapered(outerUpper, shoulder, elbow, 6.2f + .84f, 7.35f + .84f, .78f, .55f, .78f);
        TaperedPuff(outerFore, elbow, cuffAnchor, 7.35f + .84f, 4.8f + .84f, 2.05f);
        Tapered(innerUpper, shoulder, elbow, 6.2f, 7.35f, .78f, .55f, .78f);
        TaperedPuff(innerFore, elbow, cuffAnchor, 7.35f, 4.8f, 2.05f);

        var bounds = RectangleF.Union(innerUpper.GetBounds(), innerFore.GetBounds());
        using var outline = new SolidBrush(Ink);
        using var tone = new LinearGradientBrush(bounds, Pink, DarkRose, 21);
        g.FillPath(outline, outerUpper);
        g.FillPath(outline, outerFore);
        g.FillPath(tone, innerUpper);
        g.FillPath(tone, innerFore);
        if (fabric is not null)
        {
            using var clip = new Region(innerUpper);
            clip.Union(innerFore);
            var saved = g.Save(); g.SetClip(clip, CombineMode.Intersect);
            PaintMaterial(g, fabric, shoulder, elbow, 7.8f, 0, 35);
            PaintMaterial(g, fabric, elbow, cuffAnchor, 9.6f, 32, 32);
            g.Restore(saved);
        }
        if (foreLen > 8f)
        {
            var st = g.Save();
            g.TranslateTransform(cuffAnchor.X, cuffAnchor.Y);
            g.RotateTransform(DownRotation(foreDir));
            using var fold = Detail(Color.FromArgb(145, 86, 39, 51), .82f);
            g.DrawBezier(fold, -2.1f, -8.5f, -2.4f, -4.6f, -1.8f, -2.0f, -1.5f, -.6f);
            g.DrawBezier(fold, 1.8f, -7.8f, 2.1f, -4.3f, 1.6f, -2.0f, 1.3f, -.6f);
            g.Restore(st);
        }
    }

    // Two-pass continuous bare arm + hand (ink first, skin fill second) so mirroring
    // can never punch a winding hole at the wrist and no joint line crosses elbow or wrist.
    private static void ContinuousArm(Graphics g, Vector2 shoulder, Vector2 elbow, Vector2 wrist, float upper, float middle, float lower, float reach, bool right, float fist = 0)
    {
        float handAngle = DownRotation(wrist - elbow);
        using var outerUpper = new GraphicsPath();
        using var outerFore = new GraphicsPath();
        using var innerUpper = new GraphicsPath();
        using var innerFore = new GraphicsPath();
        Tapered(outerUpper, shoulder, elbow, upper + .84f, middle + .84f, .52f, .62f, .75f);
        Tapered(outerFore, elbow, wrist, middle + .84f, lower + .84f, .24f, .75f, .45f);
        Tapered(innerUpper, shoulder, elbow, upper, middle, .52f, .62f, .75f);
        Tapered(innerFore, elbow, wrist, middle, lower, .24f, .75f, .45f);

        using var xf = new Matrix();
        xf.Translate(wrist.X, wrist.Y);
        xf.Rotate(handAngle);
        if (right) xf.Scale(-1, 1);

        using var outerHand = BuildHandPath(reach, fist, .74f);
        using var innerHand = BuildHandPath(reach, fist, 0);
        outerHand.Transform(xf);
        innerHand.Transform(xf);

        var bounds = RectangleF.Union(RectangleF.Union(innerUpper.GetBounds(), innerFore.GetBounds()), innerHand.GetBounds());
        using var outline = new SolidBrush(Ink);
        using var tone = new LinearGradientBrush(bounds, Skin, SkinDark, 22);
        g.FillPath(outline, outerUpper);
        g.FillPath(outline, outerFore);
        g.FillPath(outline, outerHand);
        g.FillPath(tone, innerUpper);
        g.FillPath(tone, innerFore);
        g.FillPath(tone, innerHand);

        var st = g.Save();
        g.TranslateTransform(wrist.X, wrist.Y);
        g.RotateTransform(handAngle);
        if (right) g.ScaleTransform(-1, 1);
        DrawHandDetails(g, reach, fist);
        g.Restore(st);
    }

    private static void PaintMaterial(Graphics g, Bitmap fabric, Vector2 a, Vector2 b, float width, int row, int rows)
    {
        var saved = g.Save();
        g.TranslateTransform(a.X, a.Y);
        g.RotateTransform(DownRotation(b - a));
        PointF[] area = [new(-width, -2), new(width, -2), new(-width, Vector2.Distance(a, b) + 2)];
        g.DrawImage(fabric, area, new RectangleF(0, row, fabric.Width, rows), GraphicsUnit.Pixel);
        g.Restore(saved);
    }

    private static void Tube(Graphics g, Vector2 root, Vector2 tip, float upper, float lower, Color light, Color dark)
    {
        using var outer = new GraphicsPath();
        using var inner = new GraphicsPath();
        Tapered(outer, root, tip, upper + .78f, lower + .78f, .4f);
        Tapered(inner, root, tip, upper, lower, .4f);
        using var outline = new SolidBrush(Ink);
        using var tone = new LinearGradientBrush(inner.GetBounds(), light, dark, 22);
        g.FillPath(outline, outer);
        g.FillPath(tone, inner);
    }

    private static void Tapered(GraphicsPath shape, Vector2 start, Vector2 end, float root, float tip, float fullness, float rootCap = .78f, float tipCap = .78f)
    {
        float len = Vector2.Distance(start, end);
        if (len < .05f) return;
        var u = (end - start) / len;
        var n = new Vector2(u.Y, -u.X);
        PointF Dot(float x, float y)
        {
            var v = start + n * x + u * y;
            return P(v.X, v.Y);
        }
        shape.StartFigure();
        shape.AddBezier(Dot(-root, 0), Dot(-root - fullness, len * .32f), Dot(-tip - fullness, len * .76f), Dot(-tip, len));
        shape.AddBezier(Dot(-tip, len), Dot(-tip, len + tip * tipCap), Dot(tip, len + tip * tipCap), Dot(tip, len));
        shape.AddBezier(Dot(tip, len), Dot(tip + fullness, len * .76f), Dot(root + fullness, len * .32f), Dot(root, 0));
        shape.AddBezier(Dot(root, 0), Dot(root, -root * rootCap), Dot(-root, -root * rootCap), Dot(-root, 0));
        shape.CloseFigure();
    }

    private static void TaperedPuff(GraphicsPath shape, Vector2 start, Vector2 end, float root, float tip, float puff)
    {
        float len = Vector2.Distance(start, end);
        if (len < .05f) return;
        var u = (end - start) / len;
        var n = new Vector2(u.Y, -u.X);
        PointF Dot(float x, float y)
        {
            var v = start + n * x + u * y;
            return P(v.X, v.Y);
        }
        float bulge = MathF.Max(root, tip) + puff;
        shape.StartFigure();
        shape.AddBezier(Dot(-root, 0), Dot(-bulge, len * .34f), Dot(-bulge - .4f, len * .74f), Dot(-tip, len));
        shape.AddBezier(Dot(-tip, len), Dot(-tip, len + tip * .35f), Dot(tip, len + tip * .35f), Dot(tip, len));
        shape.AddBezier(Dot(tip, len), Dot(bulge + .4f, len * .74f), Dot(bulge, len * .34f), Dot(root, 0));
        shape.AddBezier(Dot(root, 0), Dot(root, -root * .72f), Dot(-root, -root * .72f), Dot(-root, 0));
        shape.CloseFigure();
    }

    private static void RoseCuff(Graphics g)
    {
        using var cuff = new GraphicsPath();
        Curve(cuff, -5.5f, -4.3f, -2.5f, -2.9f, 2.5f, -2.9f, 5.5f, -4.3f);
        Curve(cuff, 5.5f, -4.3f, 5.7f, -2.6f, 5.45f, -.6f, 4.65f, 1.15f);
        Curve(cuff, 4.65f, 1.15f, 2.3f, 2.35f, -2.3f, 2.35f, -4.65f, 1.15f);
        Curve(cuff, -4.65f, 1.15f, -5.45f, -.6f, -5.7f, -2.6f, -5.5f, -4.3f);
        cuff.CloseFigure();
        Shaded(g, cuff, Color.FromArgb(208, 118, 126), Color.FromArgb(148, 72, 83), 18, 1.2f);
        using var button = new SolidBrush(Color.FromArgb(116, 52, 66));
        g.FillEllipse(button, -1.0f, -1.75f, 2.0f, 2.0f);
    }

    private static float OpenAmount(float reach)
    {
        float open = Math.Clamp((reach - 36f) / 50f, 0f, 1f);
        return open * open * (3f - 2f * open);
    }

    private static GraphicsPath BuildHandPath(float reach, float fist, float expand = 0)
    {
        float open = OpenAmount(reach) * (1f - fist);
        float relaxed = (1f - open) * (1f - fist);
        float Mix(float rest, float spread, float curled) => rest * relaxed + spread * open + curled * fist;

        var hand = new GraphicsPath();
        float wWrist = 3.0f + expand;
        float thumbOutX = Mix(-3.8f, -6.9f, -4.3f) - expand * .85f;
        float thumbOutY = Mix(5.4f, 4.9f, 4.6f);
        float thumbTipX = Mix(-3.4f, -6.4f, -3.6f) - expand * .8f;
        float thumbTipY = Mix(7.1f, 2.9f, 6.2f);
        float webX = Mix(-2.65f, -3.55f, -2.75f) - expand * .4f;
        float webY = Mix(7.4f, 6.7f, 6.5f);

        Curve(hand, -wWrist, -2.2f - expand, -3.5f - expand, .4f, -3.8f - expand, 2.6f, thumbOutX, thumbOutY);
        Curve(hand, thumbOutX, thumbOutY, thumbOutX - .45f, thumbOutY - Mix(0f, 1.35f, -.3f), thumbTipX - .55f, thumbTipY + .35f, thumbTipX, thumbTipY);
        Curve(hand, thumbTipX, thumbTipY, thumbTipX + Mix(.55f, 1.25f, .65f), thumbTipY + Mix(.6f, .7f, .5f), webX - .25f, webY - .35f, webX, webY);

        // Index finger (generous smooth width so warm skin reads clearly even at 240px desktop size)
        float iTipX = Mix(-2.0f, -3.5f, -1.9f) - expand * .45f;
        float iTipY = Mix(11.0f, 13.8f, 8.7f) + expand * .7f;
        float iWebX = Mix(-.75f, -1.2f, -.7f);
        float iWebY = Mix(11.3f, 9.6f, 8.9f) + expand * .35f;
        Curve(hand, webX, webY, webX - .25f, webY + 2.1f, iTipX - .6f, iTipY - .8f, iTipX, iTipY);
        Curve(hand, iTipX, iTipY, iTipX + .8f, iTipY + .75f, iWebX - .35f, iWebY + .55f, iWebX, iWebY);

        // Middle finger
        float mTipX = Mix(-.05f, -.45f, -.05f);
        float mTipY = Mix(11.9f, 15.6f, 9.1f) + expand * .8f;
        float mWebX = Mix(.95f, 1.15f, .85f);
        float mWebY = Mix(11.4f, 9.8f, 8.85f) + expand * .35f;
        Curve(hand, iWebX, iWebY, iWebX + .1f, iWebY + 2.3f, mTipX - .75f, mTipY - .35f, mTipX, mTipY);
        Curve(hand, mTipX, mTipY, mTipX + .85f, mTipY + .4f, mWebX - .25f, mWebY + .6f, mWebX, mWebY);

        // Ring finger
        float rTipX = Mix(1.8f, 2.55f, 1.6f) + expand * .3f;
        float rTipY = Mix(11.1f, 14.5f, 8.65f) + expand * .7f;
        float rWebX = Mix(2.65f, 3.2f, 2.35f) + expand * .35f;
        float rWebY = Mix(10.1f, 9.4f, 8.15f) + expand * .35f;
        Curve(hand, mWebX, mWebY, mWebX + .3f, mWebY + 1.8f, rTipX - .65f, rTipY - .25f, rTipX, rTipY);
        Curve(hand, rTipX, rTipY, rTipX + .75f, rTipY + .35f, rWebX - .2f, rWebY + .45f, rWebX, rWebY);

        // Pinky & outer palm
        float pTipX = Mix(3.35f, 4.7f, 3.15f) + expand * .65f;
        float pTipY = Mix(9.5f, 12.1f, 7.75f) + expand * .45f;
        float outerPalmX = Mix(3.6f, 4.75f, 3.7f) + expand * .85f;
        float outerPalmY = Mix(4.8f, 5.7f, 4.6f);
        Curve(hand, rWebX, rWebY, rWebX + .4f, rWebY + 1.25f, pTipX - .5f, pTipY - .25f, pTipX, pTipY);
        Curve(hand, pTipX, pTipY, pTipX + .7f, pTipY - .7f, outerPalmX + .25f, outerPalmY + 2.0f, outerPalmX, outerPalmY);
        Curve(hand, outerPalmX, outerPalmY, outerPalmX - .1f, 1.9f, wWrist + .2f, .2f, wWrist, -2.2f - expand);
        Curve(hand, wWrist, -2.2f - expand, 1.8f, -3.2f - expand, -1.8f, -3.2f - expand, -wWrist, -2.2f - expand);
        hand.CloseFigure();
        return hand;
    }

    private static void DrawHandDetails(Graphics g, float reach, float fist)
    {
        float open = OpenAmount(reach) * (1f - fist);
        using var crease = Detail(Color.FromArgb(128, 152, 96, 88), .62f);
        g.DrawBezier(crease, -2.1f, 5.4f, -1.2f, 6.25f, -.25f, 6.75f, .95f, 6.95f);
        if (fist > .25f)
        {
            using var curl = Detail(Color.FromArgb((int)(145 * fist), 140, 88, 80), .68f);
            g.DrawBezier(curl, -2.4f, 5.2f, -1.4f, 6.3f, -.3f, 6.1f, .4f, 5.1f);
        }
        else if (open < .25f)
        {
            using var sep = Detail(Color.FromArgb(105, 156, 98, 92), .55f);
            g.DrawLine(sep, -.8f, 8.8f, -.8f, 10.6f);
            g.DrawLine(sep, .95f, 8.8f, .95f, 10.7f);
        }
    }

    private static void Palm(Graphics g, float reach, bool right, float fist = 0)
    {
        var state = g.Save();
        if (right) g.ScaleTransform(-1, 1);
        using var hand = BuildHandPath(reach, fist, 0);
        using var fill = new LinearGradientBrush(hand.GetBounds(), Skin, SkinDark, 29);
        g.FillPath(fill, hand);
        using var pen = new Pen(Color.FromArgb(255, 86, 56, 62), .72f) { LineJoin = LineJoin.Round };
        g.DrawPath(pen, hand);
        DrawHandDetails(g, reach, fist);
        g.Restore(state);
    }
}
