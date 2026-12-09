using System.Drawing.Imaging;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Text.Json;

namespace LuluPet;

internal static class SmokeTest
{
    public static void Run(string output, SpriteBank sprites)
    {
        var checks = new List<string>();
        void Check(bool match, string name)
        {
            if (!match) throw new InvalidOperationException(name);
            checks.Add(name);
        }

        var oldJournal = new CompanionJournal();
        oldJournal.Normalize(8, 4, 2);
        var dawn = new DateOnly(2026, 7, 15);
        oldJournal.Record(CompanionEvent.Treat, dawn);
        oldJournal.Record(CompanionEvent.Play, dawn.AddDays(1));
        Check(oldJournal.Lifetime is { Pets: 8, Treats: 5, Plays: 3 } &&
            oldJournal.On(dawn) is { Treats: 1, Plays: 0 } &&
            oldJournal.On(dawn.AddDays(1)) is { Plays: 1, Treats: 0 },
            "The journal imports old counters and separates local calendar days");
        for (int d = 2; d < 20; d++) oldJournal.Record(CompanionEvent.Dance, dawn.AddDays(d));
        Check(oldJournal.Days.Length == 14 && oldJournal.Lifetime.Dances == 18 && oldJournal.On(dawn).Interactions == 0,
            "Activity history keeps at most 14 days without discarding lifetime totals");

        var sc = new Scene(new Rectangle(-1920, 0, 1920, 1040), 1);
        var model = new PetMotion(new Random(12));
        var far = new Point(20_000, 20_000);
        var involved = new HashSet<ActionState>();
        void Tick(double time, Point at, bool automatic = false)
        {
            for (int i = 0; i < (int)(time * 50); i++)
            {
                model.Tick(.02, sc, at, true, automatic);
                involved.Add(model.State);
            }
        }
        model.Place(sc, sc.Area.Left + 480);
        var origin = model.X;
        Tick(2, new((int)origin + 190, (int)sc.Ground - 100));
        Check(involved.Contains(ActionState.Run) && involved.Contains(ActionState.Brake) && model.X > origin + 90 &&
              model.State == ActionState.Idle, "Follow → run → brake → idle");
        Tick(.8, new((int)model.X - 58, (int)sc.Ground - 100));
        Check(model.GetPose().Rig.Look < -.35f && model.State == ActionState.Idle, "Look toward the cursor without moving");
        var before = RigBones.Solve(model.GetPose().Rig);
        model.Wave();
        Check(RigBones.Solve(model.GetPose().Rig) == before, "Switching actions starts from the currently visible pose");
        Tick(.02, far);
        var motionStep = Vector2.Distance(RigBones.Solve(model.GetPose().Rig).WristR,before.WristR);
        Check(motionStep > .4f && motionStep < 32, "The first wave sample moves the wrist smoothly rather than snapping");
        Tick(.23, far);
        Check(model.GetPose().Rig.RightArm > 48 && model.State == ActionState.Wave, "Wave animation");
        Tick(1.1, far);
        model.Jump(sc);
        Tick(.38, far);
        Check(model.Y < sc.Ground - 60 && model.GetPose().Rig.RightArm > 48, "Jump has physical elevation");
        Tick(.7, far);
        Check(involved.Contains(ActionState.Land) && model.Y == sc.Ground && model.State == ActionState.Idle, "Jump landing recovery");
        model.DragTo(sc, sc.Area.Left - 100, sc.Area.Top - 100);
        Check(model.State == ActionState.Drag && model.X == sc.LimitX(sc.Area.Left) && model.Y == sc.LimitY(sc.Area.Top),
            "Drag clamps to visible monitor area on negative screen coordinates");
        model.Release(sc);
        Tick(.25, far);
        Check(model.State == ActionState.Drop && model.Y < sc.Ground, "Released pet falls");
        Tick(2, far);
        Check(model.State == ActionState.Idle && model.Y == sc.Ground, "Drop does not sink below the work area");
        model.Place(sc, sc.Area.Left + 300);
        involved.Clear();
        Tick(46, far, true);
        Check(involved.Contains(ActionState.Run) && involved.Contains(ActionState.Yawn) && involved.Contains(ActionState.Sit) &&
            model.State == ActionState.Sleep, "Autonomous walk, yawn, sit and sleep");
        Tick(.8, new((int)model.X + 28, (int)sc.Ground - 50));
        Check(involved.Contains(ActionState.Wake) && model.State == ActionState.Idle, "Nearby pointer wakes sleeping pet");
        model.Follow = false;
        model.Roam = false;
        involved.Clear();
        Tick(16, new((int)model.X + 145, (int)sc.Ground - 95), true);
        Check(!involved.Contains(ActionState.Run), "Disabling follow and roaming prevents automatic running");
        model.Calm = true;
        model.Jump(sc);
        Tick(.30, far);
        Check(model.State == ActionState.Jump && model.Y == sc.Ground, "Reduced motion suppresses vertical travel");
        model.Calm = false;
        Tick(.85, far);
        model.Rest(sc);
        Tick(1.85, far);
        Check(model.State == ActionState.Sleep && model.Act(ActionState.Treat) && model.State == ActionState.Wake, "An interaction wakes a sleeping pet");
        Tick(.66, far);
        Check(model.State == ActionState.Treat, "The queued interaction plays after wake");

        static bool Same(Vector2 a, Vector2 b, float length) => MathF.Abs(Vector2.Distance(a,b)-length) < .015f;
        bool fixedBones = true;
        var actions = Enum.GetValues<ActionState>();
        foreach (var action in actions)
        for (int sample=0;sample<=180;sample++)
        {
            var t=sample/50.0;
            var b=RigBones.Solve(RigMotion.Aim(action,t,t,Math.Sin(3*t),Math.Cos(2*t),t*12,sample%2==0?1:-1,135,Math.Sin(4*t),false));
            fixedBones &= Same(b.ShoulderL,b.ShoulderR,36) &&
                Same(b.ShoulderL,b.ElbowL,RigBones.UpperArm) && Same(b.ShoulderR,b.ElbowR,RigBones.UpperArm) &&
                Same(b.ElbowL,b.WristL,RigBones.Forearm) && Same(b.ElbowR,b.WristR,RigBones.Forearm) &&
                Same(b.HipL,b.KneeL,RigBones.Thigh) && Same(b.HipR,b.KneeR,RigBones.Thigh) &&
                Same(b.KneeL,b.AnkleL,RigBones.Shin) && Same(b.KneeR,b.AnkleR,RigBones.Shin);
        }
        Check(fixedBones,$"Shoulders, arms and legs keep fixed proportions over {actions.Length*181} samples across {actions.Length} states");

        Check(sprites.Canonical.Size==new Size(384,384) && sprites.Canonical.GetPixel(0,0).A==0 &&
            sprites.Frames.Count==39 && sprites.MistFrames.Count==39 && sprites.Icon.Width>0,
            "All 78 reviewed RGBA 2D frames (39 Rose + 39 Mist) and the executable icon are embedded");
        using(var art=new PetRig(sprites.Canonical))
        using(var canvas=new Bitmap(384,384))
        using(var graphics=Graphics.FromImage(canvas))
        {
            var neutral=new Pose("idle",RigPose.Neutral,0);
            art.Render(graphics,neutral,Outfit.Rose,1);
            var actual=canvas.GetPixel(207,239);
            var reference=sprites.Canonical.GetPixel(205,239);
            int difference=Math.Abs(actual.R-reference.R)+Math.Abs(actual.G-reference.G)+Math.Abs(actual.B-reference.B);
            Check(actual.A>240 && difference<19,"The default pleats retain the canonical illustration texture");
            foreach(var top in Enum.GetValues<Garment>())
            foreach(var bottom in Enum.GetValues<Garment>())
            {
                graphics.Clear(Color.Transparent);
                art.Render(graphics,neutral,Outfit.Rose with {Top=top,Bottom=bottom,Accessory=Garment.Removed},1);
                bool covered=true;
                for(int y=163;y<=221;y+=2)covered &= canvas.GetPixel(196,y).A>242;
                Check(covered,$"No waist gap when matching {top} top with {bottom} bottom");
            }
            var jumpPose = new Pose("jump", RigMotion.Aim(ActionState.Jump, .35, .35, 0, 0, 0, 1, 0, 0, false), .35,
                new Live2DParameters(Active: true, ParamAngleX: 18, ParamAngleY: 10, ParamEyeLSmile: .9f, ParamEyeRSmile: .9f,
                    ParamMouthForm: 1f, ParamMouthOpenY: .85f, ParamHairBackL1: 12, ParamHairBackL2: 20, ParamHairBackL3: 28,
                    ParamHairBackR1: 10, ParamHairBackR2: 18, ParamHairBackR3: 26, ParamHairFlare: .9f, ParamSkirtSway: .7f, ParamSkirtFlare: .9f));
            graphics.Clear(Color.Transparent);
            art.Render(graphics, jumpPose, Outfit.Rose, 1);
            Check(jumpPose.Live.ToCubismMap().Count >= 20 && canvas.GetPixel(196, 175).A > 200,
                "Live2D soft-mesh deformer and Cubism parameter bus render deformed hair, skirt and expressions");
        }
        var physicsProbe = new Live2DPhysics();
        var liveA = physicsProbe.Step(.02, ActionState.Run, .2, .2, RigMotion.Aim(ActionState.Run, .2, .2, 0, 0, 1.5, 1, 140, 0, false), 100, 300, 1, 0, 0, 1, false);
        var liveB = physicsProbe.Step(.02, ActionState.Run, .22, .22, RigMotion.Aim(ActionState.Run, .22, .22, 0, 0, 1.8, 1, 140, 0, false), 105, 300, 1, 0, 0, 1, false);
        Check(liveA.Active && liveB.Active && MathF.Abs(liveB.ParamHairBackL3) + MathF.Abs(liveB.ParamSkirtSway) > .01f,
            "Live2D 2nd-order spring physics drives coupled twin-tail and skirt motion");
        // Verify VPet A_Start -> B_Loop -> C_End sequencer, template export, external pack load, strip slicing & SFW guard
        using (var vpetEngine = new SpriteGraphEngine(sprites.Frames, discoverExternal: false, mistFrames: sprites.MistFrames))
        {
            Check(vpetEngine.CanRenderRose && vpetEngine.CanRenderMist,
                "VPet engine loads both 39-frame built-in 2D packs (Rose & Mist Academy)");
            var seq = new VPetSequencer();
            var sStart = seq.Evaluate(vpetEngine.BuiltinPack, vpetEngine.BuiltinPack, new Pose("wave", RigPose.Neutral, .05, Age: .05));
            var sLoop = seq.Evaluate(vpetEngine.BuiltinPack, vpetEngine.BuiltinPack, new Pose("wave", RigPose.Neutral, .55, Age: .55));
            var sEnd = seq.Evaluate(vpetEngine.BuiltinPack, vpetEngine.BuiltinPack, new Pose("wave", RigPose.Neutral, 1.15, Age: 1.15));
            Check(sStart.Phase == VPetPhase.A_Start && sLoop.Phase == VPetPhase.B_Loop && sEnd.Phase == VPetPhase.C_End,
                "VPet GraphCore sequencer transitions cleanly across A_Start -> B_Loop -> C_End phases");

            var packTestRoot = output + ".vpet_test";
            if (Directory.Exists(packTestRoot)) Directory.Delete(packTestRoot, true);
            var exportedDir = vpetEngine.ExportTemplate(Path.Combine(packTestRoot, "TemplatePack"));
            using var reloadedPack = VPetPackLoader.TryLoadPack(exportedDir);
            Check(reloadedPack is not null && reloadedPack.Clips.Count == 13 && reloadedPack.TotalFrames >= 33 &&
                reloadedPack.Clips["wave"].Start.Count == 1 && reloadedPack.Clips["wave"].Loop.Count == 2 && reloadedPack.Clips["wave"].End.Count == 1,
                "VPet template pack exports and reloads all 13 core action states with A_Start/B_Loop/C_End sequences");

            // Horizontal PNG strip (PNGAnimation) slicing check: 4x 64x64 cells @ 75ms
            var stripDir = Path.Combine(packTestRoot, "StripPack");
            var stripLoop = Path.Combine(stripDir, "run", "B_Loop");
            Directory.CreateDirectory(stripLoop);
            File.WriteAllText(Path.Combine(stripDir, "pack.json"), "{\"id\":\"strip-test\",\"name\":\"Strip Test\",\"rating\":\"SFW\",\"baseSize\":64}");
            using (var strip = new Bitmap(256, 64, PixelFormat.Format32bppPArgb))
            using (var sg = Graphics.FromImage(strip))
            {
                sg.Clear(Color.FromArgb(255, 214, 129, 138));
                strip.Save(Path.Combine(stripLoop, "run_75_4.png"), ImageFormat.Png);
            }
            using var stripPack = VPetPackLoader.TryLoadPack(stripDir);
            Check(stripPack is not null && stripPack.TryGetClip("run", out var runClip) &&
                runClip.Loop.Count == 4 && runClip.Loop.All(f => f.DurationMs == 75 && f.Image.Width == 64 && f.Image.Height == 64),
                "VPet horizontal PNG strip format (name_ms_count.png) slices into individual frames cleanly");

            // Non-SFW rating guard check
            var blockedDir = Path.Combine(packTestRoot, "NonSfwPack");
            Directory.CreateDirectory(Path.Combine(blockedDir, "idle", "B_Loop"));
            File.WriteAllText(Path.Combine(blockedDir, "pack.json"), "{\"id\":\"blocked\",\"rating\":\"NSFW\"}");
            sprites.Canonical.Save(Path.Combine(blockedDir, "idle", "B_Loop", "01_125.png"), ImageFormat.Png);
            Check(VPetPackLoader.TryLoadPack(blockedDir) is null,
                "VPet pack loader enforces SFW rating guard and rejects non-SFW manifests");

            // Hot-reload discovery and rendering check
            int found = vpetEngine.ReloadPacks([packTestRoot]);
            bool selected = vpetEngine.SelectPack("lulu-rose-template");
            using var vpetCanvas = new Bitmap(384, 384, PixelFormat.Format32bppPArgb);
            using (var vg = Graphics.FromImage(vpetCanvas))
                vpetEngine.Render(vg, new Pose("idle", RigPose.Neutral, 0), 1f);
            Check(found >= 2 && selected && vpetEngine.UsingExternalPack && vpetCanvas.GetPixel(196, 175).A > 200,
                "VPet engine hot-reloads external Packs/ folders and renders selected external pack");
            Directory.Delete(packTestRoot, true);
        }
        CheckStandingArt(sprites, Check);
        using var pet = new PetWindow(sprites, new PetPreferences { Calm = false, Follow = true, Roam = true, ScreenX = .73 },
            persist: false, runLiveAnimation: false);
        IntPtr foreground = GetForegroundWindow();
        pet.ShowPet(animate: false);
        Application.DoEvents();
        Check(pet.Visible && IsWindowVisible(pet.Handle) && pet.SurfaceSize >= 184, "Real per-pixel layered window starts");
        var afterShow = GetForegroundWindow();
        if (foreground != afterShow) throw new InvalidOperationException($"Foreground changed while showing: {Name(foreground)} → {Name(afterShow)}; pet={Name(pet.Handle)}");
        Check(true, "Showing the pet does not steal foreground focus");
        using var snapshot = pet.Snapshot();
        int width = snapshot.Width;
        var solid = FindSolid(snapshot);
        var empty = new Point(5, 5);
        Check(snapshot.GetPixel(empty.X, empty.Y).A == 0 && snapshot.GetPixel(solid.X, solid.Y).A > 240, "Rendered buffer preserves transparent and opaque pixels");
        var clearScreen = pet.PointToScreen(empty);
        var solidScreen = pet.PointToScreen(solid);
        IntPtr clearHit = IntPtr.Zero, solidHit = IntPtr.Zero;
        for (int tryNo = 0; tryNo < 30; tryNo++)
        {
            Application.DoEvents();
            clearHit = WindowFromPoint(NativePoint.From(clearScreen));
            solidHit = WindowFromPoint(NativePoint.From(solidScreen));
            if (clearHit != pet.Handle && solidHit == pet.Handle) break;
            Thread.Sleep(20);
        }
        if (clearHit == pet.Handle || solidHit != pet.Handle)
        {
            GetWindowRect(pet.Handle, out var painted);
            throw new InvalidOperationException($"Hit test: pet={pet.Handle}, alpha 0 at {clearScreen} → {Name(clearHit)}, " +
                $"alpha 255 at {solidScreen} → {Name(solidHit)}. Bounds={painted}, topmost={pet.TopMost}.");
        }
        Check(true, "Native hit testing passes through clear pixel and hits the character");
        // Send button messages to the real overlay. They do not move the user's physical pointer.
        void Message(int id, Point p, int keys = 0) =>
            SendMessage(pet.Handle, id, (IntPtr)keys, (IntPtr)((p.X & 65535) | ((p.Y & 65535) << 16)));
        void Tap(Point p) { Message(0x0201, p, 1); Message(0x0202, p); }
        Tap(solid); Tap(solid);
        Check(pet.Model.State == ActionState.Jump, "Native double-click dispatch requests a jump");
        Step(pet, 1.1, far);
        var startY = pet.Model.Y;
        var startX = pet.Model.X;
        Message(0x0201, solid, 1);
        Message(0x0200, new Point(solid.X - 65, solid.Y - 95), 1);
        Check(pet.Model.State == ActionState.Drag && pet.Model.Y < startY - 60 && pet.Model.X < startX - 30,
            "Native mouse down and move trigger drag");
        Message(0x0202, solid);
        Check(pet.Model.State == ActionState.Drop, "Native mouse-up triggers gravity");
        Step(pet, 1.2, far);
        Check(pet.Model.State == ActionState.Idle && Math.Abs(pet.Model.Y - pet.CurrentScene().Ground) < 1,
            "Released overlay settles on work-area baseline");
        pet.ToggleVisibility();
        Check(!pet.Visible, "Window hides without exit");
        pet.ShowPet(animate: false);
        using(var restored=pet.Snapshot())
            Check(pet.Visible && restored.Width == width, "Window restores at unchanged scale");
        Point AtRig(Vector2 local)
        {
            var side=240*pet.CurrentScene().Scale;
            return new((int)Math.Round(pet.Model.X+(local.X-192)*side/384),(int)Math.Round(pet.Model.Y+(local.Y-347)*side/384));
        }
        var geo=RigBones.Solve(pet.Model.GetPose().Rig);
        Check(pet.TargetForTap(AtRig(geo.Neck+new Vector2(0,-37)))==ActionState.Pet &&
            pet.TargetForTap(AtRig(geo.Hip+new Vector2(0,-48)))==ActionState.Wave,
            "Motion-aware head and torso input zones map to Pet and Wave reactions");
        foreach (var sampleOutfit in new[] { Outfit.Rose, Outfit.Mist })
        {
            pet.Model.Place(pet.CurrentScene(), pet.Model.X);
            pet.ApplyOutfit(sampleOutfit);
            pet.Model.Act(ActionState.Play);
            Step(pet, .72, far);
            var ball = pet.SpriteEngine?.LastRenderedBall ?? throw new InvalidOperationException("The bounced ball was not rendered");
            var target = AtRig(new Vector2(ball.X, ball.Y));
            using var preview = new Bitmap(184, 184);
            using (var g = Graphics.FromImage(preview))
                pet.DrawPreview(g, sampleOutfit, new Rectangle(Point.Empty, preview.Size), forceBuiltin: true);
            Check(pet.TargetForTap(target) == ActionState.Play && pet.SpriteEngine?.LastRenderedBall == ball,
                $"The actual moving ball is clickable, and a static portrait does not disrupt its position ({sampleOutfit.Name})");
            var client = pet.PointToClient(target);
            Tap(client);
            Check(pet.Model.State == ActionState.Play && pet.Model.GetPose().Time == 0 && pet.Settings.Plays >= 1,
                $"Clicking the drawn ball starts another round and records it ({sampleOutfit.Name})");
        }
        pet.ApplyOutfit(Outfit.Rose);

        var demo = output + ".frames";
        Directory.CreateDirectory(demo);
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output))!);
        pet.ToggleVisibility();
        var preferences = new PetPreferences { Calm = false, Follow = true, Roam = true, TimerNotification = false, AutomaticExpressions = false };
        double focusTime = 0;
        using (var ctx = new PetContext(sprites, preferences, persist: false, animate: false, focusNow: () => focusTime))
        {
            Application.DoEvents();
            Check(ctx.TrayPresent && ctx.Window.Visible, "Normal app context starts window and notification icon");
            var p = new Point(ctx.Window.SurfaceSize / 2, ctx.Window.SurfaceSize / 2);
            SendMessage(ctx.Window.Handle, 0x0205, IntPtr.Zero, (IntPtr)(p.X | (p.Y << 16)));
            Application.DoEvents();
            Check(ctx.Menu.Visible && ctx.Window.MenuOpen, "Right click opens the real desktop context menu");
            ctx.Menu.Close();
            ToolStripMenuItem Item(string label) => ctx.Menu.Items.OfType<ToolStripMenuItem>().Single(i => i.Text == label);
            Item("摸摸头").PerformClick();
            Check(preferences.Pats==1 && ctx.Window.Model.State==ActionState.Pet,"Tray action pets the head and logs the interaction");
            Item("打招呼").PerformClick();
            Check(ctx.Window.Model.State==ActionState.Wave,"Tray action waves cleanly");
            Item("打个盹").PerformClick();
            Check(ctx.Window.Model.State==ActionState.Yawn,"Tray action begins yawn-to-sleep rest cycle");
            // Regression check: cursor still sitting right next to Lulu after closing menu must NOT wake her prematurely!
            var besidePet = new Point((int)ctx.Window.Model.X + 42, (int)ctx.Window.Model.Y - 80);
            ctx.Window.AdvanceForTest(.02, besidePet, cursorAllowed: false, automatic: false);
            Step(ctx.Window, 1.80, besidePet);
            Check(ctx.Window.Model.State == ActionState.Sleep,
                "Manual rest completes Yawn -> Sit -> Sleep without waking prematurely when cursor stays nearby");
            var focus=Item("专注计时");
            ToolStripMenuItem TimerItem(string label) => focus.DropDownItems.OfType<ToolStripMenuItem>().Single(i=>i.Text==label);
            var focusBefore=GetForegroundWindow();
            TimerItem("开始 25 分钟专注").PerformClick();
            Check(ctx.FocusStatus.StartsWith("专注 · 25:") && GetForegroundWindow()==focusBefore,"The focus timer starts without stealing focus");
            Check(ctx.Window.Model.Paused && !preferences.Paused && TimerItem("专注时保持安静").Checked,
                "A focus session quiets automatic movement without modifying the saved pause toggle");
            focusTime = 75;
            TimerItem("暂停计时").PerformClick();
            Check(ctx.FocusStatus == "专注已暂停 · 23:45" && ctx.TrayText.Contains("23:45") && TimerItem("继续计时").Enabled,
                "Pausing shows the frozen countdown in both the menu and tray tooltip");
            Check(!ctx.Window.Model.Paused, "Pausing the focus timer restores the underlying movement preference");
            focusTime = 2500;
            ctx.RefreshFocusForTest();
            Check(ctx.FocusStatus == "专注已暂停 · 23:45", "A paused timer does not expire while time passes");
            TimerItem("继续计时").PerformClick();
            focusTime += 5;
            ctx.RefreshFocusForTest();
            Check(ctx.FocusStatus == "专注 · 23:40", "Resuming counts from the exact paused duration");
            TimerItem("停止计时").PerformClick();
            Check(ctx.FocusStatus=="未开始" && !TimerItem("暂停计时").Enabled,"The focus timer can be cancelled");
            TimerItem("开始 50 分钟专注").PerformClick();
            Check(ctx.FocusStatus == "专注 · 50:00", "A fifty-minute focus session is available");
            focusTime += 3000;
            ctx.RefreshFocusForTest();
            Check(ctx.FocusStatus=="专注结束" && (ctx.Window.Model.State==ActionState.Wave || ctx.Window.Model.State==ActionState.Wake),
                "The completed timer updates status and cues a wave gesture (waking first if resting)");
            TimerItem("开始 5 分钟休息").PerformClick();
            ctx.Window.ToggleVisibility();
            focusTime += 300;
            ctx.RefreshFocusForTest();
            Check(ctx.FocusStatus == "休息结束" && !ctx.Window.Visible && ctx.TrayText.Contains("休息结束"),
                "A hidden pet finishes the timer without popping back onto the desktop");
            ctx.RefreshFocusForTest();
            Check(preferences.GetJournal().Lifetime.FocusSessions == 1 && preferences.GetJournal().Lifetime.Waves == 1,
                "Only completed focus counts once; rest and reminder gestures do not inflate the journal");
            Item("移回鼠标所在屏幕").PerformClick();
            Check(ctx.Window.Visible && Math.Abs(ctx.Window.Model.Y - ctx.Window.CurrentScene().Ground) < 1,
                "Tray recall restores the pet onto the cursor monitor");
            Item("跟随附近鼠标").PerformClick();
            Item("减少动态效果").PerformClick();
            Item("保持置顶").PerformClick();
            Check(!preferences.Follow && preferences.Calm && !preferences.Top && !ctx.Window.TopMost,
                "Menu toggles mouse follow, reduced motion and topmost");
            Item("暂停自动动作").PerformClick();
            Check(preferences.Paused && ctx.Window.Paused && ctx.Window.Model.Paused, "Quiet mode updates both runtime and saved preferences");
            Check(ctx.Menu.Items.OfType<ToolStripMenuItem>().Any(i => i.Text == "使用说明…"), "Tray exposes the usage guide");
            var old = ctx.Window.SurfaceSize;
            Item("大小").DropDownItems.OfType<ToolStripMenuItem>().Single(i => i.Text == "小").PerformClick();
            Check(ctx.Window.SurfaceSize < old, "Menu size changes the actual layered surface");
            var packSub = Item("序列帧动作包").DropDownItems.OfType<ToolStripMenuItem>().Select(i => i.Text).ToList();
            Check(packSub.Contains("重新扫描动作包") && packSub.Contains("导出内置序列帧模板包") && packSub.Contains("打开动作包文件夹"),
                "Context menu exposes VPet sprite pack switcher, hot reload and template exporter");

            Item("Lulu 小屋…").PerformClick();
            Application.DoEvents();
            var home = ctx.Companion ?? throw new InvalidOperationException("Companion room did not open");
            Item("Lulu 小屋…").PerformClick();
            Check(home.Visible && ReferenceEquals(ctx.Companion, home), "The companion room opens from the real tray menu and does not duplicate");
            var roomActions = new[] { ("treat", ActionState.Treat), ("play", ActionState.Play), ("dance", ActionState.Dance),
                ("pet", ActionState.Pet), ("wave", ActionState.Wave), ("rest", ActionState.Sleep) };
            foreach (var (key, state) in roomActions)
            {
                var button = home.ActionButton(key);
                Check(button.Visible && !string.IsNullOrEmpty(button.AccessibleName), $"Room action {key} has a focusable, labelled control");
                button.PerformClick();
                Check(ctx.Window.Model.State == state, $"Room action {key} dispatches to the real desktop overlay");
            }
            Check(home.CurrentToday.Contains("互动 9 次") && home.CurrentToday.Contains("专注 1 轮") &&
                home.CurrentMood.Contains("打盹") && preferences.GetJournal().Lifetime.Tried == 6,
                "The room shows real interactions, current mood, and the completed focus count");
            CaptureForm(home, output + ".companion.png");
            home.SelectStudioTab(1);
            Application.DoEvents();
            ctx.Window.Model.Place(ctx.Window.CurrentScene(), ctx.Window.Model.X);
            home.ActionButton("nod").PerformClick();
            Check(ctx.Window.Model.State == ActionState.Nod && home.CurrentMood.Contains("点头"),
                "The new studio gestures play on the real desktop character");
            home.SelectStudioTab(2);
            Application.DoEvents();
            home.ActionButton("face_surprise").PerformClick();
            Step(ctx.Window, .24, far);
            home.RefreshView();
            Check(ctx.Window.Model.State == ActionState.Nod && ctx.Window.ExpressionFrame.Dominant == FacialExpression.Surprised,
                "A live expression is an independent layer and does not restart or replace the ongoing action");
            CaptureForm(home, output + ".expression-studio.png");
            home.SelectStudioTab(0);
            home.Size = home.MinimumSize;
            Application.DoEvents();
            var lastButton = home.ActionButton("dance");
            var onScreen = home.RectangleToClient(lastButton.RectangleToScreen(lastButton.ClientRectangle));
            Check(home.ClientRectangle.Contains(onScreen) && lastButton.CanSelect,
                "Room actions remain reachable at the minimum supported window size");
            home.Close();
            Check(ctx.Companion is null && !home.Visible, "Closing the companion room leaves the pet running");
            Step(ctx.Window, 3.2, far);

            var reactionMenu = Item("表情").DropDownItems.OfType<ToolStripMenuItem>().ToList();
            var autoReaction = reactionMenu.Single(i => i.Text == "互动时自动表情");
            autoReaction.PerformClick();
            ctx.Window.Act(ActionState.Pet);
            Step(ctx.Window, .24, far);
            Check(preferences.AutomaticExpressions && ctx.Window.ExpressionFrame.Dominant == FacialExpression.Happy,
                "The optional automatic expression responds to accepted interactions");
            autoReaction.PerformClick();
            Step(ctx.Window, 3.2, far);
            ctx.Window.Model.Place(ctx.Window.CurrentScene(), ctx.Window.Model.X);

            Item("衣柜…").PerformClick();
            Application.DoEvents();
            var wardrobe=ctx.Wardrobe ?? throw new InvalidOperationException("Wardrobe did not open");
            Check(wardrobe.Visible && wardrobe.Tabs.TabCount==3 && !wardrobe.LoadChoice.Enabled,
                "The real wardrobe opens with both original tabs and the new collection");
            Item("衣柜…").PerformClick();
            Check(ReferenceEquals(wardrobe,ctx.Wardrobe),"Opening wardrobe twice reuses one window");
            ctx.Window.Model.Place(ctx.Window.CurrentScene(),ctx.Window.Model.X);
            ctx.Window.AdvanceForTest(0,far,false,false);
            var neutralPose=ctx.Window.Model.GetPose();
            var at=(ctx.Window.Model.X,ctx.Window.Model.Y);
            using var rosePreview=ctx.Window.Snapshot();
            wardrobe.MistChoice.PerformClick();
            using var bluePreview=ctx.Window.Snapshot();
            var w=bluePreview.Width;
            Check(preferences.Outfit==Outfit.Mist && ctx.Window.Model.GetPose()==neutralPose &&
                at==(ctx.Window.Model.X,ctx.Window.Model.Y) && bluePreview.Width==rosePreview.Width,
                "One-click preset changes the outfit without resetting the pose, position or size");
            var wardrobeQA=output+".wardrobe";
            Directory.CreateDirectory(wardrobeQA);
            rosePreview.Save(Path.Combine(wardrobeQA,"rose-pet.png"),ImageFormat.Png);
            bluePreview.Save(Path.Combine(wardrobeQA,"mist-pet.png"),ImageFormat.Png);
            int facePixels=0,faceDifferences=0,torsoDifferences=0;
            for(int y=(int)(w*.19);y<(int)(w*.289);y++)
                for(int x=(int)(w*.39);x<(int)(w*.61);x++)
                {
                    if(rosePreview.GetPixel(x,y).A>235)facePixels++;
                    if(rosePreview.GetPixel(x,y)!=bluePreview.GetPixel(x,y))faceDifferences++;
                }
            for(int y=(int)(w*.37);y<(int)(w*.51);y++)
                for(int x=(int)(w*.44);x<(int)(w*.56);x++)
                    if(rosePreview.GetPixel(x,y)!=bluePreview.GetPixel(x,y))torsoDifferences++;
            Check(facePixels>100 && faceDifferences==0 && torsoDifferences>100,
                $"The preset swaps visible clothing pixels while keeping face and hair identical ({facePixels}, {faceDifferences}, {torsoDifferences})");
            void CaptureWardrobe(string file)
            {
                Application.DoEvents();
                using var bitmap=new Bitmap(wardrobe.Width,wardrobe.Height);
                wardrobe.DrawToBitmap(bitmap,new Rectangle(Point.Empty,bitmap.Size));
                bitmap.Save(Path.Combine(wardrobeQA,file),ImageFormat.Png);
            }
            CaptureWardrobe("presets.png");
            wardrobe.Tabs.SelectedIndex=1;
            var mix=Outfit.Mist;
            foreach(var slot in Enum.GetValues<ClothingSlot>())
            {
                var picker=wardrobe.Selector(slot);
                Check(picker.Visible && picker.Items.Count==4 && picker.SelectedIndex==(int)Garment.Mist,
                    $"The {slot} picker lists all three styles and a removal option");
                wardrobe.ChoosePart(slot, Garment.Removed);
                mix=mix.With(slot,Garment.Removed);
                Check(preferences.Outfit==mix,$"Removing {slot} changes only that slot");
            }
            using(var basePreview=ctx.Window.Snapshot())
            {
                basePreview.Save(Path.Combine(wardrobeQA,"base-pet.png"),ImageFormat.Png);
                Check(basePreview.GetPixel(w/2,(int)(w*.44)).A>240 && basePreview.GetPixel(w/2,(int)(w*.56)).A>240,
                    "Removing outerwear keeps an opaque base top and shorts");
            }
            wardrobe.Selector(ClothingSlot.Top).SelectedIndex=(int)Garment.Mist;
            wardrobe.Selector(ClothingSlot.Bottom).SelectedIndex=(int)Garment.Rose;
            mix=mix.With(ClothingSlot.Top,Garment.Mist).With(ClothingSlot.Bottom,Garment.Rose);
            CaptureWardrobe("parts.png");
            wardrobe.Tabs.SelectedIndex=0;
            wardrobe.SaveChoice.PerformClick();
            ctx.Window.SelectPack("lulu-mist-template");
            wardrobe.RoseChoice.PerformClick();
            Check(preferences.Outfit==Outfit.Rose && preferences.ActivePack is null && preferences.SavedOutfit==mix && wardrobe.LoadChoice.Enabled,
                "Custom mixing is saved separately and choosing Rose preset clears external pack overrides");
            wardrobe.LoadChoice.PerformClick();
            Check(preferences.Outfit==mix,"The saved mix restores every slot, including removed items");
            wardrobe.Tabs.SelectedIndex = 2;
            wardrobe.FavoriteName.Text = "  雾蓝日常  ";
            wardrobe.FavoriteSave.PerformClick();
            Check(preferences.OutfitSlots[0] == new OutfitPreset("雾蓝日常", mix) && wardrobe.FavoriteApply.Enabled,
                "Saving a free named slot keeps all individual clothing choices");
            wardrobe.FavoriteName.Text = "外出搭配";
            wardrobe.FavoriteRename.PerformClick();
            Check(preferences.OutfitSlots[0] == new OutfitPreset("外出搭配", mix), "A named preset can be renamed without replacing its clothes");
            ctx.Window.ApplyOutfit(Outfit.Rose);
            wardrobe.FavoriteApply.PerformClick();
            Check(preferences.Outfit == mix && preferences.SavedOutfit == mix, "Named favorites reapply the outfit without disturbing the legacy saved mix");
            wardrobe.FavoriteSlots.SelectedIndex = 1;
            wardrobe.FavoriteName.Text = "玫瑰原装";
            ctx.Window.ApplyOutfit(Outfit.Rose);
            wardrobe.FavoriteSave.PerformClick();
            Check(preferences.OutfitSlots[1] == new OutfitPreset("玫瑰原装", Outfit.Rose) &&
                preferences.OutfitSlots[2] is null && !ctx.Window.SetOutfitSlot(4, null), "Collection slots are independent and bounded");
            Check(wardrobe.CurrentOutfitName == "玫瑰原装",
                "Wardrobe preview and its text stay in sync even when an outfit is changed outside the dialog");
            wardrobe.Tabs.SelectedIndex = 0;
            wardrobe.LaurelChoice.PerformClick();
            Check(preferences.Outfit == Outfit.Laurel && wardrobe.CurrentOutfitName == "月桂茶会" && wardrobe.LaurelChoice.AccessibleName?.Contains("已穿上") == true,
                "The third preset is reachable and selects the entire Laurel outfit");
            using (var laurelFrame = ctx.Window.Snapshot())
                laurelFrame.Save(Path.Combine(wardrobeQA, "laurel-pet.png"), ImageFormat.Png);
            CaptureWardrobe("presets.png");
            wardrobe.Tabs.SelectedIndex = 1;
            wardrobe.ChoosePart(ClothingSlot.Legwear, Garment.Mist);
            wardrobe.ChoosePart(ClothingSlot.Accessory, Garment.Rose);
            var laurelMix = Outfit.Laurel.With(ClothingSlot.Legwear, Garment.Mist).With(ClothingSlot.Accessory, Garment.Rose);
            Check(preferences.Outfit == laurelMix && wardrobe.CurrentOutfitName == "混搭",
                "Laurel pieces can be mixed with both older themes through the existing controls");
            wardrobe.Tabs.SelectedIndex = 2;
            wardrobe.FavoriteSlots.SelectedIndex = 2;
            wardrobe.FavoriteName.Text = "月桂混搭";
            wardrobe.FavoriteSave.PerformClick();
            ctx.Window.ApplyOutfit(Outfit.Rose);
            wardrobe.FavoriteApply.PerformClick();
            Check(preferences.OutfitSlots[2] == new OutfitPreset("月桂混搭", laurelMix) && preferences.Outfit == laurelMix,
                "A saved Laurel favorite reapplies both cross-theme pieces");
            CaptureWardrobe("collection.png");
            ctx.Window.ApplyOutfit(mix);
            var local=Path.Combine(wardrobeQA,"settings-test.json");
            Check(preferences.Save(local),"Outfit settings can be saved atomically");
            var roundTrip=PetPreferences.Load(local);
            Check(roundTrip.Outfit==mix && roundTrip.SavedOutfit==mix && roundTrip.Paused,"Current and saved outfits and quiet mode survive a settings reload");
            Check(roundTrip.OutfitSlots.SequenceEqual(preferences.OutfitSlots) &&
                roundTrip.GetJournal().Lifetime == preferences.GetJournal().Lifetime &&
                roundTrip.GetJournal().Days.Length == preferences.GetJournal().Days.Length,
                "Named favorites and the local journal survive save and reload");
            File.WriteAllText(local,"{\"Size\":184,\"Pats\":7,\"Treats\":2,\"Plays\":1}");
            var migrated = PetPreferences.Load(local);
            Check(migrated.Outfit == Outfit.Rose && migrated.GetJournal().Lifetime is { Pets: 7, Treats: 2, Plays: 1 }
                && migrated.OutfitSlots.All(slot => slot is null),
                "Old settings files preserve legacy counts and start with the original outfit and empty favorites");
            File.WriteAllText(local,"{\"Outfit\":{\"Top\":44,\"Bottom\":1}}");
            Check(PetPreferences.Load(local).Outfit==Outfit.Rose.With(ClothingSlot.Bottom,Garment.Mist),
                "Invalid garment values recover per slot rather than losing other choices");
            File.WriteAllText(local,"{\"Outfit\":{\"Top\":2,\"Bottom\":1,\"Legwear\":0,\"Shoes\":2,\"Accessory\":0}}");
            Check(PetPreferences.Load(local).Outfit == new Outfit(Garment.Removed, Garment.Mist, Garment.Rose, Garment.Removed, Garment.Rose),
                "Legacy numeric value 2 still means removed garments, not the new collection");
            ctx.Window.ApplyOutfit(Outfit.Mist);
            ctx.Window.Model.Wave();
            Step(ctx.Window,.55,far);
            using(var motionFrame=ctx.Window.Snapshot())
            {
                motionFrame.Save(Path.Combine(wardrobeQA,"mist-wave.png"),ImageFormat.Png);
                Check(ctx.Window.Model.State==ActionState.Wave && ctx.Window.Settings.Outfit==Outfit.Mist,
                    "New clothes follow the animation instead of replacing the rig with a static image");
            }
            wardrobe.Size=wardrobe.MinimumSize;
            wardrobe.Tabs.SelectedIndex=1;
            Application.DoEvents();
            Check(wardrobe.Selector(ClothingSlot.Accessory).Right<=wardrobe.Selector(ClothingSlot.Accessory).Parent!.ClientSize.Width,
                "All part selectors fit at the wardrobe minimum width");
            Item("Lulu 小屋…").PerformClick();
            Application.DoEvents();
            var reopenedRoom = ctx.Companion ?? throw new InvalidOperationException("Companion room did not reopen");
            Item("退出").PerformClick();
            Check(!ctx.TrayPresent && ctx.Window.IsDisposed && wardrobe.IsDisposed && reopenedRoom.IsDisposed,
                "Exit releases the companion room, wardrobe, pet window and tray icon");
        }
        pet.ShowPet(animate:false);
        VerifyLulu25(pet, output, checks, far);
        var trace=CreatePreview(pet,demo,far);
        pet.ToggleVisibility();
        File.WriteAllText(output, JsonSerializer.Serialize(new { ok = true, checks, trace }, new JsonSerializerOptions { WriteIndented = true }));
    }

    // Compare the actual renderer output, not just the model's ankle and wrist coordinates.
    private static void CheckStandingArt(SpriteBank sprites, Action<bool, string> check)
    {
        using var rig = new PetRig(sprites, discoverExternal: false);
        using var image = new Bitmap(384, 384, PixelFormat.Format32bppPArgb);
        using var graphics = Graphics.FromImage(image);
        var boots = Rectangle.FromLTRB(143, 273, 246, 348);
        var body = Rectangle.FromLTRB(118, 54, 257, 258);
        var full = new Rectangle(0, 0, image.Width, image.Height);
        var eyes = Rectangle.FromLTRB(176, 95, 225, 122);

        int[] Pixels(Rectangle box)
        {
            var pixels = new int[box.Width * box.Height];
            var bits = image.LockBits(box, ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
            try
            {
                for (int row = 0; row < box.Height; row++)
                    Marshal.Copy(bits.Scan0 + row * bits.Stride, pixels, row * box.Width, box.Width);
            }
            finally { image.UnlockBits(bits); }
            return pixels;
        }

        foreach (var outfit in new[] { Outfit.Rose, Outfit.Mist })
        {
            void Draw(Pose pose)
            {
                graphics.Clear(Color.Transparent);
                rig.Render(graphics, pose, outfit, 1);
                graphics.Flush();
            }

            var scene = new Scene(new Rectangle(0, 0, 1600, 900), 1);
            var motion = new PetMotion(new Random(7)) { Roam = false, Follow = false };
            motion.Place(scene);
            var neutral = motion.GetPose();
            Draw(neutral);
            var planted = Pixels(boots);
            check(rig.SpriteEngine?.LastFramePlacement?.Eyelids is not null && planted.Count(p => (uint)p >> 24 > 180) > 300,
                $"{outfit.Name}: original standing art and opaque boots are present");
            int[] open = Pixels(full);
            Draw(neutral with { Rig = neutral.Rig with { Blink = .5f } });
            int[] half = Pixels(full);
            Draw(neutral with { Rig = neutral.Rig with { Blink = 1f } });
            int[] closed = Pixels(full);
            bool confined = true;
            int halfChange = 0, finalChange = 0;
            for (int i = 0; i < open.Length; i++)
            {
                if (open[i] != half[i]) halfChange++;
                if (half[i] != closed[i]) finalChange++;
                if ((open[i] != half[i] || half[i] != closed[i]) && !eyes.Contains(i % 384, i / 384)) confined = false;
            }
            check(confined && halfChange > 32 && finalChange > 32, $"{outfit.Name}: half and full blink only change the actual eye painting");

            motion.Wave();
            bool fixedBoots = true, continuous = true;
            for (int i = 0; i < 115; i++)
            {
                if (i == 16 || i == 58)
                {
                    Draw(motion.GetPose());
                    var visible = Pixels(body);
                    motion.Act(i == 16 ? ActionState.Stretch : ActionState.Bow);
                    Draw(motion.GetPose());
                    continuous &= visible.AsSpan().SequenceEqual(Pixels(body));
                }
                if (i % 4 == 0 || i == 58)
                {
                    Draw(motion.GetPose());
                    fixedBoots &= planted.AsSpan().SequenceEqual(Pixels(boots));
                }
                for (int tick = 0; tick < 2; tick++)
                    motion.Tick(1d / 60, scene, new Point(9999, 9999), false, false);
            }
            check(continuous, $"{outfit.Name}: interrupting wave and stretch retains the displayed body on the switch frame");
            check(fixedBoots, $"{outfit.Name}: visible lower legs and shoes remain pixel-registered throughout the standing relay");
        }
    }

    private static void VerifyLulu25(PetWindow pet, string output, List<string> checks, Point far)
    {
        void Check(bool pass, string name)
        {
            if (!pass) throw new InvalidOperationException(name);
            checks.Add(name);
        }
        var scene = pet.CurrentScene();
        var pin = scene.Area.Left + scene.Area.Width * .53;
        var dir = output + ".showcase25";
        Directory.CreateDirectory(dir);
        void Neutral()
        {
            pet.Model.Place(scene, pin);
            pet.AdvanceForTest(0, far, false, false);
        }
        var themes = new[] { (Outfit.Rose, "rose"), (Outfit.Mist, "mist"), (Outfit.Laurel, "laurel") };
        var gestures = new[] { (ActionState.Nod, .28, "nod"), (ActionState.Stretch, .82, "stretch"), (ActionState.Bow, .62, "bow") };
        var faces = new[] { (FacialExpression.Happy, "happy"), (FacialExpression.Surprised, "surprise"),
            (FacialExpression.Shy, "shy"), (FacialExpression.Sleepy, "sleepy") };
        foreach (var (outfit, theme) in themes)
        {
            pet.ApplyOutfit(outfit);
            Neutral();
            using var neutral = pet.Snapshot();
            neutral.Save(Path.Combine(dir, theme + "-idle.png"), ImageFormat.Png);
            foreach (var (action, peak, key) in gestures)
            {
                Neutral();
                Check(pet.Model.Act(action), $"{theme}: {key} can start from idle");
                Bitmap? peakSample = null;
                int firstBlank = -1;
                double maxShift = 0, displacement = 0, footShift = 0;
                float narrowestKnees = float.MaxValue;
                var prior = pet.Model.GetPose().Rig;
                var standing = RigBones.Solve(prior);
                for (int frame = 1; frame <= 156; frame++)
                {
                    if (frame % 16 == 0) Application.DoEvents();
                    const double dt = 1.0 / 60;
                    pet.AdvanceForTest(dt, far, false, false);
                    var current = pet.Model.GetPose().Rig;
                    var joints = RigBones.Solve(current);
                    footShift = Math.Max(footShift, Math.Max(Vector2.Distance(standing.AnkleL, joints.AnkleL),
                        Vector2.Distance(standing.AnkleR, joints.AnkleR)));
                    narrowestKnees = Math.Min(narrowestKnees, joints.KneeR.X - joints.KneeL.X);
                    maxShift = Math.Max(maxShift, Math.Max(Math.Abs(current.LeftArm - prior.LeftArm), Math.Abs(current.RightArm - prior.RightArm)));
                    prior = current;
                    displacement = Math.Max(displacement, Math.Abs(pin - pet.Model.X) + Math.Abs(scene.Ground - pet.Model.Y));
                    if (frame % 8 != 0 && frame != (int)Math.Round(peak / dt)) continue;
                    using var stage = pet.Snapshot();
                    if (Coverage(stage) < 180 && firstBlank < 0) firstBlank = frame;
                    if (frame == (int)Math.Round(peak / dt)) peakSample = (Bitmap)stage.Clone();
                }
                using var saved = peakSample ?? throw new InvalidOperationException("Missing gesture sample: " + key);
                saved.Save(Path.Combine(dir, theme + "-" + key + ".png"), ImageFormat.Png);
                Check(firstBlank == -1 && displacement < 1 && maxShift < 18 && pet.Model.State == ActionState.Idle &&
                    DifferentPixels(neutral, saved, Rectangle.Intersect(new Rectangle(0,0,neutral.Width,neutral.Height), new(0,0,saved.Width,saved.Height))) > 200,
                    $"{theme}: {key} has a distinct pose, planted anchor, smooth arm steps, no blank sampled frame, and returns to idle");
                Check(footShift <= 3.5 && narrowestKnees > 9,
                    $"{theme}: {key} keeps separate knees and level ankles (max ankle drift {footShift:0.00} logical px; min knee spacing {narrowestKnees:0.00})");
            }

            var crop = new Rectangle((int)(neutral.Width * .39), (int)(neutral.Height * .17),
                (int)(neutral.Width * .23), (int)(neutral.Height * .19));
            var faceImages = new List<Bitmap>();
            try
            {
                foreach (var (expression, key) in faces)
                {
                    Neutral();
                    Step(pet, .32, far);
                    using var baseline = pet.Snapshot();
                    Neutral();
                    pet.ShowExpression(expression);
                    Step(pet, .32, far);
                    var rendered = pet.Snapshot();
                    faceImages.Add(rendered);
                    rendered.Save(Path.Combine(dir, theme + "-" + key + ".png"), ImageFormat.Png);
                    Check(pet.ExpressionFrame is { IsActive: true, Weight: > .45f } && pet.ExpressionFrame.Dominant == expression &&
                        DifferentPixels(baseline, rendered, crop) >= 22 && rendered.GetPixel(4,4).A == 0,
                        $"{theme}: {key} visibly changes facial pixels without filling click-through background");
                    Step(pet, 3.6, far);
                    Check(!pet.ExpressionFrame.IsActive, $"{theme}: {key} settles back to neutral");
                }
                for (int i = 0; i < faceImages.Count; i++)
                for (int j = i + 1; j < faceImages.Count; j++)
                    Check(DifferentPixels(faceImages[i], faceImages[j], crop) >= 14,
                        $"{theme}: {faces[i].Item2} and {faces[j].Item2} look different in the face crop");
            }
            finally { foreach (var bmp in faceImages) bmp.Dispose(); }
        }
        pet.ApplyOutfit(Outfit.Laurel);
        Neutral();
        pet.ShowExpression(FacialExpression.Happy);
        Step(pet, .30, far);
        pet.ShowExpression(FacialExpression.Shy);
        var interrupted = pet.ExpressionFrame;
        Step(pet, .30, far);
        Check(interrupted.IsActive && interrupted.Happy > 0 && pet.ExpressionFrame.Dominant == FacialExpression.Shy,
            "Switching expressions during playback blends from the displayed expression, without a neutral flash");
        Step(pet, 3.6, far);
        pet.Settings.Calm = true;
        pet.ApplyPreferences();
        Neutral();
        pet.ShowExpression(FacialExpression.Sleepy);
        Step(pet, .40, far);
        Check(pet.ExpressionFrame is { IsActive: true, CueMotion: 0f } && pet.Model.GetPose().ReducedMotion,
            "Reduced motion keeps an expression but does not move its cue");
        Step(pet, 3.6, far);
        pet.Settings.Calm = false;
        pet.ApplyPreferences();
        pet.ApplyOutfit(Outfit.Rose);

        static int Coverage(Bitmap bitmap)
        {
            int count = 0;
            for (int y = 0; y < bitmap.Height; y += 4)
            for (int x = 0; x < bitmap.Width; x += 4)
                if (bitmap.GetPixel(x, y).A > 180) count++;
            return count;
        }
        static int DifferentPixels(Bitmap a, Bitmap b, Rectangle area)
        {
            int count = 0;
            for (int y = area.Top; y < area.Bottom; y++)
            for (int x = area.Left; x < area.Right; x++)
                if (a.GetPixel(x,y) != b.GetPixel(x,y)) count++;
            return count;
        }
    }

    private static void CaptureForm(Form form, string file)
    {
        Application.DoEvents();
        using var bitmap = new Bitmap(form.Width, form.Height);
        form.DrawToBitmap(bitmap, new Rectangle(Point.Empty, bitmap.Size));
        bitmap.Save(file, ImageFormat.Png);
    }

    private static Point FindSolid(Bitmap snap)
    {
        int x = snap.Width / 2, y = snap.Height / 2 - 20;
        for (int i = 0; i < 60; i++)
            if (snap.GetPixel(x, y + i).A > 240) return new Point(x, y + i);
        throw new InvalidDataException("A full-alpha character pixel was not found.");
    }

    private static void Step(PetWindow pet, double seconds, Point point)
    {
        for (int i = 0; i < (int)Math.Round(seconds * 25); i++)
        {
            if (i % 25 == 24) Application.DoEvents();
            pet.AdvanceForTest(.04, point, true, false);
        }
    }

    private static List<object> CreatePreview(PetWindow pet, string directory, Point far)
    {
        var result = new List<object>();
        var scene = pet.CurrentScene();
        var origin = scene.Area.Left + scene.Area.Width * .50;
        var ground = scene.Ground;
        var scale = scene.Scale;
        var snippet = "";
        var i = 0;
        void Mark(string label)
        {
            snippet = label;
            pet.Model.Place(scene, origin);
            pet.AdvanceForTest(.02, far, false, false);
        }
        void Segment(int frames, Func<int, Point> target, Action<int>? input = null)
        {
            for (int k = 0; k < frames; k++)
            {
                if (k % 12 == 0) Application.DoEvents();
                input?.Invoke(k);
                pet.AdvanceForTest(.05, target(k), true, false);
                using var snap = pet.Snapshot();
                var name = $"{i++:D4}.png";
                snap.Save(Path.Combine(directory, name), ImageFormat.Png);
                result.Add(new
                {
                    name, snippet, x = Math.Round((pet.Model.X - origin) / scale),
                    y = Math.Round((pet.Model.Y-ground)/scale), state = pet.Model.State.ToString(), pose = pet.Model.GetPose().Frame
                });
            }
        }
        Mark("look");
        Segment(37, k => k < 8 ? far : k < 20 ? new((int)(origin - 60*scale), (int)(ground - 100*scale)) :
            k < 29 ? new((int)origin, (int)(ground - 192*scale)) : new((int)(origin+59*scale),(int)(ground-108*scale)));
        Mark("run");
        Segment(45, k => k < 3 ? far : new((int)(origin + 170*scale), (int)(ground - 98*scale)));
        Mark("wave");
        Segment(27, _ => far, k => { if (k == 3) pet.Model.Wave(); });
        Mark("jump");
        Segment(30, _ => far, k => { if (k == 3) pet.Model.Jump(scene); });
        Mark("drag");
        Segment(42, _ => far, k =>
        {
            if (k >= 3 && k < 22) pet.Model.DragTo(scene, origin + 36 * scale * Math.Sin((k - 3) / 18.0 * Math.PI),
                ground - 112 * scale * Math.Min(1, (k - 3) / 9.0));
            else if (k == 22) pet.Model.Release(scene);
        });
        Mark("sleep");
        Segment(56, k => k < 44 ? far : new((int)(origin + 32 * scale), (int)(ground - 110 * scale)),
            k => { if (k == 3) pet.Model.Rest(scene); });
        Mark("pet");
        Segment(35, _ => far, k => { if (k == 3) pet.Model.Act(ActionState.Pet); });
        Mark("treat");
        Segment(43, _ => far, k => { if (k == 3) pet.Model.Act(ActionState.Treat); });
        Mark("play");
        Segment(56, _ => far, k => { if (k == 3) pet.Model.Act(ActionState.Play); });
        Mark("dance");
        Segment(71, _ => far, k => { if (k == 3) pet.Model.Act(ActionState.Dance); });
        pet.ApplyOutfit(Outfit.Laurel);
        Mark("nod");
        Segment(28, _ => far, k => { if (k == 3) pet.Model.Act(ActionState.Nod); });
        Mark("stretch");
        Segment(46, _ => far, k => { if (k == 3) pet.Model.Act(ActionState.Stretch); });
        Mark("bow");
        Segment(32, _ => far, k => { if (k == 3) pet.Model.Act(ActionState.Bow); });
        foreach (var (expression, label) in new[]
        {
            (FacialExpression.Happy, "face_happy"), (FacialExpression.Surprised, "face_surprise"),
            (FacialExpression.Shy, "face_shy"), (FacialExpression.Sleepy, "face_sleepy")
        })
        {
            Mark(label);
            Segment(53, _ => far, k => { if (k == 3) pet.ShowExpression(expression); });
        }
        return result;
    }

    [StructLayout(LayoutKind.Sequential)]
    private readonly record struct NativePoint(int X, int Y)
    {
        public static NativePoint From(Point point) => new(point.X, point.Y);
    }

    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr hwnd);
    [DllImport("user32.dll")] private static extern IntPtr WindowFromPoint(NativePoint p);
    [DllImport("user32.dll")] private static extern IntPtr SendMessage(IntPtr hwnd, int msg, IntPtr w, IntPtr l);
    [StructLayout(LayoutKind.Sequential)] private readonly record struct Edges(int Left, int Top, int Right, int Bottom);
    [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr hwnd, out Edges edges);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassName(IntPtr hwnd, System.Text.StringBuilder text, int maxCount);
    private static string Name(IntPtr h)
    {
        var buffer = new System.Text.StringBuilder(200);
        GetClassName(h, buffer, buffer.Capacity);
        return $"{h} / {buffer}";
    }
}
