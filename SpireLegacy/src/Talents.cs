namespace SpireLegacy;

/// <summary>天赋所在的分支。</summary>
internal enum Branch
{
    Body,      // 体魄
    Wealth,    // 财富
    Mind,      // 智识
    Character, // 角色专精
}

/// <summary>一个天赋的全部信息：名字、每级花费、每级效果文字、是不是第一版就能用。</summary>
internal sealed class TalentDef
{
    public string Id { get; init; } = "";
    public string Name { get; init; } = "";
    public Branch Branch { get; init; }
    public string CharacterKey { get; init; } = "";

    /// <summary>每一级的价格（多级天赋按级付费）。</summary>
    public int[] Costs { get; init; } = Array.Empty<int>();

    /// <summary>每一级的累计效果文字。</summary>
    public string[] Effects { get; init; } = Array.Empty<string>();

    /// <summary>已经实现（false 的会显示“开发中”，不能购买）。</summary>
    public bool Implemented { get; init; }

    /// <summary>新加入、还在试验的效果（界面上标“试验中”，请帮忙确认是否生效）。</summary>
    public bool Experimental { get; init; }

    public bool Capstone { get; init; }

    /// <summary>二选一的终极专精共用同一个分组名。</summary>
    public string ExclusiveGroup { get; init; } = "";

    /// <summary>打法标签，比如“箭矢”“旋律”。</summary>
    public string Style { get; init; } = "";

    /// <summary>界面上画的小图标（见 Ui/Glyphs.cs）。借不到游戏图标时用它。</summary>
    public string Glyph { get; init; } = "star";

    /// <summary>
    /// 优先使用的游戏自带图标：ui:路径（images/ui 下的图片）、atlas:路径（界面图集）、power:类名（能力图标）。
    /// 空字符串表示用 MOD 自己画的图标。
    /// </summary>
    public string Icon { get; init; } = "";

    /// <summary>联机时和单人不一样的地方（显示在详情里），比如“联机：自动选”。</summary>
    public string CoopNote { get; init; } = "";

    /// <summary>
    /// 负重：每局带上这个天赋要占几点。每条分支最弱的两档 1 点、中间两档 3 点、终极 6 点。
    /// 规则见 Loadout.cs。
    /// </summary>
    public int Load { get; init; }

    public int MaxLevel => Costs.Length;
}

internal sealed record CharacterInfo(string Key, string Name, string Theme);

/// <summary>
/// 传承树的全部内容。数值都来自设计方案，后面根据试玩反馈再调。
/// </summary>
internal static class Talents
{
    // ---- 代码里会用到的天赋编号 ----
    public const string Tough = "body.tough";
    public const string Medkit = "body.medkit";
    public const string Pouch = "body.pouch";
    public const string Stash = "wealth.stash";
    public const string Review = "mind.review";
    public const string Heirloom = "mind.heirloom";
    public const string FoolSteadyBow = "char.Fool.steadybow";

    /// <summary>已经在实际对局里确认生效的角色专精（其余的标“试验中”）。</summary>
    private static readonly HashSet<string> Verified = new() { "char.Fool.steadybow", "char.Fool.echo", "char.Fool.harmony", "char.Fool.recovered" };

    public static string Specialty(string ch) => $"char.{ch}.specialty";

    /// <summary>已删除的「精简」（开局删牌太强）。只在更新旧存档、退还余烬时用到。</summary>
    public static string LegacySlimId(string ch) => $"char.{ch}.slim";

    public const int LegacySlimCost = 80;

    // ---- 数值表（下标 = 等级） ----
    public static readonly int[] ToughHp = { 0, 2, 4, 6 };
    public static readonly int[] StashGold = { 0, 15, 30, 45 };
    public static readonly int[] ReviewUpgrades = { 0, 1, 2 };
    public const int SteadyBowAim = 2;

