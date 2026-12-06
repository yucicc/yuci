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
            ModEntry.Log.Info("UI resource survey (for the next UI pass):\n" + sb);
        }
        catch (Exception e)
        {
            ModEntry.Log.Warn($"UI resource survey failed: {e.Message}");
        }
    }
}
