using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace LuluPet;

internal sealed class PetContext : ApplicationContext
{
    private readonly PetWindow pet;
    private readonly NotifyIcon tray;
    private readonly ContextMenuStrip menu;
    private WardrobeForm? wardrobe;
    private CompanionForm? companion;
    private Outfit? shownCompanionOutfit;
    private readonly System.Windows.Forms.Timer companionTimer = new() { Interval = 750 };
    private readonly ToolStripMenuItem packsMenu;
    internal WardrobeForm? Wardrobe => wardrobe;
    internal CompanionForm? Companion => companion;
    private readonly ToolStripMenuItem visibility, follow, roam, calm, topmost, pause;
    private readonly ToolStripMenuItem focusStatus, pauseFocus, stopFocus, record, notify, focusQuiet, autoExpressions;
    private readonly System.Windows.Forms.Timer focusTimer = new() { Interval=550 };
    private readonly Func<double> focusNow;
    private readonly FocusCountdown countdown = new();
    private readonly Dictionary<int, ToolStripMenuItem> sizes = [];

    internal PetWindow Window => pet;
    internal ContextMenuStrip Menu => menu;
    internal bool TrayPresent => tray.Visible;

    public PetContext(SpriteBank sprites, PetPreferences preferences, bool persist = true, bool animate = true, Func<double>? focusNow = null)
    {
        var clock = Stopwatch.StartNew();
        this.focusNow = focusNow ?? (() => clock.Elapsed.TotalSeconds);
        pet = new PetWindow(sprites, preferences, persist, runLiveAnimation: animate);
        menu = new ContextMenuStrip { ShowImageMargin = false, ShowCheckMargin = true };
        visibility = Add(menu.Items, $"隐藏 {Program.PetName}", pet.ToggleVisibility);
        Add(menu.Items, "Lulu 小屋…", OpenCompanion);
        Add(menu.Items, "衣柜…", OpenWardrobe);
        packsMenu = new ToolStripMenuItem("序列帧动作包");
        menu.Items.Add(packsMenu);
        pause = Add(menu.Items, "暂停自动动作", () => pet.Paused = !pet.Paused);
        menu.Items.Add(new ToolStripSeparator());
        Add(menu.Items, "打招呼", pet.Wave);
        Add(menu.Items, "跳一下", pet.Jump);
        Add(menu.Items, "摸摸头", () => pet.Act(ActionState.Pet));
        Add(menu.Items, "打个盹", pet.Rest);
        var play = new ToolStripMenuItem("更多互动");
        Add(play.DropDownItems, "给点心", () => pet.Act(ActionState.Treat));
        Add(play.DropDownItems, "玩弹跳球", () => pet.Act(ActionState.Play));
        Add(play.DropDownItems, "跳个舞", () => pet.Act(ActionState.Dance));
        menu.Items.Add(play);
        var gestures = new ToolStripMenuItem("动作");
        Add(gestures.DropDownItems, "点头回应", () => pet.Act(ActionState.Nod));
        Add(gestures.DropDownItems, "伸个懒腰", () => pet.Act(ActionState.Stretch));
        Add(gestures.DropDownItems, "鞠躬致意", () => pet.Act(ActionState.Bow));
        menu.Items.Add(gestures);
        var reactions = new ToolStripMenuItem("表情");
        Add(reactions.DropDownItems, "开心", () => pet.ShowExpression(FacialExpression.Happy));
        Add(reactions.DropDownItems, "惊讶", () => pet.ShowExpression(FacialExpression.Surprised));
        Add(reactions.DropDownItems, "害羞", () => pet.ShowExpression(FacialExpression.Shy));
        Add(reactions.DropDownItems, "困倦", () => pet.ShowExpression(FacialExpression.Sleepy));
        reactions.DropDownItems.Add(new ToolStripSeparator());
        autoExpressions = Add(reactions.DropDownItems, "互动时自动表情", () =>
        {
            preferences.AutomaticExpressions = !preferences.AutomaticExpressions;
            pet.ApplyPreferences();
        });
        autoExpressions.CheckOnClick = true;
        autoExpressions.Checked = preferences.AutomaticExpressions;
        menu.Items.Add(reactions);
        var focus=new ToolStripMenuItem("专注计时");
        focusStatus=new ToolStripMenuItem("未开始") {Enabled=false};focus.DropDownItems.Add(focusStatus);
        Add(focus.DropDownItems,"开始 25 分钟专注",()=>StartFocus(25,"专注"));
        Add(focus.DropDownItems,"开始 50 分钟专注",()=>StartFocus(50,"专注"));
        Add(focus.DropDownItems,"开始 5 分钟休息",()=>StartFocus(5,"休息"));
        pauseFocus=Add(focus.DropDownItems, "暂停计时", ToggleFocusPause);
        stopFocus=Add(focus.DropDownItems,"停止计时",StopFocus);
        notify=Add(focus.DropDownItems,"结束时发通知",()=>{preferences.TimerNotification=!preferences.TimerNotification;pet.ApplyPreferences();UpdateFocus();});
        focusQuiet=Add(focus.DropDownItems,"专注时保持安静",()=>{preferences.FocusQuiet=!preferences.FocusQuiet;pet.ApplyPreferences();UpdateFocus();});
        menu.Items.Add(focus);
        record=new ToolStripMenuItem {Enabled=false};menu.Items.Add(record);
        menu.Items.Add(new ToolStripSeparator());
        follow = Add(menu.Items, "跟随附近鼠标", () => { preferences.Follow = !preferences.Follow; pet.ApplyPreferences(); });
        roam = Add(menu.Items, "自动散步", () => { preferences.Roam = !preferences.Roam; pet.ApplyPreferences(); });
        calm = Add(menu.Items, "减少动态效果", () => { preferences.Calm = !preferences.Calm; pet.ApplyPreferences(); });
        topmost = Add(menu.Items, "保持置顶", () => { preferences.Top = !preferences.Top; pet.ApplyPreferences(); });
        var sizeMenu = new ToolStripMenuItem("大小");
        foreach (var (label, size) in new[] { ("小", 184), ("中", 240), ("大", 310) })
            sizes.Add(size, Add(sizeMenu.DropDownItems, label, () => { preferences.Size = size; pet.ApplyPreferences(); }));
        menu.Items.Add(sizeMenu);
        Add(menu.Items, "移回鼠标所在屏幕", pet.Recall);
        menu.Items.Add(new ToolStripSeparator());
        Add(menu.Items, "使用说明…", ShowGuide);
        Add(menu.Items, "退出", ExitThread);
        menu.Opening += (_, _) =>
        {
            visibility.Text = (pet.Visible ? "隐藏 " : "显示 ") + Program.PetName;
            pause.Checked = pet.Paused;
            autoExpressions.Checked = preferences.AutomaticExpressions;
            follow.Checked = preferences.Follow; roam.Checked = preferences.Roam;
            calm.Checked = preferences.Calm; topmost.Checked = preferences.Top;
            foreach (var pair in sizes) pair.Value.Checked = preferences.Size == pair.Key;
            record.Text=$"今日互动：{preferences.GetJournal().On(DateOnly.FromDateTime(DateTime.Now)).Interactions} 次";
            RebuildPacksMenu();
            UpdateFocus();
            pet.MenuOpen = true;
        };
        menu.Closed += (_, _) => pet.MenuOpen = false;
        pet.MenuRequested += (_, point) => menu.Show(point);
        tray = new NotifyIcon
        {
            Text = Program.PetName + " · 左键显示／隐藏，右键菜单",
            Icon = sprites.Icon,
            ContextMenuStrip = menu,
            Visible = true
        };
        tray.MouseClick += (_, e) => { if (e.Button == MouseButtons.Left) pet.ToggleVisibility(); };
        focusTimer.Tick+=(_,_)=>UpdateFocus();
        companionTimer.Tick+=(_,_)=>RefreshCompanion();
        pet.OutfitChanged += (_, _) => RefreshCompanion();
        UpdateFocus();
        pet.ShowPet(animate);
    }

