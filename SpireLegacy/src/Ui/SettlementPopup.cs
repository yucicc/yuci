namespace SpireLegacy;

/// <summary>一局结束时的「余烬结算」面板：大号数字从 0 涨到本局所得，可以展开看每一项怎么算的。</summary>
internal static class SettlementPopup
{
    private static Control? _root;
    private static bool _layersLogged;

    public static void Close()
    {
        var root = _root;
        _root = null;
        if (root == null || !GodotObject.IsInstanceValid(root)) return;
        if (!root.IsInsideTree())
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

        tw.TweenProperty(root, "modulate:a", 0.0, 0.18);
        tw.TweenCallback(Callable.From(root.QueueFree));
    }

    public static void Show(SettlementRecord r)
    {
        if (_root != null && GodotObject.IsInstanceValid(_root)) _root.QueueFree();
        _root = null;
        var layer = LgUi.Layer();
        if (layer == null) return;

        var root = new Control { Name = "SettlementPopup", Theme = LgUi.MakeTheme(), MouseFilter = Control.MouseFilterEnum.Ignore };
        root.SetAnchorsPreset(Control.LayoutPreset.FullRect);

        var panel = new PanelContainer();
        panel.AnchorLeft = 0.5f;
        panel.AnchorRight = 0.5f;
        panel.OffsetLeft = -380;
        panel.OffsetRight = 380;
        panel.OffsetTop = 56;
        panel.GrowHorizontal = Control.GrowDirection.Both;
        panel.AddThemeStyleboxOverride("panel", Skin.Panel(36));
        if (!Skin.HasTextures) LgUi.Ornament(panel);
        root.AddChild(panel);

        var v = new VBoxContainer();
        v.AddThemeConstantOverride("separation", 10);
        panel.AddChild(v);

        // 标题写在游戏奖励画面的羊皮纸横幅上
        v.AddChild(Shrink(Skin.Banner("余烬结算", 34, new Vector2(520, 94))));
        v.AddChild(Center(LgUi.Txt("尖塔传承", 18, Pal.Dim)));

        // 主角：火焰 + 涨上去的数字
        var hero = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center, MouseFilter = Control.MouseFilterEnum.Ignore };
        hero.AddThemeConstantOverride("separation", 18);
        var flame = Skin.EmberIcon(88);
        flame.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
        hero.AddChild(flame);
        var heroCol = new VBoxContainer { Alignment = BoxContainer.AlignmentMode.Center, MouseFilter = Control.MouseFilterEnum.Ignore };
        heroCol.AddThemeConstantOverride("separation", -4);
        var number = LgUi.Txt("+0", 72, Pal.Ember, true, 10);
        heroCol.AddChild(number);
        heroCol.AddChild(LgUi.Txt(Outcome(r), 21, Pal.Dim));
        hero.AddChild(heroCol);
        v.AddChild(hero);

        v.AddChild(Center(LgUi.Txt($"余烬余额　{LegacyStore.Data.Embers}", 23, Pal.Cream)));

