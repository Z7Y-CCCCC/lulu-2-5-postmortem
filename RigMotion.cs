using System.Numerics;

namespace LuluPet;

internal readonly record struct RigPose(
    float HipX = 0, float Dip = 0, float Lean = 0, float Tilt = 0, float Look = 0,
    float LeftArm = -6, float RightArm = 6, float LeftBend = 40, float RightBend = -40,
    float StepL = -1, float StepR = -1, float LiftL = 0, float LiftR = 0,
    float Hair = 0, float Skirt = 0, float Blink = 0, float Blush = 0,
    float KneeL = -1, float KneeR = -1, float FootL = 0, float FootR = 0,
    float TorsoFold = 0, float WristL = 0, float WristR = 0)
{
    public static RigPose Neutral => new(HipX: 2, LeftArm: -6, RightArm: 6, LeftBend: 40, RightBend: -40, StepL: -1, StepR: -1, KneeL: -1, KneeR: -1);
    public static RigPose Blend(RigPose a, RigPose b, float t, float eye) => new(
        L(a.HipX, b.HipX, t), L(a.Dip, b.Dip, t), L(a.Lean, b.Lean, t), L(a.Tilt, b.Tilt, t), L(a.Look, b.Look, t),
        L(a.LeftArm, b.LeftArm, t), L(a.RightArm, b.RightArm, t), L(a.LeftBend, b.LeftBend, t), L(a.RightBend, b.RightBend, t),
        L(a.StepL, b.StepL, t), L(a.StepR, b.StepR, t), L(a.LiftL, b.LiftL, t), L(a.LiftR, b.LiftR, t),
        L(a.Hair, b.Hair, t), L(a.Skirt, b.Skirt, t), L(a.Blink, b.Blink, eye), L(a.Blush, b.Blush, t),
        L(a.KneeL, b.KneeL, t), L(a.KneeR, b.KneeR, t), L(a.FootL, b.FootL, t), L(a.FootR, b.FootR, t),
        L(a.TorsoFold, b.TorsoFold, t), L(a.WristL, b.WristL, t), L(a.WristR, b.WristR, t));
    private static float L(float a, float b, float t) => a + (b - a) * t;
}

internal static class RigMotion
{
    static float Sin(double a) => (float)Math.Sin(a);
    static float Smooth(double a) { a = Math.Clamp(a, 0, 1); return (float)(a * a * (3 - 2 * a)); }
    static float Bell(double t, double start, double end) => t <= start || t >= end ? 0 : Sin(Math.PI * (t - start) / (end - start));
    static float Gesture(double t, double start, double reach, double release, double end) =>
        Smooth((t - start) / (reach - start)) * (1 - Smooth((t - release) / (end - release)));

