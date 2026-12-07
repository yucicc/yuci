namespace SpireLegacy;

/// <summary>
/// 用游戏自己的界面图片做底图：面板（奖励画面的青灰面板）、提示框、弹窗（羊皮纸）、
/// 标题横幅、按钮（青色/蓝色/红色布条）、标签页、勾选框、火焰图标。
/// 这些图片都在你电脑上的游戏里，MOD 只是借来显示；借不到时自动退回 MOD 自己画的样式。
/// </summary>
internal static class Skin
{
    public const string PanelTex = "ui:reward_screen/reward_panel";
    public const string TipTex = "ui:hover_tip";
    public const string PopupTex = "atlas:popup_vertical";
    public const string BannerTex = "ui:reward_screen/reward_banner";
    public const string PrimaryTex = "atlas:event_button";
    public const string ConfirmTex = "atlas:popup_confirm_button";
    public const string CancelTex = "atlas:popup_cancel_button";
    public const string TabTex = "atlas:settings_tab_selected";
    public const string TabStrokeTex = "atlas:settings_tab_stroke";
    public const string EmberTex = "atlas:top_bar/top_bar_ascension";
    public const string TickedTex = "atlas:checkbox_ticked";
    public const string UntickedTex = "atlas:checkbox_unticked";

    public enum ButtonKind
    {
        Normal,  // 深青色标签底（设置界面的标签）
        Primary, // 青色长条（事件选项按钮）
        Confirm, // 蓝色布条（弹窗“确定”）
        Cancel,  // 红色布条（弹窗“取消”）
    }

    /// <summary>做一个九宫格底图：四个角保持原样，边和中间拉伸。</summary>
    public static StyleBoxTexture? Tex(string spec, float marginX, float marginY, float padX, float padY, Color? modulate = null)
    {
        var tex = GameAssets.Icon(spec);
        if (tex == null) return null;
        var sb = new StyleBoxTexture { Texture = tex, ModulateColor = modulate ?? Colors.White };
        sb.TextureMarginLeft = marginX;
        sb.TextureMarginRight = marginX;
        sb.TextureMarginTop = marginY;
        sb.TextureMarginBottom = marginY;
        sb.ContentMarginLeft = padX;
        sb.ContentMarginRight = padX;
        sb.ContentMarginTop = padY;
        sb.ContentMarginBottom = padY;
        return sb;
    }

    /// <summary>大面板：奖励画面那块带颗粒质感的青灰色面板。</summary>
    public static StyleBox Panel(float pad = 28) =>
        (StyleBox?)Tex(PanelTex, 64, 64, pad, pad, new Color(0.88f, 0.88f, 0.9f)) ?? LgUi.Frame(Pal.Panel, Pal.Bronze, pad);

    /// <summary>提示框：游戏悬停提示的底图。</summary>
    public static StyleBox Tip(float padX = 20, float padY = 14) =>
        (StyleBox?)Tex(TipTex, 14, 14, padX, padY) ?? LgUi.Frame(new Color(0.045f, 0.045f, 0.06f, 0.97f), Pal.Bronze, padX, 5);

    /// <summary>弹窗：游戏确认弹窗的羊皮纸底。</summary>
    public static StyleBox Popup(float padX = 70, float padY = 64) =>
        (StyleBox?)Tex(PopupTex, 110, 110, padX, padY) ?? LgUi.Frame(Pal.Panel, Pal.Gold, padX);

    public static bool HasTextures => GameAssets.Icon(PanelTex) != null;

