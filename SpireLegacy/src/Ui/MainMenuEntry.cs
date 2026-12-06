namespace SpireLegacy;

/// <summary>在主菜单的按钮列表里加一个「传承」按钮。</summary>
internal static class MainMenuEntry
{
    private const string NodeName = "SpireLegacyButton";

    public static void Inject(NMainMenu menu)
    {
        var template = menu.GetNodeOrNull<NMainMenuTextButton>("MainMenuTextButtons/SettingsButton");
        if (template != null)
        {
            LgUi.CaptureGameFont(template.label);
            if (template.GetParent()?.GetNodeOrNull(NodeName) != null) return;
            if (TryCloneButton(template)) return;
        }
        else
        {
            ModEntry.Log.Warn("Main menu settings button not found; adding a plain button instead");
        }

        AddPlainButton(menu);
    }

    /// <summary>复制游戏的“设置”按钮，改成「传承」，这样外观和其他按钮一样。</summary>
    private static bool TryCloneButton(NMainMenuTextButton template)
    {
        try
        {
            var btn = (NMainMenuTextButton)template.Duplicate(14);
            btn.Name = NodeName;
            btn.Visible = true;
            template.AddSibling(btn);
            AccessTools.Field(typeof(NMainMenuTextButton), "_locString")?.SetValue(btn, null);
            if (btn.label != null) btn.label.Text = "传承";
            btn.Connect(NClickableControl.SignalName.Released, Callable.From<NButton>(_ => LegacyPanel.Open()));
            btn.FocusNeighborLeft = new NodePath(".");
            btn.FocusNeighborRight = new NodePath(".");
            ModEntry.Log.Info("Main menu button added");
            return true;
        }
        catch (Exception e)
        {
            ModEntry.Log.Warn($"Cloning the main menu button failed: {e.Message}");
            return false;
        }
    }

    private static void AddPlainButton(Node menuNode)
    {
        if (menuNode is not Control menu || menu.GetNodeOrNull(NodeName) != null) return;
        var b = LgUi.MakeButton("传承", LegacyPanel.Open, 28, 200);
        b.Name = NodeName;
        b.Theme = LgUi.MakeTheme();
        b.AnchorTop = 1;
        b.AnchorBottom = 1;
        b.OffsetLeft = 40;
        b.OffsetRight = 240;
        b.OffsetTop = -120;
        b.OffsetBottom = -56;
        menu.AddChild(b);
    }
}