        if (r.FirstWin)
        {
            var ribbon = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center, MouseFilter = Control.MouseFilterEnum.Ignore };
            ribbon.AddThemeConstantOverride("separation", 10);
            ribbon.AddChild(Glyphs.Icon("star", 26, Pal.GoldBright));
            ribbon.AddChild(LgUi.Txt($"{Talents.CharacterName(r.Character)}首次获胜 · 额外 +{EmberMath.FirstWin}", 24, Pal.GoldBright, true));
            ribbon.AddChild(Glyphs.Icon("star", 26, Pal.GoldBright));
            v.AddChild(ribbon);
        }

        var details = new VBoxContainer { Visible = false, MouseFilter = Control.MouseFilterEnum.Ignore };
        details.AddThemeConstantOverride("separation", 4);
        FillDetails(details, r);
        v.AddChild(details);

        var buttons = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        buttons.AddThemeConstantOverride("separation", 20);
        Button? toggle = null;
        toggle = LgUi.Btn("查看明细", () =>
        {
            details.Visible = !details.Visible;
            if (toggle != null) toggle.Text = details.Visible ? "收起明细" : "查看明细";
        }, 22, 196, 64);
        buttons.AddChild(toggle);
        var ok = LgUi.Btn("好", Close, 22, 160, 64);
        Skin.Apply(ok, Skin.ButtonKind.Confirm);
        buttons.AddChild(ok);
        v.AddChild(buttons);

        layer.AddChild(root);
        _root = root;
        if (!_layersLogged)
        {
            _layersLogged = true;
            LgUi.Delay(0.6, () => GameAssets.LogCanvasLayers("settlement popup"));
        }

        // 动画：淡入、数字上涨、火焰轻轻跳动
        LgUi.FadeIn(root, 0.3);
        var total = r.Total;
        var count = LgUi.Anim(number);
        if (count == null)
        {
            number.Text = "+" + total;
        }
        else
        {
            count.TweenInterval(0.25);
            count.TweenMethod(Callable.From<float>(x =>
            {
                if (GodotObject.IsInstanceValid(number)) number.Text = "+" + (int)Math.Round(x);
            }), 0f, (float)total, 1.2).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
        }

        flame.PivotOffset = new Vector2(44, 44);
        var flicker = LgUi.Anim(flame);
        if (flicker != null)
        {
            flicker.SetLoops();
            flicker.TweenProperty(flame, "scale", new Vector2(1.06f, 1.08f), 0.55).SetTrans(Tween.TransitionType.Sine);
            flicker.TweenProperty(flame, "scale", Vector2.One, 0.55).SetTrans(Tween.TransitionType.Sine);
        }
    }

    private static string Outcome(SettlementRecord r)
    {
        if (r.Victory) return "登顶成功";
        if (r.Abandoned) return $"中途放弃 · 第 {r.Floors} 层";
        return $"倒在了第 {r.Floors} 层";
    }

    private static void FillDetails(VBoxContainer box, SettlementRecord r)
    {
        box.AddChild(Shrink(LgUi.Divider(470, Pal.Bronze)));
        Row(box, $"爬了 {r.Floors} 层", $"+{r.Floors * EmberMath.PerFloor}", icon: GameAssets.ScoreFloor);
        Row(box, $"击败精英 {r.Elites} 个", $"+{r.Elites * EmberMath.PerElite}", icon: GameAssets.ScoreElite);
        Row(box, $"击败 Boss {r.Bosses} 个", $"+{r.Bosses * EmberMath.PerBoss}", icon: GameAssets.ScoreBoss);
        Row(box, $"通关 {r.ActsCleared} 幕", $"+{r.ActsCleared * EmberMath.PerAct}", icon: "atlas:top_bar/top_bar_map");
        if (r.Victory) Row(box, "最终胜利", $"+{EmberMath.Victory}", icon: "ui:game_over_screen/badge_gold", glyph: "crown");
        if (r.FirstWin) Row(box, $"{Talents.CharacterName(r.Character)}首次获胜", $"+{EmberMath.FirstWin}", icon: "ui:game_over_screen/badge_perfect", glyph: "star");
        Row(box, "小计", r.BaseTotal.ToString(), Pal.Cream);
        Row(box, $"进阶 {r.Ascension}", $"×{1 + EmberMath.AscensionStep * r.Ascension:0.0#}", icon: GameAssets.ScoreAscension);
        if (r.LightBonus > 0.0001)
        {
            var why = !r.TalentsOn
                ? $"没带天赋：{r.OffReason}"
                : r.LoadUsed == 0 ? "没带天赋" : $"带了 {r.LoadUsed} 点负重";
            Row(box, $"轻装奖励（{why}）", $"×{1 + r.LightBonus:0.0#}", icon: "atlas:scrollbar_train_large", glyph: "gem");
        }

        if (r.Abandoned) Row(box, "中途放弃", "×0.5", Pal.Red);
        box.AddChild(Shrink(LgUi.Divider(470, Pal.Bronze)));
        Row(box, "合计", $"+{r.Total}", Pal.GoldBright, 26);
    }

    private static void Row(VBoxContainer box, string label, string value, Color? color = null, int size = 21, string icon = "", string glyph = "")
    {
        var row = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        row.AddThemeConstantOverride("separation", 10);
        // 行首小图标：优先用游戏结算画面自己的图标，没有就画一个
        var holder = new Control { CustomMinimumSize = new Vector2(30, 30), SizeFlagsVertical = Control.SizeFlags.ShrinkCenter, MouseFilter = Control.MouseFilterEnum.Ignore };
        var tex = GameAssets.Icon(icon);
        if (tex != null)
        {
            var rect = new TextureRect
            {
                Texture = tex,
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                MouseFilter = Control.MouseFilterEnum.Ignore,
                Size = new Vector2(30, 30),
            };
            holder.AddChild(rect);
        }
        else if (glyph.Length > 0)
        {
            var g = Glyphs.Icon(glyph, 26, Pal.Gold, 1.6f);
            g.Position = new Vector2(2, 2);
            holder.AddChild(g);
        }

        row.AddChild(holder);
        var l = LgUi.Para(label, size, Pal.Cream);
        row.AddChild(l);
        var val = LgUi.Txt(value, size, color ?? Pal.Gold, true);
        val.HorizontalAlignment = Godot.HorizontalAlignment.Right;
        row.AddChild(val);
        box.AddChild(row);
    }

    private static Label Center(Label l)
    {
        l.HorizontalAlignment = Godot.HorizontalAlignment.Center;
        return l;
    }

    private static Control Shrink(Control c)
    {
        c.SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter;
        return c;
    }
}
