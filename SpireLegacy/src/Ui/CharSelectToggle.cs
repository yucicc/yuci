namespace SpireLegacy;

/// <summary>选角界面右上角的「传承效果 开/关」按钮。</summary>
internal static class CharSelectToggle
{
    private const string NodeName = "SpireLegacyToggle";

    public static void Attach(Node screen)
    {
        if (screen is not Control host)
        {
            ModEntry.Log.Warn($"Character select screen is a {screen.GetType().Name}, not a Control; toggle not added");
            return;
        }

        var btn = host.GetNodeOrNull<Button>(NodeName);
        if (btn == null)
        {
            btn = new Button { Name = NodeName, Theme = LgUi.MakeTheme(), FocusMode = Control.FocusModeEnum.None, ZIndex = 50 };
            btn.AnchorLeft = 1;
            btn.AnchorRight = 1;
            btn.OffsetLeft = -560;
            btn.OffsetRight = -40;
            btn.OffsetTop = 36;
            btn.OffsetBottom = 96;
            btn.GrowHorizontal = Control.GrowDirection.Begin;
            btn.AddThemeFontSizeOverride("font_size", 22);
            var b = btn;
            btn.Pressed += () => ModEntry.Safe("legacy toggle", () =>
            {
                LegacyStore.Data.EnabledForNextRun = !LegacyStore.Data.EnabledForNextRun;
                LegacyStore.Save();
                Refresh(b);
            });
            host.AddChild(btn);
        }

        Refresh(btn);
    }

    private static void Refresh(Button b)
    {
        var on = LegacyStore.Data.EnabledForNextRun;
        b.Text = on ? "传承效果：开（点击关闭）" : "传承效果：关 · 本局余烬 +30%";
        b.TooltipText = on
            ? "开：开局获得已学天赋的加成。\n关闭后这局不吃天赋，结算余烬 +30%。\n每日挑战、Blitz、Dread、自定义和联机里会自动关闭。"
            : "关：这局不吃天赋，结算余烬 +30%。再点一次打开。";
        b.AddThemeColorOverride("font_color", on ? LgUi.Gold : LgUi.TextDim);
    }
}
