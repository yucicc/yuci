namespace SpireLegacy;

/// <summary>
/// 天赋效果要用到的游戏操作：加格挡、回血、抓牌、能量、金币、能力、加牌到手里、
/// 充能球、星辰、召唤。确定的用游戏现成的写法；不确定名字的按名字去找，找不到写日志。
/// </summary>
internal static class Cmds
{
    private static readonly HashSet<string> Warned = new();

    private static void WarnOnce(string key, string message)
    {
        if (Warned.Add(key)) ModEntry.Log.Warn(message);
    }

    public static async Task Block(Creature c, int amount)
    {
        if (!await Dyn.CallAsync(typeof(CreatureCmd), "GainBlock", new object?[] { c, (decimal)amount }))
            WarnOnce("block", "GainBlock not found; block talents do nothing");
    }

    public static async Task Heal(Creature c, int amount)
    {
        if (!await Dyn.CallAsync(typeof(CreatureCmd), "Heal", new object?[] { c, (decimal)amount }))
            WarnOnce("heal", "Heal not found; heal talents do nothing");
    }

    public static async Task Draw(Player p, int count)
    {
        if (!await Dyn.CallAsync(typeof(CardPileCmd), "Draw", new object?[] { new BlockingPlayerChoiceContext(), (decimal)count, p }))
            WarnOnce("draw", "Draw not found; draw talents do nothing");
    }

    public static async Task Energy(Player p, int amount)
    {
        if (!await Dyn.CallAsync(typeof(PlayerCmd), "GainEnergy", new object?[] { (decimal)amount, p }))
            WarnOnce("energy", "GainEnergy not found; energy talents do nothing");
    }

    public static async Task Gold(Player p, int amount)
    {
        if (!await Dyn.CallAsync(typeof(PlayerCmd), "GainGold", new object?[] { (decimal)amount, p }))
            WarnOnce("gold", "GainGold not found; gold talents do nothing");
    }

    /// <summary>最大生命 +amount（联机开局用：用“增加”而不是“设成某个数”，和别的效果先后顺序无关）。</summary>
    public static async Task MaxHp(Player p, int amount)
    {
        var c = p.Creature;
        if (await Dyn.CallAsync(typeof(CreatureCmd), "GainMaxHp", new object?[] { c, (decimal)amount })) return;
        WarnOnce("maxhp", "GainMaxHp not found; using SetMaxHp");
        var max = c.MaxHp;
        var current = c.CurrentHp;
        await CreatureCmd.SetMaxHp(c, max + amount);
        await CreatureCmd.SetCurrentHp(c, current + amount);
    }

    /// <summary>药水栏 +amount。</summary>
    public static async Task PotionSlots(Player p, int amount)
    {
        if (await Dyn.CallAsync(typeof(PlayerCmd), "GainMaxPotionCount", new object?[] { amount, p })) return;
        p.AddToMaxPotionCount(amount);
    }

    // ---------- 能力 ----------

    private static readonly Dictionary<string, PowerModel?> PowerCache = new();

    public static PowerModel? FindPower(string typeName)
    {
        if (PowerCache.TryGetValue(typeName, out var p)) return p;
        p = ModelDb.AllPowers.FirstOrDefault(x => x.GetType().Name == typeName);
        PowerCache[typeName] = p;
        if (p == null) WarnOnce("power:" + typeName, $"Power {typeName} not found");
        return p;
    }

    /// <summary>正在由我们自己施加能力时 &gt; 0（避免自己的施加再触发自己的天赋）。</summary>
    public static int OwnApply;

    public static async Task Power(Creature target, string powerType, int amount, Creature? source)
    {
        var power = FindPower(powerType);
        if (power == null || amount == 0) return;
        OwnApply++;
        try
        {
            await PowerCmd.Apply(new BlockingPlayerChoiceContext(), power.ToMutable(0), target, amount, source ?? target, cardSource: null);
        }
        finally
        {
            OwnApply--;
        }
    }

    public static bool HasPower(Creature c, string powerType) =>
        Compat.Items(Compat.Prop(c, "Powers")).Any(p => p.GetType().Name == powerType);

    // ---------- 牌 ----------

    private static readonly Dictionary<string, CardModel?> CardCache = new();

    public static CardModel? FindCard(string typeName)
    {
        if (CardCache.TryGetValue(typeName, out var c)) return c;
        c = ModelDb.AllCards.FirstOrDefault(x => x.GetType().Name == typeName);
        CardCache[typeName] = c;
        if (c == null) WarnOnce("card:" + typeName, $"Card {typeName} not found");
        return c;
    }

