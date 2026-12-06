namespace SpireLegacy;

/// <summary>
/// 主菜单「传承」面板：四个标签页（体魄、财富、智识、角色专精），
/// 每个天赋显示等级、效果、花费；右上角是余烬余额和重置按钮。
/// 第一版是简易的列表 + 按钮。
/// </summary>
internal static class LegacyPanel
{
    private static Control? _root;
    private static VBoxContainer? _content;
    private static Branch _tab = Branch.Mind;
    private static string _char = "Fool";
    private static string _message = "";
    private static bool _resetArmed;
    private static int _scroll;

    // 测试模式：连点标题 5 下打开，只在这次游戏运行期间有效。
    private static bool _testMode;
    private static int _titleClicks;
    private static ulong _firstClickMs;

    public static bool IsOpen => _root != null && GodotObject.IsInstanceValid(_root);

    public static void Open()
    {
        Close();
        var layer = LgUi.Layer();
        if (layer == null) return;

        var root = new Control { Name = "LegacyPanel", Theme = LgUi.MakeTheme(), MouseFilter = Control.MouseFilterEnum.Stop };
        root.SetAnchorsPreset(Control.LayoutPreset.FullRect);

        var dim = new ColorRect { Color = new Color(0, 0, 0, 0.78f), MouseFilter = Control.MouseFilterEnum.Stop };
        dim.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        dim.GuiInput += e =>
        {
            // 点面板外面的空白处 = 关闭
            if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left }) LgUi.Defer(Close);
        };
        root.AddChild(dim);

        var margin = new MarginContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        margin.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        margin.AddThemeConstantOverride("margin_left", 150);
        margin.AddThemeConstantOverride("margin_right", 150);
        margin.AddThemeConstantOverride("margin_top", 60);
        margin.AddThemeConstantOverride("margin_bottom", 60);
        root.AddChild(margin);

        var panel = new PanelContainer();
        margin.AddChild(panel);
        var vb = new VBoxContainer();
        vb.AddThemeConstantOverride("separation", 12);
        panel.AddChild(vb);

        layer.AddChild(root);
        _root = root;
        _content = vb;
        _message = "";
        _resetArmed = false;
        _scroll = 0;
        Rebuild();
    }

    public static void Close()
    {
        if (_root != null && GodotObject.IsInstanceValid(_root)) _root.QueueFree();
        _root = null;
        _content = null;
    }

    private static void Refresh() => LgUi.Defer(Rebuild);

    private static void Rebuild()
    {
        var vb = _content;
        if (vb == null || !GodotObject.IsInstanceValid(vb)) return;

        var oldScroll = vb.FindChild("TalentScroll", false, false) as ScrollContainer;
        if (oldScroll != null) _scroll = oldScroll.ScrollVertical;
        foreach (var child in vb.GetChildren())
        {
            vb.RemoveChild(child);
            child.QueueFree();
        }

        var data = LegacyStore.Data;

        // ---- 标题行 ----
        var header = new HBoxContainer();
        header.AddThemeConstantOverride("separation", 16);
        var title = LgUi.MakeLabel("尖塔传承", 38, LgUi.Gold);
        title.MouseFilter = Control.MouseFilterEnum.Stop;
        title.GuiInput += e =>
        {
            if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left }) OnTitleClicked();
        };
        header.AddChild(title);
        header.AddChild(LgUi.Spacer());
        if (_testMode)
        {
            header.AddChild(LgUi.MakeButton("测试：+500 余烬", () =>
            {
                LegacyStore.Data.Embers += 500;
                LegacyStore.Save();
                _message = "测试模式：已加 500 余烬（不计入累计获得）。";
                Refresh();
            }, 20));
        }

        header.AddChild(LgUi.MakeLabel($"余烬 {data.Embers}", 32, LgUi.Ember));
        header.AddChild(LgUi.MakeButton(_resetArmed ? "确定重置？再点一次" : "重置天赋", OnReset, 22));
        header.AddChild(LgUi.MakeButton("关闭", Close, 22, 110));
        vb.AddChild(header);

        var spent = Talents.SpentOn(data.Levels);
        var nextRun = data.EnabledForNextRun ? "开" : "关（余烬 +30%）";
        vb.AddChild(LgUi.MakeLabel(
            $"累计获得 {data.TotalEarned} 余烬 · 已投入 {spent} · 下一局传承效果：{nextRun}（在选角界面切换）",
            18, LgUi.TextDim));

        // ---- 标签页 ----
        var tabs = new HBoxContainer();
        tabs.AddThemeConstantOverride("separation", 10);
        foreach (var b in new[] { Branch.Body, Branch.Wealth, Branch.Mind, Branch.Character })
        {
            var branch = b;
            tabs.AddChild(TabButton(Talents.BranchName(branch), _tab == branch, () =>
            {
                _tab = branch;
                _message = "";
                _scroll = 0;
                Refresh();
            }));
        }

        vb.AddChild(tabs);

        if (_tab == Branch.Character)
        {
            var chars = new HBoxContainer();
            chars.AddThemeConstantOverride("separation", 8);
            foreach (var c in Talents.Characters)
            {
                var key = c.Key;
                chars.AddChild(TabButton(c.Name, _char == key, () =>
                {
                    _char = key;
                    _message = "";
                    _scroll = 0;
                    Refresh();
                }, 20));
            }

            vb.AddChild(chars);
        }

        var blurb = _tab == Branch.Character
            ? $"{Talents.CharacterName(_char)}专精（{Talents.Character(_char)?.Theme}）：只在用这个角色时生效。从上往下解锁；两个终极专精只能二选一。"
            : Talents.BranchBlurb(_tab) + "从上往下解锁；终极天赋要先把本分支其他天赋各学 1 级。";
        vb.AddChild(LgUi.MakeLabel(blurb, 19, LgUi.TextDim, wrap: true));

        // ---- 天赋列表 ----
        var scroll = new ScrollContainer { Name = "TalentScroll" };
        scroll.SizeFlagsVertical = Control.SizeFlags.ExpandFill;
        scroll.HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled;
        var list = new VBoxContainer();
        list.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        list.AddThemeConstantOverride("separation", 10);
        scroll.AddChild(list);
        foreach (var t in Talents.InBranch(_tab, _char)) list.AddChild(Row(t, data));
        vb.AddChild(scroll);

        var keep = _scroll;
        if (keep > 0) LgUi.Delay(0.05, () => { if (GodotObject.IsInstanceValid(scroll)) scroll.ScrollVertical = keep; });

        // ---- 底部 ----
        if (_message.Length > 0) vb.AddChild(LgUi.MakeLabel(_message, 20, LgUi.Gold, wrap: true));
        vb.AddChild(LgUi.MakeLabel(
            "天赋从下一局开始生效。每日挑战、Blitz、Dread、自定义模式和联机里自动不生效，但照常结算余烬。",
            17, LgUi.TextDim, wrap: true));
    }

    private static Button TabButton(string text, bool selected, Action onPressed, int size = 24)
    {
        var b = LgUi.MakeButton(text, onPressed, size, 120);
        if (selected)
        {
            var box = LgUi.Box(new Color(0.45f, 0.3f, 0.12f), LgUi.Gold, 2, 8, 10);
            b.AddThemeStyleboxOverride("normal", box);
            b.AddThemeStyleboxOverride("hover", box);
            b.AddThemeColorOverride("font_color", LgUi.Gold);
        }

        return b;
    }

    private static Control Row(TalentDef t, LegacySaveData data)
    {
        var lv = Math.Min(Talents.LevelIn(data.Levels, t.Id), t.MaxLevel);
        var lockReason = lv < t.MaxLevel ? Talents.LockReason(t, data.Levels) : null;

        var panel = new PanelContainer();
        var bg = !t.Implemented ? new Color(0.1f, 0.1f, 0.1f) : lv > 0 ? new Color(0.18f, 0.145f, 0.1f) : LgUi.RowBg;
        var border = lv >= t.MaxLevel ? LgUi.Gold : new Color(0.35f, 0.3f, 0.24f);
        panel.AddThemeStyleboxOverride("panel", LgUi.Box(bg, border, 1, 8, 12));

        var hb = new HBoxContainer();
        hb.AddThemeConstantOverride("separation", 16);
        panel.AddChild(hb);

        var info = new VBoxContainer();
        info.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        info.AddThemeConstantOverride("separation", 4);
        hb.AddChild(info);

        var mainColor = t.Implemented ? LgUi.TextMain : LgUi.TextDim;
        var title = new HBoxContainer();
        title.AddThemeConstantOverride("separation", 12);
        title.AddChild(LgUi.MakeLabel((t.Capstone ? "终极 · " : "") + t.Name, 26, t.Capstone && t.Implemented ? LgUi.Gold : mainColor));
        var levelText = t.MaxLevel > 1 ? $"{lv}/{t.MaxLevel} 级" : lv > 0 ? "已学会" : "未学";
        title.AddChild(LgUi.MakeLabel(levelText, 20, lv > 0 ? LgUi.Good : LgUi.TextDim));
        if (t.Branch == Branch.Character && t.Style.Length > 0) title.AddChild(LgUi.MakeLabel($"〔{t.Style}〕", 18, LgUi.TextDim));
        if (!t.Implemented) title.AddChild(LgUi.MakeLabel("第二版开放", 18, LgUi.TextDim));
        info.AddChild(title);

        string effect;
        if (lv == 0) effect = "效果：" + t.Effects[0];
        else if (lv >= t.MaxLevel) effect = "当前：" + t.Effects[lv - 1];
        else effect = $"当前：{t.Effects[lv - 1]}　→　下一级：{t.Effects[lv]}";
        info.AddChild(LgUi.MakeLabel(effect, 20, mainColor, wrap: true));

        if (t.MaxLevel > 1) info.AddChild(LgUi.MakeLabel("每级花费：" + string.Join(" / ", t.Costs), 17, LgUi.TextDim));
        if (lockReason != null && t.Implemented) info.AddChild(LgUi.MakeLabel(lockReason, 18, LgUi.Bad, wrap: true));

        string btnText;
        var enabled = false;
        if (lv >= t.MaxLevel)
        {
            btnText = "已满级";
        }
        else if (!t.Implemented)
        {
            btnText = "暂未开放";
        }
        else if (lockReason != null)
        {
            btnText = $"未解锁 · {t.Costs[lv]}";
        }
        else
        {
            var cost = t.Costs[lv];
            btnText = (lv == 0 ? "学习" : "升级") + $" · {cost} 余烬";
            enabled = data.Embers >= cost;
        }

        var btn = LgUi.MakeButton(btnText, () =>
        {
            LegacyStore.TryBuy(t, out var msg);
            _message = msg;
            _resetArmed = false;
            Refresh();
        }, 22, 240);
        btn.Disabled = !enabled;
        btn.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
        hb.AddChild(btn);
        return panel;
    }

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
        _message = _testMode ? "已打开测试模式：右上角多了「测试：+500 余烬」按钮。" : "已关闭测试模式。";
        ModEntry.Log.Info($"Test mode {(_testMode ? "on" : "off")}");
        Refresh();
    }

    private static void OnReset()
    {
        if (!_resetArmed)
        {
            _resetArmed = true;
            _message = "再点一次「确定重置」：清空所有天赋，已花的余烬全额退回。";
            Refresh();
            LgUi.Delay(6, () =>
            {
                if (!_resetArmed) return;
                _resetArmed = false;
                _message = "";
                Rebuild();
            });
            return;
        }

        _resetArmed = false;
        var refund = LegacyStore.ResetAll();
        _message = $"已重置所有天赋，退回 {refund} 余烬。";
        Refresh();
    }
}
