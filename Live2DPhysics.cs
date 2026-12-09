namespace LuluPet;

// Real 2nd-order damped spring-pendulum physics engine modeled after Live2D Cubism physics3.json.
// Produces natural traveling S-waves down multi-segment twin-tails and reactive skirt billow/sway.
internal sealed class Live2DPhysics
{
    private struct SpringNode
    {
        public float Position;
        public float Velocity;

        public void Reset(float value = 0)
        {
            Position = value;
            Velocity = 0;
        }

        public float Step(float dt, float target, float stiffness, float damping, float impulse = 0, float limit = 34f)
        {
            float acc = (target - Position) * stiffness - Velocity * damping + impulse;
            Velocity += acc * dt;
            Position += Velocity * dt;
            if (Position > limit) { Position = limit; if (Velocity > 0) Velocity *= -.2f; }
            else if (Position < -limit) { Position = -limit; if (Velocity < 0) Velocity *= -.2f; }
            return Position;
        }
    }

    private SpringNode hairL1, hairL2, hairL3;
    private SpringNode hairR1, hairR2, hairR3;
    private SpringNode hairFlare, skirtSway, skirtFlare;
    private float prevX, prevY, prevLean;
    private bool initialized;

    public void Reset()
    {
        hairL1.Reset(); hairL2.Reset(); hairL3.Reset();
        hairR1.Reset(); hairR2.Reset(); hairR3.Reset();
        hairFlare.Reset(); skirtSway.Reset(); skirtFlare.Reset();
        initialized = false;
    }