    /// <summary>把按钮换成游戏的按钮底图（悬停变亮、按下变暗、不可用变灰）。</summary>
    public static void Apply(Button b, ButtonKind kind)
    {
        var (spec, mx, my, px, py) = kind switch
        {
            ButtonKind.Primary => (PrimaryTex, 46f, 30f, 44f, 8f),
            ButtonKind.Confirm => (ConfirmTex, 42f, 30f, 36f, 8f),
            ButtonKind.Cancel => (CancelTex, 42f, 30f, 36f, 8f),
            _ => (TabTex, 40f, 28f, 28f, 6f),
        };
        var normal = Tex(spec, mx, my, px, py);
        if (normal == null) return; // 借不到图：保留 MOD 自己画的样式
        b.AddThemeStyleboxOverride("normal", normal);
        b.AddThemeStyleboxOverride("hover", Tex(spec, mx, my, px, py, new Color(1.2f, 1.2f, 1.2f))!);
        b.AddThemeStyleboxOverride("pressed", Tex(spec, mx, my, px, py, new Color(0.82f, 0.82f, 0.82f))!);
        b.AddThemeStyleboxOverride("hover_pressed", Tex(spec, mx, my, px, py, new Color(0.9f, 0.9f, 0.9f))!);
        b.AddThemeStyleboxOverride("disabled", Tex(spec, mx, my, px, py, new Color(0.38f, 0.38f, 0.42f, 0.95f))!);
        b.AddThemeStyleboxOverride("focus", new StyleBoxEmpty());
        b.AddThemeColorOverride("font_color", Pal.Cream);
        b.AddThemeColorOverride("font_hover_color", Colors.White);
        b.AddThemeColorOverride("font_pressed_color", Pal.Cream);
        b.AddThemeColorOverride("font_disabled_color", new Color(0.62f, 0.6f, 0.57f));
    }

    /// <summary>
    /// 选中的标签页：游戏的“描边”图其实是实心的，要垫在按钮后面、比按钮大一圈，
    /// 露出来的边缘就成了一圈金边。（叠在按钮上面会把文字盖住。）
    /// 返回包好的控件；借不到图时返回 null。
    /// </summary>
    public static Control? WrapWithStroke(Button button, float grow = 6)
    {
        var tex = GameAssets.Icon(TabStrokeTex);
        if (tex == null) return null;
        var wrap = new Control
        {
            CustomMinimumSize = button.CustomMinimumSize,
            SizeFlagsHorizontal = button.SizeFlagsHorizontal,
            SizeFlagsVertical = button.SizeFlagsVertical,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        var stroke = new NinePatchRect
        {
            Texture = tex,
            PatchMarginLeft = 40,
            PatchMarginRight = 40,
            PatchMarginTop = 28,
            PatchMarginBottom = 28,
            Modulate = Pal.A(Pal.GoldBright, 0.95f),
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        stroke.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        stroke.OffsetLeft = -grow;
        stroke.OffsetTop = -grow;
        stroke.OffsetRight = grow;
        stroke.OffsetBottom = grow;
        wrap.AddChild(stroke);
        button.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        wrap.AddChild(button);
        return wrap;
    }

    /// <summary>游戏顶栏的火焰图标，用来表示“余烬”。借不到时用 MOD 画的火焰。</summary>
    public static Control EmberIcon(float size)
    {
        var tex = GameAssets.Icon(EmberTex);
        if (tex == null) return Glyphs.Icon("flame", size, Pal.Ember);
        return new TextureRect
        {
            Texture = tex,
            CustomMinimumSize = new Vector2(size, size),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
    }

    /// <summary>奖励画面的羊皮纸横幅，上面写标题。</summary>
    public static Control Banner(string text, int fontSize, Vector2 size)
    {
        var box = new Control { CustomMinimumSize = size, Size = size, MouseFilter = Control.MouseFilterEnum.Ignore };
        var tex = GameAssets.Icon(BannerTex);
        if (tex != null)
        {
            var r = new TextureRect
            {
                Texture = tex,
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.Scale,
                MouseFilter = Control.MouseFilterEnum.Ignore,
            };
            r.SetAnchorsPreset(Control.LayoutPreset.FullRect);
            box.AddChild(r);
        }

        var l = LgUi.Txt(text, fontSize, tex != null ? Pal.Cream : Pal.GoldBright, true, 9);
        l.HorizontalAlignment = Godot.HorizontalAlignment.Center;
        l.VerticalAlignment = Godot.VerticalAlignment.Center;
        l.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        l.OffsetBottom = -size.Y * 0.08f; // 横幅的布面略偏上
        box.AddChild(l);
        return box;
    }

    /// <summary>游戏的勾选框（开/关）。借不到就返回 null。</summary>
    public static TextureRect? Checkbox(bool ticked, float size)
    {
        var tex = GameAssets.Icon(ticked ? TickedTex : UntickedTex);
        if (tex == null) return null;
        return new TextureRect
        {
            Texture = tex,
            CustomMinimumSize = new Vector2(size, size),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
    }
}
