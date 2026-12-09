namespace LuluPet;

internal enum ActionState { Idle, Run, Brake, Jump, Drag, Drop, Land, Wave, Pet, Shift, Nod, Stretch, Bow, Treat, Play, Dance, Yawn, Sit, Sleep, Wake }
internal readonly record struct Scene(Rectangle Area, double Scale)
{
    public double Ground => Area.Bottom - 6 * Scale;
    public double LimitX(double x)
    {
        var p = Math.Min(106 * Scale, Area.Width / 2.0);
        return Math.Clamp(x, Area.Left + p, Area.Right - p);
    }
    public double LimitY(double y) => Math.Clamp(y, Math.Min(Ground, Area.Top + 169 * Scale), Ground);
}

internal readonly record struct Pose(
    string Frame,
    RigPose Rig,
    double Time,
    Live2DParameters Live = default,
    int Facing = 1,
    double GazeX = 0,
    double GazeY = 0,
    double Gait = 0,
    double Age = 0,
    bool ReducedMotion = false);

internal sealed class PetMotion(Random? random = null)
{
    private readonly Random rng = random ?? Random.Shared;
    private readonly Live2DPhysics physics = new();
    private double elapsed, quiet, nextStroll = 12, jumpOrigin, gazeX, gazeY, runPhase, dropSpeed, age, tug;
    private RigPose displayed = RigPose.Neutral;
    private Live2DParameters live = Live2DParameters.Neutral;
    private ActionState? wakeAction;
    private double? strollGoal;
    private double velocity;
    private int facing = 1;
    private bool cursorKnown;
    private Point lastCursor;
    private bool wasNear;
    private bool lastCursorAllowed = true;
    private bool manualRest;
    private bool restPointerLeft;
    private double pointerNearTime;

    public double X { get; private set; }
    public double Y { get; private set; }
    public ActionState State { get; private set; } = ActionState.Idle;
    public bool Follow { get; set; } = true;
    public bool Roam { get; set; } = true;
    public bool Calm { get; set; }
    public bool Paused { get; set; }
    public bool Held { get; set; }
    public double Velocity => velocity;

    public void Place(Scene scene, double? x = null)
    {
        X = scene.LimitX(x ?? scene.Area.Right - 125 * scene.Scale);
        Y = scene.Ground;
        quiet = 0; nextStroll = 12;
        velocity = 0; gazeX = gazeY = 0;
        cursorKnown = wasNear = Held = manualRest = restPointerLeft = false;
        lastCursorAllowed = true;
        pointerNearTime = 0;
        strollGoal = null;
        age=tug=runPhase=0;
        displayed=RigPose.Neutral;
        physics.Reset();
        live=Live2DParameters.Neutral;
        wakeAction=null;
        elapsed=0;
        Enter(ActionState.Idle);
    }

    static bool GroundAction(ActionState s) => s is ActionState.Wave or ActionState.Pet or ActionState.Shift or ActionState.Nod or ActionState.Stretch or ActionState.Bow or ActionState.Treat or ActionState.Play or ActionState.Dance;

    public bool Act(ActionState s)
    {
        if (!GroundAction(s)) return false;
        Engage();
        if (State is ActionState.Drag or ActionState.Drop or ActionState.Jump) return false;
        manualRest = restPointerLeft = false;
        if (State is ActionState.Sleep or ActionState.Sit or ActionState.Wake)
        { wakeAction=s; Enter(ActionState.Wake); return true; }
        velocity = 0;
        if (State==s) elapsed=0;
        Enter(s);return true;
    }

    public void Wave()=>Act(ActionState.Wave);

    public void Jump(Scene scene)
    {
        Engage();
        if (State is ActionState.Drag or ActionState.Drop or ActionState.Jump) return;
        velocity = 0;
        manualRest = restPointerLeft = false;
        if (State is ActionState.Sleep or ActionState.Sit or ActionState.Wake)
        { wakeAction=ActionState.Jump; Enter(ActionState.Wake); return; }
        Y = jumpOrigin = scene.Ground;
        Enter(ActionState.Jump);
    }

    public void DragTo(Scene scene, double x, double y)
    {
        if (State != ActionState.Drag) Engage();
        velocity = 0;
        Enter(ActionState.Drag);
        var at=scene.LimitX(x);
        var dx=(at-X)/scene.Scale;
        if (Math.Abs(dx)>.2) tug=tug*.35+Math.Clamp(dx/16,-1,1)*.65;
        X = at;
        Y = scene.LimitY(y);
    }

    public void Release(Scene scene)
    {
        if (State != ActionState.Drag) return;
        Held = false;
        Engage();
        dropSpeed = 0;
        if (Calm || Y >= scene.Ground - 1)
        {
            Y = scene.Ground;
            Enter(Calm ? ActionState.Idle : ActionState.Land);
        }
        else Enter(ActionState.Drop);
    }