    private static void ShowGuide() => MessageBox.Show(
        "单击上半部摸摸头，单击身体打招呼；双击跳跃，按住可拖动。\n\n"
        + "「Lulu 小屋」有互动、动作、表情；「衣柜」可换上月桂茶会或收藏三套搭配。\n\n"
        + "右键角色或任务栏通知区域的图标打开菜单。找不到角色时，选择「移回鼠标所在屏幕」。\n\n"
        + "退出请用菜单里的「退出」；临时隐藏不会结束专注计时。",
        Program.Title, MessageBoxButtons.OK, MessageBoxIcon.Information);

    private void OpenCompanion()
    {
        if (companion is { IsDisposed: false }) { companion.Activate(); return; }
        companion = new CompanionForm(
            (g, bounds) => pet.DrawPreview(g, pet.Settings.Outfit, bounds, forceBuiltin: true),
            GetCompanionView, RunCompanionAction, pet.Icon!);
        shownCompanionOutfit = null;
        companion.FormClosed += (_, _) => { companionTimer.Stop(); companion = null; };
        companion.Show();
        RefreshCompanion();
        companionTimer.Start();
    }

    private void RefreshCompanion()
    {
        if (companion is not { IsDisposed: false } open) return;
        if (shownCompanionOutfit != pet.Settings.Outfit)
        {
            open.RefreshPortrait(pet.Settings.Outfit.Top);
            shownCompanionOutfit = pet.Settings.Outfit;
        }
        open.RefreshView();
    }

