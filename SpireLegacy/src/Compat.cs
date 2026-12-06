using System.Collections;
using System.Reflection;

namespace SpireLegacy;

/// <summary>
/// “兼容层”：游戏还在测试版，一些内部名字可能会变。
/// 不确定的地方都通过这里“按名字去找”，找不到就退回到保守的做法，而不是直接报错。
/// </summary>
internal static class Compat
{
    private const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;

    /// <summary>按名字读一个属性或字段，读不到返回 null。</summary>
    public static object? Prop(object? o, string name)
    {
        if (o == null) return null;
        var t = o as Type ?? o.GetType();
        var target = o is Type ? null : o;
        try
        {
            var p = AccessTools.Property(t, name);
            if (p != null && p.GetIndexParameters().Length == 0) return p.GetValue(target);
            var f = AccessTools.Field(t, name);
            if (f != null) return f.GetValue(target);
        }
        catch (Exception e)
        {
            ModEntry.Log.Warn($"Reading {t.Name}.{name} failed: {e.GetBaseException().Message}");
        }

        return null;
    }

    public static string Text(object? o, string name) => Prop(o, name)?.ToString() ?? "";

    public static int Int(object? o, string name, int fallback = 0)
    {
        var v = Prop(o, name);
        try
        {
            return v == null ? fallback : Convert.ToInt32(v);
        }
        catch
        {
            return fallback;
        }
    }

    public static bool Bool(object? o, string name, bool fallback = false) => Prop(o, name) is bool b ? b : fallback;

    public static IEnumerable<object> Items(object? o) =>
        o is IEnumerable e && o is not string ? e.Cast<object?>().Where(x => x != null).Cast<object>() : Enumerable.Empty<object>();

    /// <summary>模型（卡牌、遗物、药水……）的编号，比如 STRIKE_FOOL。</summary>
    public static string IdOf(AbstractModel? m)
    {
        try
        {
            return m?.Id.Entry ?? "";
        }
        catch
        {
            return "";
        }
    }

    /// <summary>模型的中文名（游戏当前语言），拿不到就用编号。</summary>
    public static string NameOf(object? model)
    {
        if (model == null) return "";
        foreach (var prop in new[] { "Title", "Name", "DisplayName" })
        {
            var v = Prop(model, prop);
            if (v is LocString ls)
            {
                try
                {
                    var s = ls.GetFormattedText();
                    if (!string.IsNullOrWhiteSpace(s)) return StripTags(s);
                }
                catch
                {
                    // 试下一个
                }
            }
            else if (v is string str && !string.IsNullOrWhiteSpace(str))
            {
                return StripTags(str);
            }
        }

        return model is AbstractModel am ? IdOf(am) : model.ToString() ?? "";
    }

    /// <summary>去掉游戏富文本里的 [gold]…[/gold] 之类的标记。</summary>
    public static string StripTags(string s)
    {
        var sb = new System.Text.StringBuilder(s.Length);
        var depth = 0;
        foreach (var ch in s)
        {
            if (ch == '[') depth++;
            else if (ch == ']' && depth > 0) depth--;
            else if (depth == 0) sb.Append(ch);
        }

        return sb.ToString().Trim();
    }

    public static string RarityOf(object? model) => Text(model, "Rarity");

    /// <summary>游戏模式名字：Standard / Daily / Blitz / Dread …</summary>
    public static string GameModeName(RunState state) => Text(state, "GameMode");

    public static bool IsCustomGame(RunState state) => Bool(state, "IsCustomGame");

    /// <summary>
    /// 某个卡牌/遗物/药水在这一局里是否允许出现（比如多人专用、未解锁的会被排除）。
    /// 找不到判断方法时默认允许。
    /// </summary>
    public static bool Allowed(object model, object state)
    {
        foreach (var name in new[] { "IsAllowedInRun", "IsAllowed" })
        {
            MethodInfo? m;
            try
            {
                m = model.GetType().GetMethods(Any).FirstOrDefault(mi =>
                    mi.Name == name && mi.ReturnType == typeof(bool) && !mi.IsStatic &&
                    mi.GetParameters().Length == 1 && mi.GetParameters()[0].ParameterType.IsInstanceOfType(state));
            }
            catch
            {
                m = null;
            }

            if (m == null) continue;
            try
            {
                return (bool)m.Invoke(model, new[] { state })!;
            }
            catch
            {
                return true;
            }
        }

        return true;
    }

