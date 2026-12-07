using System.Text.RegularExpressions;

namespace SpireLegacy;

/// <summary>
/// 界面工具箱：图层、延时、统一的文字/面板/按钮样式、提示条。
/// 字体用游戏自己的 Kreon；颜色和描边仿照游戏的暗色奇幻风格。
/// </summary>
internal static class LgUi
{
    private static CanvasLayer? _layer;
    private static VBoxContainer? _toasts;

    public static SceneTree? Tree => Engine.GetMainLoop() as SceneTree;

    // ---------- 线程与时间 ----------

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
        // 图层要高于游戏的结算画面等界面，否则游戏的淡出文字会叠在我们的面板上
        _layer = new CanvasLayer { Name = "SpireLegacyUi", Layer = 200 };
        _layer.ProcessMode = Node.ProcessModeEnum.Always;
        root.CallDeferred(Node.MethodName.AddChild, _layer);
        _toasts = null;
        return _layer;
    }

    public static void CaptureGameFont(Control? source) => GameAssets.CaptureLabelFont(source);

    // ---------- 样式 ----------

    public static Theme MakeTheme()
    {
        var t = new Theme { DefaultFont = GameAssets.Body, DefaultFontSize = 22 };
        t.SetColor("font_color", "Label", Pal.Cream);
        t.SetColor("font_outline_color", "Label", Pal.Outline);
        t.SetConstant("outline_size", "Label", 5);

        t.SetFont("font", "Button", GameAssets.Title);
        t.SetStylebox("normal", "Button", ButtonBox(Pal.PanelLight, Pal.Bronze));
        t.SetStylebox("hover", "Button", ButtonBox(new Color(0.17f, 0.13f, 0.09f, 0.98f), Pal.Gold));
        t.SetStylebox("pressed", "Button", ButtonBox(new Color(0.24f, 0.17f, 0.08f, 0.98f), Pal.GoldBright));
        t.SetStylebox("hover_pressed", "Button", ButtonBox(new Color(0.24f, 0.17f, 0.08f, 0.98f), Pal.GoldBright));
        t.SetStylebox("disabled", "Button", ButtonBox(new Color(0.07f, 0.07f, 0.08f, 0.92f), Pal.BronzeDim));
        t.SetStylebox("focus", "Button", new StyleBoxEmpty());
        t.SetColor("font_color", "Button", Pal.Cream);
        t.SetColor("font_hover_color", "Button", Pal.GoldBright);
        t.SetColor("font_pressed_color", "Button", Pal.GoldBright);
        t.SetColor("font_hover_pressed_color", "Button", Pal.GoldBright);
        t.SetColor("font_focus_color", "Button", Pal.Cream);
        t.SetColor("font_disabled_color", "Button", Pal.Faint);
        t.SetColor("font_outline_color", "Button", Pal.Outline);
        t.SetConstant("outline_size", "Button", 5);

        t.SetStylebox("panel", "PanelContainer", Frame());
        t.SetStylebox("panel", "TooltipPanel", Frame(Pal.Panel, Pal.Bronze, 12));
        t.SetColor("font_color", "TooltipLabel", Pal.Cream);
        t.SetFont("font", "TooltipLabel", GameAssets.Body);
        t.SetFontSize("font_size", "TooltipLabel", 20);

        var grabber = new StyleBoxFlat { BgColor = Pal.A(Pal.Bronze, 0.85f) };
        grabber.SetCornerRadiusAll(4);
        var track = new StyleBoxFlat { BgColor = new Color(0, 0, 0, 0.35f) };
        track.SetCornerRadiusAll(4);
        t.SetStylebox("grabber", "VScrollBar", grabber);
        t.SetStylebox("grabber_highlight", "VScrollBar", grabber);
        t.SetStylebox("grabber_pressed", "VScrollBar", grabber);
        t.SetStylebox("scroll", "VScrollBar", track);
        return t;
    }

    /// <summary>面板底：深色、青铜描边、柔和投影。</summary>
    public static StyleBoxFlat Frame(Color? bg = null, Color? border = null, float padding = 22, int radius = 6, int borderWidth = 2)
    {
        var sb = new StyleBoxFlat
        {
            BgColor = bg ?? Pal.Panel,
            BorderColor = border ?? Pal.Bronze,
            ShadowColor = new Color(0, 0, 0, 0.55f),
            ShadowSize = 16,
            AntiAliasing = true,
        };
        sb.SetBorderWidthAll(borderWidth);
        sb.SetCornerRadiusAll(radius);
        sb.SetContentMarginAll(padding);
        return sb;
    }

    public static StyleBoxFlat ButtonBox(Color bg, Color border, int radius = 5)
    {
        var sb = new StyleBoxFlat { BgColor = bg, BorderColor = border, ShadowColor = new Color(0, 0, 0, 0.45f), ShadowSize = 5, AntiAliasing = true };
        sb.SetBorderWidthAll(2);
        sb.SetCornerRadiusAll(radius);
        sb.ContentMarginLeft = 22;
        sb.ContentMarginRight = 22;
        sb.ContentMarginTop = 8;
        sb.ContentMarginBottom = 8;
        return sb;
    }

    /// <summary>给面板加一圈内描线和四角的小菱形装饰。</summary>
    public static void Ornament(Control c, Color? color = null, float inset = 8)
    {
        var col = color ?? Pal.Gold;
        c.Draw += () =>
        {
            var s = c.Size;
            if (s.X < inset * 3 || s.Y < inset * 3) return;
            var r = new Rect2(inset, inset, s.X - inset * 2, s.Y - inset * 2);
            c.DrawRect(r, Pal.A(Pal.Bronze, 0.4f), false, 1f);
            foreach (var p in new[] { r.Position, new Vector2(r.End.X, r.Position.Y), r.End, new Vector2(r.Position.X, r.End.Y) })
                Diamond(c, p, 5f, col);
        };
    }

    public static void Diamond(CanvasItem ci, Vector2 center, float r, Color color)
    {
        ci.DrawColoredPolygon(new[]
        {
            center + new Vector2(0, -r), center + new Vector2(r, 0), center + new Vector2(0, r), center + new Vector2(-r, 0),
        }, color);
    }

    /// <summary>一条两头渐隐、中间带菱形的分隔线。</summary>
    public static Control Divider(float width, Color? color = null)
    {
        var col = color ?? Pal.Gold;
        var c = new Control { CustomMinimumSize = new Vector2(width, 16), MouseFilter = Control.MouseFilterEnum.Ignore };
        c.Draw += () =>
        {
            var w = c.Size.X;
            var y = c.Size.Y / 2;
            const int seg = 28;
            for (var i = 0; i < seg; i++)
            {
                var t0 = i / (float)seg;
                var t1 = (i + 1) / (float)seg;
                var a = Mathf.Sin(Mathf.Pi * (t0 + t1) / 2);
                c.DrawLine(new Vector2(w * t0, y), new Vector2(w * t1, y), Pal.A(col, 0.8f * a), 1.5f, true);
            }

            var mid = new Vector2(w / 2, y);
            Diamond(c, mid, 5.5f, col);
            Diamond(c, mid + new Vector2(-15, 0), 2.6f, Pal.A(col, 0.75f));
            Diamond(c, mid + new Vector2(15, 0), 2.6f, Pal.A(col, 0.75f));
        };
        return c;
    }

    // ---------- 文字 ----------

    /// <summary>带深色描边的文字（游戏里的字都有一圈描边）。</summary>
    public static Label Txt(string text, int size, Color color, bool title = false, int outline = 5)
    {
        var l = new Label { Text = text, MouseFilter = Control.MouseFilterEnum.Ignore };
        l.AddThemeFontOverride("font", title ? GameAssets.Title : GameAssets.Body);
        l.AddThemeFontSizeOverride("font_size", size);
        l.AddThemeColorOverride("font_color", color);
        l.AddThemeColorOverride("font_outline_color", Pal.Outline);
        l.AddThemeConstantOverride("outline_size", outline);
        return l;
    }

    /// <summary>可以自动换行的文字（中文没有空格，按字换行）。</summary>
    public static Label Para(string text, int size, Color color, float width = 0)
    {
        var l = Txt(text, size, color);
        l.AutowrapMode = TextServer.AutowrapMode.Arbitrary;
        l.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        if (width > 0) l.CustomMinimumSize = new Vector2(width, 0);
        return l;
    }

    /// <summary>富文本：可以给数字上色。</summary>
    public static RichTextLabel Rich(string bbcode, int size, Color color, float width = 0)
    {
        var r = new RichTextLabel
        {
            BbcodeEnabled = true,
            FitContent = true,
            ScrollActive = false,
            AutowrapMode = TextServer.AutowrapMode.Arbitrary,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        r.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        if (width > 0) r.CustomMinimumSize = new Vector2(width, 0);
        r.AddThemeFontOverride("normal_font", GameAssets.Body);
        r.AddThemeFontOverride("bold_font", GameAssets.Title);
        r.AddThemeFontSizeOverride("normal_font_size", size);
        r.AddThemeFontSizeOverride("bold_font_size", size);
        r.AddThemeColorOverride("default_color", color);
        r.AddThemeColorOverride("font_outline_color", Pal.Outline);
        r.AddThemeConstantOverride("outline_size", 4);
        r.Text = bbcode;
        return r;
    }

    private static readonly Regex Number = new(@"[+\-]?\d+(?:\.\d+)?%?", RegexOptions.Compiled);

    /// <summary>把效果文字里的数字标成亮金色，像游戏卡牌里的关键数值。</summary>
    public static string HighlightNumbers(string text)
    {
        var safe = text.Replace("[", "[lb]").Replace("]", "[rb]");
        return Number.Replace(safe, m => $"[color=#{Pal.Hex(Pal.GoldBright)}]{m.Value}[/color]");
    }

    // ---------- 按钮 ----------

    public static Button Btn(string text, Action onPressed, int size = 24, int minWidth = 0, int minHeight = 54, bool primary = false)
    {
        var b = new Button
        {
            Text = text,
            FocusMode = Control.FocusModeEnum.None,
            MouseDefaultCursorShape = Control.CursorShape.PointingHand,
            CustomMinimumSize = new Vector2(minWidth, minHeight),
        };
        b.AddThemeFontOverride("font", GameAssets.Title);
        b.AddThemeFontSizeOverride("font_size", size);
        if (primary)
        {
            b.AddThemeStyleboxOverride("normal", ButtonBox(new Color(0.3f, 0.17f, 0.07f, 0.98f), Pal.Gold));
            b.AddThemeStyleboxOverride("hover", ButtonBox(new Color(0.42f, 0.24f, 0.08f, 0.98f), Pal.GoldBright));
            b.AddThemeStyleboxOverride("pressed", ButtonBox(new Color(0.5f, 0.29f, 0.1f, 0.98f), Pal.GoldBright));
            b.AddThemeStyleboxOverride("hover_pressed", ButtonBox(new Color(0.5f, 0.29f, 0.1f, 0.98f), Pal.GoldBright));
            b.AddThemeColorOverride("font_color", Pal.GoldBright);
        }

        b.Pressed += () => ModEntry.Safe("button", onPressed);
        b.MouseEntered += () => Pop(b, 1.03f);
        b.MouseExited += () => Pop(b, 1f);
        return b;
    }

    /// <summary>
    /// 动画：由场景树统一驱动、绑定在节点上（节点删掉动画自动停）。
    /// 节点还没显示到屏幕上时也能用，不会因为“还没进入场景”而失败。
    /// </summary>
    public static Tween? Anim(Node bind)
    {
        var tree = Tree;
        if (tree == null || !GodotObject.IsInstanceValid(bind)) return null;
        var tw = tree.CreateTween();
        tw.BindNode(bind);
        tw.SetPauseMode(Tween.TweenPauseMode.Process);
        return tw;
    }

    /// <summary>从透明渐显。万一动画起不来，直接显示，绝不留下看不见的界面。</summary>
    public static void FadeIn(CanvasItem c, double seconds)
    {
        var tw = Anim(c);
        if (tw == null)
        {
            c.Modulate = Colors.White;
            return;
        }

        c.Modulate = new Color(1, 1, 1, 0);
        tw.TweenProperty(c, "modulate:a", 1.0, seconds);
    }

    /// <summary>轻微放大/还原（鼠标移上去的反馈）。</summary>
    public static void Pop(Control c, float scale, double seconds = 0.08)
    {
        c.PivotOffset = c.Size / 2;
        Anim(c)?.TweenProperty(c, "scale", new Vector2(scale, scale), seconds);
    }

    /// <summary>小标签（比如“终极”“箭矢”）。</summary>
    public static Control Pill(string text, Color color)
    {
        var p = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        var sb = new StyleBoxFlat { BgColor = Pal.A(color, 0.16f), BorderColor = Pal.A(color, 0.7f) };
        sb.SetBorderWidthAll(1);
        sb.SetCornerRadiusAll(10);
        sb.ContentMarginLeft = 10;
        sb.ContentMarginRight = 10;
        sb.ContentMarginTop = 2;
        sb.ContentMarginBottom = 3;
        p.AddThemeStyleboxOverride("panel", sb);
        p.AddChild(Txt(text, 16, color, outline: 3));
        return p;
    }

    /// <summary>
    /// 游戏自己的“返回”按钮（左下角那个）。借不到时用 MOD 自己的按钮代替。
    /// </summary>
    public static Control BackButton(Control parent, Action onBack, Vector2 fallbackPosition)
    {
        var game = GameAssets.Instantiate(GameAssets.BackButtonScene);
        if (game != null)
        {
            try
            {
                game.Name = "LegacyBackButton";
                parent.AddChild(game);
                if (game.HasSignal(NClickableControl.SignalName.Released) &&
                    game.Connect(NClickableControl.SignalName.Released, Callable.From<GodotObject>(_ => onBack())) == Godot.Error.Ok)
                {
                    Defer(() =>
                    {
                        if (GodotObject.IsInstanceValid(game)) GameAssets.CallIfExists(game, "Enable");
                    });
                    return game;
                }

                ModEntry.Log.Warn("Game back button has no Released signal; using our own");
                game.QueueFree();
            }
            catch (Exception e)
            {
                ModEntry.Log.Warn($"Game back button failed: {e.Message}");
                if (GodotObject.IsInstanceValid(game)) game.QueueFree();
            }
        }

        var b = Btn("返回", onBack, 26, 190, 62);
        b.Position = fallbackPosition;
        parent.AddChild(b);
        return b;
    }

    // ---------- 提示条 ----------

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
            _toasts = new VBoxContainer { Name = "Toasts", MouseFilter = Control.MouseFilterEnum.Ignore };
            _toasts.AnchorLeft = 0.5f;
            _toasts.AnchorRight = 0.5f;
            _toasts.OffsetLeft = -480;
            _toasts.OffsetRight = 480;
            _toasts.OffsetTop = 84;
            _toasts.GrowHorizontal = Control.GrowDirection.Both;
            _toasts.AddThemeConstantOverride("separation", 10);
            layer.AddChild(_toasts);
        }

        var banner = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        var sb = new StyleBoxFlat
        {
            BgColor = new Color(0.045f, 0.045f, 0.06f, 0.94f),
            BorderColor = Pal.A(Pal.Gold, 0.85f),
            ShadowColor = new Color(0, 0, 0, 0.5f),
            ShadowSize = 12,
        };
        sb.BorderWidthTop = 2;
        sb.BorderWidthBottom = 2;
        sb.SetCornerRadiusAll(3);
        sb.ContentMarginLeft = 20;
        sb.ContentMarginRight = 26;
        sb.ContentMarginTop = 12;
        sb.ContentMarginBottom = 12;
        banner.AddThemeStyleboxOverride("panel", sb);
        Ornament(banner, Pal.Gold, 4);

        var row = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        row.AddThemeConstantOverride("separation", 14);
        var flame = Glyphs.Icon("flame", 34, Pal.Ember);
        flame.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
        row.AddChild(flame);
        var label = Para(text, 22, Pal.Cream);
        label.VerticalAlignment = Godot.VerticalAlignment.Center;
        row.AddChild(label);
        banner.AddChild(row);
        _toasts.AddChild(banner);

        banner.Modulate = new Color(1, 1, 1, 0);
        var tree = Tree;
        if (tree == null) return;
        var tween = tree.CreateTween();
        tween.BindNode(banner);
        tween.SetPauseMode(Tween.TweenPauseMode.Process);
        tween.TweenProperty(banner, "modulate:a", 1.0, 0.25);
        tween.TweenInterval(seconds);
        tween.TweenProperty(banner, "modulate:a", 0.0, 0.5);
        tween.TweenCallback(Callable.From(banner.QueueFree));
    }

    // ---------- 氛围 ----------

    /// <summary>从屏幕下方缓缓升起的余烬火星。</summary>
    public static CpuParticles2D EmberMotes(Vector2 bottomCenter, float width, int amount = 46)
    {
        var ramp = new Gradient();
        ramp.SetColor(0, Pal.A(Pal.Ember, 0f));
        ramp.SetColor(1, Pal.A(Pal.EmberDeep, 0f));
        ramp.AddPoint(0.15f, Pal.A(Pal.GoldBright, 0.9f));
        ramp.AddPoint(0.6f, Pal.A(Pal.Ember, 0.55f));
        return new CpuParticles2D
        {
            Position = bottomCenter,
            Amount = amount,
            Lifetime = 7,
            Preprocess = 7,
            EmissionShape = CpuParticles2D.EmissionShapeEnum.Rectangle,
            EmissionRectExtents = new Vector2(width / 2, 8),
            Direction = new Vector2(0, -1),
            Spread = 18,
            Gravity = new Vector2(0, -6),
            InitialVelocityMin = 22,
            InitialVelocityMax = 64,
            ScaleAmountMin = 1.5f,
            ScaleAmountMax = 4f,
            ColorRamp = ramp,
        };
    }

    /// <summary>四周暗、中间亮的暗角，让面板像浮在游戏画面上。</summary>
    public static TextureRect Vignette()
    {
        var g = new Gradient();
        g.SetColor(0, new Color(0, 0, 0, 0));
        g.SetColor(1, new Color(0, 0, 0, 0.7f));
        g.AddPoint(0.55f, new Color(0, 0, 0, 0.12f));
        var tex = new GradientTexture2D
        {
            Gradient = g,
            Fill = GradientTexture2D.FillEnum.Radial,
            FillFrom = new Vector2(0.5f, 0.5f),
            FillTo = new Vector2(1.1f, 1.1f),
            Width = 256,
            Height = 256,
        };
        var rect = new TextureRect
        {
            Texture = tex,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.Scale,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        rect.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        return rect;
    }
}
