namespace SpireLegacy;

/// <summary>
/// 主菜单「传承」界面。
/// 左边是传承树：「通用传承」页把体魄、财富、智识三条分支并排画成节点连线；
/// 「角色专精」页先选角色，再看这个角色的专精（两个终极专精画成分叉，二选一）。
/// 右边是选中天赋的详情卡片和「学习」「带上」按钮；下方是携带方案（每个角色单独搭配，受负重上限限制）。
/// 整个界面按 1920×1080 设计，自动缩放到你的屏幕。
/// </summary>
internal static class LegacyPanel
{
    private const float StageW = 1920;
    private const float StageH = 1080;
    // 左边留出游戏“返回”按钮的位置（它固定在屏幕左侧），右边留出边距
    private static readonly Rect2 BodyRect = new(150, 196, 1140, 712);
    private static readonly Rect2 CardRect = new(1310, 196, 530, 770);
    // 传承树下方：携带方案（角色、负重条、提高上限）
    private static readonly Rect2 BarRect = new(150, 916, 1140, 60);

    private static Control? _root;
    private static Control? _stage;
    private static Control? _body;
    private static VBoxContainer? _detail;
    private static HBoxContainer? _tabs;
    private static Label? _emberLabel;
    private static Label? _emberSub;
    private static HBoxContainer? _emberRow;
    private static HBoxContainer? _bar;
    private static Control? _tip;
    private static Control? _modal;
    private static Godot.Viewport? _viewport;
    private static readonly Dictionary<string, NodeView> Views = new();

    private static bool _charTab;
    private static bool _gallery;
    private static bool _layersLogged;
    private static bool _charChosen;
    private static string _char = "Fool";
    private static string _selected = Talents.Tough;
    private static string _message = "";

    // 测试模式：连点标题 5 下打开，只在这次游戏运行期间有效。
    private static bool _testMode;
    private static int _titleClicks;
    private static ulong _firstClickMs;

    public static bool IsOpen => _root != null && GodotObject.IsInstanceValid(_root);

    public static void Open()
    {
        Close(true);
        var layer = LgUi.Layer();
        if (layer == null) return;
        GameAssets.DumpOnce();
        if (!_layersLogged)
        {
            _layersLogged = true;
            LgUi.Delay(0.5, () => GameAssets.LogCanvasLayers("legacy screen open"));
        }

        var root = new Control { Name = "LegacyPanel", Theme = LgUi.MakeTheme(), MouseFilter = Control.MouseFilterEnum.Stop };
        root.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        var shade = new ColorRect { Color = new Color(0.012f, 0.014f, 0.022f, 0.95f), MouseFilter = Control.MouseFilterEnum.Stop };
        shade.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        root.AddChild(shade);
        root.AddChild(LgUi.Vignette());

        var stage = new Control { Name = "Stage", MouseFilter = Control.MouseFilterEnum.Ignore, Size = new Vector2(StageW, StageH) };
        root.AddChild(stage);
        stage.AddChild(LgUi.EmberMotes(new Vector2(StageW / 2, StageH + 12), StageW));

        BuildHeader(stage);

        _tabs = new HBoxContainer { Position = new Vector2(70, 92), MouseFilter = Control.MouseFilterEnum.Ignore };
        _tabs.AddThemeConstantOverride("separation", 12);
        stage.AddChild(_tabs);

        _body = new Control { Position = BodyRect.Position, Size = BodyRect.Size, MouseFilter = Control.MouseFilterEnum.Ignore };
        stage.AddChild(_body);

        var card = new PanelContainer { Position = CardRect.Position, Size = CardRect.Size };
        card.AddThemeStyleboxOverride("panel", Skin.Panel(34));
        if (!Skin.HasTextures) LgUi.Ornament(card);
        _detail = new VBoxContainer();
        _detail.AddThemeConstantOverride("separation", 10);
        card.AddChild(_detail);
        stage.AddChild(card);

        var bar = new PanelContainer { Position = BarRect.Position, Size = BarRect.Size, MouseFilter = Control.MouseFilterEnum.Ignore };
        bar.AddThemeStyleboxOverride("panel", Skin.Tip(18, 4));
        _bar = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore, Alignment = BoxContainer.AlignmentMode.Center };
        _bar.AddThemeConstantOverride("separation", 12);
        bar.AddChild(_bar);
        stage.AddChild(bar);

        // 第一次打开时，默认看上一局玩的角色
        if (!_charChosen)
        {
            _charChosen = true;
            var last = LegacyStore.Data.History.FirstOrDefault()?.Character ?? "";
            if (Talents.Character(last) is { } info) _char = info.Key;
        }

        var hint = LgUi.Txt("天赋从下一局开始生效 · 每个角色单独搭配要带的天赋 · 每日挑战、Blitz、Dread、自定义模式里不生效，照常结算余烬", 18, Pal.Dim);
        hint.HorizontalAlignment = Godot.HorizontalAlignment.Center;
        hint.Position = new Vector2(300, 992);
        hint.Size = new Vector2(1320, 30);
        stage.AddChild(hint);

        var reset = LgUi.Btn("重置天赋", ShowResetConfirm, 21, 196, 64);
        Skin.Apply(reset, Skin.ButtonKind.Cancel);
        reset.Position = new Vector2(1640, 978);
        stage.AddChild(reset);

        LgUi.BackButton(stage, () => Close(), new Vector2(56, 978));

        _root = root;
        _stage = stage;
        _message = "";

        // 界面真正显示到屏幕上时，再按窗口大小缩放（第一次打开时图层可能晚一帧才就位）
        root.Ready += OnRootReady;
        layer.AddChild(root);

