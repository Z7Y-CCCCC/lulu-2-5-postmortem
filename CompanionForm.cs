using System.Drawing.Drawing2D;

namespace LuluPet;

internal sealed class CompanionForm : Form
{
    private static readonly (string Key, string Label, string Hint)[] Actions =
    [
        ("pet", "摸摸头", "摸摸 Lulu 的头"),
        ("treat", "给点心", "给 Lulu 一份点心"),
        ("play", "玩弹力球", "和 Lulu 玩弹力球"),
        ("dance", "跳个舞", "请 Lulu 跳个舞"),
        ("wave", "打招呼", "请 Lulu 挥手"),
        ("rest", "打个盹", "让 Lulu 休息一会儿")
    ];

    private static readonly (string Key, string Label, string Hint)[] Gestures =
    [
        ("nod", "点头回应", "让 Lulu 连点两次头"),
        ("stretch", "伸个懒腰", "让 Lulu 伸展并放松"),
        ("bow", "鞠躬致意", "让 Lulu 行一个礼")
    ];

    private static readonly (string Key, string Label, string Hint)[] Expressions =
    [
        ("face_happy", "开心", "让 Lulu 露出笑眼"),
        ("face_surprise", "惊讶", "看 Lulu 睁眼惊讶"),
        ("face_shy", "害羞", "看 Lulu 脸红"),
        ("face_sleepy", "困倦", "看 Lulu 困得眯眼")
    ];

    private readonly Func<CompanionView> getView;
    private readonly Dictionary<string, Button> buttons = new(StringComparer.Ordinal);
    private readonly Font bodyFont = new("Microsoft YaHei UI", 9);
    private readonly Font strongFont = new("Microsoft YaHei UI", 9, FontStyle.Bold);
    private readonly Font sectionFont = new("Microsoft YaHei UI", 11, FontStyle.Bold);
    private readonly Font titleFont = new("Microsoft YaHei UI", 19, FontStyle.Bold);
    private readonly bool highContrast = SystemInformation.HighContrast;
    private readonly Color ink, subtle, shell, paper, border;
    private readonly PortraitStage portrait;
    private readonly Label mood, today, lifetime, milestone;
    private readonly Button close;
    private readonly TabControl studio;
    private Garment theme;