    public Live2DParameters Step(
        double deltaTime,
        ActionState state,
        double stateTime,
        double age,
        RigPose rig,
        double worldX,
        double worldY,
        double scale,
        double gazeX,
        double gazeY,
        int facing,
        bool calm)
    {
        float dt = (float)Math.Clamp(deltaTime, 0, .05);
        float xNorm = scale > .01 ? (float)(worldX / scale) : (float)worldX;
        float yNorm = scale > .01 ? (float)(worldY / scale) : (float)worldY;

        float vx = 0, vy = 0, leanVel = 0;
        if (initialized && dt > .0001f)
        {
            vx = Math.Clamp((xNorm - prevX) / dt, -420f, 420f);
            vy = Math.Clamp((yNorm - prevY) / dt, -480f, 480f);
            leanVel = Math.Clamp((rig.Lean - prevLean) / dt, -260f, 260f);
        }
        prevX = xNorm;
        prevY = yNorm;
        prevLean = rig.Lean;
        initialized = true;

        float breath = .5f + .5f * MathF.Sin((float)age * 2.45f);
        float breezeL = MathF.Sin((float)age * 1.95f) * 1.6f + MathF.Sin((float)age * 3.6f + .7f) * .65f;
        float breezeR = MathF.Sin((float)age * 1.85f + .55f) * 1.5f + MathF.Sin((float)age * 3.3f + 1.4f) * .6f;

        // Horizontal air drag + pose hair flow + subtle ambient breeze
        float windDrag = calm ? 0f : Math.Clamp(vx * .11f, -22f, 22f);
        float leanDrag = calm ? 0f : -leanVel * .16f;
        float targetHair = rig.Hair + windDrag;

        float flareTarget = state switch
        {
            ActionState.Jump when stateTime >= .14 => .88f * Bell(stateTime, .14, .68),
            ActionState.Drop => .72f,
            ActionState.Drag => .45f + .15f * MathF.Sin((float)stateTime * 6f),
            ActionState.Land => .35f * Bell(stateTime, 0, .32),
            ActionState.Run => .28f,
            ActionState.Dance => .32f + .16f * MathF.Abs(MathF.Sin((float)stateTime * 6f)),
            _ => 0f
        };
        if (calm) flareTarget *= .2f;

        float verticalImpulse = calm ? 0f : Math.Clamp(vy * .0032f, -.9f, .9f);
        if (dt > 0)
        {
            // Coupled 3-segment hair pendulum chains (upper -> middle -> tip) for true S-wave motion
            float l1 = hairL1.Step(dt, targetHair * .72f + breezeL * .6f, 52f, 7.6f, leanDrag * .45f, 30f);
            float l2 = hairL2.Step(dt, l1 * 1.18f + breezeL * 1.1f, 34f, 5.4f, (l1 - hairL2.Position) * 14f + leanDrag * .35f, 36f);
            hairL3.Step(dt, l2 * 1.14f + breezeL * 1.45f, 22f, 4.1f, (l2 - hairL3.Position) * 16f, 42f);

            float r1 = hairR1.Step(dt, targetHair * .68f + breezeR * .6f, 48f, 7.2f, leanDrag * .42f, 30f);
            float r2 = hairR2.Step(dt, r1 * 1.16f + breezeR * 1.05f, 31f, 5.1f, (r1 - hairR2.Position) * 14f + leanDrag * .32f, 36f);
            hairR3.Step(dt, r2 * 1.12f + breezeR * 1.4f, 20f, 3.9f, (r2 - hairR3.Position) * 16f, 42f);

            hairFlare.Step(dt, flareTarget, 42f, 7.2f, MathF.Max(0, verticalImpulse) * 2.2f, 1.2f);
            skirtSway.Step(dt, Math.Clamp((rig.Skirt + windDrag * .55f) / 14f, -1.2f, 1.2f), 46f, 7.4f, leanDrag * .018f, 1.35f);

            float skirtFlareTarget = state switch
            {
                ActionState.Jump when stateTime >= .14 => .92f * Bell(stateTime, .14, .68),
                ActionState.Drop => .75f,
                ActionState.Run => .48f,
                ActionState.Brake => .45f * Bell(stateTime, 0, .44),
                ActionState.Dance => .38f + .18f * MathF.Abs(MathF.Sin((float)stateTime * 6f)),
                ActionState.Play => .30f,
                ActionState.Land => .45f * Bell(stateTime, 0, .34),
                _ => 0f
            };
            if (calm) skirtFlareTarget *= .25f;
            skirtFlare.Step(dt, skirtFlareTarget, 44f, 7.0f, MathF.Max(0, verticalImpulse) * 1.8f, 1.2f);
        }

        // 2.5D head yaw & pitch (Live2D ParamAngleX / ParamAngleY)
        float angleX = state switch
        {
            ActionState.Run => facing * 22f,
            ActionState.Brake => facing * 14f,
            ActionState.Shift => 14f * Bell(stateTime, 0, .65),
            ActionState.Treat => 9f,
            ActionState.Play => (float)Math.Sin(stateTime * 6) * 14f,
            ActionState.Dance => (float)Math.Sin(stateTime * 6) * 12f,
            _ => Math.Clamp((float)gazeX * 22f + rig.Look * 6f, -26f, 26f)
        };
        float angleY = state switch
        {
            ActionState.Bow => -18f * Bell(stateTime, 0, 1.35),
            ActionState.Nod => -15f * MathF.Sin((float)stateTime * 9f),
            ActionState.Sit or ActionState.Sleep => -12f,
            ActionState.Jump when stateTime >= .16 => 11f * Bell(stateTime, .16, .64),
            ActionState.Stretch => 12f * Bell(stateTime, 0, 2.15),
            ActionState.Pet => 6f * MathF.Sin((float)stateTime * 7f),
            _ => Math.Clamp(-(float)gazeY * 18f, -20f, 20f)
        };
        if (calm) { angleX *= .45f; angleY *= .45f; }

        // Expressive eyes & mouth matching 2D concept sheet emotions
        float eyeOpen = Math.Clamp(1f - rig.Blink, 0f, 1f);
        float eyeSmile = state switch
        {
            ActionState.Jump when stateTime >= .16 => Bell(stateTime, .16, .62),
            ActionState.Pet => .92f,
            ActionState.Dance => .55f + .35f * MathF.Max(0, MathF.Sin((float)stateTime * 6f)),
            ActionState.Treat => Bell(stateTime, .42, 1.28),
            _ => 0f
        };

        float mouthOpen = state switch
        {
            ActionState.Jump when stateTime >= .16 => .85f * Bell(stateTime, .16, .62),
            ActionState.Wave => .55f * Bell(stateTime, .12, 1.08),
            ActionState.Yawn => .95f * Bell(stateTime, .08, .68),
            ActionState.Brake => .52f * Bell(stateTime, 0, .40),
            ActionState.Shift => .58f * Bell(stateTime, 0, .55),
            ActionState.Treat => .15f + .45f * MathF.Max(0, MathF.Sin((float)stateTime * 15f)) * Bell(stateTime, .25, 1.65),
            ActionState.Play => .38f + .24f * MathF.Abs(MathF.Sin((float)stateTime * 6f)),
            ActionState.Dance => .32f + .25f * MathF.Max(0, MathF.Sin((float)stateTime * 6f)),
            _ => 0f
        };

        float mouthForm = state switch
        {
            ActionState.Jump or ActionState.Wave or ActionState.Play or ActionState.Dance or ActionState.Pet => 1f,
            ActionState.Yawn or ActionState.Brake or ActionState.Shift => -.72f,
            ActionState.Treat => .35f,
            _ => .25f
        };

        float ballX = state == ActionState.Run ? facing * .72f : Math.Clamp((float)gazeX, -1f, 1f);
        float ballY = Math.Clamp((float)gazeY, -1f, 1f);

        return new Live2DParameters(
            Active: true,
            ParamAngleX: angleX,
            ParamAngleY: angleY,
            ParamAngleZ: Math.Clamp(rig.Tilt + rig.Lean * .45f, -30f, 30f),
            ParamEyeLOpen: eyeOpen,
            ParamEyeROpen: eyeOpen,
            ParamEyeLSmile: eyeSmile,
            ParamEyeRSmile: eyeSmile,
            ParamEyeBallX: ballX,
            ParamEyeBallY: ballY,
            ParamMouthForm: mouthForm,
            ParamMouthOpenY: mouthOpen,
            ParamCheek: Math.Clamp(rig.Blush + (state is ActionState.Jump or ActionState.Dance or ActionState.Wave ? .28f : 0f), 0f, 1f),
            ParamBreath: breath,
            ParamBodyAngleX: Math.Clamp(angleX * .34f, -10f, 10f),
            ParamBodyAngleZ: Math.Clamp(rig.Lean, -30f, 30f),
            ParamHairBackL1: hairL1.Position,
            ParamHairBackL2: hairL2.Position,
            ParamHairBackL3: hairL3.Position,
            ParamHairBackR1: hairR1.Position,
            ParamHairBackR2: hairR2.Position,
            ParamHairBackR3: hairR3.Position,
            ParamHairFlare: Math.Clamp(hairFlare.Position, 0f, 1.15f),
            ParamSkirtSway: Math.Clamp(skirtSway.Position, -1.2f, 1.2f),
            ParamSkirtFlare: Math.Clamp(skirtFlare.Position, 0f, 1.15f));
    }

    private static float Bell(double t, double start, double end) =>
        t <= start || t >= end ? 0f : (float)Math.Sin(Math.PI * (t - start) / (end - start));
}
