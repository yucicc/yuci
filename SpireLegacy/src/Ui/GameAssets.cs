using System.Text;

namespace SpireLegacy;

/// <summary>
/// 借用游戏自带的界面素材：字体、返回按钮、角色头像。
/// 这些素材都在你电脑上安装的游戏里，MOD 只是引用，不带任何游戏文件。
/// 找不到时自动退回到 MOD 自己画的样式。
/// </summary>
internal static class GameAssets
{
    public const string TitleFontPath = "res://themes/kreon_bold_shared.tres";
    public const string BodyFontPath = "res://themes/kreon_regular_shared.tres";
    public const string BackButtonScene = "res://scenes/ui/back_button.tscn";

    private static Font? _captured;
    private static Font? _title;
    private static Font? _body;
    private static Font? _cjk;

    /// <summary>记下游戏按钮正在用的字体（它能显示当前语言的文字，包括中文）。</summary>
    public static void CaptureLabelFont(Control? source)
    {
        if (source == null) return;
        try
        {
            var f = source.GetThemeFont("font");
            if (f == null) return;
            _captured = f;
            _title = null;
            _body = null;
        }
        catch (Exception e)
        {
            ModEntry.Log.Warn($"Font capture failed: {e.Message}");
        }
    }

    /// <summary>标题字体：游戏的 Kreon 粗体，中文用游戏当前字体，再不行用系统中文字体。</summary>
    public static Font Title => _title ??= Chain(TitleFontPath);

    /// <summary>正文字体：游戏的 Kreon 常规体 + 同样的中文后备。</summary>
    public static Font Body => _body ??= Chain(BodyFontPath);

    private static Font Chain(string path)
    {
        var baseFont = Load<Font>(path) ?? _captured ?? ThemeDB.FallbackFont;
        var v = new FontVariation { BaseFont = baseFont };
        var fallbacks = new Godot.Collections.Array<Font>();
        if (_captured != null && !ReferenceEquals(_captured, baseFont)) fallbacks.Add(_captured);
        fallbacks.Add(Cjk);
        v.Fallbacks = fallbacks;
        return v;
    }

    private static Font Cjk => _cjk ??= new SystemFont
    {
        FontNames = new[]
        {
            "Microsoft YaHei UI", "Microsoft YaHei", "SimHei", "DengXian", "Noto Sans CJK SC",
            "Source Han Sans SC", "PingFang SC", "WenQuanYi Zen Hei", "WenQuanYi Micro Hei",
        },
    };

    public static T? Load<T>(string path) where T : class
    {
        try
        {
            return ResourceLoader.Exists(path) ? ResourceLoader.Load<T>(path) : null;
        }
        catch (Exception e)
        {
            ModEntry.Log.Warn($"Loading {path} failed: {e.Message}");
            return null;
        }
    }

    /// <summary>实例化游戏里的一个界面部件，失败返回 null。</summary>
    public static Control? Instantiate(string scenePath)
    {
        var scene = Load<PackedScene>(scenePath);
        if (scene == null) return null;
        try
        {
            var node = scene.Instantiate();
            if (node is Control c) return c;
            node.QueueFree();
        }
        catch (Exception e)
        {
            ModEntry.Log.Warn($"Instantiating {scenePath} failed: {e.Message}");
        }

        return null;
    }

    public static string CharacterIconScene(string key) => $"res://scenes/ui/character_icons/{key.ToLowerInvariant()}_icon.tscn";

    // ---------- 图标 ----------

    private static readonly Dictionary<string, Texture2D?> IconCache = new();