    public static RigPose Aim(ActionState action, double time, double age, double gazeX, double gazeY, double gait, int dir, double speed, double tugX, bool calm)
    {
        var g = (float)gazeX;
        var breath = Sin(age * 2.45) * 1.25f;
        var blink = (age + 1.13) % 4.35;
        var p = RigPose.Neutral with
        {
            HipX = 2 + g * 1.8f,
            Dip = breath,
            Tilt = 3.4f * g + (float)gazeY * 2.0f,
            Look = g,
            Hair = Sin(age * 2.1 - .85) * 1.2f,
            Blink = Bell(blink, 4.13, 4.32)
        };
        float s = Sin(gait), c = (float)Math.Cos(gait);
        float stride = .30f + .70f * Smooth(speed / 152);
        float a = 0;
        float tx = (float)Math.Clamp(tugX, -1, 1);
        float backArm = (-34f + s * 22f) * stride, backBend = (28f - s * 10f) * stride;
        float frontArm = (26f - s * 22f) * stride, frontBend = (64f + s * 14f) * stride;
        float nod = action == ActionState.Nod
            ? Gesture(time, .09, .26, .32, .50) + .67f * Gesture(time, .52, .67, .73, .99) : 0;
        float wave = action == ActionState.Wave ? Gesture(time, -.03, .21, .77, 1.18) : 0;
        float waveFore = action == ActionState.Wave ? Gesture(time, .015, .34, .77, 1.12) : 0;
        float wristBeat = action == ActionState.Wave ? Gesture(time, .28, .44, .76, .99) * Sin((time-.40)*17) : 0;
        float stretch = action == ActionState.Stretch ? Gesture(time, .12, .77, 1.21, 1.99) : 0;
        float stretchRight = action == ActionState.Stretch ? Gesture(time, .23, .89, 1.31, 2.04) : 0;
        float bow = action == ActionState.Bow ? Gesture(time, .09, .50, .75, 1.30) : 0;
        p = action switch
        {
            ActionState.Run => p with
            {
                HipX = dir * 3f,
                Dip = (5.0f - 3.2f * Math.Abs(c)) * stride,
                Lean = dir * 13f * stride,
                Tilt = -dir * 4 + s * 2.2f,
                Look = dir,
                LeftArm = dir > 0 ? backArm : -frontArm,
                RightArm = dir > 0 ? frontArm : -backArm,
                LeftBend = dir > 0 ? backBend : -frontBend,
                RightBend = dir > 0 ? frontBend : -backBend,
                StepL = (-4 + dir * s * 26) * stride,
                StepR = (4 - dir * s * 26) * stride,
                LiftL = (Math.Max(0, -c) * 24 + Math.Max(0, -dir * s) * 10) * stride,
                LiftR = (Math.Max(0, c) * 24 + Math.Max(0, dir * s) * 10) * stride,
                KneeL = -dir,
                KneeR = -dir,
                FootL = (-dir * s * 16f) * stride,
                FootR = (dir * s * 16f) * stride,
                Hair = (dir * 13 + Sin(gait - .8) * 5) * stride,
                Skirt = (dir * 5 + s * 7) * stride
            },
            ActionState.Brake => p with
            {
                HipX = -dir * 4f * Bell(time, 0, .42),
                Dip = 11 * Bell(time, 0, .43),
                Lean = -dir * 12 * Bell(time, 0, .44),
                Tilt = dir * 6 * Bell(time, 0, .44),
                LeftArm = -42 * Bell(time, 0, .42),
                RightArm = 42 * Bell(time, 0, .42),
                LeftBend = 18,
                RightBend = -18,
                StepL = dir > 0 ? -12 * Bell(time, 0, .44) : -14 * Bell(time, 0, .44),
                StepR = dir > 0 ? 14 * Bell(time, 0, .44) : 12 * Bell(time, 0, .44),
                KneeL = -dir,
                KneeR = -dir,
                FootL = -dir * 8 * Bell(time, 0, .44),
                FootR = dir * 10 * Bell(time, 0, .44),
                Hair = -dir * 16 * Bell(time, 0, .5),
                Skirt = -dir * 9 * Bell(time, 0, .43)
            },
            ActionState.Jump when time < .18 => p with
            {
                Dip = 18 * Smooth(time / .15),
                Lean = 8 * Smooth(time / .15),
                Tilt = -5,
                LeftArm = -15,
                RightArm = 15,
                LeftBend = 86 * Smooth(time / .15) + 40 * (1 - Smooth(time / .15)),
                RightBend = -86 * Smooth(time / .15) - 40 * (1 - Smooth(time / .15)),
                StepL = -2,
                StepR = -2,
                KneeL = -1,
                KneeR = -1,
                FootL = -8 * Smooth(time / .15),
                FootR = -8 * Smooth(time / .15),
                Skirt = -5
            },
            ActionState.Jump => p with
            {
                Dip = -2 + 6 * Bell(time, .23, .58),
                Lean = dir * 4,
                Tilt = -6,
                LeftArm = -144 * Bell(time, .155, .64),
                RightArm = 146 * Bell(time, .155, .64),
                LeftBend = 8,
                RightBend = -8,
                StepL = -17 * Bell(time, .155, .64),
                StepR = -7 * Bell(time, .155, .64),
                LiftL = 32 * Bell(time, .19, .62),
                LiftR = 36 * Bell(time, .19, .62),
                KneeL = -1,
                KneeR = -1,
                FootL = 16 * Bell(time, .19, .62),
                FootR = 18 * Bell(time, .19, .62),
                Hair = 18 * Bell(time, .20, .69),
                Skirt = 9 * Bell(time, .18, .67)
            },
            ActionState.Drag or ActionState.Drop => p with
            {
                HipX = tx * 9,
                Dip = 5,
                Lean = (float)tugX * 15,
                Tilt = (float)tugX * -12,
                LeftArm = -40 + Sin(time * 6) * 10,
                RightArm = 42 + Sin(time * 6) * 10,
                LeftBend = 18,
                RightBend = -18,
                StepL = -8 + Sin(time * 7) * 9,
                StepR = 4 + Sin(time * 7 + .4) * 9,
                LiftL = 14 + Sin(time * 7 + 1) * 9,
                LiftR = 16 - Sin(time * 7 + 1) * 9,
                KneeL = -1,
                KneeR = -1,
                FootL = 10 + Sin(time * 7) * 8,
                FootR = 10 - Sin(time * 7) * 8,
                Hair = (float)tugX * 15 + Sin(time * 5) * 3,
                Skirt = (float)tugX * -9
            },
            ActionState.Land => p with
            {
                Dip = 18 * Bell(time, -.06, .34),
                Lean = 7 * Bell(time, -.06, .32),
                LeftArm = -34 * Bell(time, -.03, .3),
                RightArm = 34 * Bell(time, -.03, .3),
                LeftBend = 20,
                RightBend = -20,
                KneeL = -1,
                KneeR = -1,
                FootL = -8 * Bell(time, -.06, .34),
                FootR = -8 * Bell(time, -.06, .34),
                Tilt = 8 * Bell(time, -.03, .32),
                Hair = -12 * Bell(time, -.03, .35),
                Skirt = 8 * Bell(time, -.03, .3)
            },
            ActionState.Wave => p with
            {
                Tilt = p.Tilt - 6.5f * waveFore,
                Lean = -1.8f * wave,
                LeftArm = -6 - 3 * wave,
                LeftBend = 40 - 6 * waveFore,
                RightArm = 6 + 79 * wave + 2.5f * wristBeat,
                RightBend = -40 + 123 * waveFore + 8 * wristBeat,
                WristR = 16 * wristBeat - 4 * waveFore,
                Hair = p.Hair - 3.2f * waveFore
            },
            ActionState.Pet => p with
            {
                Dip = 4 + 2 * Sin(time * 7),
                Tilt = -10 + 4 * Sin(time * 8),
                LeftArm = -10,
                RightArm = 10,
                LeftBend = 46,
                RightBend = -46,
                Hair = -4 + Sin(time * 6) * 2,
                Blink = .95f,
                Blush = 1
            },
            ActionState.Shift => p with
            {
                HipX = -8 * Bell(time, 0, .63),
                Dip = 10 * Bell(time, 0, .7),
                Lean = -8 * Bell(time, 0, .7),
                Look = 1,
                Tilt = 12 * Bell(time, 0, .7),
                LeftArm = -32 * Bell(time, 0, .7),
                RightArm = 36 * Bell(time, 0, .7),
                LeftBend = 28,
                RightBend = -28,
                StepL = -11 * Bell(time, 0, .7),
                StepR = 3 * Bell(time, 0, .7),
                Blush = .48f
            },
            ActionState.Nod => p with
            {
                Tilt = p.Tilt * .18f + 1.5f * nod,
                Dip = .28f + .68f * nod,
                Lean = 0,
                TorsoFold = .072f * nod,
                Look = p.Look * .24f,
                LeftArm = -6 - 1.5f * nod,
                RightArm = 6 + 1.5f * nod,
                LeftBend = 40 + 4 * nod,
                RightBend = -40 - 4 * nod,
                Hair = 1.3f * nod,
                Blink = Math.Min(p.Blink, .16f)
            },
            ActionState.Stretch => p with
            {
                Dip = .25f + .29f * (1 - stretch),
                Tilt = p.Tilt * .20f - 2 * (stretch - stretchRight),
                HipX = 2,
                Lean = 0,
                LeftArm = -6 - 152 * stretch,
                RightArm = 6 + 146 * stretchRight,
                // Gather at the elbow before the shoulder opens; the second hand follows
                // a beat later. Both limbs settle by their own route, without a T-shaped hold.
                LeftBend = 40 - 105 * Gesture(time,.045,.51,1.16,1.89) + 34 * Gesture(time,.5,.84,1.23,1.57),
                RightBend = -40 + 103 * Gesture(time,.13,.62,1.25,1.96) - 33 * Gesture(time,.6,.95,1.31,1.68),
                WristL = -9 * stretch, WristR = 7 * stretchRight,
                Hair = 1.8f * stretch,
                Skirt = 1.0f * stretch * Sin(time * 4),
                Blink = Math.Max(p.Blink, .83f * Gesture(time, .62, .85, 1.14, 1.44))
            },
            ActionState.Bow => p with
            {
                HipX = 2,
                Dip = .34f + .82f * bow,
                Lean = 0,
                // Foreshorten the torso/neck around the waist. A sideways
                // roll or a deep hip drop buckles the planted 2D IK knees.
                TorsoFold = .215f * bow,
                Tilt = p.Tilt * .14f,
                Look = p.Look * (1 - bow),
                LeftArm = -6 - 4 * bow,
                RightArm = 6 + 4 * bow,
                LeftBend = 40 + 6 * bow,
                RightBend = -40 - 6 * bow,
                Hair = 2.1f * bow,
                Skirt = 0,
                Blink = Math.Max(p.Blink, .9f * bow)
            },
            ActionState.Treat => p with
            {
                Tilt = -8,
                Look = .3f,
                LeftArm = -8,
                LeftBend = 36,
                RightArm = 40,
                RightBend = -158,
                Lean = -4,
                Dip = 3 + Sin(time * 14) * 1.6f,
                Hair = -3,
                Blink = Bell(time, .53, 1.12),
                Blush = .65f
            },
            ActionState.Play => p with
            {
                HipX = Sin(time * 4) * 7,
                Dip = 10 + 6 * Sin(time * 8),
                Tilt = 7 * Sin(time * 6),
                LeftArm = -56 + Sin(time * 6) * 34,
                RightArm = 56 + Sin(time * 6 + 1) * 34,
                LeftBend = 24,
                RightBend = -24,
                StepL = -8,
                StepR = 8,
                Hair = Sin(time * 6 - .45) * 9,
                Skirt = Sin(time * 6) * 6
            },
            ActionState.Dance => p with
            {
                HipX = 11 * Sin(time * 6),
                Dip = 6 + 4 * Sin(time * 12),
                Lean = 8 * Sin(time * 6),
                Tilt = -9 * Sin(time * 6 - .2),
                LeftArm = -68 + 46 * Sin(time * 6),
                RightArm = 68 + 46 * Sin(time * 6),
                LeftBend = 34,
                RightBend = -34,
                StepL = -8 + 7 * Sin(time * 6),
                StepR = 8 + 7 * Sin(time * 6),
                LiftL = 12 * Math.Max(0, Sin(time * 6)),
                LiftR = 12 * Math.Max(0, Sin(time * 6 + Math.PI)),
                FootL = 10 * Math.Max(0, Sin(time * 6)),
                FootR = 10 * Math.Max(0, Sin(time * 6 + Math.PI)),
                Hair = 8 * Sin(time * 6 - .9),
                Skirt = 7 * Sin(time * 6 - .45)
            },
            ActionState.Yawn => p with
            {
                LeftArm = -8,
                LeftBend = 34,
                RightArm = 36,
                RightBend = -150,
                Tilt = -8,
                Blink = .9f,
                Dip = 3
            },
            ActionState.Sit or ActionState.Sleep => p with
            {
                Dip = 70 + breath * .6f,
                Lean = 4,
                Tilt = -10 + breath,
                LeftArm = -8,
                RightArm = 8,
                LeftBend = 42,
                RightBend = -42,
                StepL = -25,
                StepR = -10,
                LiftL = -13,
                LiftR = -12,
                KneeL = -1,
                KneeR = -1,
                FootL = 12,
                FootR = 16,
                Blink = action == ActionState.Sleep ? 1 : .25f,
                Hair = -4,
                Skirt = -4
            },
            ActionState.Wake => p with
            {
                Dip = 70 * (1 - Smooth(time / .42)),
                Lean = 4 * (1 - Smooth(time / .42)),
                Tilt = -8,
                Blink = .8f * (1 - Smooth(time / .3)),
                LeftArm = -8,
                LeftBend = 36,
                RightArm = 34 * Bell(time, 0, .52) + 8 * (1 - Bell(time, 0, .52)),
                RightBend = -142 * Bell(time, 0, .52) - 38 * (1 - Bell(time, 0, .52)),
                StepL = -25 * (1 - Smooth(time / .42)) - Smooth(time / .42),
                StepR = -10 * (1 - Smooth(time / .42)) - Smooth(time / .42),
                LiftL = -13 * (1 - Smooth(time / .42)),
                LiftR = -12 * (1 - Smooth(time / .42)),
                FootL = 12 * (1 - Smooth(time / .42)),
                FootR = 16 * (1 - Smooth(time / .42))
            },
            _ => p
        };
        if (!calm) return p;
        a = action is ActionState.Sleep or ActionState.Sit or ActionState.Wake ? 1 : .33f;
        var neutral = RigPose.Neutral;
        return p with
        {
            HipX = p.HipX * .25f,
            Dip = p.Dip * a,
            Lean = p.Lean * .33f,
            Tilt = p.Tilt * .48f,
            LeftArm = neutral.LeftArm + (p.LeftArm - neutral.LeftArm) * .42f,
            RightArm = neutral.RightArm + (p.RightArm - neutral.RightArm) * .42f,
            LeftBend = neutral.LeftBend + (p.LeftBend - neutral.LeftBend) * .54f,
            RightBend = neutral.RightBend + (p.RightBend - neutral.RightBend) * .54f,
            StepL = neutral.StepL + (p.StepL - neutral.StepL) * (action is ActionState.Sleep or ActionState.Sit or ActionState.Wake ? 1f : .15f),
            StepR = neutral.StepR + (p.StepR - neutral.StepR) * (action is ActionState.Sleep or ActionState.Sit or ActionState.Wake ? 1f : .15f),
            LiftL = action is ActionState.Sleep or ActionState.Sit or ActionState.Wake ? p.LiftL : 0,
            LiftR = action is ActionState.Sleep or ActionState.Sit or ActionState.Wake ? p.LiftR : 0,
            FootL = action is ActionState.Sleep or ActionState.Sit or ActionState.Wake ? p.FootL : 0,
            FootR = action is ActionState.Sleep or ActionState.Sit or ActionState.Wake ? p.FootR : 0,
            Hair = 0,
            Skirt = 0,
            TorsoFold = p.TorsoFold * .55f, WristL = p.WristL * .42f, WristR = p.WristR * .42f
        };
    }
}

