using System.Globalization;
using System.Runtime.CompilerServices;

namespace SpireLegacy;

/// <summary>
/// “这件事是哪名玩家的、他学了什么”。
/// 单人：只有自己，天赋来自本局记录（和以前一样）。
/// 联机：每台电脑都按同一份全队名单，给每名玩家算他自己的天赋——大家算出来一样，就不会不同步。
/// </summary>
internal static class Who
{
    private static ActiveRunRecord? Rec => RunFlow.Active;

    /// <summary>这一局是联机。</summary>
    public static bool Coop => Rec is { Multiplayer: true };

    public static RunState? State => RunFlow.LiveState();

    /// <summary>全队玩家，按编号排序（每台电脑顺序都一样）。</summary>
    public static List<Player> Players()
    {
        var state = State;
        if (state == null) return new List<Player>();
        try
        {
            var list = state.Players.ToList();
            if (list.Count <= 1) return list;
            return list.Select((p, i) => (p, i))
                .OrderBy(x => NumericId(x.p) ?? ulong.MaxValue)
                .ThenBy(x => x.i)
                .Select(x => x.p)
                .ToList();
        }
        catch
        {
            return new List<Player>();
        }
    }

    public static string NetIdOf(Player? p)
    {
        var n = NumericId(p);
        return n?.ToString(CultureInfo.InvariantCulture) ?? "";
    }

    private static ulong? NumericId(Player? p)
    {
        var v = Compat.Prop(p, "NetId");
        if (v == null) return null;
        try
        {
            return Convert.ToUInt64(v, CultureInfo.InvariantCulture);
        }
        catch
        {
            return null;
        }
    }

    public static bool IsLocal(Player? p)
    {
        if (p == null) return false;
        if (!Coop) return true; // 单人只有自己
        return ReferenceEquals(p, RunFlow.LocalPlayer(State));
    }

    public static Player? Local() => RunFlow.LocalPlayer(State);

    /// <summary>这名玩家这一局生效的天赋；没开传承（或联机名单里没有他）返回 null。</summary>
    public static IReadOnlyDictionary<string, int>? LevelsOf(Player? p)
    {
        var rec = Rec;
        if (rec == null || p == null) return null;
        if (!rec.Multiplayer) return rec.TalentsOn ? rec.Levels : null;
        if (!rec.CoopOn) return null;
        var e = rec.CoopEntryFor(NetIdOf(p));
        return e is { Enabled: true } ? e.Levels : null;
    }

    public static int Level(Player? p, string id) => LevelsOf(p) is { } l ? Talents.LevelIn(l, id) : 0;

    private static readonly ConditionalWeakTable<object, string> CharCache = new();

    /// <summary>玩家的角色编号：Fool / Ironclad / Silent / Defect / Regent / Necrobinder。</summary>
    public static string CharOf(Player? p)
    {
        if (p == null) return "";
        if (CharCache.TryGetValue(p, out var c)) return c;
        try
        {
            c = RunFlow.CharacterKeyOf(p.Character);
        }
        catch
        {
            c = "";
        }

        CharCache.AddOrUpdate(p, c);
        return c;
    }

    /// <summary>这名玩家是这个角色、并且学了这个角色专精。</summary>
    public static bool Has(Player? p, string character, string id) =>
        p != null && Level(p, $"char.{character}.{id}") > 0 && CharOf(p) == character;

    /// <summary>有没有任何一名玩家学了这个角色专精（先做便宜的判断，再找具体是谁）。</summary>
    public static bool Anyone(string character, string id) => Players().Any(p => Has(p, character, id));

    public static Player? OfCreature(object? creature)
    {
        if (creature == null) return null;
        foreach (var p in Players())
        {
            if (ReferenceEquals(SafeCreature(p), creature)) return p;
        }

        return null;
    }

    public static Player? OfCard(object? card) => Compat.Prop(card, "Owner") as Player;

    public static Player? OfOsty(object? creature)
    {
        if (creature == null) return null;
        foreach (var p in Players())
        {
            if (ReferenceEquals(Compat.Prop(p, "Osty"), creature)) return p;
        }

        return null;
    }

    private static Creature? SafeCreature(Player p)
    {
        try
        {
            return p.Creature;
        }
        catch
        {
            return null;
        }
    }

    /// <summary>每名玩家这一局的状态（不屈、老主顾的赠品、再想想）。</summary>
    public static PlayerRunFlags? FlagsOf(Player? p)
    {
        var rec = Rec;
        if (rec == null || p == null) return null;
        return rec.FlagsFor(rec.Multiplayer ? NetIdOf(p) : "local");
    }

    /// <summary>提示里怎么称呼这名玩家。</summary>
    public static string Label(Player? p) => IsLocal(p) ? "" : "队友";
}