    /// <summary>
    /// 把图标写法换成游戏里的图片：
    /// ui:路径 → res://images/ui/路径.png；atlas:路径 → 界面图集里的一张；power:类名 → 那个能力的图标。
    /// 找不到返回 null（界面会改用 MOD 自己画的图标）。
    /// </summary>
    public static Texture2D? Icon(string spec)
    {
        if (string.IsNullOrEmpty(spec)) return null;
        if (IconCache.TryGetValue(spec, out var cached)) return cached;
        Texture2D? tex = null;
        try
        {
            var colon = spec.IndexOf(':');
            var kind = colon > 0 ? spec[..colon] : "";
            var name = colon > 0 ? spec[(colon + 1)..] : spec;
            tex = kind switch
            {
                "ui" => Load<Texture2D>($"res://images/ui/{name}.png"),
                "atlas" => Load<Texture2D>($"res://images/atlases/ui_atlas.sprites/{name}.tres"),
                "power" => ModelTexture(ModelDb.AllPowers.FirstOrDefault(p => p.GetType().Name == name), "Icon", "BigIcon"),
                "relic" => ModelTexture(ModelDb.AllRelics.FirstOrDefault(r => r.GetType().Name == name), "Icon", "BigIcon"),
                "res" => Load<Texture2D>(name),
                _ => null,
            };
        }
        catch (Exception e)
        {
            ModEntry.Log.Warn($"Icon {spec} failed: {e.Message}");
        }

        IconCache[spec] = tex;
        return tex;
    }

    private static Texture2D? ModelTexture(object? model, params string[] props)
    {
        if (model == null) return null;
        foreach (var p in props)
        {
            try
            {
                if (Compat.Prop(model, p) is Texture2D t) return t;
            }
            catch
            {
                // 试下一个
            }
        }

        return null;
    }

    /// <summary>结算明细里每一行配的游戏图标。</summary>
    public const string ScoreFloor = "ui:game_over_screen/score_floor";
    public const string ScoreElite = "ui:game_over_screen/score_elite";
    public const string ScoreBoss = "ui:game_over_screen/score_boss";
    public const string ScoreAscension = "ui:game_over_screen/score_ascension";

    /// <summary>测试模式「素材」页里展示的候选素材（用来挑下一版界面用哪些）。</summary>
    public static readonly string[] Gallery =
    {
        "ui:hover_tip", "ui:dialogue_nine_patch", "ui:tiny_nine_patch", "ui:fuzzy_nine_patch_char_select",
        "ui:keyboard_icon_ninepatch", "ui:color_tab_bar", "ui:chain_link",
        "ui:reward_screen/reward_panel", "ui:reward_screen/reward_banner", "ui:reward_screen/reward_item_button",
        "ui:reward_screen/reward_skip_button", "ui:reward_screen/reward_chain",
        "ui:reward_screen/reward_icon_money", "ui:reward_screen/reward_icon_card", "ui:reward_screen/reward_icon_card_removal",
        "ui:reward_screen/reward_icon_card_upgrade", "ui:reward_screen/reward_icon_shared_relic", "ui:reward_screen/reward_icon_rare",
        "ui:reward_screen/reward_icon_uncommon", "ui:reward_screen/reward_icon_special_card",
        "atlas:submenu_panel", "atlas:submenu_panel_short", "atlas:popup_vertical", "atlas:popup_confirm_button",
        "atlas:popup_cancel_button", "atlas:confirm_button", "atlas:proceed_button", "atlas:back_button", "atlas:event_button",
        "atlas:ancient_event_option_button", "atlas:settings_tab_selected", "atlas:settings_tab_stroke",
        "atlas:submenu_compendium_button", "atlas:checkbox_ticked", "atlas:checkbox_unticked",
        "atlas:scrollbar_track_center", "atlas:scrollbar_train_large",
        "atlas:top_bar/top_bar", "atlas:top_bar/top_bar_heart", "atlas:top_bar/top_bar_gold", "atlas:top_bar/top_bar_floor",
        "atlas:top_bar/top_bar_ascension", "atlas:top_bar/top_bar_deck", "atlas:top_bar/top_bar_map",
        "ui:game_over_screen/score_floor", "ui:game_over_screen/score_elite", "ui:game_over_screen/score_boss",
        "ui:game_over_screen/score_ascension", "ui:game_over_screen/score_gold", "ui:game_over_screen/discovery_potion",
        "ui:game_over_screen/discovery_relic", "ui:game_over_screen/discovery_card", "ui:game_over_screen/badge_healer",
        "ui:game_over_screen/badge_restful", "ui:game_over_screen/badge_perfect", "ui:game_over_screen/badge_bronze",
        "ui:game_over_screen/badge_gold", "ui:game_over_screen/badge_outline",
        "ui:rest_site/option_heal", "ui:rest_site/option_smith", "ui:rest_site/option_outline",
        "ui:run_history/shop", "ui:run_history/elite", "ui:run_history/treasure", "ui:run_history/rest_site",
        "ui:main_menu/submenu_portrait_frame", "ui:main_menu/submenu_standard", "ui:emote/heart",
        "power:AimPower", "power:StrengthPower", "power:PoisonPower", "power:FocusPower", "power:DoomPower",
    };