    public static readonly CharacterInfo[] Characters =
    {
        new("Fool", "愚者", "箭矢与旋律"),
        new("Ironclad", "铁甲战士", "力量、自残、消耗"),
        new("Silent", "静默猎手", "中毒、小刀"),
        new("Defect", "故障机器人", "充能球、集中"),
        new("Regent", "储君", "星辰、锻造"),
        new("Necrobinder", "亡灵契约师", "Osty、灵魂、灾厄"),
    };

    public static readonly IReadOnlyList<TalentDef> All = Build();

    private static readonly Dictionary<string, TalentDef> ById = All.ToDictionary(t => t.Id);

    public static TalentDef? Get(string id) => ById.TryGetValue(id, out var t) ? t : null;

    public static string BranchName(Branch b) => b switch
    {
        Branch.Body => "体魄",
        Branch.Wealth => "财富",
        Branch.Mind => "智识",
        _ => "角色专精",
    };

    public static string BranchBlurb(Branch b) => b switch
    {
        Branch.Body => "体魄：更耐打。",
        Branch.Wealth => "财富：更有钱。",
        Branch.Mind => "智识：更多选择，几乎不改数值，最适合先点。",
        _ => "角色专精：只对对应角色生效。",
    };

    public static string BranchTagline(Branch b) => b switch
    {
        Branch.Body => "更耐打",
        Branch.Wealth => "更有钱",
        Branch.Mind => "更多选择",
        _ => "角色专精",
    };

    public static CharacterInfo? Character(string key) =>
        Characters.FirstOrDefault(c => string.Equals(c.Key, key, StringComparison.OrdinalIgnoreCase));

    public static string CharacterName(string key) => Character(key)?.Name ?? key;

    /// <summary>某条分支里的天赋，按从上到下的顺序。</summary>
    public static List<TalentDef> InBranch(Branch b, string characterKey = "") =>
        All.Where(t => t.Branch == b && (b != Branch.Character || t.CharacterKey == characterKey)).ToList();

    public static int LevelIn(IReadOnlyDictionary<string, int> levels, string id) =>
        levels.TryGetValue(id, out var v) ? Math.Max(0, v) : 0;

    /// <summary>
    /// 为什么现在不能学这个天赋。返回 null 表示可以学（不考虑余烬够不够）。
    /// 规则：从上往下解锁；终极天赋要先把同分支其他天赋各点 1 级；二选一的终极只能学一个。
    /// 还在开发的天赋不能学，也不会挡住后面的天赋。
    /// </summary>
    public static string? LockReason(TalentDef t, IReadOnlyDictionary<string, int> levels)
    {
        if (!t.Implemented) return "开发中";

        var list = InBranch(t.Branch, t.CharacterKey);

        if (t.Capstone)
        {
            var missing = list
                .Where(o => !o.Capstone && o.Implemented && LevelIn(levels, o.Id) < 1)
                .Select(o => o.Name)
                .ToList();
            if (missing.Count > 0) return "需要先学：" + string.Join("、", missing);

            if (!string.IsNullOrEmpty(t.ExclusiveGroup))
            {
                var other = list.FirstOrDefault(o =>
                    o != t && o.ExclusiveGroup == t.ExclusiveGroup && LevelIn(levels, o.Id) > 0);
                if (other != null) return $"已选另一个终极专精「{other.Name}」（重置后可以换）";
            }

            return null;
        }

        var index = list.IndexOf(t);
        for (var i = index - 1; i >= 0; i--)
        {
            var prev = list[i];
            if (!prev.Implemented || prev.Capstone) continue;
            if (LevelIn(levels, prev.Id) < 1) return $"需要先学：{prev.Name}";
            break;
        }

        return null;
    }

    /// <summary>已经花在天赋上的余烬总数（重置时全额退回）。</summary>
    public static int SpentOn(IReadOnlyDictionary<string, int> levels)
    {
        var sum = 0;
        foreach (var t in All)
        {
            var lv = Math.Min(LevelIn(levels, t.Id), t.MaxLevel);
            for (var i = 0; i < lv; i++) sum += t.Costs[i];
        }

        return sum;
    }