    private void RunCompanionAction(string key)
    {
        switch (key)
        {
            case "pet": pet.Act(ActionState.Pet); break;
            case "treat": pet.Act(ActionState.Treat); break;
            case "play": pet.Act(ActionState.Play); break;
            case "dance": pet.Act(ActionState.Dance); break;
            case "wave": pet.Wave(); break;
            case "rest": pet.Rest(); break;
            case "nod": pet.Act(ActionState.Nod); break;
            case "stretch": pet.Act(ActionState.Stretch); break;
            case "bow": pet.Act(ActionState.Bow); break;
            case "face_happy": pet.ShowExpression(FacialExpression.Happy); break;
            case "face_surprise": pet.ShowExpression(FacialExpression.Surprised); break;
            case "face_shy": pet.ShowExpression(FacialExpression.Shy); break;
            case "face_sleepy": pet.ShowExpression(FacialExpression.Sleepy); break;
        }
    }

    private CompanionView GetCompanionView()
    {
        var journal = pet.Settings.GetJournal();
        var today = journal.On(DateOnly.FromDateTime(DateTime.Now));
        var all = journal.Lifetime;
        var mood = !pet.Visible ? "已隐藏在托盘" : pet.Model.State switch
        {
            ActionState.Treat => "在吃点心",
            ActionState.Play => "正在玩球",
            ActionState.Dance => "正在跳舞",
            ActionState.Wave => "在打招呼",
            ActionState.Pet => "开心地眯起眼睛",
            ActionState.Sleep or ActionState.Sit or ActionState.Yawn => "正在打盹",
            ActionState.Wake => "刚刚醒来",
            ActionState.Run => "在桌面小跑",
            ActionState.Drag => "被你提了起来",
            ActionState.Nod => "正在点头回应",
            ActionState.Stretch => "在伸懒腰",
            ActionState.Bow => "在鞠躬致意",
            _ => pet.Model.Paused ? "安静陪伴中" : "在桌面等你"
        };
        if (pet.Visible && pet.ExpressionFrame is { IsActive: true } face)
        {
            mood = face.Dominant switch
            {
                FacialExpression.Happy => "露出开心的笑眼",
                FacialExpression.Surprised => "睁大了眼睛",
                FacialExpression.Shy => "害羞得脸红",
                FacialExpression.Sleepy => "困得眯起眼睛",
                _ => mood
            };
        }
        return new(
            mood,
            $"今日：互动 {today.Interactions} 次 · 专注 {today.FocusSessions} 轮\n摸头 {today.Pets} · 点心 {today.Treats} · 玩球 {today.Plays}",
            $"累计：互动 {all.Interactions} 次 · 专注 {all.FocusSessions} 轮\n最近有记录：{journal.Days.Length} 天",
            pet.JournalSaveFailed ? "记录暂存在内存，未能写入本机。" :
                all.Tried == 6 ? "六种互动都体验过了" : $"已体验 {all.Tried} / 6 种互动");
    }

    private void OpenWardrobe()
    {
        if(wardrobe is { IsDisposed: false }) { wardrobe.Activate(); return; }
        wardrobe=new WardrobeForm(pet);
        wardrobe.FormClosed+=(_,_)=>wardrobe=null;
        wardrobe.Show();
    }