    /// <summary>把屏幕上所有图层（游戏的和 MOD 的）记进日志，用来确认谁盖在谁上面。</summary>
    public static void LogCanvasLayers(string when)
    {
        try
        {
            var root = LgUi.Tree?.Root;
            if (root == null) return;
            var sb = new StringBuilder();

            void Walk(Node n, int depth)
            {
                if (n is CanvasLayer cl) sb.Append($"  {cl.Name} layer={cl.Layer} visible={cl.Visible}\n");
                if (depth >= 6) return;
                foreach (var child in n.GetChildren()) Walk(child, depth + 1);
            }

            Walk(root, 0);
            ModEntry.Log.Info($"Canvas layers ({when}):\n{sb}");
        }
        catch (Exception e)
        {
            ModEntry.Log.Warn($"Listing canvas layers failed: {e.Message}");
        }
    }

    /// <summary>按名字调用一个无参数的方法（游戏部件的方法名不确定时用）。</summary>
    public static bool CallIfExists(object target, string method)
    {
        try
        {
            var m = target.GetType().GetMethod(method,
                System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance,
                null, Type.EmptyTypes, null);
            if (m == null) return false;
            m.Invoke(target, null);
            return true;
        }
        catch (Exception e)
        {
            ModEntry.Log.Warn($"{target.GetType().Name}.{method}() failed: {e.GetBaseException().Message}");
            return false;
        }
    }

    private static bool _dumped;

    /// <summary>
    /// 第一次打开传承面板时，把游戏里可用的界面素材名单写进日志。
    /// 作者看日志就知道还能借用哪些素材，下一版界面可以更贴近原版。
    /// </summary>
    public static void DumpOnce()
    {
        if (_dumped) return;
        _dumped = true;
        try
        {
            var sb = new StringBuilder();
            foreach (var p in new[] { TitleFontPath, BodyFontPath, BackButtonScene })
                sb.Append(p).Append(ResourceLoader.Exists(p) ? "  OK" : "  MISSING").Append('\n');
            foreach (var c in Talents.Characters)
            {
                var p = CharacterIconScene(c.Key);
                sb.Append(p).Append(ResourceLoader.Exists(p) ? "  OK" : "  MISSING").Append('\n');
            }

            var count = 0;

            void Walk(string dir, int depth)
            {
                string[] entries;
                try
                {
                    entries = ResourceLoader.ListDirectory(dir);
                }
                catch
                {
                    return;
                }

                foreach (var e in entries)
                {
                    if (++count > 700) return;
                    sb.Append(dir).Append(e).Append('\n');
                    if (depth > 0 && e.EndsWith("/", StringComparison.Ordinal)) Walk(dir + e, depth - 1);
                }
            }

            Walk("res://images/ui/", 1);
            Walk("res://images/atlases/ui_atlas.sprites/", 1);
            Walk("res://scenes/ui/", 0);
            Walk("res://themes/", 0);
            sb.Append("powers: ").Append(string.Join(' ', ModelDb.AllPowers.Select(p => p.GetType().Name))).Append('\n');
            sb.Append("relics: ").Append(string.Join(' ', ModelDb.AllRelics.Select(r => r.GetType().Name))).Append('\n');
            sb.Append("potions: ").Append(string.Join(' ', ModelDb.AllPotions.Select(p => p.GetType().Name))).Append('\n');
            ModEntry.Log.Info("UI resource survey (for the next UI pass):\n" + sb);
        }
        catch (Exception e)
        {
            ModEntry.Log.Warn($"UI resource survey failed: {e.Message}");
        }
    }
}