    private static List<TalentDef> Build()
    {
        var list = new List<TalentDef>
        {
            // ===== 体魄（共 1310） =====
            new()
            {
                Id = Tough, Load = 1, Icon = "atlas:top_bar/top_bar_heart", Glyph = "heart", Name = "坚韧", Branch = Branch.Body, Implemented = true,
                Costs = new[] { 20, 60, 100 },
                Effects = new[] { "最大生命 +2", "最大生命 +4", "最大生命 +6" },
            },
            new()
            {
                Id = "body.breather", Load = 1, Implemented = true, Icon = "ui:run_history/rest_site", Glyph = "campfire", Name = "喘息", Branch = Branch.Body,
                Costs = new[] { 60, 120 },
                Effects = new[] { "篝火休息时多回复 5% 最大生命", "篝火休息时多回复 10% 最大生命" },
            },
            new()
            {
                Id = Medkit, Load = 3, Icon = "ui:game_over_screen/discovery_potion", Glyph = "flask", Name = "应急药囊", Branch = Branch.Body, Implemented = true,
                Costs = new[] { 100 },
                Effects = new[] { "开局自带 1 瓶随机药水" },
            },
            new()
            {
                Id = Pouch, Load = 3, Icon = "ui:game_over_screen/discovery_potion", Glyph = "flasks", Name = "大号药包", Branch = Branch.Body, Implemented = true,
                Costs = new[] { 250 },
                Effects = new[] { "药水栏 +1" },
            },
            new()
            {
                Id = "body.undying", Load = 6, Implemented = true, Experimental = true, Icon = "ui:game_over_screen/badge_perfect", Glyph = "revive", Name = "不屈", Branch = Branch.Body, Capstone = true,
                Costs = new[] { 600 },
                Effects = new[] { "每局 1 次：受到致命伤害时保留 1 点生命，并回复 10% 最大生命" },
            },

            // ===== 财富（共 1210） =====
            new()
            {
                Id = Stash, Load = 1, Icon = "ui:reward_screen/reward_icon_money", Glyph = "coin", Name = "私房钱", Branch = Branch.Wealth, Implemented = true,
                Costs = new[] { 20, 60, 100 },
                Effects = new[] { "开局金币 +15", "开局金币 +30", "开局金币 +45" },
            },
            new()
            {
                Id = "wealth.regular", Load = 1, Implemented = true, Icon = "ui:run_history/shop", Glyph = "tag", Name = "熟客", Branch = Branch.Wealth,
                Costs = new[] { 80, 150 },
                Effects = new[] { "商店价格 -5%", "商店价格 -10%" },
            },
            new()
            {
                Id = "wealth.declutter", Load = 3, Implemented = true, Icon = "ui:reward_screen/reward_icon_card_removal", Glyph = "cardx", Name = "断舍离", Branch = Branch.Wealth,
                Costs = new[] { 120 },
                Effects = new[] { "商店删牌价格 -25%" },
            },
            new()
            {
                Id = "wealth.spoils", Load = 3, Implemented = true, Icon = "ui:run_history/elite", Glyph = "coins", Name = "战利品", Branch = Branch.Wealth,
                Costs = new[] { 60, 120 },
                Effects = new[] { "击败精英多得 10 金币", "击败精英多得 20 金币" },
            },
            new()
            {
                Id = "wealth.patron", Load = 6, CoopNote = "联机：自动选", Implemented = true, Icon = "ui:run_history/treasure", Glyph = "gift", Name = "老主顾的赠品", Branch = Branch.Wealth, Capstone = true,
                Costs = new[] { 500 },
                Effects = new[] { "每局第一次进商店，可免费拿 1 张非稀有卡" },
            },

            // ===== 智识（共 1260） =====
            new()
            {
                Id = "mind.rethink", Load = 1, CoopNote = "联机：暂不生效", Implemented = true, Icon = "ui:reward_screen/reward_icon_card", Glyph = "cycle", Name = "再想想", Branch = Branch.Mind,
                Costs = new[] { 80, 200 },
                Effects = new[] { "每幕可刷新卡牌奖励 1 次", "每幕可刷新卡牌奖励 2 次" },
            },
            new()
            {
                Id = "mind.keeneye", Load = 1, Implemented = true, Icon = "ui:reward_screen/reward_icon_rare", Glyph = "eye", Name = "慧眼", Branch = Branch.Mind,
                Costs = new[] { 100 },
                Effects = new[] { "Boss 战后的卡牌奖励多 1 个选项" },
            },
            new()
            {
                Id = Review, Load = 3, CoopNote = "联机：自动选", Icon = "ui:reward_screen/reward_icon_card_upgrade", Glyph = "book", Name = "温故", Branch = Branch.Mind, Implemented = true,
                Costs = new[] { 60, 120 },
                Effects = new[] { "开局自选 1 张初始牌升级", "开局自选 2 张初始牌升级" },
            },
            new()
            {
                Id = "mind.tradeoff", Load = 3, CoopNote = "联机：暂不生效", Implemented = true, Icon = "ui:game_over_screen/score_gold", Glyph = "scale", Name = "取舍", Branch = Branch.Mind,
                Costs = new[] { 100 },
                Effects = new[] { "跳过卡牌奖励时获得 15 金币" },
            },
            new()
            {
                Id = Heirloom, Load = 6, CoopNote = "联机：自动选", Icon = "ui:reward_screen/reward_icon_shared_relic", Glyph = "gem", Name = "传家之宝", Branch = Branch.Mind, Capstone = true, Implemented = true,
                Costs = new[] { 600 },
                Effects = new[] { "开局从 3 个随机普通遗物中选 1 个" },
            },
        };

        // ===== 角色专精（每个角色 700；0.4.0 删掉了开局删牌的「精简」） =====
        AddCharacter(list, "Fool",
            ("steadybow", "稳弓", 120, "每场战斗开始时瞄准 +2（初始遗物的 6 层变成 8 层）", "箭矢", true, "bow", "power:AimPower"),
            ("echo", "余音", 160, "每场战斗第一次打出旋律牌时，抽 1 张牌", "旋律", true, "note", "power:EncorePower"),
            ("recovered", "失而复得", 300, "每场战斗第一次拔出箭矢时，获得 1 点能量", "箭矢", true, "arrowback", "power:ArcheryPower"),
            ("harmony", "和声", 300, "每回合第一次打出旋律牌时，获得 2 点格挡", "旋律", true, "notes", "power:EnsemblePower"));

        AddCharacter(list, "Ironclad",
            ("boilingblood", "沸血", 120, "战斗结束时多回复 2 点生命（与初始遗物叠加）", "通用", true, "drop", "relic:BurningBlood"),
            ("firststrike", "先声夺人", 160, "每场战斗第一回合力量 +2，回合结束后消失", "通用", true, "sword", "power:StrengthPower"),
            ("bloodbath", "浴血", 300, "每场战斗第一次因自己的牌失去生命时，获得 2 点力量", "自残", true, "dropsword", "power:RupturePower"),
            ("burnout", "焚尽", 300, "每消耗 1 张牌获得 2 点格挡，每场最多 5 次", "消耗", true, "flame", "power:FeelNoPainPower"));

        AddCharacter(list, "Silent",
            ("thickpoison", "浓毒", 120, "每场战斗第一次让敌人中毒时，额外 +2 层", "中毒", true, "drop", "power:PoisonPower"),
            ("sleeveknife", "袖里刀", 160, "每场战斗开始时，手里多 1 张小刀", "小刀", true, "dagger", "power:InfiniteBladesPower"),
            ("corrode", "蚀骨", 300, "每回合开始时，已中毒的敌人中毒 +1（每场战斗最多 3 次）", "中毒", true, "skull", "power:NoxiousFumesPower"),
            ("flyingknife", "飞刀", 300, "小刀伤害 +1", "小刀", true, "daggers", "power:AccuracyPower"));

        AddCharacter(list, "Defect",
            ("coolant", "冷却液", 120, "战斗开始时额外生成 1 个冰霜充能球", "通用", true, "snowflake", "power:CoolantPower"),
            ("residual", "余电", 160, "每场战斗第一次激发充能球时，抽 1 张牌", "通用", true, "bolt", "power:StormPower"),
            ("expansion", "扩容", 300, "充能球栏位 +1", "多球", true, "orbs", "relic:RunicCapacitor"),
            ("calibration", "精密调校", 300, "每场战斗开始时获得 1 点集中", "集中", true, "gear", "power:FocusPower"));

        AddCharacter(list, "Regent",
            ("starfire", "星火", 120, "每场战斗开始时星辰 +1", "星辰", true, "star", "power:StarNextTurnPower"),
            ("temper", "淬炼", 160, "每场战斗第一次锻造时，多锻造 3 点", "铸剑", true, "hammer", "power:FurnacePower"),
            ("undyingstar", "不熄之星", 300, "回合开始时如果没有星辰，获得 1 点（每场战斗最多 2 次）", "星辰", true, "sun", "power:ChildOfTheStarsPower"),
            ("sovereignty", "王权", 300, "君主之刃伤害 +3", "铸剑", true, "crown", "power:SwordSagePower"));

        AddCharacter(list, "Necrobinder",
            ("sturdybones", "强健骨架", 120, "每场战斗开始时额外召唤 3，Osty 最大生命 +3", "召唤", true, "bone", "power:CalcifyPower"),
            ("soulresonance", "灵魂共鸣", 160, "每场战斗开始时，手里多 1 张灵魂（0 费，抽 2 张牌）", "灵魂", true, "ghost", "power:SoulboundPower"),
            ("together", "生死与共", 300, "Osty 的攻击伤害 +2", "召唤", true, "link", "power:DieForYouPower"),
            ("spreadingdoom", "厄运蔓延", 300, "每回合开始时，有灾厄的敌人灾厄 +1", "灾厄", true, "skull", "power:DoomPower"));

        return list;
    }