    /// <summary>读 ModelDb 上的某个静态集合（比如共享遗物池）。</summary>
    public static IEnumerable<object> ModelDbCollection(string name)
    {
        try
        {
            var p = AccessTools.Property(typeof(ModelDb), name);
            if (p != null && p.GetGetMethod(true)?.IsStatic == true) return Items(p.GetValue(null));
            var f = AccessTools.Field(typeof(ModelDb), name);
            if (f != null && f.IsStatic) return Items(f.GetValue(null));
            var m = AccessTools.Method(typeof(ModelDb), name, Type.EmptyTypes);
            if (m != null && m.IsStatic) return Items(m.Invoke(null, null));
        }
        catch (Exception e)
        {
            ModEntry.Log.Warn($"ModelDb.{name} failed: {e.GetBaseException().Message}");
        }

        return Enumerable.Empty<object>();
    }

    /// <summary>从若干“池子”里取出所有模型（池子上的 AllRelics / AllPotions 等）。</summary>
    public static List<T> FromPools<T>(IEnumerable<object?> pools, string listName) where T : class
    {
        var result = new List<T>();
        foreach (var pool in pools)
        {
            if (pool == null) continue;
            result.AddRange(Items(Prop(pool, listName)).OfType<T>());
        }

        return result;
    }

    public static bool InCombat()
    {
        try
        {
            var cm = CombatManager.Instance;
            return cm != null && cm.IsInProgress;
        }
        catch
        {
            return false;
        }
    }

    public static bool MapOpen()
    {
        try
        {
            return NMapScreen.Instance is { IsOpen: true };
        }
        catch
        {
            return false;
        }
    }

    public static object? TopOverlay()
    {
        try
        {
            return NOverlayStack.Instance?.Peek();
        }
        catch
        {
            return null;
        }
    }

    /// <summary>房间类型名：Monster / Elite / Boss / Event / Shop / RestSite / Treasure / Map …</summary>
    public static string RoomKind(object? room)
    {
        if (room == null) return "";
        var kind = Text(room, "RoomType");
        if (!string.IsNullOrEmpty(kind)) return kind;
        var n = room.GetType().Name;
        if (n.Contains("Combat") || n.Contains("Monster")) return "Monster";
        if (n.Contains("Event") || n.Contains("Ancient")) return "Event";
        if (n.Contains("Shop") || n.Contains("Merchant")) return "Shop";
        if (n.Contains("Rest")) return "RestSite";
        if (n.Contains("Treasure")) return "Treasure";
        if (n.Contains("Map")) return "Map";
        return n;
    }

    public static bool IsCalmRoom(string kind) =>
        kind is "Event" or "Shop" or "RestSite" or "Treasure";

    /// <summary>
    /// 地图历史里的一格是什么：Elite / Boss / Other。
    /// 先问游戏 HasRoomOfType，再看格子类型，再看里面的房间。
    /// </summary>
    public static string HistoryEntryKind(object entry)
    {
        try
        {
            var has = entry.GetType().GetMethods(Any).FirstOrDefault(m =>
                m.Name == "HasRoomOfType" && m.GetParameters().Length == 1 &&
                m.GetParameters()[0].ParameterType == typeof(RoomType));
            if (has != null)
            {
                if ((bool)has.Invoke(entry, new object[] { RoomType.Boss })!) return "Boss";
                if ((bool)has.Invoke(entry, new object[] { RoomType.Elite })!) return "Elite";
                return "Other";
            }
        }
        catch
        {
            // 退回到按名字判断
        }

        var point = Text(entry, "MapPointType");
        if (point == "Boss" || point == "Elite") return point;
        foreach (var room in Items(Prop(entry, "Rooms")))
        {
            var rt = Text(room, "RoomType");
            if (rt == "Boss" || rt == "Elite") return rt;
        }

        return "Other";
    }

    /// <summary>根据游戏里的种子算一个稳定的随机数种子：同一局重进，候选还是那几个。</summary>
    public static System.Random StableRandom(string seed, string salt)
    {
        unchecked
        {
            var h = (int)2166136261;
            foreach (var ch in seed + "|" + salt)
            {
                h ^= ch;
                h *= 16777619;
            }

            return new System.Random(h);
        }
    }
}
