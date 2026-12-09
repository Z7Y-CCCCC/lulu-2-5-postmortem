using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace LuluPet;

internal sealed class WardrobeForm : Form
{
    private static readonly Garment[] Choices = [Garment.Rose, Garment.Mist, Garment.Laurel, Garment.Removed];
    private static readonly (ClothingSlot Slot, string Label, string Rose, string Mist, string Laurel, string Remove)[] Parts =
    [
        (ClothingSlot.Top,"上装","玫瑰长袖衬衫","学院水手衫","奶油泡袖衬衫","脱下外衣（基础背心）"),
        (ClothingSlot.Bottom,"下装","黑色褶裙","雾蓝双线褶裙","酒红月桂裙","脱下裙子（基础短裤）"),
        (ClothingSlot.Legwear,"袜子","深色裤袜","蓝边及膝袜","金边奶油短袜","不穿袜子"),
        (ClothingSlot.Shoes,"鞋子","黑色短靴","雾蓝搭扣鞋","琥珀搭扣鞋","不穿鞋"),
        (ClothingSlot.Accessory,"领饰","黑色蝴蝶结","星扣领巾","月桂胸针","摘下领饰")
    ];

    private readonly PetWindow pet;
    private readonly TabControl tabs=new() {Dock=DockStyle.Fill,Name="wardrobeTabs"};
    private readonly Dictionary<ClothingSlot,ComboBox> selectors=[];
    private readonly List<Bitmap> thumbnails=[];
    private readonly Button rose, mist, laurel, load, save;
    private readonly ComboBox favoriteSlots;
    private readonly TextBox favoriteName;
    private readonly Button favoriteSave, favoriteApply, favoriteRename, favoriteRemove;
    private readonly Label favoriteInfo;
    private readonly Label wearing, status;
    private readonly CostumeStage stage;
    private readonly Font uiFont=new("Microsoft YaHei UI",9);
    private readonly Font titleFont=new("Microsoft YaHei UI",15,FontStyle.Bold);
    private readonly Font strongFont=new("Microsoft YaHei UI",9,FontStyle.Bold);
    private readonly Color ink, subdued, panel, accent, selected, border;
    private bool syncing;
    private bool syncingFavorites;

    internal TabControl Tabs=>tabs;
    internal Button RoseChoice=>rose;
    internal Button MistChoice=>mist;
    internal Button LaurelChoice=>laurel;
    internal Button SaveChoice=>save;
    internal Button LoadChoice=>load;
    internal ComboBox Selector(ClothingSlot slot)=>selectors[slot];
    internal void ChoosePart(ClothingSlot slot, Garment garment) =>
        selectors[slot].SelectedIndex = Array.IndexOf(Choices, garment);
    internal ComboBox FavoriteSlots=>favoriteSlots;
    internal TextBox FavoriteName=>favoriteName;
    internal Button FavoriteSave=>favoriteSave;
    internal Button FavoriteApply=>favoriteApply;
    internal Button FavoriteRename=>favoriteRename;
    internal Button FavoriteRemove=>favoriteRemove;
    internal string CurrentOutfitName => wearing.Text;