    public bool Rest(Scene scene, bool manual = true)
    {
        if (State is ActionState.Drag or ActionState.Drop or ActionState.Jump) return false;
        velocity = 0; strollGoal = null;
        wakeAction=null;
        manualRest = manual;
        restPointerLeft = false;
        Y = scene.Ground;
        Enter(Calm ? ActionState.Sleep : ActionState.Yawn);
        return true;
    }

    public Pose GetPose()=> new(State.ToString().ToLowerInvariant(),displayed,elapsed,live,facing,gazeX,gazeY,runPhase,age,Calm);

    public void Tick(double dt, Scene scene, Point cursor, bool cursorAllowed = true, bool automatic = true)
    {
        dt = Math.Clamp(dt, 0, .065);
        age+=dt;
        TickLogic(dt,scene,cursor,cursorAllowed,automatic);
        tug*=Math.Exp(-dt*(State==ActionState.Drag?2:4));
        var target=RigMotion.Aim(State,elapsed,age,gazeX,gazeY,runPhase,facing,Math.Abs(velocity)/scene.Scale,tug,Calm);
        if (Held&&State==ActionState.Idle) target=target with {Dip=target.Dip+4,Tilt=target.Tilt-3};
        if (Paused&&State==ActionState.Idle) target=RigPose.Neutral;
        var response=State is ActionState.Run or ActionState.Land ? 22 : State is ActionState.Drag or ActionState.Drop ? 15 : 11;
        displayed=RigPose.Blend(displayed,target,(float)(1-Math.Exp(-dt*response)),(float)(1-Math.Exp(-dt*31)));
        live=physics.Step(dt,State,elapsed,age,displayed,X,Y,scene.Scale,gazeX,gazeY,facing,Calm||Paused);
    }