    private void RebuildPacksMenu()
    {
        packsMenu.DropDownItems.Clear();
        var engine = pet.SpriteEngine;
        if (engine is not null)
        {
            foreach (var pack in engine.AvailablePacks)
            {
                var id = pack.Id;
                var label = pack.IsBuiltin ? pack.Name : $"{pack.Name}（{pack.TotalFrames} 帧）";
                var item = Add(packsMenu.DropDownItems, label, () => pet.SelectPack(id));
                item.Checked = id switch
                {
                    VPetPackLoader.BuiltinPackId => pet.Settings.Outfit == Outfit.Rose && !engine.UsingExternalPack,
                    VPetPackLoader.BuiltinMistPackId => pet.Settings.Outfit == Outfit.Mist,
                    _ => pet.Settings.Outfit == Outfit.Rose && string.Equals(engine.ActivePack.Id, id, StringComparison.OrdinalIgnoreCase)
                };
            }
            packsMenu.DropDownItems.Add(new ToolStripSeparator());
        }
        Add(packsMenu.DropDownItems, "重新扫描动作包", () =>
        {
            PackAction(() =>
            {
                int count = pet.ReloadPacks();
                tray.ShowBalloonTip(2000, Program.Title, $"已重新扫描序列帧目录，发现 {count} 个外部动作包。", ToolTipIcon.Info);
            });
        });
        Add(packsMenu.DropDownItems, "导出内置序列帧模板包", () =>
        {
            PackAction(() =>
            {
                var exported = pet.ExportTemplatePack();
                if (exported is not null)
                    tray.ShowBalloonTip(2600, Program.Title, $"已导出 VPet 模板包到：\n{exported}", ToolTipIcon.Info);
            });
        });
        Add(packsMenu.DropDownItems, "打开动作包文件夹", () =>
        {
            PackAction(() =>
            {
                var dir = VPetPackLoader.PreferredPacksDirectory();
                Directory.CreateDirectory(dir);
                Process.Start(new ProcessStartInfo("explorer.exe", dir) { UseShellExecute = true });
            });
        });
    }

    private void PackAction(System.Action action)
    {
        try { action(); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or Win32Exception or InvalidOperationException)
        {
            tray.ShowBalloonTip(2600, Program.Title, "动作包文件无法访问，请检查目录是否可读写。", ToolTipIcon.Warning);
        }
    }
    internal void RefreshFocusForTest() => UpdateFocus();
    internal string FocusStatus=>focusStatus.Text??"";
    internal string TrayText => tray.Text;
    private void StartFocus(int minutes, string label)
    {
        countdown.Start(minutes, label, focusNow());
        UpdateFocus();
        focusTimer.Start();
    }

    private void StopFocus()
    {
        countdown.Stop();
        focusTimer.Stop();
        UpdateFocus();
    }

    private void ToggleFocusPause()
    {
        UpdateFocus();
        countdown.TogglePause(focusNow());
        if (countdown.Phase == FocusPhase.Running) focusTimer.Start();
        else focusTimer.Stop();
        UpdateFocus();
    }

    private void UpdateFocus()
    {
        var now = focusNow();
        if (countdown.CompleteIfDue(now))
        {
            focusTimer.Stop();
            if (countdown.Label == "专注") pet.RecordInteraction(CompanionEvent.Focus);
            if (pet.Visible) pet.WaveReminder();
            if (pet.Settings.TimerNotification)
                tray.ShowBalloonTip(2400, Program.Title, $"{countdown.Label}结束。", ToolTipIcon.Info);
        }
        notify.Checked = pet.Settings.TimerNotification;
        focusQuiet.Checked = pet.Settings.FocusQuiet;
        pet.SetFocusQuiet(pet.Settings.FocusQuiet && countdown.Phase == FocusPhase.Running && countdown.Label == "专注");
        pauseFocus.Enabled = stopFocus.Enabled = countdown.Active;
        pauseFocus.Text = countdown.Phase == FocusPhase.Paused ? "继续计时" : "暂停计时";
        var status = countdown.Status(now);
        focusStatus.Text = status;
        var tip = countdown.Phase == FocusPhase.Idle
            ? Program.PetName + " · 左键显示／隐藏，右键菜单"
            : Program.PetName + " · " + status;
        if (tray.Text != tip) tray.Text = tip;
    }