        Rebuild();
        LgUi.FadeIn(root, 0.22);
        if (LegacyStore.Data.Notice.Length > 0) LgUi.Delay(0.35, ShowNotice);
    }

    private static void OnRootReady()
    {
        if (_root == null || !GodotObject.IsInstanceValid(_root)) return;
        _viewport = _root.GetViewport();
        if (_viewport != null) _viewport.SizeChanged += FitStage;
        FitStage();
    }

    public static void Close() => Close(false);

    private static void Close(bool immediate)
    {
        HideTip();
        if (_viewport != null && GodotObject.IsInstanceValid(_viewport)) _viewport.SizeChanged -= FitStage;
        _viewport = null;
        var root = _root;
        _root = null;
        _stage = null;
        _body = null;
        _detail = null;
        _tabs = null;
        _emberLabel = null;
        _emberSub = null;
        _emberRow = null;
        _bar = null;
        _modal = null;
        Views.Clear();
        if (root == null || !GodotObject.IsInstanceValid(root)) return;
        if (immediate || !root.IsInsideTree())
        {
            root.QueueFree();
            return;
        }

        root.MouseFilter = Control.MouseFilterEnum.Ignore;
        var tw = LgUi.Anim(root);
        if (tw == null)
        {
            root.QueueFree();
            return;
        }

        tw.TweenProperty(root, "modulate:a", 0.0, 0.15);
        tw.TweenCallback(Callable.From(root.QueueFree));
    }

    /// <summary>把 1920×1080 的设计稿等比缩放到当前窗口，居中。</summary>
    private static void FitStage()
    {
        if (_root == null || _stage == null || !GodotObject.IsInstanceValid(_stage)) return;
        var vp = _root.GetViewportRect().Size;
        if (vp.X <= 0 || vp.Y <= 0) return;
        var s = Math.Min(vp.X / StageW, vp.Y / StageH);
        _stage.Scale = new Vector2(s, s);
        _stage.Position = (vp - new Vector2(StageW, StageH) * s) / 2;
    }

    // ---------- 顶部 ----------

    private static void BuildHeader(Control stage)
    {
        var head = new VBoxContainer
        {
            Position = new Vector2(560, 14),
            Size = new Vector2(800, 170),
            Alignment = BoxContainer.AlignmentMode.Begin,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        head.AddThemeConstantOverride("separation", 0);
        // 标题写在游戏奖励画面的羊皮纸横幅上
        var title = Skin.Banner("传  承", 54, new Vector2(660, 118));
        title.SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter;
        title.MouseFilter = Control.MouseFilterEnum.Stop;
        title.GuiInput += e =>
        {
            if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left }) OnTitleClicked();
        };
        head.AddChild(title);
        var sub = LgUi.Txt("以余烬点亮永久天赋", 21, Pal.Dim);
        sub.HorizontalAlignment = Godot.HorizontalAlignment.Center;
        head.AddChild(sub);
        stage.AddChild(head);

        var embers = new HBoxContainer
        {
            Position = new Vector2(1230, 40),
            Size = new Vector2(600, 100),
            Alignment = BoxContainer.AlignmentMode.End,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        embers.AddThemeConstantOverride("separation", 12);
        stage.AddChild(embers);
        _emberRow = embers;
        RebuildEmberRow();
    }

    private static void RebuildEmberRow()
    {
        var row = _emberRow;
        if (row == null || !GodotObject.IsInstanceValid(row)) return;
        foreach (var child in row.GetChildren())
        {
            row.RemoveChild(child);
            child.QueueFree();
        }

        var data = LegacyStore.Data;
        if (_testMode)
        {
            var test = LgUi.Btn("测试：+500", () =>
            {
                var before = LegacyStore.Data.Embers;
                LegacyStore.Data.Embers += 500;
                LegacyStore.Save();
                _message = "测试模式：已加 500 余烬（不计入累计获得）。";
                LgUi.Defer(() =>
                {
                    Rebuild();
                    AnimateEmbers(before, LegacyStore.Data.Embers);
                });
            }, 18, 150, 58);
            test.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
            row.AddChild(test);
        }

        var flame = Skin.EmberIcon(64);
        flame.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
        row.AddChild(flame);
        var col = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore, Alignment = BoxContainer.AlignmentMode.Center };
        col.AddThemeConstantOverride("separation", -6);
        _emberLabel = LgUi.Txt(data.Embers.ToString(), 50, Pal.Ember, true, 9);
        _emberLabel.HorizontalAlignment = Godot.HorizontalAlignment.Right;
        col.AddChild(_emberLabel);
        _emberSub = LgUi.Txt($"余烬 · 累计获得 {data.TotalEarned}", 17, Pal.Dim);
        _emberSub.HorizontalAlignment = Godot.HorizontalAlignment.Right;
        col.AddChild(_emberSub);
        row.AddChild(col);
    }

    private static void AnimateEmbers(int from, int to)
    {
        var label = _emberLabel;
        if (label == null || !GodotObject.IsInstanceValid(label)) return;
        var tw = LgUi.Anim(label);
        if (tw == null) return;
        label.Text = from.ToString();
        tw.TweenMethod(Callable.From<float>(v =>
        {
            if (GodotObject.IsInstanceValid(label)) label.Text = ((int)Math.Round(v)).ToString();
        }), (float)from, (float)to, 0.45);
    }

    private static void RebuildTabs()
    {
        var tabs = _tabs;
        if (tabs == null || !GodotObject.IsInstanceValid(tabs)) return;
        foreach (var child in tabs.GetChildren())
        {
            tabs.RemoveChild(child);
            child.QueueFree();
        }

        tabs.AddChild(Tab("通用传承", !_charTab && !_gallery, () => SwitchTab(false, false)));
        tabs.AddChild(Tab("角色专精", _charTab && !_gallery, () => SwitchTab(true, false)));
        if (_testMode) tabs.AddChild(Tab("素材", _gallery, () => SwitchTab(_charTab, true)));
    }

    private static Control Tab(string text, bool selected, Action onPressed)
    {
        var b = LgUi.Btn(text, onPressed, 26, 210, 64);
        return MarkSelected(b, selected);
    }

    /// <summary>选中的标签/角色：后面垫一圈金边、文字变金色；没选中的稍微暗一点。</summary>
    private static Control MarkSelected(Button b, bool selected)
    {
        if (!selected)
        {
            if (Skin.HasTextures) b.Modulate = new Color(0.78f, 0.78f, 0.82f);
            return b;
        }

        b.AddThemeColorOverride("font_color", Pal.GoldBright);
        b.AddThemeColorOverride("font_hover_color", Pal.GoldBright);
        var wrapped = Skin.WrapWithStroke(b);
        if (wrapped != null) return wrapped;

        var box = LgUi.ButtonBox(new Color(0.3f, 0.19f, 0.08f, 0.98f), Pal.GoldBright);
        box.BorderWidthBottom = 4;
        b.AddThemeStyleboxOverride("normal", box);
        b.AddThemeStyleboxOverride("hover", box);
        return b;
    }

    private static void SwitchTab(bool charTab, bool gallery)
    {
        if (_charTab == charTab && _gallery == gallery) return;
        _charTab = charTab;
        _gallery = gallery;
        _message = "";
        _selected = charTab ? Talents.Specialty(_char) : Talents.Tough;
        LgUi.Defer(Rebuild);
    }

    // ---------- 整体刷新 ----------

    private static void Rebuild()
    {
        if (_body == null || !GodotObject.IsInstanceValid(_body)) return;
        HideTip();
        Views.Clear();
        foreach (var child in _body.GetChildren())
        {
            _body.RemoveChild(child);
            child.QueueFree();
        }

        if (_gallery) BuildGalleryPage(_body);
        else if (_charTab) BuildCharacterPage(_body);
        else BuildGeneralPage(_body);
        RebuildTabs();
        RebuildEmberRow();
        RebuildLoadBar();
        RebuildDetail();
    }

    private static void BuildGeneralPage(Control body)
    {
        var row = new HBoxContainer { Size = body.Size, MouseFilter = Control.MouseFilterEnum.Ignore };
        row.AddThemeConstantOverride("separation", 20);
        body.AddChild(row);
        foreach (var b in new[] { Branch.Body, Branch.Wealth, Branch.Mind })
        {
            var list = Talents.InBranch(b);
            var learned = list.Count(t => LegacyStore.Level(t.Id) > 0);
            var col = Column(Talents.BranchName(b), $"{Talents.BranchTagline(b)} · 已学 {learned}/{Learnable(list)}");
            col.Content.AddChild(Chain(list, false));
            row.AddChild(col.Panel);
        }
    }

    private static void BuildCharacterPage(Control body)
    {
        var row = new HBoxContainer { Size = body.Size, MouseFilter = Control.MouseFilterEnum.Ignore };
        row.AddThemeConstantOverride("separation", 20);
        body.AddChild(row);

        var listPanel = new PanelContainer { CustomMinimumSize = new Vector2(300, 0), SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        listPanel.AddThemeStyleboxOverride("panel", Skin.Panel(22));
        var list = new VBoxContainer();
        list.AddThemeConstantOverride("separation", 10);
        listPanel.AddChild(list);
        var head = LgUi.Txt("选择角色", 26, Pal.Gold, true);
        head.HorizontalAlignment = Godot.HorizontalAlignment.Center;
        list.AddChild(head);
        var div = LgUi.Divider(220);
        div.SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter;
        list.AddChild(div);
        foreach (var c in Talents.Characters) list.AddChild(CharacterButton(c));
        row.AddChild(listPanel);

        var info = Talents.Character(_char);
        var branch = Talents.InBranch(Branch.Character, _char);
        var learned = branch.Count(t => LegacyStore.Level(t.Id) > 0);
        var col = Column($"{info?.Name ?? _char}专精", $"{info?.Theme} · 已学 {learned}/{Learnable(branch)} · 终极专精二选一");
        col.Panel.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        col.Content.AddChild(Chain(branch, true));
        row.AddChild(col.Panel);
    }

    /// <summary>一条分支最多能学几个天赋（二选一的终极只算一个）。</summary>
    private static int Learnable(List<TalentDef> list) =>
        list.Count(t => string.IsNullOrEmpty(t.ExclusiveGroup)) + (list.Any(t => !string.IsNullOrEmpty(t.ExclusiveGroup)) ? 1 : 0);

    private static (PanelContainer Panel, VBoxContainer Content) Column(string title, string subtitle)
    {
        var panel = new PanelContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        panel.AddThemeStyleboxOverride("panel", Skin.Panel(20));
        var v = new VBoxContainer();
        v.AddThemeConstantOverride("separation", 2);
        panel.AddChild(v);
        var t = LgUi.Txt(title, 32, Pal.Gold, true, 7);
        t.HorizontalAlignment = Godot.HorizontalAlignment.Center;
        v.AddChild(t);
        var s = LgUi.Txt(subtitle, 17, Pal.Dim);
        s.HorizontalAlignment = Godot.HorizontalAlignment.Center;
        v.AddChild(s);
        var div = LgUi.Divider(260);
        div.SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter;
        v.AddChild(div);
        return (panel, v);
    }

    private static Control CharacterButton(CharacterInfo c)
    {
        var selected = c.Key == _char;
        var branch = Talents.InBranch(Branch.Character, c.Key);
        var learned = branch.Count(t => LegacyStore.Level(t.Id) > 0);
        var b = LgUi.Btn("", () =>
        {
            if (_char == c.Key) return;
            _char = c.Key;
            _selected = Talents.Specialty(c.Key);
            _message = "";
            LgUi.Defer(Rebuild);
        }, 20, 0, 82);
        var row = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        row.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        row.OffsetLeft = 14;
        row.OffsetRight = -10;
        row.AddThemeConstantOverride("separation", 12);
        row.AddChild(CharacterIcon(c.Key, 56));
        var col = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore, Alignment = BoxContainer.AlignmentMode.Center };
        col.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        col.AddThemeConstantOverride("separation", -2);
        col.AddChild(LgUi.Txt(c.Name, 25, selected ? Pal.GoldBright : Pal.Cream, true));
        col.AddChild(LgUi.Txt(learned > 0 ? $"已学 {learned}/{Learnable(branch)}" : "尚未学习", 16, learned > 0 ? Pal.Gold : Pal.Dim));
        row.AddChild(col);
        b.AddChild(row);
        return MarkSelected(b, selected);
    }

    /// <summary>角色头像：优先用游戏自己的头像，没有就画一个代表图标。</summary>
    private static Control CharacterIcon(string key, float size)
    {
        var holder = new Control
        {
            CustomMinimumSize = new Vector2(size, size),
            SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
            MouseFilter = Control.MouseFilterEnum.Ignore,
            ClipContents = true,
        };
        var icon = GameAssets.Instantiate(GameAssets.CharacterIconScene(key));
        if (icon != null)
        {
            icon.MouseFilter = Control.MouseFilterEnum.Ignore;
            holder.AddChild(icon);
            LgUi.Defer(() =>
            {
                if (!GodotObject.IsInstanceValid(icon)) return;
                var s = icon.Size;
                var m = Math.Max(s.X, s.Y);
                if (m > 1)
                {
                    var k = size / m;
                    icon.Scale = new Vector2(k, k);
                    icon.Position = (new Vector2(size, size) - s * k) / 2;
                }
            });
            return holder;
        }

        var glyph = key switch
        {
            "Fool" => "bow",
            "Ironclad" => "sword",
            "Silent" => "dagger",
            "Defect" => "orbs",
            "Regent" => "crown",
            "Necrobinder" => "skull",
            _ => "star",
        };
        holder.Draw += () =>
        {
            var c = holder.Size / 2;
            holder.DrawCircle(c, size / 2 - 1, Pal.Socket);
            holder.DrawArc(c, size / 2 - 2, 0, Mathf.Tau, 48, Pal.Bronze, 2f, true);
            var gs = size * 0.62f;
            Glyphs.Draw(holder, glyph, new Rect2(c - new Vector2(gs, gs) / 2, new Vector2(gs, gs)), Pal.Gold, 1.8f);
        };
        return holder;
    }

    // ---------- 节点 + 连线 ----------

    private static Control Chain(List<TalentDef> list, bool forkCapstones)
    {
        var canvas = new Control
        {
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        var lines = new Control { MouseFilter = Control.MouseFilterEnum.Ignore };
        lines.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        canvas.AddChild(lines);
        var col = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore, Alignment = BoxContainer.AlignmentMode.Center };
        col.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        col.AddThemeConstantOverride("separation", 30);
        canvas.AddChild(col);

        var data = LegacyStore.Data;
        var chain = new List<NodeView>();
        var caps = new List<NodeView>();
        foreach (var t in forkCapstones ? list.Where(t => !t.Capstone) : list)
        {
            var v = MakeNode(t, data);
            col.AddChild(v.Root);
            chain.Add(v);
        }

        if (forkCapstones)
        {
            var capRow = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center, MouseFilter = Control.MouseFilterEnum.Ignore };
            capRow.AddThemeConstantOverride("separation", 14);
            var capList = list.Where(t => t.Capstone).ToList();
            for (var i = 0; i < capList.Count; i++)
            {
                if (i > 0)
                {
                    var or = LgUi.Txt("或", 24, Pal.Dim, true);
                    or.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
                    capRow.AddChild(or);
                }

                var v = MakeNode(capList[i], data);
                capRow.AddChild(v.Root);
                caps.Add(v);
            }

            col.AddChild(capRow);
        }

        // 万一屏幕放不下整条分支，就整体按比例缩小一点
        var k = 1f;

        void Fit()
        {
            if (!GodotObject.IsInstanceValid(col) || !GodotObject.IsInstanceValid(canvas)) return;
            var need = col.GetCombinedMinimumSize().Y;
            var have = canvas.Size.Y;
            k = need > have && have > 0 ? have / need : 1f;
            col.PivotOffset = new Vector2(canvas.Size.X / 2, 0);
            col.Scale = new Vector2(k, k);
            lines.QueueRedraw();
        }

        lines.Draw += () => DrawConnectors(lines, chain, caps, k);
        col.SortChildren += () => lines.QueueRedraw();
        canvas.Resized += Fit;
        LgUi.Delay(0.05, Fit);
        return canvas;
    }

    private static NodeView MakeNode(TalentDef t, LegacySaveData data)
    {
        var equipped = LegacyStore.Level(t.Id) > 0 && LegacyStore.IsEquipped(EquipCharacter(t), t.Id);
        var v = NodeView.Build(t, data, () => t.Id == _selected, Select, ShowTip, HideTip, equipped);
        Views[t.Id] = v;
        return v;
    }

    private static void DrawConnectors(Control lines, List<NodeView> chain, List<NodeView> caps, float scale)
    {
        if (chain.Count == 0) return;
        var inv = lines.GetGlobalTransform().AffineInverse();
        Vector2 Center(NodeView v) => inv * v.Holder.GetGlobalRect().GetCenter();
        for (var i = 0; i + 1 < chain.Count; i++)
            Connector(lines, Center(chain[i]), chain[i].Radius * scale, Center(chain[i + 1]), chain[i + 1].Radius * scale, chain[i].Level > 0);
        var last = chain[^1];
        foreach (var c in caps) Connector(lines, Center(last), last.Radius * scale, Center(c), c.Radius * scale, last.Level > 0);
    }

    private static void Connector(Control ci, Vector2 a, float ra, Vector2 b, float rb, bool lit)
    {
        var d = b - a;
        if (d.Length() < 1) return;
        var dir = d.Normalized();
        var p0 = a + dir * (ra + 9);
        var p1 = b - dir * (rb + 9);
        if ((p1 - p0).Dot(dir) <= 4) return;
        var col = lit ? Pal.A(Pal.Gold, 0.9f) : Pal.A(Pal.BronzeDim, 0.95f);
        ci.DrawLine(p0, p1, col, lit ? 3f : 2f, true);
        LgUi.Diamond(ci, (p0 + p1) / 2, lit ? 4.5f : 3.5f, col);
    }

    /// <summary>点选一个节点：只刷新选中圈和右侧详情，不重建整棵树。</summary>
    private static void Select(TalentDef t)
    {
        if (_selected == t.Id) return;
        _selected = t.Id;
        _message = "";
        foreach (var v in Views.Values)
        {
            if (GodotObject.IsInstanceValid(v.Face)) v.Face.QueueRedraw();
        }

        LgUi.Defer(RebuildDetail);
    }

    // ---------- 悬停提示 ----------

    private static void ShowTip(NodeView v)
    {
        HideTip();
        var stage = _stage;
        if (stage == null || !GodotObject.IsInstanceValid(stage)) return;
        var t = v.Def;
        var data = LegacyStore.Data;
        NodeView.StateOf(t, data.Levels, out var lv, out var reason);

        var panel = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Ignore, ZIndex = 100 };
        panel.AddThemeStyleboxOverride("panel", Skin.Tip(22, 16));
        var box = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        box.AddThemeConstantOverride("separation", 4);
        panel.AddChild(box);
        box.AddChild(LgUi.Txt(t.MaxLevel > 1 ? $"{t.Name}　{lv}/{t.MaxLevel} 级" : t.Name, 23, Pal.Gold, true));
        var effect = lv >= t.MaxLevel ? t.Effects[t.MaxLevel - 1] : t.Effects[lv];
        var prefix = lv == 0 || lv >= t.MaxLevel ? "" : "下一级：";
        box.AddChild(LgUi.Rich(prefix + LgUi.HighlightNumbers(effect), 19, Pal.Cream, 340));
        string status;
        Color statusColor;
        if (!t.Implemented)
        {
            status = "开发中，暂时不能学";
            statusColor = Pal.Faint;
        }
        else if (lv >= t.MaxLevel)
        {
            status = "已满级";
            statusColor = Pal.GoldBright;
        }
        else if (reason != null)
        {
            status = reason;
            statusColor = Pal.Red;
        }
        else
        {
            var cost = t.Costs[lv];
            status = data.Embers >= cost ? $"可以学习 · {cost} 余烬" : $"需要 {cost} 余烬（还差 {cost - data.Embers}）";
            statusColor = data.Embers >= cost ? Pal.Green : Pal.Dim;
        }

        var st = LgUi.Para(status, 18, statusColor, 340);
        box.AddChild(st);
        var ch = EquipCharacter(t);
        var on = lv > 0 && LegacyStore.IsEquipped(ch, t.Id);
        box.AddChild(LgUi.Para(
            $"负重 {t.Load} 点" + (lv > 0 ? on ? $" · {Talents.CharacterName(ch)}已带上" : $" · {Talents.CharacterName(ch)}没带" : ""),
            18, on ? Pal.Green : Pal.Dim, 340));
        stage.AddChild(panel);
        _tip = panel;

        var inv = stage.GetGlobalTransform().AffineInverse();
        var rect = v.Holder.GetGlobalRect();
        var tl = inv * rect.Position;
        var br = inv * rect.End;
        var x = br.X + 10;
        if (x + 390 > StageW - 20) x = tl.X - 390 - 10;
        var y = Math.Clamp(tl.Y, 20, StageH - 230);
        panel.Position = new Vector2(x, y);
    }

    private static void HideTip()
    {
        if (_tip != null && GodotObject.IsInstanceValid(_tip)) _tip.QueueFree();
        _tip = null;
    }

    // ---------- 右侧详情 ----------

    private static void RebuildDetail()
    {
        var d = _detail;
        if (d == null || !GodotObject.IsInstanceValid(d)) return;
        foreach (var child in d.GetChildren())
        {
            d.RemoveChild(child);
            child.QueueFree();
        }

        if (_gallery)
        {
            d.AddChild(LgUi.Txt("素材预览", 36, Pal.GoldBright, true, 8));
            d.AddChild(Centered(LgUi.Divider(440)));
            d.AddChild(LgUi.Para("这里列出游戏自带、MOD 可以借用的界面图片。请把左边整页截图发给作者（可以滚动，分几张截）。作者会挑选合适的素材，让下一版界面更像原版。", 21, Pal.Cream));
            d.AddChild(LgUi.Para("这些图片都在你自己电脑上的游戏里，MOD 只是借来显示。", 18, Pal.Dim));
            return;
        }

        var t = Talents.Get(_selected);
        if (t == null || (_charTab ? t.Branch != Branch.Character || t.CharacterKey != _char : t.Branch == Branch.Character))
        {
            t = _charTab ? Talents.InBranch(Branch.Character, _char).FirstOrDefault() : Talents.Get(Talents.Tough);
            if (t == null) return;
            _selected = t.Id;
        }

        var data = LegacyStore.Data;
        var state = NodeView.StateOf(t, data.Levels, out var lv, out var reason);

        // 顶部：大图标 + 名字 + 标签
        var top = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        top.AddThemeConstantOverride("separation", 20);
        var big = new Control { CustomMinimumSize = new Vector2(120, 120), MouseFilter = Control.MouseFilterEnum.Ignore };
        var bigFace = new Control { MouseFilter = Control.MouseFilterEnum.Ignore };
        bigFace.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        bigFace.Draw += () => NodeView.DrawSocket(bigFace, t, state, lv, false, 52);
        big.AddChild(bigFace);
        big.AddChild(NodeView.IconControl(t, state, 52, new Vector2(120, 120)));
        top.AddChild(big);
        var nameCol = new VBoxContainer { Alignment = BoxContainer.AlignmentMode.Center, MouseFilter = Control.MouseFilterEnum.Ignore };
        nameCol.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        nameCol.AddThemeConstantOverride("separation", 8);
        nameCol.AddChild(LgUi.Txt(t.Name, 40, t.Capstone ? Pal.GoldBright : Pal.Cream, true, 8));
        var tags = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        tags.AddThemeConstantOverride("separation", 6);
        tags.AddChild(LgUi.Pill(t.Branch == Branch.Character ? Talents.CharacterName(t.CharacterKey) : Talents.BranchName(t.Branch), Pal.Dim));
        if (t.Capstone) tags.AddChild(LgUi.Pill("终极", Pal.Gold));
        if (!string.IsNullOrEmpty(t.ExclusiveGroup)) tags.AddChild(LgUi.Pill("二选一", Pal.Ember));
        if (t.Branch == Branch.Character && t.Style.Length > 0) tags.AddChild(LgUi.Pill(t.Style, Pal.Dim));
        if (!t.Implemented) tags.AddChild(LgUi.Pill("开发中", Pal.Faint));
        if (t.Experimental) tags.AddChild(LgUi.Pill("试验中", Pal.Ember));
        if (t.CoopNote.Length > 0) tags.AddChild(LgUi.Pill(t.CoopNote, Pal.Dim));
        nameCol.AddChild(tags);
        top.AddChild(nameCol);
        d.AddChild(top);
        d.AddChild(Centered(LgUi.Divider(470)));

        // 等级
        var lvRow = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        lvRow.AddThemeConstantOverride("separation", 14);
        lvRow.AddChild(LgUi.Txt("等级", 20, Pal.Dim));
        if (t.MaxLevel > 1)
        {
            var pips = new Control { CustomMinimumSize = new Vector2(30 + t.MaxLevel * 22, 24), MouseFilter = Control.MouseFilterEnum.Ignore };
            pips.Draw += () => NodeView.DrawPips(pips, t.MaxLevel, lv, 7f, 22);
            lvRow.AddChild(pips);
            lvRow.AddChild(LgUi.Txt($"{lv} / {t.MaxLevel}", 24, lv > 0 ? Pal.Gold : Pal.Cream, true));
        }
        else
        {
            lvRow.AddChild(LgUi.Txt(lv > 0 ? "已学会" : "尚未学习", 22, lv > 0 ? Pal.Gold : Pal.Cream, true));
        }

        d.AddChild(lvRow);
        var equipChar = EquipCharacter(t);
        d.AddChild(LoadRow(t, lv, equipChar));

        // 效果：单级天赋直接写；多级天赋列出每一级（已学的标金，下一级高亮）
        if (t.MaxLevel == 1)
        {
            d.AddChild(Section("效果"));
            d.AddChild(LgUi.Rich(LgUi.HighlightNumbers(t.Effects[0]), 24, Pal.Cream));
        }
        else
        {
            d.AddChild(Section("各级效果"));
            for (var i = 0; i < t.MaxLevel; i++) d.AddChild(LevelRow(t, i, lv));
        }

        if (reason != null && t.Implemented && lv < t.MaxLevel)
            d.AddChild(LgUi.Para(reason, 20, Pal.Red));

        d.AddChild(new Control { SizeFlagsVertical = Control.SizeFlags.ExpandFill, MouseFilter = Control.MouseFilterEnum.Ignore });

        if (_message.Length > 0) d.AddChild(LgUi.Para(_message, 20, Pal.Gold));

        // 花费 + 按钮
        if (t.Implemented && lv < t.MaxLevel)
        {
            var cost = t.Costs[lv];
            var costRow = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center, MouseFilter = Control.MouseFilterEnum.Ignore };
            costRow.AddThemeConstantOverride("separation", 8);
            costRow.AddChild(LgUi.Txt("花费", 20, Pal.Dim));
            var fl = Skin.EmberIcon(32);
            fl.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
            costRow.AddChild(fl);
            costRow.AddChild(LgUi.Txt(cost.ToString(), 30, data.Embers >= cost ? Pal.Ember : Pal.Red, true, 6));
            costRow.AddChild(LgUi.Txt($"（拥有 {data.Embers}）", 18, Pal.Dim));
            d.AddChild(costRow);
        }

        var buttons = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        buttons.AddThemeConstantOverride("separation", 12);
        var learn = ActionButton(t, state, lv, reason, data);
        learn.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        buttons.AddChild(learn);
        var equip = EquipButton(t, lv, equipChar);
        equip.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        buttons.AddChild(equip);
        d.AddChild(buttons);
    }

    /// <summary>带天赋时算在哪个角色的携带方案里：角色专精算它自己的角色，通用天赋算正在搭配的角色。</summary>
    private static string EquipCharacter(TalentDef t) => t.Branch == Branch.Character ? t.CharacterKey : _char;

    /// <summary>详情里的“负重”一行：占几点、这个角色带了没有、带不上的原因。</summary>
    private static Control LoadRow(TalentDef t, int lv, string ch)
    {
        var row = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        row.AddThemeConstantOverride("separation", 14);
        row.AddChild(LgUi.Txt("负重", 20, Pal.Dim));
        row.AddChild(LgUi.Txt($"{t.Load} 点", 24, t.Capstone ? Pal.GoldBright : Pal.Cream, true));
        var name = Talents.CharacterName(ch);
        var list = LegacyStore.LoadoutOf(ch);
        string text;
        Color color;
        if (!t.Implemented || lv <= 0)
        {
            text = t.Capstone ? "学会后才能带 · 终极每局只能带 1 个" : "学会后才能带";
            color = Pal.Faint;
        }
        else if (list.Contains(t.Id))
        {
            text = $"{name}已带上";
            color = Pal.Green;
        }
        else
        {
            var why = Loadout.CannotEquip(t, LegacyStore.Data.Levels, list, LegacyStore.Data.LoadLimit, ch, replaceCapstone: true);
            var other = t.Capstone ? Loadout.CapstoneIn(list) : null;
            text = why != null ? $"{name}没带 · {why}"
                : other != null ? $"{name}没带 · 带上会换下「{other.Name}」"
                : $"{name}没带";
            color = why != null ? Pal.Red : Pal.Dim;
        }

        var state = LgUi.Para(text, 19, color);
        state.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        row.AddChild(state);
        return row;
    }

    private static Button EquipButton(TalentDef t, int lv, string ch)
    {
        var list = LegacyStore.LoadoutOf(ch);
        string text;
        var enabled = false;
        var primary = false;
        if (!t.Implemented || lv <= 0)
        {
            text = "未学会";
        }
        else if (list.Contains(t.Id))
        {
            text = "卸  下";
            enabled = true;
        }
        else if (Loadout.CannotEquip(t, LegacyStore.Data.Levels, list, LegacyStore.Data.LoadLimit, ch, replaceCapstone: true) == null)
        {
            text = t.Capstone && Loadout.CapstoneIn(list) != null ? "换上终极" : "带  上";
            enabled = true;
            primary = true;
        }
        else
        {
            text = "负重不够";
        }

        var b = LgUi.Btn(text, () => ToggleEquip(t), 26, 0, 72, primary);
        b.Disabled = !enabled;
        return b;
    }

    private static void ToggleEquip(TalentDef t)
    {
        var ch = EquipCharacter(t);
        string msg;
        if (LegacyStore.IsEquipped(ch, t.Id)) LegacyStore.Unequip(t, ch, out msg);
        else LegacyStore.TryEquip(t, ch, out msg);
        _message = msg;
        LgUi.Defer(Rebuild);
    }

    // ---------- 携带方案（树下方的一条） ----------

    private static void RebuildLoadBar()
    {
        var bar = _bar;
        if (bar == null || !GodotObject.IsInstanceValid(bar)) return;
        foreach (var child in bar.GetChildren())
        {
            bar.RemoveChild(child);
            child.QueueFree();
        }

        var data = LegacyStore.Data;
        var limit = data.LoadLimit;
        var used = LegacyStore.UsedLoad(_char);

        // 6 个角色小头像（点一下切换正在搭配的角色）+ 角色名
        var icons = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        icons.AddThemeConstantOverride("separation", 6);
        icons.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
        foreach (var c in Talents.Characters) icons.AddChild(LoadoutCharButton(c));
        bar.AddChild(icons);
        var who = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore, Alignment = BoxContainer.AlignmentMode.Center };
        who.AddThemeConstantOverride("separation", -4);
        who.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
        who.CustomMinimumSize = new Vector2(96, 0);
        who.AddChild(LgUi.Txt("携带方案", 15, Pal.Dim, outline: 3));
        who.AddChild(LgUi.Txt(Talents.CharacterName(_char), 22, Pal.GoldBright, true));
        bar.AddChild(who);

        var meter = new Control
        {
            CustomMinimumSize = new Vector2(Loadout.MaxLimit * MeterCell, 30),
            SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
            MouseFilter = Control.MouseFilterEnum.Pass,
            TooltipText = $"负重：每局能带的天赋。\n天赋占 1 / 3 / 6 点，终极每局只能带 1 个。\n上限 {limit} 点，可以用余烬提高，最高 {Loadout.MaxLimit} 点。\n每个角色单独搭配。",
        };
        meter.Draw += () => DrawMeter(meter, used, limit);
        bar.AddChild(meter);
        var count = LgUi.Txt($"{used}/{limit}", 25, used > 0 ? Pal.Cream : Pal.Dim, true);
        count.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
        bar.AddChild(count);

        var light = (int)Math.Round(EmberMath.LightBonus(used) * 100);
        var bonus = LgUi.Txt($"轻装 +{light}%", 19, light > 0 ? Pal.Ember : Pal.Dim);
        bonus.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
        bonus.MouseFilter = Control.MouseFilterEnum.Pass;
        bonus.TooltipText = $"轻装奖励：每少带 1 点负重（按 {Loadout.MaxLimit} 点算），这局结算余烬 +3%。\n什么都不带（或选角时关闭传承）= +30%。";
        bar.AddChild(bonus);

        var price = Loadout.RaisePrice(limit);
        Button raise;
        if (price <= 0)
        {
            raise = LgUi.Btn("上限已满", () => { }, 18, 170, 46);
            raise.Disabled = true;
        }
        else
        {
            raise = LgUi.Btn($"提高上限 · {price}", RaiseLimit, 18, 170, 46, primary: data.Embers >= price);
            raise.Disabled = data.Embers < price;
            raise.TooltipText = $"花 {price} 余烬，负重上限 {limit} → {limit + 1}（所有角色通用）";
        }

        raise.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
        bar.AddChild(raise);
    }

    private const float MeterCell = 19;

    /// <summary>负重条：实心 = 已带，空心 = 还能带，暗格 = 还没解锁的上限。</summary>
    private static void DrawMeter(Control c, int used, int limit)
    {
        const float cell = MeterCell;
        var h = c.Size.Y;
        for (var i = 0; i < Loadout.MaxLimit; i++)
        {
            var rect = new Rect2(i * cell + 2, 3, cell - 5, h - 6);
            if (i < used)
            {
                c.DrawRect(rect, Pal.Gold);
                c.DrawRect(rect, Pal.GoldBright, false, 1.2f);
            }
            else if (i < limit)
            {
                c.DrawRect(rect, Pal.A(Pal.Gold, 0.08f));
                c.DrawRect(rect, Pal.A(Pal.Cream, 0.75f), false, 1.4f);
            }
            else
            {
                c.DrawRect(rect, Pal.A(Pal.Socket, 0.9f));
                c.DrawRect(rect, Pal.A(Pal.Faint, 0.6f), false, 1f);
            }
        }
    }

    /// <summary>携带方案里的角色小头像：点一下切换正在搭配的角色。</summary>
    private static Control LoadoutCharButton(CharacterInfo c)
    {
        const float size = 40;
        var selected = c.Key == _char;
        var holder = new Control
        {
            CustomMinimumSize = new Vector2(size, size),
            SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
            MouseFilter = Control.MouseFilterEnum.Stop,
            MouseDefaultCursorShape = Control.CursorShape.PointingHand,
            TooltipText = $"{c.Name}：负重 {LegacyStore.UsedLoad(c.Key)}/{LegacyStore.Data.LoadLimit}",
        };
        var icon = CharacterIcon(c.Key, size - 6);
        icon.Position = new Vector2(3, 3);
        if (!selected) icon.Modulate = new Color(0.62f, 0.62f, 0.66f);
        holder.AddChild(icon);
        var ring = new Control { MouseFilter = Control.MouseFilterEnum.Ignore };
        ring.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        ring.Draw += () =>
        {
            var center = ring.Size / 2;
            ring.DrawArc(center, size / 2 - 1.5f, 0, Mathf.Tau, 48, selected ? Pal.GoldBright : Pal.A(Pal.Bronze, 0.6f), selected ? 3f : 1.5f, true);
        };
        holder.AddChild(ring);
        holder.GuiInput += e =>
        {
            if (e is not InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } || _char == c.Key) return;
            _char = c.Key;
            if (_charTab) _selected = Talents.Specialty(c.Key);
            _message = "";
            LgUi.Defer(Rebuild);
        };
        holder.MouseEntered += () => LgUi.Pop(holder, 1.08f);
        holder.MouseExited += () => LgUi.Pop(holder, 1f);
        return holder;
    }

    private static void RaiseLimit()
    {
        var before = LegacyStore.Data.Embers;
        var ok = LegacyStore.TryRaiseLimit(out var msg);
        _message = msg;
        LgUi.Defer(() =>
        {
            Rebuild();
            if (ok) AnimateEmbers(before, LegacyStore.Data.Embers);
        });
    }

    private static Control LevelRow(TalentDef t, int i, int lv)
    {
        var learned = i < lv;
        var next = i == lv && t.Implemented;
        var box = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        var sb = new StyleBoxFlat { BgColor = next ? Pal.A(Pal.Gold, 0.1f) : new Color(0, 0, 0, 0) };
        if (next)
        {
            sb.BorderColor = Pal.A(Pal.Gold, 0.45f);
            sb.SetBorderWidthAll(1);
        }

        sb.SetCornerRadiusAll(5);
        sb.ContentMarginLeft = 10;
        sb.ContentMarginRight = 12;
        sb.ContentMarginTop = 4;
        sb.ContentMarginBottom = 4;
        box.AddThemeStyleboxOverride("panel", sb);

        var row = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        row.AddThemeConstantOverride("separation", 12);
        box.AddChild(row);
        var mark = new Control { CustomMinimumSize = new Vector2(14, 28), MouseFilter = Control.MouseFilterEnum.Ignore };
        mark.Draw += () =>
        {
            var p = mark.Size / 2;
            if (learned)
            {
                LgUi.Diamond(mark, p, 6, Pal.Gold);
                return;
            }

            var r = 6f;
            var pts = new[] { p + new Vector2(0, -r), p + new Vector2(r, 0), p + new Vector2(0, r), p + new Vector2(-r, 0), p + new Vector2(0, -r) };
            mark.DrawPolyline(pts, next ? Pal.GoldBright : Pal.Faint, 1.4f, true);
        };
        row.AddChild(mark);
        row.AddChild(LgUi.Txt($"{i + 1}级", 20, learned ? Pal.Gold : next ? Pal.GoldBright : Pal.Faint, true));
        row.AddChild(LgUi.Rich(learned || next ? LgUi.HighlightNumbers(t.Effects[i]) : t.Effects[i], 21, learned || next ? Pal.Cream : Pal.Dim));
        var cost = LgUi.Txt(learned ? "已学" : t.Costs[i].ToString(), 19, learned ? Pal.Faint : next ? Pal.Ember : Pal.Dim, true, 4);
        cost.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
        row.AddChild(cost);
        return box;
    }

    // ---------- 测试模式：素材预览 ----------

    private static void BuildGalleryPage(Control body)
    {
        var panel = new PanelContainer { Size = body.Size };
        panel.AddThemeStyleboxOverride("panel", Skin.Panel(20));
        body.AddChild(panel);
        var scroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        panel.AddChild(scroll);
        var grid = new GridContainer { Columns = 6 };
        grid.AddThemeConstantOverride("h_separation", 10);
        grid.AddThemeConstantOverride("v_separation", 12);
        scroll.AddChild(grid);
        foreach (var spec in GameAssets.Gallery)
        {
            var cell = new VBoxContainer { CustomMinimumSize = new Vector2(172, 0), MouseFilter = Control.MouseFilterEnum.Ignore };
            cell.AddThemeConstantOverride("separation", 2);
            var frame = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
            var fsb = new StyleBoxFlat { BgColor = new Color(0.16f, 0.16f, 0.19f) };
            fsb.SetCornerRadiusAll(4);
            fsb.SetContentMarginAll(4);
            frame.AddThemeStyleboxOverride("panel", fsb);
            var tex = GameAssets.Icon(spec);
            frame.AddChild(new TextureRect
            {
                Texture = tex,
                CustomMinimumSize = new Vector2(164, 110),
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                MouseFilter = Control.MouseFilterEnum.Ignore,
            });
            cell.AddChild(frame);
            cell.AddChild(LgUi.Para(spec, 13, Pal.Cream, 168));
            cell.AddChild(LgUi.Txt(tex == null ? "（没找到）" : $"{tex.GetWidth()}×{tex.GetHeight()}", 13, Pal.Dim, outline: 2));
            grid.AddChild(cell);
        }
    }

    private static Control Section(string text)
    {
        var row = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        row.AddThemeConstantOverride("separation", 8);
        var dot = new Control { CustomMinimumSize = new Vector2(12, 12), SizeFlagsVertical = Control.SizeFlags.ShrinkCenter, MouseFilter = Control.MouseFilterEnum.Ignore };
        dot.Draw += () => LgUi.Diamond(dot, dot.Size / 2, 5, Pal.Bronze);
        row.AddChild(dot);
        row.AddChild(LgUi.Txt(text, 20, Pal.Dim, true));
        return row;
    }

    private static Control Centered(Control c)
    {
        c.SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter;
        return c;
    }

    private static Button ActionButton(TalentDef t, NodeState state, int lv, string? reason, LegacySaveData data)
    {
        string text;
        var enabled = false;
        if (state == NodeState.Future)
        {
            text = "开发中";
        }
        else if (lv >= t.MaxLevel)
        {
            text = "已满级";
        }
        else if (reason != null)
        {
            text = "未解锁";
        }
        else if (data.Embers < t.Costs[lv])
        {
            text = $"还差 {t.Costs[lv] - data.Embers} 余烬";
        }
        else
        {
            text = lv == 0 ? "学  习" : $"升到 {lv + 1} 级";
            enabled = true;
        }

        var b = LgUi.Btn(text, () => Buy(t), 26, 0, 72, primary: enabled);
        b.Disabled = !enabled;
        return b;
    }

    private static void Buy(TalentDef t)
    {
        var before = LegacyStore.Data.Embers;
        var ok = LegacyStore.TryBuy(t, out var msg);
        _message = msg;
        LgUi.Defer(() =>
        {
            Rebuild();
            if (!ok) return;
            AnimateEmbers(before, LegacyStore.Data.Embers);
            LgUi.Delay(0.06, () => Celebrate(t.Id));
        });
    }

    /// <summary>学会天赋时，节点闪一下并迸出金色火星。</summary>
    private static void Celebrate(string id)
    {
        if (!Views.TryGetValue(id, out var v) || _stage == null || !GodotObject.IsInstanceValid(v.Holder)) return;
        var holder = v.Holder;
        holder.PivotOffset = holder.Size / 2;
        holder.Scale = new Vector2(1.3f, 1.3f);
        var tw = LgUi.Anim(holder);
        if (tw == null) holder.Scale = Vector2.One;
        else tw.TweenProperty(holder, "scale", Vector2.One, 0.35).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);

        var inv = _stage.GetGlobalTransform().AffineInverse();
        var center = inv * holder.GetGlobalRect().GetCenter();
        var ramp = new Gradient();
        ramp.SetColor(0, Pal.GoldBright);
        ramp.SetColor(1, Pal.A(Pal.Ember, 0f));
        var burst = new CpuParticles2D
        {
            Position = center,
            Amount = 34,
            Lifetime = 0.9,
            OneShot = true,
            Explosiveness = 0.92f,
            Spread = 180,
            Gravity = new Vector2(0, 160),
            InitialVelocityMin = 90,
            InitialVelocityMax = 230,
            ScaleAmountMin = 2.5f,
            ScaleAmountMax = 5f,
            ColorRamp = ramp,
            Emitting = true,
        };
        _stage.AddChild(burst);
        LgUi.Delay(1.6, () =>
        {
            if (GodotObject.IsInstanceValid(burst)) burst.QueueFree();
        });
    }

    // ---------- 重置确认 ----------

    private static void ShowResetConfirm()
    {
        var stage = _stage;
        if (stage == null || !GodotObject.IsInstanceValid(stage)) return;
        CloseModal();
        HideTip();
        var spent = Talents.SpentOn(LegacyStore.Data.Levels);

        var modal = new Control { Size = new Vector2(StageW, StageH), MouseFilter = Control.MouseFilterEnum.Stop, ZIndex = 200 };
        var dim = new ColorRect { Color = new Color(0, 0, 0, 0.6f), Size = new Vector2(StageW, StageH), MouseFilter = Control.MouseFilterEnum.Stop };
        modal.AddChild(dim);
        var panel = new PanelContainer { Position = new Vector2(600, 300), Size = new Vector2(720, 0) };
        panel.AddThemeStyleboxOverride("panel", Skin.Popup(72, 60));
        if (!Skin.HasTextures) LgUi.Ornament(panel);
        var v = new VBoxContainer();
        v.AddThemeConstantOverride("separation", 16);
        panel.AddChild(v);
        var title = LgUi.Txt("重置全部天赋？", 38, Pal.GoldBright, true, 8);
        title.HorizontalAlignment = Godot.HorizontalAlignment.Center;
        v.AddChild(title);
        v.AddChild(Centered(LgUi.Divider(420)));
        var body = LgUi.Para(spent > 0 ? $"已投入的 {spent} 余烬会全部退回，可以重新分配；携带方案会清空，负重上限保留。重置完全免费。" : "现在还没有学任何天赋，不需要重置。", 23, Pal.Cream);
        body.HorizontalAlignment = Godot.HorizontalAlignment.Center;
        v.AddChild(body);
        var buttons = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        buttons.AddThemeConstantOverride("separation", 24);
        if (spent > 0)
        {
            buttons.AddChild(LgUi.Btn("确定重置", () =>
            {
                var before = LegacyStore.Data.Embers;
                var refund = LegacyStore.ResetAll();
                _message = $"已重置所有天赋，退回 {refund} 余烬。";
                CloseModal();
                LgUi.Defer(() =>
                {
                    Rebuild();
                    AnimateEmbers(before, LegacyStore.Data.Embers);
                });
            }, 24, 220, 70));
            Skin.Apply((Button)buttons.GetChild(buttons.GetChildCount() - 1), Skin.ButtonKind.Confirm);
        }

        var close = LgUi.Btn(spent > 0 ? "取消" : "好", CloseModal, 24, 190, 70);
        Skin.Apply(close, spent > 0 ? Skin.ButtonKind.Cancel : Skin.ButtonKind.Confirm);
        buttons.AddChild(close);
        v.AddChild(buttons);
        modal.AddChild(panel);
        stage.AddChild(modal);
        _modal = modal;
        LgUi.FadeIn(modal, 0.15);
    }

    private static void CloseModal()
    {
        if (_modal != null && GodotObject.IsInstanceValid(_modal)) _modal.QueueFree();
        _modal = null;
    }

    // ---------- 更新说明（只弹一次） ----------

    private static void ShowNotice()
    {
        var stage = _stage;
        var text = LegacyStore.Data.Notice;
        if (stage == null || !GodotObject.IsInstanceValid(stage) || text.Length == 0) return;
        LegacyStore.Data.Notice = "";
        LegacyStore.Save();
        CloseModal();
        HideTip();

        var modal = new Control { Size = new Vector2(StageW, StageH), MouseFilter = Control.MouseFilterEnum.Stop, ZIndex = 200 };
        var dim = new ColorRect { Color = new Color(0, 0, 0, 0.6f), Size = new Vector2(StageW, StageH), MouseFilter = Control.MouseFilterEnum.Stop };
        modal.AddChild(dim);
        var panel = new PanelContainer { Position = new Vector2(540, 250), Size = new Vector2(840, 0) };
        panel.AddThemeStyleboxOverride("panel", Skin.Popup(72, 60));
        if (!Skin.HasTextures) LgUi.Ornament(panel);
        var v = new VBoxContainer();
        v.AddThemeConstantOverride("separation", 16);
        panel.AddChild(v);
        var title = LgUi.Txt("传承更新", 38, Pal.GoldBright, true, 8);
        title.HorizontalAlignment = Godot.HorizontalAlignment.Center;
        v.AddChild(title);
        v.AddChild(Centered(LgUi.Divider(420)));
        v.AddChild(LgUi.Para(text, 22, Pal.Cream, 690));
        var ok = LgUi.Btn("知道了", CloseModal, 24, 220, 70);
        Skin.Apply(ok, Skin.ButtonKind.Confirm);
        v.AddChild(Centered(ok));
        modal.AddChild(panel);
        stage.AddChild(modal);
        _modal = modal;
        LgUi.FadeIn(modal, 0.15);
    }

    // ---------- 测试模式 ----------

    private static void OnTitleClicked()
    {
        var now = Godot.Time.GetTicksMsec();
        if (_titleClicks == 0 || now - _firstClickMs > 3000)
        {
            _titleClicks = 0;
            _firstClickMs = now;
        }

        if (++_titleClicks < 5) return;
        _titleClicks = 0;
        _testMode = !_testMode;
        if (!_testMode) _gallery = false;
        _message = _testMode ? "已打开测试模式：右上角多了「测试：+500」按钮。" : "已关闭测试模式。";
        ModEntry.Log.Info($"Test mode {(_testMode ? "on" : "off")}");
        LgUi.Defer(Rebuild);
    }
}
