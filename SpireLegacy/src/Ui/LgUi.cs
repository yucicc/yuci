namespace SpireLegacy;

/// <summary>
/// 界面小工具：颜色、字体、按钮/文字的统一样式、提示条（toast）、延时执行。
/// 我们的界面都放在一个独立的图层里，不改动游戏原有的界面。
/// </summary>
internal static class LgUi
{
    public static readonly Color Gold = new(0.96f, 0.78f, 0.36f);
    public static readonly Color Ember = new(1.0f, 0.56f, 0.22f);
    public static readonly Color TextMain = new(0.93f, 0.9f, 0.84f);
    public static readonly Color TextDim = new(0.62f, 0.6f, 0.56f);
    public static readonly Color Bad = new(0.95f, 0.48f, 0.42f);
    public static readonly Color Good = new(0.58f, 0.86f, 0.52f);
    public static readonly Color PanelBg = new(0.085f, 0.075f, 0.07f, 0.97f);
    public static readonly Color RowBg = new(0.14f, 0.125f, 0.11f);
    public static readonly Color Border = new(0.55f, 0.4f, 0.22f);

    private static CanvasLayer? _layer;
    private static VBoxContainer? _toasts;
    private static Font? _gameFont;
    private static Font? _uiFont;

    public static SceneTree? Tree => Engine.GetMainLoop() as SceneTree;

    /// <summary>放到这一帧的空闲时间在主线程执行（从任何地方调用都安全）。</summary>
    public static void Defer(Action action) =>
        Callable.From(() => ModEntry.Safe("deferred ui", action)).CallDeferred();

    /// <summary>过几秒后在主线程执行。</summary>
    public static void Delay(double seconds, Action action) =>
        Defer(() =>
        {
            var tree = Tree;
            if (tree == null)
            {
                action();
                return;
            }

            var timer = tree.CreateTimer(seconds, true);
            timer.Timeout += () => ModEntry.Safe("delayed ui", action);
        });

    /// <summary>在异步流程里等几秒（只能在主线程用）。</summary>
    public static async Task Wait(double seconds)
    {
        var tree = Tree;
        if (tree == null) return;
        await tree.ToSignal(tree.CreateTimer(seconds, true), SceneTreeTimer.SignalName.Timeout);
    }

    /// <summary>我们自己的图层，盖在游戏界面上面。</summary>
    public static CanvasLayer? Layer()
    {
        if (_layer != null && GodotObject.IsInstanceValid(_layer)) return _layer;
        var root = Tree?.Root;
        if (root == null) return null;
        _layer = new CanvasLayer { Name = "SpireLegacyUi", Layer = 110 };
        _layer.ProcessMode = Node.ProcessModeEnum.Always;
        root.CallDeferred(Node.MethodName.AddChild, _layer);
        _toasts = null;
        return _layer;
    }

    /// <summary>借用游戏按钮上的字体，让我们的界面和游戏风格一致、中文正常显示。</summary>
    public static void CaptureGameFont(Control? source)
    {
        if (source == null) return;
        try
        {
            var f = source.GetThemeFont("font");
            if (f != null)
            {
                _gameFont = f;
                _uiFont = null;
            }
        }
        catch (Exception e)
        {
            ModEntry.Log.Warn($"Font capture failed: {e.Message}");
        }
    }

    public static Font UiFont()
    {
        if (_uiFont != null) return _uiFont;
        var cjk = new SystemFont
        {
            FontNames = new[]
            {
                "Microsoft YaHei UI", "Microsoft YaHei", "SimHei", "DengXian",
                "Noto Sans CJK SC", "Source Han Sans SC", "PingFang SC", "WenQuanYi Micro Hei",
            },
        };
        var v = new FontVariation { BaseFont = _gameFont ?? ThemeDB.FallbackFont };
        v.Fallbacks = new Godot.Collections.Array<Font> { cjk };
        _uiFont = v;
        return v;
    }