    private static ToolStripMenuItem Add(ToolStripItemCollection target, string label, System.Action action)
    {
        var item = new ToolStripMenuItem(label);
        item.Click += (_, _) => action();
        target.Add(item);
        return item;
    }

    protected override void ExitThreadCore()
    {
        tray.Visible = false;
        companion?.Close();
        wardrobe?.Close();
        pet.Close();
        base.ExitThreadCore();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            tray.Dispose();
            companion?.Dispose();
            companionTimer.Dispose();
            wardrobe?.Dispose();
            focusTimer.Dispose();
            menu.Dispose();
            pet.Dispose();
        }
        base.Dispose(disposing);
    }
}

internal sealed class PetWindow : Form
{
    private readonly PetPreferences settings;
    private readonly bool persist;
    private readonly bool runLiveAnimation;
    private readonly PetMotion motion = new();
    private readonly LayeredSurface surface = new();
    private readonly PetRig rig;
    private readonly System.Windows.Forms.Timer timer = new() { Interval = 16 };
    private readonly Stopwatch clock = Stopwatch.StartNew();
    private double oldTime;
    private bool pressed, dragged, ready;
    private Point press, lastTap;
    private double offsetX, offsetY;
    private double tapDeadline = -1;
    private ActionState tapAction;
    private bool focusQuiet;
    private FacialFeedbackPlayer face = new();
    private double faceTime;
    public event EventHandler<Point>? MenuRequested;
    internal event EventHandler? OutfitChanged;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    internal bool MenuOpen { get; set; }
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    internal bool Paused
    {
        get => settings.Paused;
        set
        {
            settings.Paused = value;
            motion.Paused = settings.Paused || focusQuiet;
            PaintPose();
            if (persist) settings.Save();
        }
    }
    internal PetMotion Model => motion;
    internal PetPreferences Settings=>settings;
    internal bool JournalSaveFailed { get; private set; }
    internal FacialFeedback ExpressionFrame => face.Sample(faceTime, settings.Calm);
    internal int SurfaceSize => surface.Size;
    internal Bitmap Snapshot() => surface.Snapshot();
    internal SpriteGraphEngine? SpriteEngine => rig.SpriteEngine;
    internal bool SelectPack(string? packId)
    {
        if (rig.SpriteEngine is null) return false;
        if (string.Equals(packId, VPetPackLoader.BuiltinMistPackId, StringComparison.OrdinalIgnoreCase))
        {
            rig.SpriteEngine.SelectPack(VPetPackLoader.BuiltinPackId);
            settings.ActivePack = null;
            settings.Outfit = Outfit.Mist;
        }
        else
        {
            rig.SpriteEngine.SelectPack(packId);
            settings.ActivePack = rig.SpriteEngine.ActivePack.IsBuiltin ? null : rig.SpriteEngine.ActivePack.Id;
            if (settings.Outfit != Outfit.Rose) settings.Outfit = Outfit.Rose;
        }
        PaintPose();
        var saved = !persist || settings.Save();
        OutfitChanged?.Invoke(this, EventArgs.Empty);
        return saved;
    }

    internal int ReloadPacks()
    {
        if (rig.SpriteEngine is null) return 0;
        int count = rig.SpriteEngine.ReloadPacks();
        PaintPose();
        return count;
    }

    internal string? ExportTemplatePack(string? targetDirectory = null)
    {
        if (rig.SpriteEngine is null) return null;
        var path = rig.SpriteEngine.ExportTemplate(targetDirectory);
        rig.SpriteEngine.ReloadPacks();
        return path;
    }

    internal bool ApplyOutfit(Outfit outfit)
    {
        settings.Outfit=outfit.Normalize();
        // Applying a wardrobe preset/mix always returns to the built-in pack so an external pack never hijacks Rose!
        settings.ActivePack = null;
        rig.SpriteEngine?.SelectPack(VPetPackLoader.BuiltinPackId);
        PaintPose();
        var saved = !persist || settings.Save();
        OutfitChanged?.Invoke(this, EventArgs.Empty);
        return saved;
    }