    /// <summary>战斗中往手里加一张牌（比如小刀、灵魂）。</summary>
    public static async Task AddToHand(Player p, string cardType)
    {
        var canonical = FindCard(cardType);
        var cs = p.Creature.CombatState;
        if (canonical == null || cs == null) return;
        var card = cs.CreateCard(canonical.CanonicalInstance, p);
        await CardPileCmd.AddGeneratedCardToCombat(card, PileType.Hand, p);
    }

    // ---------- 充能球 ----------

    public static async Task OrbSlots(Player p, int amount)
    {
        if (!await Dyn.CallAsync(Dyn.GameType("OrbCmd"), "AddSlots", new object?[] { p, amount }))
            WarnOnce("orbslots", "OrbCmd.AddSlots not found; 扩容 does nothing");
    }

    public static async Task Channel(Player p, string orbType)
    {
        var orb = Compat.ModelDbCollection("AllOrbs").FirstOrDefault(o => o.GetType().Name == orbType)
                  ?? Compat.ModelDbCollection("Orbs").FirstOrDefault(o => o.GetType().Name == orbType);
        if (orb == null)
        {
            WarnOnce("orb:" + orbType, $"Orb {orbType} not found; 冷却液 does nothing");
            return;
        }

        var mutable = Dyn.Call(orb.GetType(), "ToMutable") ?? Invoke(orb, "ToMutable") ?? orb;
        var ctx = new BlockingPlayerChoiceContext();
        var orbCmd = Dyn.GameType("OrbCmd");
        if (!await Dyn.CallAsync(orbCmd, "Channel",
                new object?[] { ctx, mutable, p }, new object?[] { mutable, p }, new object?[] { p, mutable }, new object?[] { ctx, p, mutable }))
            WarnOnce("channel", "OrbCmd.Channel not found; 冷却液 does nothing");
    }

    // ---------- 星辰（储君） ----------

    public static int Stars(Player p) => Compat.Int(Compat.Prop(p, "PlayerCombatState"), "Stars", -1);

    public static async Task GainStars(Player p, int amount)
    {
        var sets = new[]
        {
            new object?[] { (decimal)amount, p }, new object?[] { p, (decimal)amount },
            new object?[] { new BlockingPlayerChoiceContext(), (decimal)amount, p },
        };
        foreach (var name in new[] { "GainStars", "AddStars", "GainStar" })
        {
            if (await Dyn.CallAsync(typeof(PlayerCmd), name, sets)) return;
            if (await Dyn.CallAsync(Dyn.GameType("StarCmd") ?? Dyn.GameType("StarsCmd"), name, sets)) return;
        }

        // 找不到命令：直接改数值（界面可能要等下次刷新才显示）
        var pcs = Compat.Prop(p, "PlayerCombatState");
        var prop = pcs == null ? null : AccessTools.Property(pcs.GetType(), "Stars");
        if (prop?.CanWrite == true)
        {
            prop.SetValue(pcs, Convert.ChangeType(Stars(p) + amount, prop.PropertyType));
            return;
        }

        WarnOnce("stars", "No way to gain stars found; 星火/不熄之星 do nothing");
    }

    // ---------- 召唤（亡灵契约师） ----------

    public static async Task Summon(Player p, int amount)
    {
        var sets = new[]
        {
            new object?[] { new BlockingPlayerChoiceContext(), (decimal)amount, p }, new object?[] { (decimal)amount, p },
            new object?[] { p, (decimal)amount }, new object?[] { new BlockingPlayerChoiceContext(), p, (decimal)amount },
        };
        foreach (var typeName in new[] { "OstyCmd", "SummonCmd", "PlayerCmd", "CreatureCmd" })
        {
            var t = typeName == "PlayerCmd" ? typeof(PlayerCmd) : typeName == "CreatureCmd" ? typeof(CreatureCmd) : Dyn.GameType(typeName);
            if (await Dyn.CallAsync(t, "Summon", sets)) return;
        }

        WarnOnce("summon", "No Summon command found; 强健骨架 only raises Osty's max HP");
    }

    public static async Task OstyMaxHp(Player p, int amount)
    {
        if (Compat.Prop(p, "Osty") is not Creature osty) return;
        var max = osty.MaxHp;
        var cur = osty.CurrentHp;
        await CreatureCmd.SetMaxHp(osty, max + amount);
        await CreatureCmd.SetCurrentHp(osty, cur + amount);
    }

    private static object? Invoke(object target, string method)
    {
        try
        {
            return target.GetType().GetMethod(method, Type.EmptyTypes)?.Invoke(target, null);
        }
        catch
        {
            return null;
        }
    }
}
