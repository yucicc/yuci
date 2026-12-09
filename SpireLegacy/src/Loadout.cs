namespace SpireLegacy;

/// <summary>
/// 负重：每局只能带一部分学过的天赋（纯计算，不碰游戏，方便单独检查）。
/// · 每个天赋占的负重：每条分支最弱的两档 1 点，中间两档 3 点，终极 6 点。
/// · 终极天赋每局只能带 1 个。
/// · 上限从 4 点开始，用余烬一点点提高，最高 10 点（正好是“终极 6 + 中档 3 + 小天赋 1”）。
/// · 每个角色单独搭配。别的 MOD 加的角色没有自己的搭配，自动带学过的通用天赋。
/// </summary>
internal static class Loadout
{
    public const int StartLimit = 4;
    public const int MaxLimit = 10;

    /// <summary>MOD 角色（不是游戏自带的 6 个）用的搭配编号。</summary>
    public const string OtherCharacters = "*";

    /// <summary>上限从 L 提高到 L+1 的价格（下标 = L - 4）：4→5 要 150，……，9→10 要 650，共 2400。</summary>
    public static readonly int[] RaisePrices = { 150, 250, 350, 450, 550, 650 };

    public static int ClampLimit(int limit) => Math.Clamp(limit, StartLimit, MaxLimit);

    /// <summary>上限再提高 1 点要多少余烬；已经最高时返回 0。</summary>
    public static int RaisePrice(int limit)
    {
        var l = ClampLimit(limit);
        return l >= MaxLimit ? 0 : RaisePrices[Math.Min(l - StartLimit, RaisePrices.Length - 1)];
    }

    /// <summary>一组天赋一共占多少负重（不认识的编号不算）。</summary>
    public static int LoadOf(IEnumerable<string> ids) => ids.Distinct().Sum(id => Talents.Get(id)?.Load ?? 0);

    /// <summary>这个天赋能不能出现在某个角色的搭配里（别的角色的专精不行）。</summary>
    public static bool Belongs(TalentDef t, string character) =>
        t.Branch != Branch.Character || string.Equals(t.CharacterKey, character, StringComparison.OrdinalIgnoreCase);

    /// <summary>这套搭配里已经带着的终极天赋（没有就是 null）。</summary>
    public static TalentDef? CapstoneIn(IEnumerable<string> ids) =>
        ids.Select(Talents.Get).FirstOrDefault(t => t is { Capstone: true });

    /// <summary>
    /// 能不能把这个天赋放进这套搭配：返回 null 表示可以，否则返回原因（给玩家看的中文）。
    /// replaceCapstone = true 时，带终极天赋可以顶掉已经带着的另一个终极。
    /// </summary>
    public static string? CannotEquip(TalentDef t, IReadOnlyDictionary<string, int> levels, IReadOnlyCollection<string> current,
        int limit, string character, bool replaceCapstone = false)
    {
        if (current.Contains(t.Id)) return null;
        if (!Belongs(t, character)) return $"这是{Talents.CharacterName(t.CharacterKey)}的专精";
        if (!t.Implemented || Talents.LevelIn(levels, t.Id) <= 0) return "还没学会";

        var rest = current.ToList();
        if (t.Capstone && CapstoneIn(rest) is { } other)
        {
            if (!replaceCapstone) return $"终极天赋每局只能带 1 个（已经带了「{other.Name}」）";
            rest.Remove(other.Id);
        }

        var free = ClampLimit(limit) - LoadOf(rest);
        return t.Load > free ? $"负重不够：要 {t.Load} 点，还剩 {Math.Max(0, free)} 点" : null;
    }

    /// <summary>
    /// 自动搭配：从学过的天赋里按“负重大的先、本角色专精先、界面上的顺序”往里放，放满为止。
    /// 更新到负重版本时、玩 MOD 角色时用。
    /// </summary>
    public static List<string> AutoFill(IReadOnlyDictionary<string, int> levels, string character, int limit, bool generalOnly = false)
    {
        var result = new List<string>();
        var order = Talents.All
            .Select((t, i) => (t, i))
            .Where(x => Talents.LevelIn(levels, x.t.Id) > 0 && Belongs(x.t, character) && !(generalOnly && x.t.Branch == Branch.Character))
            .OrderByDescending(x => x.t.Load)
            .ThenBy(x => x.t.Branch == Branch.Character ? 0 : 1)
            .ThenBy(x => x.i)
            .Select(x => x.t);
        foreach (var t in order)
        {
            if (CannotEquip(t, levels, result, limit, character) == null) result.Add(t.Id);
        }

        return result;
    }

    /// <summary>整理一套搭配：去掉没学会的、别的角色的、重复的；超出上限或多出来的终极从后往前去掉。</summary>
    public static List<string> Clean(IEnumerable<string>? ids, IReadOnlyDictionary<string, int> levels, int limit, string character)
    {
        var result = new List<string>();
        foreach (var id in ids ?? Enumerable.Empty<string>())
        {
            var t = Talents.Get(id);
            if (t == null || result.Contains(id)) continue;
            if (CannotEquip(t, levels, result, limit, character) == null) result.Add(id);
        }

        return result;
    }

    /// <summary>这套搭配实际带进这一局的天赋和等级。</summary>
    public static Dictionary<string, int> EquippedLevels(IReadOnlyDictionary<string, int> levels, IEnumerable<string> loadout)
    {
        var result = new Dictionary<string, int>();
        foreach (var id in loadout)
        {
            var lv = Talents.LevelIn(levels, id);
            if (lv > 0) result[id] = lv;
        }

        return result;
    }
}