    private static void AddCharacter(
        List<TalentDef> list,
        string ch,
        (string id, string name, int cost, string effect, string style, bool implemented, string glyph, string icon) smallA,
        (string id, string name, int cost, string effect, string style, bool implemented, string glyph, string icon) smallB,
        (string id, string name, int cost, string effect, string style, bool implemented, string glyph, string icon) capA,
        (string id, string name, int cost, string effect, string style, bool implemented, string glyph, string icon) capB)
    {
        list.Add(new TalentDef
        {
            Id = Specialty(ch), Load = 1, CoopNote = "联机：自动选", Icon = "ui:game_over_screen/discovery_card", Glyph = "cardstar", Name = "专长", Branch = Branch.Character, CharacterKey = ch, Implemented = true,
            Costs = new[] { 120 }, Effects = new[] { $"开局从 3 张{CharacterName(ch)}普通牌中选 1 张加入牌组" },
            Style = "通用",
        });

        foreach (var s in new[] { smallA, smallB })
        {
            list.Add(new TalentDef
            {
                Id = $"char.{ch}.{s.id}", Load = 3, Name = s.name, Branch = Branch.Character, CharacterKey = ch,
                Implemented = s.implemented, Experimental = !Verified.Contains($"char.{ch}.{s.id}"), Costs = new[] { s.cost }, Effects = new[] { s.effect }, Style = s.style,
                Glyph = s.glyph, Icon = s.icon,
            });
        }

        foreach (var c in new[] { capA, capB })
        {
            list.Add(new TalentDef
            {
                Id = $"char.{ch}.{c.id}", Load = 6, Name = c.name, Branch = Branch.Character, CharacterKey = ch,
                Implemented = c.implemented, Experimental = !Verified.Contains($"char.{ch}.{c.id}"), Capstone = true, ExclusiveGroup = $"char.{ch}.capstone",
                Costs = new[] { c.cost }, Effects = new[] { c.effect }, Style = c.style, Glyph = c.glyph, Icon = c.icon,
            });
        }
    }
}