    private void TickLogic(double dt, Scene scene, Point cursor, bool cursorAllowed, bool automatic)
    {
        if (Paused && !Held && State is (ActionState.Idle or ActionState.Run or ActionState.Brake or ActionState.Sleep))
        {
            if (State != ActionState.Sleep) { velocity = 0; Enter(ActionState.Idle); }
            X = scene.LimitX(X); Y = scene.Ground;
            return;
        }

        elapsed += dt;
        if (State == ActionState.Drag) return;
        X = scene.LimitX(X);

        var cursorDx = (cursor.X - X) / scene.Scale;
        var cursorDy = (cursor.Y - (Y - 104 * scene.Scale)) / scene.Scale;
        var near = cursorAllowed && Math.Abs(cursorDx) < 272 && cursorDy > -148 && cursorDy < 130;
        bool menuJustClosed = cursorAllowed && !lastCursorAllowed;
        if (!cursorAllowed)
        {
            lastCursor = cursor;
            cursorKnown = true;
            lastCursorAllowed = false;
        }
        else if (menuJustClosed)
        {
            // Closing a context menu must not fire a phantom "!wasNear" wake edge while the pointer is still beside the pet
            lastCursor = cursor;
            cursorKnown = true;
            wasNear = near;
            lastCursorAllowed = true;
        }
        else
        {
            var moved = cursorKnown && DistanceSquared(lastCursor, cursor) > Math.Pow(3 * scene.Scale, 2);
            if (State == ActionState.Sleep && manualRest && !near)
                restPointerLeft = true;

            if (near && (moved || !wasNear) && !Held)
            {
                quiet = 0;
                // Never abort Yawn/Sit mid-transition from passive pointer presence;
                // for manual Rest(), keep sleeping until pointer leaves and later returns (or user clicks/acts).
                if (State == ActionState.Sleep && (!manualRest || (restPointerLeft && elapsed >= 1.0)))
                {
                    manualRest = restPointerLeft = false;
                    Enter(ActionState.Wake);
                }
            }
            lastCursor = cursor;
            cursorKnown = true;
            wasNear = near;
            lastCursorAllowed = true;
        }
        pointerNearTime = near ? pointerNearTime + dt : 0;
        if (!Held) quiet += dt;
        if (near && Follow && !Held)
        {
            gazeX = Approach(gazeX, Math.Clamp(cursorDx / 94, -1, 1), dt * 4.5);
            gazeY = Approach(gazeY, Math.Clamp(cursorDy / 85, -1, 1), dt * 4.5);
        }
        else
        {
            gazeX = Approach(gazeX, 0, dt * 4.5);
            gazeY = Approach(gazeY, 0, dt * 4.5);
        }

        switch (State)
        {
            case ActionState.Jump:
                if (Calm)
                {
                    Y = scene.Ground;
                    if (elapsed >= .42) Enter(ActionState.Idle);
                    return;
                }
                var phase = (elapsed - .165) / .51;
                if (phase < 0) Y = scene.Ground;
                else if (phase < 1) Y = scene.LimitY(jumpOrigin - 78 * scene.Scale * 4 * phase * (1 - phase));
                else { Y = scene.Ground; Enter(ActionState.Land); }
                return;
            case ActionState.Drop:
                if (!Calm)
                {
                    dropSpeed += 1430 * scene.Scale * dt;
                    Y += dropSpeed * dt;
                    if (Y < scene.Ground) return;
                }
                Y = scene.Ground;
                Enter(Calm ? ActionState.Idle : ActionState.Land);
                return;
            case ActionState.Land:
                Y = scene.Ground;
                if (elapsed >= .40) Enter(ActionState.Idle);
                return;
            case ActionState.Yawn:
                if (elapsed >= .73) Enter(ActionState.Sit);
                return;
            case ActionState.Sit:
                if (elapsed >= .65) Enter(ActionState.Sleep);
                return;
            case ActionState.Sleep:
                Y = scene.Ground;
                return;
            case ActionState.Wake:
                if (elapsed >= .58)
                {
                    var queued=wakeAction; wakeAction=null; Enter(ActionState.Idle);
                    if (queued==ActionState.Jump) Jump(scene);else if (queued is { } action) Act(action);
                }
                return;
        }

        if (GroundAction(State))
        {
            Y=scene.Ground;
            var duration=State switch {ActionState.Shift=>.75,ActionState.Wave=>1.24,ActionState.Pet=>1.35,
                ActionState.Nod=>1.2,ActionState.Stretch=>2.15,ActionState.Bow=>1.45,ActionState.Treat=>1.85,
                ActionState.Play=>2.65,ActionState.Dance=>3.35,_=>1.2};
            if (elapsed>=duration) Enter(ActionState.Idle);
            return;
        }

        Y = scene.Ground;
        if (Held || Calm || Paused)
        {
            velocity = 0;
            Enter(ActionState.Idle);
            return;
        }
        if (automatic && quiet >= 44 && State == ActionState.Idle) { Rest(scene, manual: false); return; }

        nextStroll -= dt;
        // Hysteresis prevents rapid 1-frame Idle <-> Run <-> Brake stutter when pointer hovers near threshold
        double chaseThreshold = State == ActionState.Run ? 60 : 84;
        bool chasing = Follow && near && pointerNearTime > .25 && Math.Abs(cursorDx) > chaseThreshold;
        if (chasing) strollGoal = null;
        else if (!Roam || !automatic) strollGoal = null;
        else if (!near && nextStroll <= 0 && quiet < 39 && State == ActionState.Idle)
        {
            var direction = (X > scene.Area.Left + scene.Area.Width * .64) ? -1 :
                (X < scene.Area.Left + scene.Area.Width * .36) ? 1 : rng.Next(2) == 0 ? -1 : 1;
            strollGoal = scene.LimitX(X + direction * rng.Next(130, 245) * scene.Scale);
            nextStroll = rng.Next(12, 18);
        }
        double? target = chasing ? scene.LimitX(cursor.X - Math.Sign(cursorDx) * 61 * scene.Scale) : strollGoal;
        if (target is { } at && Math.Abs(at - X) < 9 * scene.Scale)
        {
            target = null;
            strollGoal = null;
        }
        var desired = target is { } dest ? Math.Sign(dest - X) * 152 * scene.Scale : 0;
        var previous = velocity;
        velocity = Approach(velocity, desired, dt * (desired == 0 ? 680 : 520) * scene.Scale);
        var nextX = scene.LimitX(X + velocity * dt);
        if (SceneStoppedAtEdge(nextX, scene)) velocity = 0;
        X = nextX;
        if (desired == 0 && Math.Abs(previous) > 23 * scene.Scale && State == ActionState.Run) Enter(ActionState.Brake);
        if (State == ActionState.Brake && desired == 0 && elapsed < .46) return;
        if (Math.Abs(velocity) > 12 * scene.Scale)
        {
            var direction = Math.Sign(velocity);
            if (State != ActionState.Run) runPhase = 0;
            facing = direction;
            Enter(ActionState.Run);
            runPhase = (runPhase+dt*(8+6*Math.Abs(velocity)/(152*scene.Scale)))%(2*Math.PI);
        }
        else Enter(ActionState.Idle);
    }

    private bool SceneStoppedAtEdge(double x, Scene scene) =>
        (velocity < 0 && x <= scene.LimitX(scene.Area.Left)) ||
        (velocity > 0 && x >= scene.LimitX(scene.Area.Right));

    private void Engage()
    {
        quiet = 0;
        nextStroll = 12;
        strollGoal = null;
    }

    private void Enter(ActionState next)
    {
        if (State == next) return;
        State = next;
        elapsed = 0;
    }

    private static double DistanceSquared(Point a, Point b) =>
        Math.Pow(a.X - (double)b.X, 2) + Math.Pow(a.Y - (double)b.Y, 2);

    private static double Approach(double at, double to, double speed) =>
        at < to ? Math.Min(at + speed, to) : Math.Max(at - speed, to);
}
