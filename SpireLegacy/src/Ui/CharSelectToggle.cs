namespace SpireLegacy;

/// <summary>选角界面右上角的「尖塔传承」开关：点一下切换本局开/关。</summary>
internal static class CharSelectToggle
{
    private const string NodeName = "SpireLegacyToggle";

    public static void Attach(Node screen)
    {
        // 联机大厅：接上联机通道，把自己的天赋告诉队友
        ModEntry.Safe("coop lobby", () => CoopSync.AttachLobby(screen));

        if (screen is not Control host)
        {
            ModEntry.Log.Warn($"Character select screen is a {screen.GetType().Name}, not a Control; toggle not added");
            return;
        }

        var existing = host.GetNodeOrNull<Control>(NodeName);
        if (existing != null)
        {
            Refresh(existing);
            return;
        }

        var panel = new PanelContainer
        {
            Name = NodeName,
            Theme = LgUi.MakeTheme(),
            ZIndex = 50,
            MouseFilter = Control.MouseFilterEnum.Stop,
            MouseDefaultCursorShape = Control.CursorShape.PointingHand,
        };
        panel.AnchorLeft = 1;
        panel.AnchorRight = 1;
        panel.OffsetLeft = -480;
        panel.OffsetRight = -36;
        panel.OffsetTop = 30;
        panel.GrowHorizontal = Control.GrowDirection.Begin;
        // 底图用游戏悬停提示的面板
        panel.AddThemeStyleboxOverride("panel", Skin.Tip(22, 16));

        var row = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        row.AddThemeConstantOverride("separation", 14);
        panel.AddChild(row);
        var flame = Skin.EmberIcon(50);
        flame.Name = "Flame";
        flame.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
        row.AddChild(flame);

        var col = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore, Alignment = BoxContainer.AlignmentMode.Center };
        col.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        col.AddThemeConstantOverride("separation", 0);
        col.AddChild(LgUi.Txt("尖塔传承", 25, Pal.Gold, true));
        var state = LgUi.Txt("", 19, Pal.Cream);
        state.Name = "State";
        col.AddChild(state);
        row.AddChild(col);

        // 开关：优先用游戏自己的勾选框；借不到就画一个拨动开关
        var check = Skin.Checkbox(LegacyStore.Data.EnabledForNextRun, 54);
        if (check != null)
        {
            check.Name = "Check";
            check.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
            row.AddChild(check);
        }
        else
        {
            var sw = new Control
            {
                Name = "Switch",
                CustomMinimumSize = new Vector2(86, 40),
                SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
                MouseFilter = Control.MouseFilterEnum.Ignore,
            };
            sw.Draw += () => DrawSwitch(sw, LegacyStore.Data.EnabledForNextRun);
            row.AddChild(sw);
        }

        panel.GuiInput += e =>
        {
            if (e is not InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left }) return;
            ModEntry.Safe("legacy toggle", () =>
            {
                LegacyStore.Data.EnabledForNextRun = !LegacyStore.Data.EnabledForNextRun;
                LegacyStore.Save();
                CoopSync.Announce(1);
                Refresh(panel);
                LgUi.Pop(panel, 1.04f, 0.06);
                LgUi.Delay(0.08, () =>
                {
                    if (GodotObject.IsInstanceValid(panel)) LgUi.Pop(panel, 1f, 0.1);
                });
            });
        };
        panel.MouseEntered += () => LgUi.Pop(panel, 1.02f);
        panel.MouseExited += () => LgUi.Pop(panel, 1f);
        host.AddChild(panel);
        Refresh(panel);
    }

    private static void Refresh(Control panel)
    {
        var on = LegacyStore.Data.EnabledForNextRun;
        if (panel.FindChild("State", true, false) is Label state)
        {
            state.Text = on ? "传承：带上携带方案" : "已关闭 · 本局余烬 +30%";
            state.AddThemeColorOverride("font_color", on ? Pal.Cream : Pal.Dim);
        }

        if (panel.FindChild("Flame", true, false) is Control flame) flame.Modulate = on ? Colors.White : new Color(1, 1, 1, 0.35f);
        (panel.FindChild("Switch", true, false) as Control)?.QueueRedraw();
        if (panel.FindChild("Check", true, false) is TextureRect check)
            check.Texture = GameAssets.Icon(on ? Skin.TickedTex : Skin.UntickedTex);
        panel.TooltipText = on
            ? "开启：开局带上这个角色携带方案里的天赋（主菜单「传承」里搭配）。\n带得越少，结算余烬越多：每少带 1 点负重 +3%。\n关闭后这一局不带天赋，结算余烬 +30%。\n每日挑战、Blitz、Dread、自定义模式里会自动关闭。\n联机时全队都装了同版本 MOD 才生效。"
            : "关闭：这一局不带天赋，结算余烬 +30%。\n再点一次重新开启。";
    }

    private static void DrawSwitch(Control c, bool on)
    {
        var s = c.Size;
        var r = s.Y / 2;
        // 颜色必须不透明：轨道由两个圆和一个矩形拼成，半透明会在重叠处出现深色条纹
        var track = on ? new Color(0.86f, 0.5f, 0.2f) : new Color(0.24f, 0.23f, 0.22f);
        c.DrawCircle(new Vector2(r, r), r, track);
        c.DrawCircle(new Vector2(s.X - r, r), r, track);
        c.DrawRect(new Rect2(r, 0, s.X - 2 * r, s.Y), track);
        var knob = new Vector2(on ? s.X - r : r, r);
        c.DrawCircle(knob, r - 5, on ? Pal.Cream : Pal.Dim);
        c.DrawArc(knob, r - 5, 0, Mathf.Tau, 32, Pal.A(Pal.Outline, 0.7f), 1.5f, true);
    }
}