    internal bool SaveCurrentOutfit()
    {
        var previous=settings.SavedOutfit;
        settings.SavedOutfit=settings.Outfit;
        if (!persist || settings.Save()) return true;
        settings.SavedOutfit=previous;
        return false;
    }

    internal bool SetOutfitSlot(int index, OutfitPreset? value)
    {
        if (index is < 0 or >= OutfitCollection.SlotCount) return false;
        var previous = settings.OutfitSlots;
        var next = OutfitCollection.Normalize(previous);
        next[index] = value is null ? null : new(OutfitCollection.NormalizeName(value.Name, index), value.Outfit.Normalize());
        settings.OutfitSlots = next;
        if (!persist || settings.Save()) return true;
        settings.OutfitSlots = previous;
        return false;
    }

    internal void DrawPreview(Graphics g, Outfit outfit, Rectangle bounds, bool forceBuiltin = false)
    {
        float side=Math.Min(bounds.Width*1.27f,bounds.Height*1.18f);
        if(side<1)return;
        var state=g.Save();
        g.TranslateTransform(bounds.X+(bounds.Width-side)/2,bounds.Y+(bounds.Height-side)/2-side*.034f);
        var neutral=RigPose.Neutral with {Tilt=-1};
        rig.Render(g,new Pose("idle",neutral,0),outfit,side/384f,forceBuiltin);
        g.Restore(state);
    }

    public PetWindow(SpriteBank sprites, PetPreferences settings, bool persist = true, bool runLiveAnimation = true)
    {
        this.settings = settings; this.persist = persist;
        this.runLiveAnimation = runLiveAnimation;
        rig = new PetRig(sprites);
        rig.SpriteEngine?.SelectPack(settings.ActivePack);
        SuspendLayout();
        Text = Program.Title;
        ShowInTaskbar = false;
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        AutoScaleMode = AutoScaleMode.None;
        Icon = sprites.Icon;
        var screen = Screen.AllScreens.FirstOrDefault(s => s.DeviceName == settings.ScreenName) ??
            Screen.PrimaryScreen ?? Screen.FromPoint(Cursor.Position);
        Location = new Point(screen.WorkingArea.Right - 230, screen.WorkingArea.Bottom - 240);
        Size = new Size(1, 1);
        ReadPreferences();
        var scene = CreateScene(screen);
        motion.Place(scene, settings.ScreenX is { } fraction ? scene.Area.Left + fraction * scene.Area.Width : null);
        ready = true;
        timer.Tick += (_, _) => AdvanceFrame();
        ResumeLayout(false);
    }

