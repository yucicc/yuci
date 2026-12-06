namespace SpireLegacy;

/// <summary>一局结束时的「本局获得余烬」弹窗，可以展开看明细。</summary>
internal static class SettlementPopup
{
    private static Control? _root;

    public static void Close()
    {
        if (_root != null && GodotObject.IsInstanceValid(_root)) _root.QueueFree();
        _root = null;
    }

    public static void Show(SettlementRecord r)
    {
        Close();
        var layer = LgUi.Layer();
        if (layer == null) return;

        var root = new Control { Name = "SettlementPopup", Theme = LgUi.MakeTheme(), MouseFilter = Control.MouseFilterEnum.Ignore };
        root.SetAnchorsPreset(Control.LayoutPreset.FullRect);

        var panel = new PanelContainer();
        panel.AnchorLeft = 0.5f;
        panel.AnchorRight = 0.5f;
        panel.OffsetLeft = -340;
        panel.OffsetRight = 340;
        panel.OffsetTop = 70;
        panel.GrowHorizontal = Control.GrowDirection.Both;
        root.AddChild(panel);

        var vb = new VBoxContainer();
        vb.AddThemeConstantOverride("separation", 8);
        panel.AddChild(vb);

        vb.AddChild(Centered(LgUi.MakeLabel("尖塔传承", 22, LgUi.Gold)));
        vb.AddChild(Centered(LgUi.MakeLabel($"本局获得余烬 +{r.Total}", 36, LgUi.Ember)));
        vb.AddChild(Centered(LgUi.MakeLabel($"余烬余额：{LegacyStore.Data.Embers}", 20, LgUi.TextMain)));
        if (r.FirstWin)
            vb.AddChild(Centered(LgUi.MakeLabel($"{Talents.CharacterName(r.Character)}首次获胜！额外 +50", 22, LgUi.Gold)));

        var details = new VBoxContainer { Visible = false };
        details.AddThemeConstantOverride("separation", 4);
        foreach (var line in Lines(r)) details.AddChild(LgUi.MakeLabel(line, 19, LgUi.TextMain, wrap: true));
        vb.AddChild(details);

        var buttons = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        buttons.AddThemeConstantOverride("separation", 16);
        Button? toggle = null;
        toggle = LgUi.MakeButton("查看明细", () =>
        {
            details.Visible = !details.Visible;
            if (toggle != null) toggle.Text = details.Visible ? "收起明细" : "查看明细";
        }, 20, 150);
        buttons.AddChild(toggle);
        buttons.AddChild(LgUi.MakeButton("好", Close, 20, 120));
        vb.AddChild(buttons);

        layer.AddChild(root);
        _root = root;
    }

    private static Control Centered(Label l)
    {
        l.HorizontalAlignment = HorizontalAlignment.Center;
        return l;
    }

    private static IEnumerable<string> Lines(SettlementRecord r)
    {
        yield return $"爬了 {r.Floors} 层：+{r.Floors * EmberMath.PerFloor}";
        yield return $"击败精英 {r.Elites} 个：+{r.Elites * EmberMath.PerElite}";
        yield return $"击败 Boss {r.Bosses} 个：+{r.Bosses * EmberMath.PerBoss}";
        yield return $"通关 {r.ActsCleared} 幕：+{r.ActsCleared * EmberMath.PerAct}";
        if (r.Victory) yield return $"最终胜利：+{EmberMath.Victory}";
        if (r.FirstWin) yield return $"{Talents.CharacterName(r.Character)}首次获胜：+{EmberMath.FirstWin}";
        yield return $"小计：{r.BaseTotal}";
        yield return $"进阶 {r.Ascension}：×{1 + 0.1 * r.Ascension:0.0}";
        if (!r.TalentsOn) yield return $"纯净奖励（{r.OffReason}）：×1.3";
        if (r.Abandoned) yield return "中途放弃：×0.5";
        yield return $"合计：{r.BaseTotal} × {r.Multiplier:0.###} ≈ {r.Total}";
    }
}
