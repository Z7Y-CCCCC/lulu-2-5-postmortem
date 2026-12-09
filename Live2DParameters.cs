namespace LuluPet;

// Standard Live2D Cubism 5 parameter bus. Every parameter ID matches the official
// Cubism naming convention so both the built-in 2D soft-mesh engine and an external
// Cubism Runtime (.moc3) backend consume the exact same real-time parameter frame.
internal readonly record struct Live2DParameters(
    bool Active = false,
    float ParamAngleX = 0,
    float ParamAngleY = 0,
    float ParamAngleZ = 0,
    float ParamEyeLOpen = 1,
    float ParamEyeROpen = 1,
    float ParamEyeLSmile = 0,
    float ParamEyeRSmile = 0,
    float ParamEyeBallX = 0,
    float ParamEyeBallY = 0,
    float ParamMouthForm = 0.25f,
    float ParamMouthOpenY = 0,
    float ParamCheek = 0,
    float ParamBreath = 0.5f,
    float ParamBodyAngleX = 0,
    float ParamBodyAngleZ = 0,
    float ParamHairBackL1 = 0,
    float ParamHairBackL2 = 0,
    float ParamHairBackL3 = 0,
    float ParamHairBackR1 = 0,
    float ParamHairBackR2 = 0,
    float ParamHairBackR3 = 0,
    float ParamHairFlare = 0,
    float ParamSkirtSway = 0,
    float ParamSkirtFlare = 0)
{
    public static Live2DParameters Neutral => new(Active: true);

    public static Live2DParameters Resolve(Pose pose)
    {
        if (pose.Live.Active) return pose.Live;
        var p = pose.Rig;
        float blink = Math.Clamp(p.Blink, 0f, 1f);
        return new Live2DParameters(
            Active: true,
            ParamAngleX: Math.Clamp(p.Look * 22f, -30f, 30f),
            ParamAngleY: 0f,
            ParamAngleZ: Math.Clamp(p.Tilt + p.Lean * .45f, -30f, 30f),
            ParamEyeLOpen: 1f - blink,
            ParamEyeROpen: 1f - blink,
            ParamEyeLSmile: 0f,
            ParamEyeRSmile: 0f,
            ParamEyeBallX: Math.Clamp(p.Look, -1f, 1f),
            ParamEyeBallY: 0f,
            ParamMouthForm: 0.25f,
            ParamMouthOpenY: 0f,
            ParamCheek: Math.Clamp(p.Blush, 0f, 1f),
            ParamBreath: 0.5f,
            ParamBodyAngleX: Math.Clamp(p.Look * 5f, -10f, 10f),
            ParamBodyAngleZ: Math.Clamp(p.Lean, -30f, 30f),
            ParamHairBackL1: p.Hair * .65f,
            ParamHairBackL2: p.Hair * .95f,
            ParamHairBackL3: p.Hair * 1.2f,
            ParamHairBackR1: p.Hair * .60f,
            ParamHairBackR2: p.Hair * .88f,
            ParamHairBackR3: p.Hair * 1.12f,
            ParamHairFlare: pose.Frame == "jump" ? Math.Clamp(p.Hair / 18f, 0f, 1f) : 0f,
            ParamSkirtSway: Math.Clamp(p.Skirt / 14f, -1f, 1f),
            ParamSkirtFlare: pose.Frame == "jump" ? .75f : 0f);
    }

    public IReadOnlyDictionary<string, float> ToCubismMap() => new Dictionary<string, float>
    {
        ["ParamAngleX"] = ParamAngleX,
        ["ParamAngleY"] = ParamAngleY,
        ["ParamAngleZ"] = ParamAngleZ,
        ["ParamEyeLOpen"] = ParamEyeLOpen,
        ["ParamEyeROpen"] = ParamEyeROpen,
        ["ParamEyeLSmile"] = ParamEyeLSmile,
        ["ParamEyeRSmile"] = ParamEyeRSmile,
        ["ParamEyeBallX"] = ParamEyeBallX,
        ["ParamEyeBallY"] = ParamEyeBallY,
        ["ParamMouthForm"] = ParamMouthForm,
        ["ParamMouthOpenY"] = ParamMouthOpenY,
        ["ParamCheek"] = ParamCheek,
        ["ParamBreath"] = ParamBreath,
        ["ParamBodyAngleX"] = ParamBodyAngleX,
        ["ParamBodyAngleZ"] = ParamBodyAngleZ,
        ["ParamHairBackL1"] = ParamHairBackL1,
        ["ParamHairBackL2"] = ParamHairBackL2,
        ["ParamHairBackL3"] = ParamHairBackL3,
        ["ParamHairBackR1"] = ParamHairBackR1,
        ["ParamHairBackR2"] = ParamHairBackR2,
        ["ParamHairBackR3"] = ParamHairBackR3,
        ["ParamHairFlare"] = ParamHairFlare,
        ["ParamSkirtSway"] = ParamSkirtSway,
        ["ParamSkirtFlare"] = ParamSkirtFlare
    };
}