    public static Theme MakeTheme()
    {
        var t = new Theme { DefaultFont = UiFont(), DefaultFontSize = 22 };
        t.SetColor("font_color", "Label", TextMain);
        t.SetStylebox("panel", "PanelContainer", Box(PanelBg, Border, 2, 12, 18));

        t.SetStylebox("normal", "Button", Box(new Color(0.22f, 0.17f, 0.12f), new Color(0.6f, 0.45f, 0.25f), 2, 8, 10));
        t.SetStylebox("hover", "Button", Box(new Color(0.32f, 0.24f, 0.15f), Gold, 2, 8, 10));
        t.SetStylebox("pressed", "Button", Box(new Color(0.42f, 0.29f, 0.14f), Gold, 2, 8, 10));
        t.SetStylebox("disabled", "Button", Box(new Color(0.15f, 0.14f, 0.13f), new Color(0.3f, 0.28f, 0.26f), 2, 8, 10));
        t.SetStylebox("focus", "Button", new StyleBoxEmpty());
        t.SetColor("font_color", "Button", TextMain);
        t.SetColor("font_hover_color", "Button", Gold);
        t.SetColor("font_pressed_color", "Button", Gold);
        t.SetColor("font_focus_color", "Button", TextMain);
        t.SetColor("font_hover_pressed_color", "Button", Gold);
        t.SetColor("font_disabled_color", "Button", TextDim);
        return t;
    }

    public static StyleBoxFlat Box(Color bg, Color border, int borderWidth = 2, int radius = 10, float padding = 12)
    {
        var sb = new StyleBoxFlat { BgColor = bg, BorderColor = border };
        sb.SetBorderWidthAll(borderWidth);
        sb.SetCornerRadiusAll(radius);
        sb.SetContentMarginAll(padding);
        return sb;
    }

    public static Label MakeLabel(string text, int size = 22, Color? color = null, bool wrap = false)
    {
        var l = new Label { Text = text };
        l.AddThemeFontSizeOverride("font_size", size);
        if (color.HasValue) l.AddThemeColorOverride("font_color", color.Value);
        if (wrap)
        {
            // 中文没有空格，用“任意位置换行”
            l.AutowrapMode = TextServer.AutowrapMode.Arbitrary;
            l.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        }

        return l;
    }

    public static Button MakeButton(string text, Action onPressed, int size = 22, int minWidth = 0)
    {
        var b = new Button { Text = text, FocusMode = Control.FocusModeEnum.None };
        b.AddThemeFontSizeOverride("font_size", size);
        if (minWidth > 0) b.CustomMinimumSize = new Vector2(minWidth, 0);
        b.Pressed += () => ModEntry.Safe("button", onPressed);
        return b;
    }

    public static Control Spacer()
    {
        var c = new Control { MouseFilter = Control.MouseFilterEnum.Ignore };
        c.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        return c;
    }

    /// <summary>屏幕上方弹出一条提示，几秒后自动消失。</summary>
    public static void Toast(string text, double seconds = 4.5)
    {
        ModEntry.Log.Info("Toast: " + text);
        Defer(() => ShowToast(text, seconds));
    }

    private static void ShowToast(string text, double seconds)
    {
        var layer = Layer();
        if (layer == null) return;
        if (_toasts == null || !GodotObject.IsInstanceValid(_toasts))
        {
            _toasts = new VBoxContainer { Name = "Toasts", MouseFilter = Control.MouseFilterEnum.Ignore, Theme = MakeTheme() };
            _toasts.AnchorLeft = 0.5f;
            _toasts.AnchorRight = 0.5f;
            _toasts.OffsetLeft = -430;
            _toasts.OffsetRight = 430;
            _toasts.OffsetTop = 90;
            _toasts.GrowHorizontal = Control.GrowDirection.Both;
            _toasts.AddThemeConstantOverride("separation", 8);
            layer.AddChild(_toasts);
        }

        var panel = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        panel.AddThemeStyleboxOverride("panel", Box(new Color(0.07f, 0.06f, 0.05f, 0.94f), Ember, 2, 10, 14));
        var label = MakeLabel(text, 22, TextMain, wrap: true);
        label.HorizontalAlignment = HorizontalAlignment.Center;
        label.CustomMinimumSize = new Vector2(820, 0);
        panel.AddChild(label);
        _toasts.AddChild(panel);

        var tree = Tree;
        if (tree == null) return;
        var tween = tree.CreateTween();
        tween.BindNode(panel);
        tween.SetPauseMode(Tween.TweenPauseMode.Process);
        tween.TweenInterval(seconds);
        tween.TweenProperty(panel, "modulate:a", 0.0, 0.6);
        tween.TweenCallback(Callable.From(panel.QueueFree));
    }
}