    public WardrobeForm(PetWindow pet)
    {
        this.pet=pet;
        bool highContrast=SystemInformation.HighContrast;
        ink=highContrast?SystemColors.WindowText:Color.FromArgb(38,35,46);
        subdued=highContrast?SystemColors.WindowText:Color.FromArgb(93,84,102);
        panel=highContrast?SystemColors.Window:Color.FromArgb(248,246,250);
        accent=highContrast?SystemColors.HotTrack:Color.FromArgb(96,67,116);
        selected=highContrast?SystemColors.Control:Color.FromArgb(242,232,247);
        border=highContrast?SystemColors.WindowText:Color.FromArgb(222,213,229);
        Text="Lulu · 衣柜";Icon=pet.Icon;AutoScaleMode=AutoScaleMode.Dpi;
        Font=uiFont;ForeColor=ink;BackColor=panel;
        status=Label("换装即时生效",uiFont,subdued);
        ClientSize=new Size(658,452);MinimumSize=new Size(547,416);
        MaximizeBox=false;MinimizeBox=false;StartPosition=FormStartPosition.Manual;
        var anchor=Screen.FromPoint(Cursor.Position).WorkingArea;
        Location=new Point(anchor.Left+Math.Max(0,(anchor.Width-Width)/2),anchor.Top+Math.Max(0,(anchor.Height-Height)/2));

        var root=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=3,Padding=new Padding(17,10,17,10)};
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute,48));
        root.RowStyles.Add(new RowStyle(SizeType.Percent,100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute,45));
        Controls.Add(root);
        root.Controls.Add(Label("衣柜",titleFont,ink),0,0);
        var body=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=1,Margin=Padding.Empty};
        body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,38));
        body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,62));
        root.Controls.Add(body,0,1);

        var preview=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=3,BackColor=panel,
            CellBorderStyle=TableLayoutPanelCellBorderStyle.Single,Margin=new Padding(0,0,12,0),Padding=new Padding(9)};
        preview.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        preview.RowStyles.Add(new RowStyle(SizeType.Absolute,25));
        preview.RowStyles.Add(new RowStyle(SizeType.Percent,100));
        preview.RowStyles.Add(new RowStyle(SizeType.Absolute,29));
        preview.Controls.Add(Label("当前穿搭",uiFont,subdued,ContentAlignment.MiddleCenter),0,0);
        stage=new CostumeStage(pet,accent,border) {Dock=DockStyle.Fill,AccessibleName="当前角色预览"};
        preview.Controls.Add(stage,0,1);
        wearing=Label("",strongFont,ink,ContentAlignment.MiddleCenter);
        preview.Controls.Add(wearing,0,2);
        body.Controls.Add(preview,0,0);
        tabs.Margin=Padding.Empty;
        body.Controls.Add(tabs,1,0);

        var sets=new TabPage("套装") {BackColor=panel,Padding=new Padding(10),UseVisualStyleBackColor=false};
        var parts=new TabPage("单部件") {BackColor=panel,Padding=new Padding(10),UseVisualStyleBackColor=false};
        var favorites=new TabPage("搭配收藏") {BackColor=panel,Padding=new Padding(10),UseVisualStyleBackColor=false};
        tabs.TabPages.Add(sets);tabs.TabPages.Add(parts);tabs.TabPages.Add(favorites);
        var setLayout=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=3,Margin=Padding.Empty};
        setLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        setLayout.RowStyles.Add(new RowStyle(SizeType.Percent,100));
        setLayout.RowStyles.Add(new RowStyle(SizeType.Absolute,12));
        setLayout.RowStyles.Add(new RowStyle(SizeType.Absolute,40));
        sets.Controls.Add(setLayout);
        var cards=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=3,RowCount=1,Margin=Padding.Empty};
        for (int i = 0; i < 3; i++) cards.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100f / 3));
        setLayout.Controls.Add(cards,0,0);
        rose=Preset(Outfit.Rose);mist=Preset(Outfit.Mist);laurel=Preset(Outfit.Laurel);
        rose.Margin=new Padding(0,0,3,0);mist.Margin=new Padding(3,0,3,0);laurel.Margin=new Padding(3,0,0,0);
        cards.Controls.Add(rose,0,0);cards.Controls.Add(mist,1,0);cards.Controls.Add(laurel,2,0);
        var personal=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=1,Margin=Padding.Empty};
        personal.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));
        personal.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));
        load=Button("穿上我的搭配",()=> {if(pet.Settings.SavedOutfit is { } preset) Apply(preset);});
        save=Button("保存当前搭配",()=>
        {
            status.Text=pet.SaveCurrentOutfit()?"已保存到「我的搭配」":"没能保存到本机，请重试。";
            RefreshOutfit();
        });
        load.Margin=new Padding(0,0,5,0);save.Margin=new Padding(5,0,0,0);
        personal.Controls.Add(load,0,0);personal.Controls.Add(save,1,0);
        setLayout.Controls.Add(personal,0,2);

        var options=new TableLayoutPanel{Dock=DockStyle.Top,ColumnCount=2,RowCount=Parts.Length,AutoSize=true,Margin=Padding.Empty};
        options.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,62));
        options.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        parts.AutoScroll=true;parts.Controls.Add(options);
        foreach(var entry in Parts)
        {
            int row=options.Controls.Count/2;
            options.RowStyles.Add(new RowStyle(SizeType.Absolute,43));
            options.Controls.Add(Label(entry.Label,uiFont,ink),0,row);
            var picker=new ComboBox
            {
                DropDownStyle=ComboBoxStyle.DropDownList,DropDownHeight=190,IntegralHeight=false,Anchor=AnchorStyles.Left|AnchorStyles.Right,
                Margin=new Padding(0,2,0,2),AccessibleName=entry.Label,Name=entry.Slot.ToString()
            };
            picker.Items.AddRange([entry.Rose,entry.Mist,entry.Laurel,entry.Remove]);
            picker.SelectedIndexChanged+=(_,_) =>
            {
                if(!syncing && picker.SelectedIndex>=0) Apply(pet.Settings.Outfit.With(entry.Slot,Choices[picker.SelectedIndex]));
            };
            selectors.Add(entry.Slot,picker);
            options.Controls.Add(picker,1,row);
        }

        var favoriteLayout=new TableLayoutPanel
        {
            Dock=DockStyle.Top,AutoSize=true,ColumnCount=2,RowCount=6,Margin=Padding.Empty
        };
        favoriteLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));
        favoriteLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));
        foreach (int height in new[] { 25, 37, 25, 38, 43, 43 })
            favoriteLayout.RowStyles.Add(new RowStyle(SizeType.Absolute,height));
        favorites.AutoScroll=true;
        favorites.Controls.Add(favoriteLayout);
        void WholeRow(Control control,int row)
        {
            favoriteLayout.Controls.Add(control,0,row);
            favoriteLayout.SetColumnSpan(control,2);
        }
        WholeRow(Label("收藏位",strongFont,ink),0);
        favoriteSlots=new ComboBox
        {
            Dock=DockStyle.Top,DropDownStyle=ComboBoxStyle.DropDownList,Name="favoriteSlots",
            AccessibleName="收藏位",Margin=new Padding(0,2,0,0),TabIndex=0
        };
        WholeRow(favoriteSlots,1);
        WholeRow(Label("搭配名称（最多 16 字）",strongFont,ink),2);
        favoriteName=new TextBox
        {
            Dock=DockStyle.Top,MaxLength=OutfitCollection.InputLimit,Name="favoriteName",
            AccessibleName="搭配名称（最多 16 字）",Margin=new Padding(0,2,0,0),TabIndex=1,
            PlaceholderText="留空时使用默认名称"
        };
        WholeRow(favoriteName,3);
        favoriteSave=Button("保存当前",SaveFavorite);
        favoriteApply=Button("穿上",ApplyFavorite);
        favoriteRename=Button("仅改名",RenameFavorite);
        favoriteRemove=Button("移除…",RemoveFavorite);
        favoriteSave.TabIndex=2;favoriteApply.TabIndex=3;favoriteRename.TabIndex=4;favoriteRemove.TabIndex=5;
        favoriteSave.Margin=favoriteRename.Margin=new Padding(0,0,4,8);
        favoriteApply.Margin=favoriteRemove.Margin=new Padding(4,0,0,8);
        favoriteLayout.Controls.Add(favoriteSave,0,4);favoriteLayout.Controls.Add(favoriteApply,1,4);
        favoriteLayout.Controls.Add(favoriteRename,0,5);favoriteLayout.Controls.Add(favoriteRemove,1,5);
        favoriteLayout.RowCount=7;
        favoriteLayout.RowStyles.Add(new RowStyle(SizeType.Absolute,30));
        favoriteInfo=Label("",uiFont,subdued);
        WholeRow(favoriteInfo,6);
        favoriteSlots.SelectedIndexChanged+=(_,_)=> { if(!syncingFavorites) ReadFavorite(); };
        favoriteName.TextChanged+=(_,_)=> { if(!syncingFavorites) UpdateFavoriteButtons(); };
        RefreshFavoriteSlots(0);
        pet.OutfitChanged += OnOutfitChanged;

        var footer=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=1,Padding=new Padding(0,7,0,0),Margin=Padding.Empty};
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,92));
        footer.Controls.Add(status,0,0);
        var close=Button("关闭",Close);close.Margin=Padding.Empty;
        CancelButton=close;
        footer.Controls.Add(close,1,0);
        root.Controls.Add(footer,0,2);
        RefreshOutfit();
    }

    private Button Preset(Outfit outfit)
    {
        var tile=Button(outfit.Name,()=>Apply(outfit));
        var mini=new Bitmap(86,138,PixelFormat.Format32bppPArgb);
        using(var g=Graphics.FromImage(mini))pet.DrawPreview(g,outfit,new Rectangle(Point.Empty,mini.Size),forceBuiltin:true);
        thumbnails.Add(mini);
        tile.Image=mini;
        tile.TextImageRelation=TextImageRelation.ImageAboveText;
        tile.ImageAlign=ContentAlignment.MiddleCenter;
        return tile;
    }

    private System.Windows.Forms.Button Button(string text,Action clicked)
    {
        var button=new Button
        {
            Text=text,Dock=DockStyle.Fill,FlatStyle=FlatStyle.Flat,BackColor=panel,
            ForeColor=ink,Cursor=Cursors.Hand,UseVisualStyleBackColor=false
        };
        button.FlatAppearance.BorderColor=border;
        button.FlatAppearance.MouseOverBackColor=selected;
        button.Click+=(_,_)=>clicked();
        return button;
    }

    private static Label Label(string text,Font font,Color color,ContentAlignment alignment=ContentAlignment.MiddleLeft)=>
        new(){Text=text,AutoEllipsis=true,Dock=DockStyle.Fill,TextAlign=alignment,Font=font,ForeColor=color,Margin=Padding.Empty};

    private void Apply(Outfit outfit)
    {
        status.Text=pet.ApplyOutfit(outfit)?"已应用 · "+outfit.Name:"已换装，但没能保存到本机。";
        RefreshOutfit();
    }

    private int SelectedFavorite => Math.Clamp(favoriteSlots.SelectedIndex,0,OutfitCollection.SlotCount-1);
    private OutfitPreset? ReadSlot(int index) =>
        pet.Settings.OutfitSlots is { } slots && index < slots.Length ? slots[index] : null;

    private void RefreshFavoriteSlots(int index)
    {
        syncingFavorites=true;
        favoriteSlots.BeginUpdate();
        try
        {
            favoriteSlots.Items.Clear();
            for(int i=0;i<OutfitCollection.SlotCount;i++)
                favoriteSlots.Items.Add($"{i+1}. {ReadSlot(i)?.Name ?? "空位"}");
            favoriteSlots.SelectedIndex=index;
        }
        finally
        {
            favoriteSlots.EndUpdate();
            syncingFavorites=false;
        }
        ReadFavorite();
    }

    private void ReadFavorite()
    {
        syncingFavorites=true;
        try { favoriteName.Text=ReadSlot(SelectedFavorite)?.Name ?? ""; }
        finally { syncingFavorites=false; }
        UpdateFavoriteButtons();
    }

    private void UpdateFavoriteButtons()
    {
        var preset=ReadSlot(SelectedFavorite);
        favoriteSave.Text=preset is null?"保存当前":"覆盖为当前…";
        favoriteApply.Enabled=favoriteRemove.Enabled=preset is not null;
        favoriteRename.Enabled=preset is not null &&
            OutfitCollection.NormalizeName(favoriteName.Text,SelectedFavorite)!=preset.Name;
        favoriteInfo.Text=preset is null?"可将当前穿搭保存到这个空位。":
            (preset.Outfit==pet.Settings.Outfit?"已穿上 · ":"收藏款式 · ")+preset.Outfit.Name;
    }

    private bool ConfirmFavorite(string message) => MessageBox.Show(this,message,"Lulu · 搭配收藏",
        MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)==DialogResult.Yes;

    private void SaveFavorite()
    {
        int index=SelectedFavorite;
        var old=ReadSlot(index);
        if(old is not null && !ConfirmFavorite($"用当前穿搭覆盖「{old.Name}」？原搭配将不再保留。")) return;
        var name=OutfitCollection.NormalizeName(favoriteName.Text,index);
        WriteFavorite(index,new(name,pet.Settings.Outfit),$"已收藏 · {name}");
    }

    private void ApplyFavorite()
    {
        if(ReadSlot(SelectedFavorite) is not { } preset) return;
        status.Text=pet.ApplyOutfit(preset.Outfit)?$"已穿上 · {preset.Name}":"已换装，但没能保存到本机。";
        RefreshOutfit();
    }

    private void RenameFavorite()
    {
        int index=SelectedFavorite;
        if(ReadSlot(index) is not { } preset) return;
        var name=OutfitCollection.NormalizeName(favoriteName.Text,index);
        if(name!=preset.Name) WriteFavorite(index,preset with {Name=name},$"已改名 · {name}");
    }

    private void RemoveFavorite()
    {
        int index=SelectedFavorite;
        if(ReadSlot(index) is not { } preset || !ConfirmFavorite($"移除收藏「{preset.Name}」？不会更改当前穿搭。")) return;
        WriteFavorite(index,null,"已移除此收藏");
    }

    private void WriteFavorite(int index,OutfitPreset? preset,string success)
    {
        if(!pet.SetOutfitSlot(index,preset))
        {
            status.Text="没能保存收藏，请重试。";
            return;
        }
        status.Text=success;
        RefreshFavoriteSlots(index);
    }

    private void RefreshOutfit()
    {
        var outfit=pet.Settings.Outfit;
        syncing=true;
        foreach(var (slot,picker) in selectors)picker.SelectedIndex=Array.IndexOf(Choices,outfit[slot]);
        syncing=false;
        wearing.Text=outfit.Name;
        stage.Invalidate();
        SetTile(rose,Outfit.Rose,outfit==Outfit.Rose);
        SetTile(mist,Outfit.Mist,outfit==Outfit.Mist);
        SetTile(laurel,Outfit.Laurel,outfit==Outfit.Laurel);
        load.Enabled=pet.Settings.SavedOutfit.HasValue;
        UpdateFavoriteButtons();
    }

    private void OnOutfitChanged(object? sender, EventArgs e)
    {
        RefreshOutfit();
        status.Text = $"当前穿搭 · {pet.Settings.Outfit.Name}";
    }

    private void SetTile(Button tile,Outfit outfit,bool chosen)
    {
        tile.Text=chosen?outfit.Name+"  ✓":outfit.Name;
        tile.AccessibleName=chosen?outfit.Name+"，已穿上":outfit.Name;
        tile.BackColor=chosen?selected:panel;
        tile.FlatAppearance.BorderColor=chosen?accent:border;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) pet.OutfitChanged -= OnOutfitChanged;
        base.Dispose(disposing);
        if(!disposing)return;
        foreach(var image in thumbnails)image.Dispose();
        uiFont.Dispose();titleFont.Dispose();strongFont.Dispose();
    }

    private sealed class CostumeStage : Panel
    {
        private readonly PetWindow pet;
        private readonly Color accent,border;
        public CostumeStage(PetWindow pet,Color accent,Color border)
        {
            this.pet=pet;this.accent=accent;this.border=border;
            DoubleBuffered=true;ResizeRedraw=true;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            var g=e.Graphics;
            g.SmoothingMode=SmoothingMode.AntiAlias;
            using var halo=new SolidBrush(Color.FromArgb(18,accent));
            using var edge=new Pen(border,1);
            int diameter=(int)Math.Min(Width*.85,Height*.69);
            if(diameter>1)
            {
                float x=(Width-diameter)*.5f,y=(Height-diameter)*.48f;
                g.FillEllipse(halo,x,y,diameter,diameter);
                g.DrawEllipse(edge,x,y,diameter,diameter);
            }
            pet.DrawPreview(g,pet.Settings.Outfit,ClientRectangle,forceBuiltin:true);
        }
    }
}