    public CompanionForm(Action<Graphics, Rectangle> drawPet, Func<CompanionView> getView,
        Action<string> onAction, Icon icon)
    {
        this.getView = getView;
        ink = highContrast ? SystemColors.WindowText : Color.FromArgb(38, 30, 43);
        subtle = highContrast ? SystemColors.WindowText : Color.FromArgb(96, 77, 103);
        shell = highContrast ? SystemColors.Window : Color.FromArgb(249, 246, 249);
        paper = highContrast ? SystemColors.Window : Color.FromArgb(255, 253, 254);
        border = highContrast ? SystemColors.WindowText : Color.FromArgb(221, 207, 224);
        Font = bodyFont;
        ForeColor = ink;
        BackColor = shell;
        Text = "Lulu · 小屋";
        Name = "luluCompanion";
        Icon = icon;
        AutoScaleDimensions = new SizeF(96, 96);
        AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(664, 484);
        MinimumSize = new Size(574, 479);
        StartPosition = FormStartPosition.CenterScreen;
        MaximizeBox = false;

        var root = Table(1, 3);
        root.Padding = new Padding(20, 13, 20, 15);
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 53));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 46));
        Controls.Add(root);
        var heading = TextLabel("Lulu 小屋", titleFont, ink);
        root.Controls.Add(heading, 0, 0);

        var body = Table(2, 1);
        body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 38));
        body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 62));
        root.Controls.Add(body, 0, 1);

        var left = Table(1, 3);
        left.BackColor = paper;
        left.Margin = new Padding(0, 0, 13, 0);
        left.Padding = new Padding(11, 9, 11, 11);
        left.RowStyles.Add(new RowStyle(SizeType.Absolute, 29));
        left.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        left.RowStyles.Add(new RowStyle(SizeType.Absolute, 39));
        left.Controls.Add(TextLabel("当前穿搭", sectionFont, ink, ContentAlignment.MiddleCenter), 0, 0);
        portrait = new PortraitStage(drawPet, highContrast) { BackColor = paper, AccessibleName = "Lulu 当前穿搭预览" };
        left.Controls.Add(portrait, 0, 1);
        mood = TextLabel("", strongFont, ink, ContentAlignment.MiddleCenter);
        mood.AccessibleName = "当前状态";
        left.Controls.Add(mood, 0, 2);
        body.Controls.Add(left, 0, 0);

        var right = Table(1, 3);
        right.RowStyles.Add(new RowStyle(SizeType.Absolute, 157));
        right.RowStyles.Add(new RowStyle(SizeType.Absolute, 12));
        right.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        body.Controls.Add(right, 1, 0);

        studio = new TabControl { Dock = DockStyle.Fill, AccessibleName = "互动、动作和表情" };
        studio.TabPages.Add(Page("一起玩", Actions, 3));
        studio.TabPages.Add(Page("动作", Gestures, 3, "动作在桌面 Lulu 身上播放。"));
        studio.TabPages.Add(Page("表情", Expressions, 2, "表情会自然收回，不打断当前动作。"));
        right.Controls.Add(studio, 0, 0);

        TabPage Page(string title, (string Key, string Label, string Hint)[] choices, int columns, string? note = null)
        {
            var page = new TabPage(title) { BackColor = paper, UseVisualStyleBackColor = false, Padding = new(10, 6, 10, 6) };
            var rows = (choices.Length + columns - 1) / columns;
            var layout = Table(1, note is null ? 1 : 2);
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            if (note is not null)
            {
                layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 25));
                layout.Controls.Add(TextLabel(note, bodyFont, subtle), 0, 1);
            }
            var grid = Table(columns, rows);
            for (int col = 0; col < columns; col++) grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / columns));
            for (int row = 0; row < rows; row++) grid.RowStyles.Add(new RowStyle(SizeType.Percent, 100f / rows));
            for (int i = 0; i < choices.Length; i++)
            {
                var (key, label, hint) = choices[i];
                var button = MakeButton(label, hint, () => { onAction(key); RefreshView(); });
                button.Name = "companion_" + key;
                button.TabIndex = i;
                button.Margin = new Padding(i % columns == 0 ? 0 : 3, 3, i % columns == columns - 1 ? 0 : 3, 3);
                grid.Controls.Add(button, i % columns, i / columns);
                buttons.Add(key, button);
            }
            layout.Controls.Add(grid, 0, 0);
            page.Controls.Add(layout);
            return page;
        }

        var records = Table(1, 4);
        records.Padding = new Padding(12, 7, 12, 11);
        records.BackColor = paper;
        records.RowStyles.Add(new RowStyle(SizeType.Absolute, 32));
        records.RowStyles.Add(new RowStyle(SizeType.Percent, 37));
        records.RowStyles.Add(new RowStyle(SizeType.Percent, 37));
        records.RowStyles.Add(new RowStyle(SizeType.Percent, 26));
        records.Controls.Add(TextLabel("陪伴手账", sectionFont, ink), 0, 0);
        today = TextLabel("", bodyFont, ink);
        lifetime = TextLabel("", bodyFont, ink);
        milestone = TextLabel("", strongFont, ink);
        milestone.Padding = new Padding(7, 1, 7, 1);
        records.Controls.Add(today, 0, 1);
        records.Controls.Add(lifetime, 0, 2);
        records.Controls.Add(milestone, 0, 3);
        right.Controls.Add(records, 0, 2);

        var footer = Table(2, 1);
        footer.Padding = new Padding(0, 8, 0, 0);
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 86));
        footer.Controls.Add(TextLabel("手账仅保存在本机", bodyFont, subtle), 0, 0);
        close = MakeButton("关闭", "关闭 Lulu 小屋", Close);
        close.Margin = Padding.Empty;
        footer.Controls.Add(close, 1, 0);
        CancelButton = close;
        root.Controls.Add(footer, 0, 2);

        RefreshPalette();
        RefreshView();
    }

    internal Button ActionButton(string key) => buttons[key];
    internal void SelectStudioTab(int index) => studio.SelectedIndex = index;
    internal string CurrentToday => today.Text;
    internal string CurrentMood => mood.Text;

    internal void RefreshView()
    {
        if (IsDisposed) return;
        var view = getView();
        UpdateText(mood, view.Mood);
        UpdateText(today, view.Today);
        UpdateText(lifetime, view.Lifetime);
        UpdateText(milestone, view.Milestone);
    }

    internal void RefreshPortrait(Garment tone)
    {
        if (IsDisposed) return;
        if (theme != tone)
        {
            theme = tone;
            RefreshPalette();
        }
        portrait.Invalidate();
    }

    private void RefreshPalette()
    {
        var accent = highContrast ? SystemColors.WindowText : theme switch
        {
            Garment.Mist => Color.FromArgb(45, 72, 110),
            Garment.Laurel => Color.FromArgb(113, 63, 41),
            _ => Color.FromArgb(108, 54, 93)
        };
        var tint = highContrast ? SystemColors.Window : theme switch
        {
            Garment.Mist => Color.FromArgb(230, 238, 247),
            Garment.Laurel => Color.FromArgb(251, 234, 216),
            _ => Color.FromArgb(245, 232, 244)
        };
        foreach (var button in buttons.Values.Append(close))
        {
            button.FlatAppearance.BorderColor = border;
            button.FlatAppearance.MouseOverBackColor = tint;
            button.FlatAppearance.MouseDownBackColor = tint;
        }
        mood.ForeColor = milestone.ForeColor = accent;
        mood.BackColor = milestone.BackColor = tint;
        portrait.SetAccent(accent);
    }

    private Button MakeButton(string text, string accessibleName, Action action)
    {
        var button = new Button
        {
            Text = text, AccessibleName = accessibleName, Dock = DockStyle.Fill, FlatStyle = FlatStyle.Flat,
            ForeColor = highContrast ? SystemColors.ControlText : ink,
            BackColor = highContrast ? SystemColors.Control : paper, UseVisualStyleBackColor = false
        };
        button.Click += (_, _) => action();
        return button;
    }

    private static TableLayoutPanel Table(int cols, int rows) => new()
    {
        ColumnCount = cols, RowCount = rows, Dock = DockStyle.Fill, Margin = Padding.Empty,
        GrowStyle = TableLayoutPanelGrowStyle.FixedSize, TabStop = false
    };

    private static Label TextLabel(string text, Font font, Color color,
        ContentAlignment alignment = ContentAlignment.MiddleLeft) => new()
    {
        Text = text, AutoEllipsis = true, Dock = DockStyle.Fill, TextAlign = alignment,
        Font = font, ForeColor = color, Margin = Padding.Empty, UseMnemonic = false
    };

    private static void UpdateText(Label label, string text)
    {
        if (label.Text == text) return;
        label.Text = text;
        label.AccessibleName = text;
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (!disposing) return;
        bodyFont.Dispose();
        strongFont.Dispose();
        sectionFont.Dispose();
        titleFont.Dispose();
    }

    private sealed class PortraitStage : Panel
    {
        private readonly Action<Graphics, Rectangle> drawPet;
        private readonly bool highContrast;
        private Color accent;

        public void SetAccent(Color value) => accent = value;

        public PortraitStage(Action<Graphics, Rectangle> drawPet, bool highContrast)
        {
            this.drawPet = drawPet;
            this.highContrast = highContrast;
            Dock = DockStyle.Fill;
            Margin = Padding.Empty;
            DoubleBuffered = true;
            ResizeRedraw = true;
            TabStop = false;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            if (ClientSize.Width < 10 || ClientSize.Height < 10) return;
            var graphics = e.Graphics;
            var state = graphics.Save();
            try
            {
                graphics.SmoothingMode = SmoothingMode.AntiAlias;
                var size = (float)Math.Min(Width * .86, Height * .67);
                var halo = new RectangleF((Width - size) / 2, (Height - size) * .51f, size, size);
                using var fill = new SolidBrush(Color.FromArgb(17, accent));
                using var outline = new Pen(highContrast ? SystemColors.WindowText : Color.FromArgb(46, accent));
                if (!highContrast) graphics.FillEllipse(fill, halo);
                graphics.DrawEllipse(outline, halo);
                drawPet(graphics, Rectangle.Inflate(ClientRectangle, -4, -3));
            }
            finally { graphics.Restore(state); }
        }
    }
}