internal readonly record struct RigGeometry(Vector2 Hip, Vector2 Neck, Vector2 ShoulderL, Vector2 ShoulderR,
    Vector2 ElbowL, Vector2 ElbowR, Vector2 WristL, Vector2 WristR, Vector2 HipL, Vector2 HipR, Vector2 KneeL, Vector2 KneeR, Vector2 AnkleL, Vector2 AnkleR);

internal static class RigBones
{
    public const float UpperArm = 29, Forearm = 28, Thigh = 65, Shin = 54.5f;
    internal static float TorsoScaleY(RigPose p) => 1f - Math.Clamp(p.TorsoFold, 0f, .24f);
    public static Vector2 Rotate(Vector2 value, float angle)
    {
        var radians = angle * (MathF.PI / 180); var c = MathF.Cos(radians); var s = MathF.Sin(radians);
        return new(value.X * c - value.Y * s, value.X * s + value.Y * c);
    }
    static Vector2 Down(float length, float angle) => Rotate(new(0, length), -angle);
    static (Vector2, Vector2) Leg(Vector2 hip, Vector2 aim, float sign)
    {
        var delta = aim - hip;
        float dist = Math.Clamp(delta.Length(), 8, Thigh + Shin - .025f);
        var unit = delta.LengthSquared() < .001f ? Vector2.UnitY : Vector2.Normalize(delta);
        float along = (Thigh * Thigh - Shin * Shin + dist * dist) / (2 * dist);
        var sideways = MathF.Sqrt(Math.Max(0, Thigh * Thigh - along * along));
        return (hip + unit * along + new Vector2(-unit.Y, unit.X) * sideways * sign, hip + unit * dist);
    }
    public static RigGeometry Solve(RigPose p)
    {
        var hip = new Vector2(193 + p.HipX, 188 + p.Dip);
        Vector2 Body(float x, float y) => hip + Rotate(new(x, y), p.Lean);
        float upperBodyScale = TorsoScaleY(p);
        var l = Body(-18, -45 * upperBodyScale); var r = Body(18, -45 * upperBodyScale);
        var el = l + Down(UpperArm, p.LeftArm - p.Lean); var er = r + Down(UpperArm, p.RightArm - p.Lean);
        var wl = el + Down(Forearm, p.LeftArm + p.LeftBend - p.Lean); var wr = er + Down(Forearm, p.RightArm + p.RightBend - p.Lean);
        var hl = Body(-8, 4); var hr = Body(8, 4);
        var (kl, al) = Leg(hl, new(182 + p.StepL, 311 - p.LiftL), p.KneeL >= 0 ? 1f : -1f);
        var (kr, ar) = Leg(hr, new(202 + p.StepR, 311 - p.LiftR), p.KneeR >= 0 ? 1f : -1f);
        return new(hip, Body(0, -65 * upperBodyScale), l, r, el, er, wl, wr, hl, hr, kl, kr, al, ar);
    }
}