    protected override bool ShowWithoutActivation => true;
    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.ExStyle |= LayeredSurface.WS_EX_LAYERED | LayeredSurface.WS_EX_TOOLWINDOW | LayeredSurface.WS_EX_NOACTIVATE;
            return cp;
        }
    }

    protected override void OnPaintBackground(PaintEventArgs e) { }
    protected override void OnPaint(PaintEventArgs e) { }
    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x0021) { m.Result = (IntPtr)3; return; } // MA_NOACTIVATE
        base.WndProc(ref m);
    }

    public void ToggleVisibility()
    {
        if (Visible)
        {
            tapDeadline = -1;
            if (pressed) EndPointer(Cursor.Position, false);
            face = new();
            timer.Stop();
            Hide();
        }
        else ShowPet();
    }

    public void ShowPet(bool animate = true)
    {
        var wasHidden = !Visible;
        if (wasHidden)
        {
            Show();
            surface.Invalidate();
        }
        PaintPose();
        if (wasHidden)
        {
            // Place the freshly layered HWND in the chosen z-order without stealing
            // focus. A process launched through a shell can inherit a hidden show flag.
            SetWindowPos(Handle, new IntPtr(TopMost ? -1 : -2), 0, 0, 0, 0, 0x1 | 0x2 | 0x10 | 0x40 | 0x200);
        }
        if (animate && runLiveAnimation)
        {
            oldTime = clock.Elapsed.TotalSeconds;
            timer.Start();
        }
    }

    public void Wave() => Act(ActionState.Wave);
    internal void WaveReminder() { motion.Wave(); PaintPose(); }
    public void Jump() { ShowPet(); motion.Jump(CurrentScene()); PaintPose(); }
    public void Rest()
    {
        ShowPet();
        if (motion.Rest(CurrentScene()))
        {
            RecordInteraction(CompanionEvent.Rest);
            if (settings.AutomaticExpressions) face.Trigger(FacialExpression.Sleepy, faceTime);
        }
        PaintPose();
    }

    internal void ShowExpression(FacialExpression expression)
    {
        ShowPet();
        face.Trigger(expression, faceTime);
        // Start with a nonzero but subtle envelope so the next frame has immediate feedback.
        faceTime += .025;
        PaintPose();
    }

    public void Act(ActionState action)
    {
        ShowPet();
        if(!motion.Act(action))return;
        CompanionEvent? activity = action switch
        {
            ActionState.Pet => CompanionEvent.Pet,
            ActionState.Treat => CompanionEvent.Treat,
            ActionState.Play => CompanionEvent.Play,
            ActionState.Dance => CompanionEvent.Dance,
            ActionState.Wave => CompanionEvent.Wave,
            _ => null
        };
        if (activity is { } counted) RecordInteraction(counted);
        if (settings.AutomaticExpressions && action is ActionState.Pet or ActionState.Treat)
            face.Trigger(FacialExpression.Happy, faceTime);
        PaintPose();
    }

    internal void RecordInteraction(CompanionEvent activity)
    {
        var journal = settings.GetJournal();
        journal.Record(activity, DateOnly.FromDateTime(DateTime.Now));
        settings.Pats = journal.Lifetime.Pets;
        settings.Treats = journal.Lifetime.Treats;
        settings.Plays = journal.Lifetime.Plays;
        JournalSaveFailed = persist && !settings.Save();
    }

    internal void SetFocusQuiet(bool value)
    {
        if (focusQuiet == value) return;
        focusQuiet = value;
        motion.Paused = settings.Paused || focusQuiet;
    }

    internal ActionState TargetForTap(Point at)
    {
        float side=(float)(240*CurrentScene().Scale);
        var pose=motion.GetPose();
        float x=(float)((at.X-motion.X)*384/side+192),y=(float)((at.Y-motion.Y)*384/side+347);
        if (rig.BallForHit(pose, settings.Outfit) is { } ball)
        {
            var dx = x - ball.X;
            var dy = y - ball.Y;
            if (dx * dx + dy * dy <= 15 * 15) return ActionState.Play;
        }
        var geo=RigBones.Solve(pose.Rig);
        if(y>=geo.Neck.Y-69&&y<geo.Neck.Y-2&&Math.Abs(x-geo.Neck.X)<34)return ActionState.Pet;
        return ActionState.Wave;
    }

    public void Recall()
    {
        if (pressed) EndPointer(Cursor.Position, false);
        var scene = CreateScene(Screen.FromPoint(Cursor.Position));
        motion.Place(scene);
        SavePosition();
        ShowPet();
        PaintPose();
    }

    public void ApplyPreferences()
    {
        ReadPreferences();
        motion.Tick(0, CurrentScene(), Cursor.Position, false, false);
        PaintPose();
        if (persist) settings.Save();
    }

    private void ReadPreferences()
    {
        motion.Follow = settings.Follow;
        motion.Roam = settings.Roam;
        motion.Calm = settings.Calm;
        motion.Paused = settings.Paused || focusQuiet;
        TopMost = settings.Top;
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button != MouseButtons.Left || pressed) return;
        BeginPointer(PointToScreen(e.Location));
        Capture = true;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (!pressed) return;
        MovePointer(PointToScreen(e.Location));
        PaintPose();
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (e.Button == MouseButtons.Left && pressed)
        {
            EndPointer(PointToScreen(e.Location), true);
            Capture = false;
        }
        else if (e.Button == MouseButtons.Right && !pressed) MenuRequested?.Invoke(this, Cursor.Position);
    }

    protected override void OnMouseCaptureChanged(EventArgs e)
    {
        base.OnMouseCaptureChanged(e);
        if (pressed && !Capture) EndPointer(Cursor.Position, false);
    }

    internal void BeginPointer(Point point)
    {
        pressed = true;
        dragged = false;
        press = point;
        offsetX = motion.X - press.X; offsetY = motion.Y - press.Y;
        motion.Held = true;
    }

    internal void MovePointer(Point point)
    {
        if (!pressed) return;
        var size = SystemInformation.DragSize;
        if (!dragged && Math.Abs(point.X - press.X) < Math.Max(4, size.Width / 2) &&
            Math.Abs(point.Y - press.Y) < Math.Max(4, size.Height / 2)) return;
        tapDeadline = -1;
        dragged = true;
        var target = CreateScene(Screen.FromPoint(point));
        motion.DragTo(target, point.X + offsetX, point.Y + offsetY);
    }

    internal void EndPointer(Point point, bool acceptTap)
    {
        if (acceptTap) MovePointer(point);
        pressed = motion.Held = false;
        if (dragged)
        {
            dragged = false;
            motion.Release(CurrentScene());
            SavePosition();
        }
        else if (acceptTap)
        {
            var size = SystemInformation.DoubleClickSize;
            var now = clock.Elapsed.TotalSeconds;
            var action=TargetForTap(point);
            if(action==ActionState.Play)
            {
                tapDeadline=-1;
                Act(ActionState.Play);
                return;
            }
            if (tapDeadline >= now && Math.Abs(lastTap.X - point.X) <= Math.Max(6, size.Width) &&
                Math.Abs(lastTap.Y - point.Y) <= Math.Max(6, size.Height))
            {
                tapDeadline = -1;
                motion.Jump(CurrentScene());
            }
            else
            {
                if (tapDeadline >= 0) Act(tapAction);
                lastTap = point;
                tapAction=action;
                tapDeadline = now + SystemInformation.DoubleClickTime / 1000.0;
            }
        }
        PaintPose();
    }

    private void AdvanceFrame()
    {
        var now = clock.Elapsed.TotalSeconds;
        var point = Cursor.Position;
        if (pressed)
        {
            MovePointer(point);
            // A non-activating overlay can lose the mouse-up outside its nonzero-alpha pixels.
            if ((GetAsyncKeyState(SystemInformation.MouseButtonsSwapped ? 2 : 1) & 0x8000) == 0)
            {
                EndPointer(point, true);
                Capture = false;
            }
        }
        if (tapDeadline >= 0 && now >= tapDeadline && !pressed)
        {
            tapDeadline = -1; Act(tapAction);
        }
        AdvanceForTest(now - oldTime, point, !MenuOpen, !MenuOpen);
        oldTime = now;
    }

    internal void AdvanceForTest(double dt, Point point, bool cursorAllowed, bool automatic)
    {
        if (double.IsFinite(dt)) faceTime += Math.Clamp(dt, 0, .10);
        motion.Tick(dt, CurrentScene(), point, cursorAllowed, automatic);
        PaintPose();
    }

    internal Scene CurrentScene()
    {
        var point = new Point((int)motion.X, (int)motion.Y - 35);
        return CreateScene(Screen.FromPoint(point));
    }

    private Scene CreateScene(Screen screen)
    {
        int dpi = IsHandleCreated ? (int)GetDpiForWindow(Handle) : 96;
        return new Scene(screen.WorkingArea, settings.Size / 240.0 * (dpi == 0 ? 96 : dpi) / 96.0);
    }

    private void PaintPose()
    {
        if (!ready || !Visible || IsDisposed) return;
        var pose = motion.GetPose();
        var side = (int)Math.Round(240 * CurrentScene().Scale);
        var position = new Point((int)Math.Round(motion.X - side / 2.0), (int)Math.Round(motion.Y - side * (347.0 / 384)));
        surface.Present(Handle,position,side,pose,settings.Outfit,rig,ExpressionFrame);
    }

    private void SavePosition()
    {
        if (!persist) return;
        var screen = Screen.FromPoint(new Point((int)motion.X, (int)motion.Y - 35));
        var area = screen.WorkingArea;
        settings.ScreenName = screen.DeviceName;
        if (area.Width > 0) settings.ScreenX = Math.Clamp((motion.X - area.Left) / area.Width, 0, 1);
        settings.Save();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            timer.Dispose();
            surface.Dispose();
            rig.Dispose();
        }
        base.Dispose(disposing);
    }

    [DllImport("user32.dll")] private static extern uint GetDpiForWindow(IntPtr hwnd);
    [DllImport("user32.dll")] private static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int width, int height, uint flags);
}
