using System.Reflection;

namespace SpireLegacy;

/// <summary>
/// 新增的天赋效果：战斗中、商店、篝火、卡牌奖励里的各种加成。
/// 战斗开始/回合开始/回合结束/战斗结束 由 CombatWatcher 通知；
/// 伤害、回血、能力变化、商店价格等通过“钩子”接入：游戏在算这些数值或发生这些事情时顺便问一下我们。
/// 每个效果都单独保护：出错只写日志，不影响游戏和其他效果。传承效果关闭时全部不生效。
/// </summary>
internal static class TalentEffects
{
    // ---------- 本局生效的天赋 ----------

    private static ActiveRunRecord? Rec => RunFlow.Active is { TalentsOn: true } r ? r : null;

    private static int Lv(string id) => Rec?.Level(id) ?? 0;

    private static bool Has(string ch, string id) => Rec is { } r && r.Character == ch && r.Level($"char.{ch}.{id}") > 0;

    private static Player? MyPlayer() => RunFlow.LocalPlayer(RunFlow.LiveState());

    private static Creature? Me() => MyPlayer()?.Creature;

    // ---------- 每场战斗/每回合的状态 ----------

    private static bool _echoUsed;
    private static bool _recoveredUsed;
    private static bool _thickPoisonUsed;
    private static bool _bloodbathUsed;
    private static bool _residualUsed;
    private static bool _temperUsed;
    private static bool _firstStrikeActive;
    private static int _burnoutCount;
    private static bool _harmonyThisTurn;
    private static int _melodiesSeen;

    public static void OnCombatSetUp()
    {
        _echoUsed = false;
        _recoveredUsed = false;
        _thickPoisonUsed = false;
        _bloodbathUsed = false;
        _residualUsed = false;
        _temperUsed = false;
        _firstStrikeActive = false;
        _burnoutCount = 0;
        _harmonyThisTurn = false;
        _melodiesSeen = 0;
        _undyingTarget = null;
    }

    /// <summary>玩家回合开始（firstTurn = 这场战斗的第一个回合，用来做“战斗开始时”的效果）。</summary>
    public static void OnPlayerTurnStart(bool firstTurn)
    {
        _harmonyThisTurn = false;
        _melodiesSeen = 0;
        if (Rec == null) return;
        LgUi.Delay(0.35, () => TaskHelper.RunSafely(ModEntry.SafeAsync("turn start talents", () => TurnStartAsync(firstTurn))));
    }

    private static async Task TurnStartAsync(bool firstTurn)
    {
        if (!Compat.InCombat() || Rec == null) return;
        var player = MyPlayer();
        var me = player?.Creature;
        if (player == null || me == null) return;

        if (firstTurn)
        {
            if (Has("Ironclad", "firststrike"))
            {
                await Cmds.Power(me, "StrengthPower", 2, me);
                _firstStrikeActive = true;
                Note("先声夺人：本回合力量 +2");
            }

            if (Has("Silent", "sleeveknife"))
            {
                await Cmds.AddToHand(player, "Shiv");
                Note("袖里刀：手里多 1 张小刀");
            }

            if (Has("Defect", "expansion")) await Cmds.OrbSlots(player, 1);
            if (Has("Defect", "coolant")) await Cmds.Channel(player, "FrostOrb");
            if (Has("Defect", "calibration")) await Cmds.Power(me, "FocusPower", 1, me);
            if (Has("Regent", "starfire")) await Cmds.GainStars(player, 1);
            if (Has("Necrobinder", "sturdybones"))
            {
                await Cmds.Summon(player, 3);
                await Cmds.OstyMaxHp(player, 3);
            }

            if (Has("Necrobinder", "soulresonance")) await Cmds.AddToHand(player, "Soul");
        }

        // 每个玩家回合开始
        if (Has("Silent", "corrode"))
        {
            foreach (var enemy in Enemies().Where(e => Cmds.HasPower(e, "PoisonPower")))
                await Cmds.Power(enemy, "PoisonPower", 1, me);
        }

        if (Has("Regent", "undyingstar") && Cmds.Stars(player) == 0) await Cmds.GainStars(player, 1);

        if (Has("Necrobinder", "spreadingdoom"))
        {
            foreach (var enemy in Enemies().Where(e => Cmds.HasPower(e, "DoomPower")))
                await Cmds.Power(enemy, "DoomPower", 2, me);
        }
    }

    public static void OnPlayerTurnEnd()
    {
        if (!_firstStrikeActive) return;
        _firstStrikeActive = false;
        var me = Me();
        if (me == null) return;
        TaskHelper.RunSafely(ModEntry.SafeAsync("first strike end", () => Cmds.Power(me, "StrengthPower", -2, me)));
    }

    public static void OnCombatEnded(object? room)
    {
        _firstStrikeActive = false;
        if (Rec == null) return;
        var player = MyPlayer();
        var me = player?.Creature;
        if (player == null || me == null || me.CurrentHp <= 0) return;

        var boiling = Has("Ironclad", "boilingblood");
        var spoils = Lv("wealth.spoils");
        var elite = Compat.RoomKind(room) == "Elite";
        if (!boiling && !(spoils > 0 && elite)) return;

        LgUi.Delay(0.4, () => TaskHelper.RunSafely(ModEntry.SafeAsync("combat end talents", async () =>
        {
            if (boiling) await Cmds.Heal(me, 2);
            if (spoils > 0 && elite)
            {
                await Cmds.Gold(player, 10 * spoils);
                LgUi.Toast($"传承·战利品：击败精英，多得 {10 * spoils} 金币");
            }
        })));
    }

    private static IEnumerable<Creature> Enemies()
    {
        var cs = CombatManager.Instance?.DebugOnlyGetState();
        return Compat.Items(Compat.Prop(cs, "Enemies")).OfType<Creature>().Where(e => Compat.Bool(e, "IsAlive", true));
    }

    private static readonly HashSet<string> Noted = new();

    /// <summary>每种效果第一次触发时写一条日志，方便核对。</summary>
    internal static void Note(string text)
    {
        if (Noted.Add(text)) ModEntry.Log.Info("Talent fired: " + text);
    }

    // ======================================================================
    // 钩子：在游戏的计算/事件方法后面顺便处理我们的天赋
    // ======================================================================

    private static readonly Dictionary<MethodBase, List<Func<MethodBase, object?[], decimal, decimal>>> DecimalHooks = new();
    private static readonly Dictionary<MethodBase, List<Func<MethodBase, object?[], int, int>>> IntHooks = new();
    private static readonly Dictionary<MethodBase, List<Func<MethodBase, object?[], bool, bool>>> BoolHooks = new();
    private static readonly Dictionary<MethodBase, List<Func<MethodBase, object?[], Func<Task>?>>> TaskHooks = new();
    private static readonly HashSet<MethodBase> Patched = new();

    public static void Install(Harmony harmony)
    {
        var hooks = typeof(Hook).GetMethods(Dyn.Statics).Where(m => !m.ContainsGenericParameters).ToList();

        Attach(harmony, hooks, "伤害加成（飞刀/王权/生死与共）", m => m.Name == "ModifyDamage", dec: OnModifyDamage);
        Attach(harmony, hooks, "篝火回血（喘息）", m => m.Name is "ModifyRestSiteHealAmount" or "ModifyHealAmount", dec: OnModifyHeal);
        Attach(harmony, hooks, "能力变化（浓毒）", m => m.Name == "AfterPowerAmountChanged", task: OnPowerChanged);
        Attach(harmony, hooks, "出牌（余音/和声：旋律）", m => m.Name == "AfterCardPlayed", task: OnCardPlayed);
        _arrowHookFound = Attach(harmony, hooks, "拔出箭矢（失而复得）", m => m.Name == "AfterArrowDislodged", task: OnArrowDislodged);
        Attach(harmony, hooks, "受到伤害（浴血）", m => m.Name == "AfterDamageReceived", task: OnDamageReceived);
        // 只认“会不会死”这类判断（不能碰到“要不要播死亡动画”之类的方法）
        var deathName = new System.Text.RegularExpressions.Regex("^Should(Prevent)?(Creature)?(Die|Death)(Late|Early)?$");
        Attach(harmony, hooks, "免死（不屈）", m => m.ReturnType == typeof(bool) && deathName.IsMatch(m.Name), boolean: OnShouldDie,
            postfixFor: m => m.GetParameters().Any(p => p.Name == "preventer" && p.ParameterType == typeof(AbstractModel).MakeByRefType())
                ? nameof(DeathPostfix)
                : null);
        Attach(harmony, hooks, "免死后补血（不屈）", m => m.Name == "AfterPreventingDeath", task: OnPreventedDeath);
        Attach(harmony, hooks, "商店价格（熟客/断舍离）",
            m => m.Name.StartsWith("Modify", StringComparison.Ordinal) &&
                 (m.Name.Contains("Merchant") || m.Name.Contains("Price") || m.Name.Contains("Removal")) &&
                 !NameHasAny(m.Name, "Count", "Odds", "Rarity", "Chance", "Number"),
            dec: OnPrice, integer: (mb, a, r) => (int)OnPrice(mb, a, r));
        Attach(harmony, hooks, "消耗（焚尽）",
            m => m.Name.StartsWith("After", StringComparison.Ordinal) && NameHasAny(m.Name, "Exhausted", "CardExhaust"), task: OnExhausted);
        Attach(harmony, hooks, "激发充能球（余电）",
            m => m.Name.StartsWith("After", StringComparison.Ordinal) && NameHasAny(m.Name, "Evoked", "OrbEvoke"), task: OnEvoked);
        Attach(harmony, hooks, "领取奖励（取舍：跳过后又拿牌就退回金币）", m => m.Name == "AfterRewardTaken", task: RewardEffects.OnRewardTaken);
        PatchForge(harmony);
        RewardEffects.Install(harmony);
    }

    /// <summary>淬炼：游戏没有“修改锻造数值”的钩子，直接在“锻造”这个动作开始前改数值。</summary>
    private static void PatchForge(Harmony harmony)
    {
        var done = new List<string>();
        var forge = Dyn.GameAssembly.GetType("MegaCrit.Sts2.Core.Commands.ForgeCmd") ?? Dyn.GameType("ForgeCmd");
        var prefix = new HarmonyMethod(typeof(TalentEffects).GetMethod(nameof(ForgePrefix), Dyn.Statics));
        foreach (var m in forge?.GetMethods(Dyn.Statics).Where(m => m.Name == "Forge" &&
                     m.GetParameters().Any(p => p.Name == "amount" && p.ParameterType == typeof(decimal))) ?? Enumerable.Empty<MethodInfo>())
        {
            try
            {
                harmony.Patch(m, prefix: prefix);
                done.Add("ForgeCmd." + Dyn.Describe(m));
            }
            catch (Exception e)
            {
                ModEntry.Log.Warn($"Patching ForgeCmd.Forge failed: {e.GetBaseException().Message}");
            }
        }

        ModEntry.Log.Info(done.Count > 0
            ? $"Talent hook 锻造（淬炼）: {string.Join("; ", done)}"
            : "Talent hook 锻造（淬炼）: NOT FOUND in this game version");
    }

    private static bool Attach(
        Harmony harmony,
        List<MethodInfo> hooks,
        string what,
        Func<MethodInfo, bool> match,
        Func<MethodBase, object?[], decimal, decimal>? dec = null,
        Func<MethodBase, object?[], int, int>? integer = null,
        Func<MethodBase, object?[], bool, bool>? boolean = null,
        Func<MethodBase, object?[], Func<Task>?>? task = null,
        Func<MethodInfo, string?>? postfixFor = null)
    {
        var attached = new List<string>();
        foreach (var m in hooks.Where(match))
        {
            string? postfix = null;
            if (m.ReturnType == typeof(decimal) && dec != null)
            {
                Add(DecimalHooks, m, dec);
                postfix = nameof(DecimalPostfix);
            }
            else if (m.ReturnType == typeof(int) && integer != null)
            {
                Add(IntHooks, m, integer);
                postfix = nameof(IntPostfix);
            }
            else if (m.ReturnType == typeof(bool) && boolean != null)
            {
                Add(BoolHooks, m, boolean);
                postfix = nameof(BoolPostfix);
            }
            else if (m.ReturnType == typeof(Task) && task != null)
            {
                Add(TaskHooks, m, task);
                postfix = nameof(TaskPostfix);
            }

            if (postfix == null) continue;
            postfix = postfixFor?.Invoke(m) ?? postfix;
            try
            {
                // 先在游戏方法开始时记下参数（Capture），再在结束后处理。
                // 不能在“结束后”直接读参数列表：Harmony 会把列表写回游戏的参数，
                // 把游戏刚算出来的输出参数（比如“哪些东西改了伤害”）冲掉，战斗会卡住。
                if (Patched.Add(m))
                    harmony.Patch(m,
                        prefix: new HarmonyMethod(typeof(TalentEffects).GetMethod(nameof(Capture), Dyn.Statics)),
                        postfix: new HarmonyMethod(typeof(TalentEffects).GetMethod(postfix, Dyn.Statics)));
                attached.Add(Dyn.Describe(m));
            }
            catch (Exception e)
            {
                ModEntry.Log.Warn($"Attaching {what} to {m.Name} failed: {e.GetBaseException().Message}");
            }
        }

        ModEntry.Log.Info(attached.Count > 0
            ? $"Talent hook {what}: {string.Join("; ", attached)}"
            : $"Talent hook {what}: NOT FOUND in this game version");
        return attached.Count > 0;
    }

    private static bool NameHasAny(string name, params string[] parts) => parts.Any(p => name.Contains(p, StringComparison.Ordinal));

    private static void Add<T>(Dictionary<MethodBase, List<T>> map, MethodBase m, T handler)
    {
        if (!map.TryGetValue(m, out var list)) map[m] = list = new List<T>();
        list.Add(handler);
    }

    // ---- Harmony 用的“前处理”（记参数）和四种“后处理” ----

    /// <summary>游戏方法开始时记下参数，交给后处理用。只读不改，不会影响游戏。</summary>
    private static void Capture(object[] __args, out object? __state) => __state = __args;

    private static object?[] Args(object? state) => state as object?[] ?? Array.Empty<object?>();

    private static void DecimalPostfix(MethodBase __originalMethod, object? __state, ref decimal __result)
    {
        if (!DecimalHooks.TryGetValue(__originalMethod, out var list)) return;
        var args = Args(__state);
        foreach (var h in list)
        {
            try
            {
                __result = h(__originalMethod, args, __result);
            }
            catch (Exception e)
            {
                LogOnce(__originalMethod, e);
            }
        }
    }

    private static void IntPostfix(MethodBase __originalMethod, object? __state, ref int __result)
    {
        if (!IntHooks.TryGetValue(__originalMethod, out var list)) return;
        var args = Args(__state);
        foreach (var h in list)
        {
            try
            {
                __result = h(__originalMethod, args, __result);
            }
            catch (Exception e)
            {
                LogOnce(__originalMethod, e);
            }
        }
    }

    private static void BoolPostfix(MethodBase __originalMethod, object? __state, ref bool __result)
    {
        if (!BoolHooks.TryGetValue(__originalMethod, out var list)) return;
        var args = Args(__state);
        foreach (var h in list)
        {
            try
            {
                __result = h(__originalMethod, args, __result);
            }
            catch (Exception e)
            {
                LogOnce(__originalMethod, e);
            }
        }
    }

    /// <summary>
    /// “会不会死”的判断：和 BoolPostfix 一样，另外在我们免死时告诉游戏“是谁救的”。
    /// 游戏拿到“没死”后会通知救人的那个东西；留空的话，游戏可能在这里出错。
    /// 用玩家自己的角色当作救人者：它不会因此触发任何额外效果。
    /// </summary>
    private static void DeathPostfix(MethodBase __originalMethod, object? __state, ref bool __result, ref AbstractModel? preventer)
    {
        var before = __result;
        BoolPostfix(__originalMethod, __state, ref __result);
        if (__result == before || preventer != null) return;
        try
        {
            preventer = MyPlayer()?.Character;
        }
        catch (Exception e)
        {
            LogOnce(__originalMethod, e);
        }
    }

    private static void TaskPostfix(MethodBase __originalMethod, object? __state, ref Task __result)
    {
        if (!TaskHooks.TryGetValue(__originalMethod, out var list)) return;
        var args = Args(__state);
        List<Func<Task>>? work = null;
        foreach (var h in list)
        {
            try
            {
                var w = h(__originalMethod, args);
                if (w != null) (work ??= new List<Func<Task>>()).Add(w);
            }
            catch (Exception e)
            {
                LogOnce(__originalMethod, e);
            }
        }

        if (work != null) __result = After(__result, work);
    }

    /// <summary>等游戏自己的处理做完，再做我们的天赋效果（和游戏的遗物一样排在同一条流程里）。</summary>
    private static async Task After(Task original, List<Func<Task>> work)
    {
        await original;
        foreach (var w in work)
        {
            try
            {
                await w();
            }
            catch (Exception e)
            {
                ModEntry.Log.Error($"Talent effect failed: {e}");
            }
        }
    }

    private static readonly HashSet<string> LoggedErrors = new();

    private static void LogOnce(MethodBase m, Exception e)
    {
        if (LoggedErrors.Add(m.Name)) ModEntry.Log.Error($"Talent hook on {m.Name} failed: {e}");
    }

    // ======================================================================
    // 各个效果
    // ======================================================================

    /// <summary>飞刀（小刀 +1）、王权（君主之刃 +5）、生死与共（Osty +2）。</summary>
    private static decimal OnModifyDamage(MethodBase m, object?[] args, decimal result)
    {
        if (Rec == null) return result;
        // 游戏会分“加法”和“乘法”两步算伤害；只在加法这一步加，这样后面的易伤等倍率也会算上
        var hookType = Dyn.Arg(m, args, "modifyDamageHookType")?.ToString();
        if (hookType != null && !(hookType.Contains("Additive") || hookType.Contains("All"))) return result;

        var player = MyPlayer();
        if (player == null) return result;
        var bonus = 0m;
        if (Dyn.Arg(m, args, "cardSource") is CardModel card && ReferenceEquals(Compat.Prop(card, "Owner"), player))
        {
            var n = card.GetType().Name;
            if (n == "Shiv" && Has("Silent", "flyingknife")) bonus += 1;
            if (n == "SovereignBlade" && Has("Regent", "sovereignty")) bonus += 5;
        }

        if (Has("Necrobinder", "together") && Dyn.Arg(m, args, "dealer") is Creature dealer &&
            ReferenceEquals(dealer, Compat.Prop(player, "Osty")))
            bonus += 2;

        return result + bonus;
    }

    /// <summary>喘息：在篝火休息时多回复 5%/10% 最大生命。</summary>
    private static decimal OnModifyHeal(MethodBase m, object?[] args, decimal result)
    {
        var lv = Lv("body.breather");
        if (lv <= 0 || result <= 0 || Compat.InCombat()) return result;
        var me = Me();
        if (me == null || !ReferenceEquals(Dyn.ArgOf<Creature>(args), me)) return result;
        decimal max = me.MaxHp;
        // 游戏专门算“篝火休息回多少血”的钩子可以直接用；通用的回血钩子只认篝火里的大额回血
        if (m.Name != "ModifyRestSiteHealAmount" && (RunFlow.RoomKindNow() != "RestSite" || result < max * 0.2m)) return result;
        var extra = Math.Round(max * 0.05m * lv, MidpointRounding.AwayFromZero);
        Note($"喘息：休息多回复 {extra}");
        return result + extra;
    }

    /// <summary>不屈：每局一次，受到致命伤害时保留 1 点生命并回复 10% 最大生命。</summary>
    private static bool OnShouldDie(MethodBase m, object?[] args, bool result)
    {
        var rec = Rec;
        if (rec == null || rec.UndyingUsed || Lv("body.undying") <= 0) return result;
        var me = Me();
        if (me == null || !ReferenceEquals(Dyn.ArgOf<Creature>(args), me)) return result;

        var preventStyle = m.Name.Contains("Prevent");
        var willDie = preventStyle ? !result : result;
        if (!willDie) return result;

        rec.UndyingUsed = true;
        LegacyStore.Save();
        var hp = Math.Max(1, 1 + (int)Math.Round(me.MaxHp * 0.1m, MidpointRounding.AwayFromZero));
        // 游戏在同一瞬间就会判断输赢，血量必须马上补回来，不能等。
        // 两层保险：①现在立刻设血量；②游戏处理“免死”时（和蜥蜴尾巴同一时机，游戏会等它做完）再补一次。
        _undyingTarget = me;
        _undyingHp = hp;
        RestoreNow(me, hp);
        LgUi.Toast("传承·不屈：挺住了！保留生命并回复 10% 最大生命（本局已用）");
        ModEntry.Log.Info($"Undying triggered via {m.Name}; HP now {me.CurrentHp}");
        return preventStyle;
    }

    private static Creature? _undyingTarget;
    private static int _undyingHp;

    /// <summary>立刻把血量设回来。游戏的“设定血量”命令没有马上生效的话，直接改血量数值。</summary>
    private static void RestoreNow(Creature me, int hp)
    {
        try
        {
            TaskHelper.RunSafely(CreatureCmd.SetCurrentHp(me, hp));
        }
        catch (Exception e)
        {
            ModEntry.Log.Error($"Undying: setting HP failed: {e}");
        }

        if (me.CurrentHp > 0) return;
        try
        {
            var t = me.GetType();
            var prop = AccessTools.Property(t, "CurrentHp");
            if (prop?.SetMethod != null)
            {
                prop.SetValue(me, Convert.ChangeType(hp, prop.PropertyType));
                return;
            }

            foreach (var name in new[] { "<CurrentHp>k__BackingField", "_currentHp", "currentHp" })
            {
                var f = AccessTools.Field(t, name);
                if (f == null) continue;
                f.SetValue(me, Convert.ChangeType(hp, f.FieldType));
                return;
            }

            ModEntry.Log.Warn("Undying: could not find where the game keeps HP");
        }
        catch (Exception e)
        {
            ModEntry.Log.Error($"Undying: setting HP directly failed: {e}");
        }
    }

    /// <summary>
    /// 不屈：游戏确认“这次不死”之后会先通知救人的东西（蜥蜴尾巴就是在这时回血的），等它做完才判断输赢。
    /// 我们在这一步把血量补到位，并刷新血条。
    /// </summary>
    private static Func<Task>? OnPreventedDeath(MethodBase m, object?[] args)
    {
        var target = _undyingTarget;
        if (target == null || !ReferenceEquals(Dyn.Arg(m, args, "creature"), target)) return null;
        _undyingTarget = null;
        var hp = _undyingHp;
        return async () =>
        {
            var before = target.CurrentHp;
            await CreatureCmd.SetCurrentHp(target, Math.Max(hp, before));
            ModEntry.Log.Info($"Undying: death prevented, HP {before} -> {target.CurrentHp}");
        };
    }

    /// <summary>熟客（商品 -5%/-10%）、断舍离（删牌 -25%）。</summary>
    private static decimal OnPrice(MethodBase m, object?[] args, decimal result)
    {
        if (Rec == null || result <= 0) return result;
        var entry = args.FirstOrDefault(a => a != null && a.GetType().Name.Contains("Merchant"));
        var isRemoval = m.Name.Contains("Removal") || (entry?.GetType().Name.Contains("Removal") ?? false);
        if (isRemoval)
        {
            if (Lv("wealth.declutter") <= 0) return result;
            Note("断舍离：删牌 -25%");
            return Math.Round(result * 0.75m, MidpointRounding.AwayFromZero);
        }

        var lv = Lv("wealth.regular");
        if (lv <= 0) return result;
        Note($"熟客：商品 -{5 * lv}%");
        return Math.Round(result * (1 - 0.05m * lv), MidpointRounding.AwayFromZero);
    }

    /// <summary>焚尽：每消耗 1 张牌获得 2 点格挡，每场最多 5 次。</summary>
    private static Func<Task>? OnExhausted(MethodBase m, object?[] args)
    {
        if (!Has("Ironclad", "burnout") || _burnoutCount >= 5) return null;
        var player = MyPlayer();
        var me = player?.Creature;
        var card = Dyn.ArgOf<CardModel>(args);
        if (me == null || (card != null && !ReferenceEquals(Compat.Prop(card, "Owner"), player))) return null;
        _burnoutCount++;
        Note("焚尽：消耗得格挡");
        return () => Cmds.Block(me, 2);
    }

    /// <summary>余电：每场战斗第一次激发充能球时抽 1 张牌。</summary>
    private static Func<Task>? OnEvoked(MethodBase m, object?[] args)
    {
        if (!Has("Defect", "residual") || _residualUsed) return null;
        var player = MyPlayer();
        if (player == null) return null;
        _residualUsed = true;
        Note("余电：第一次激发抽 1 张");
        return () => Cmds.Draw(player, 1);
    }

    /// <summary>淬炼：每场战斗第一次锻造时多锻造 3 点（在游戏的“锻造”动作开始前改数值）。</summary>
    private static void ForgePrefix(ref decimal amount)
    {
        try
        {
            if (!Has("Regent", "temper") || _temperUsed || amount <= 0 || !Compat.InCombat()) return;
            _temperUsed = true;
            amount += 3;
            Note("淬炼：第一次锻造 +3");
        }
        catch (Exception e)
        {
            ModEntry.Log.Error($"Temper failed: {e}");
        }
    }

    // ---- 能力变化：静默的中毒；愚者的箭矢（备用办法） ----

    private static Func<Task>? OnPowerChanged(MethodBase m, object?[] args)
    {
        if (Rec == null || Cmds.OwnApply > 0) return null;
        var power = Dyn.ArgOf<PowerModel>(args);
        if (power == null) return null;
        var amount = Dyn.Arg(m, args, "amount") is decimal d ? d : 0m;
        var applier = Dyn.Arg(m, args, "applier") as Creature;
        var owner = Compat.Prop(power, "Owner") as Creature;
        var player = MyPlayer();
        var me = player?.Creature;
        if (player == null || me == null) return null;
        var name = power.GetType().Name;
        Func<Task>? work = null;

        // 箭矢被拔出：敌人身上的“穿刺”减少（只在游戏没有“拔出箭矢”事件时用这个办法）
        if (!_arrowHookFound && name == "ImpaledPower" && amount < 0 && !ReferenceEquals(owner, me) && Has("Fool", "recovered") && !_recoveredUsed)
        {
            _recoveredUsed = true;
            Note("失而复得：第一次拔出箭矢 +1 能量");
            work = Combine(work, () => Cmds.Energy(player, 1));
        }

        if (name == "PoisonPower" && amount > 0 && ReferenceEquals(applier, me) && owner != null && !ReferenceEquals(owner, me) &&
            Has("Silent", "thickpoison") && !_thickPoisonUsed)
        {
            _thickPoisonUsed = true;
            Note("浓毒：第一次中毒额外 +2");
            var target = owner;
            work = Combine(work, () => Cmds.Power(target, "PoisonPower", 2, me));
        }

        return work;
    }

    /// <summary>旋律（余音：每场第一次；和声：每回合第一次）。</summary>
    private static Func<Task>? MelodyWork(Player player, Creature me)
    {
        Func<Task>? work = null;
        if (Has("Fool", "echo") && !_echoUsed)
        {
            _echoUsed = true;
            Note("余音：第一次旋律抽 1 张");
            work = Combine(work, () => Cmds.Draw(player, 1));
        }

        if (Has("Fool", "harmony") && !_harmonyThisTurn)
        {
            _harmonyThisTurn = true;
            Note("和声：本回合第一次旋律得 3 格挡");
            work = Combine(work, () => Cmds.Block(me, 3));
        }

        return work;
    }

    private static Type? _melodyCmd;
    private static bool _melodyBroken;
    private static readonly HashSet<int> MelodyCountsLogged = new();

    /// <summary>
    /// 愚者每打出一张牌：问游戏“这回合奏了几段旋律”（游戏自己的 MelodyCmd.MelodiesThisTurn），
    /// 比上次多了就算获得了旋律。放在出牌处理完之后再问，保证游戏已经记上这张牌。
    /// </summary>
    private static Func<Task>? OnCardPlayed(MethodBase m, object?[] args)
    {
        if (_melodyBroken || Rec?.Character != "Fool" || !(Has("Fool", "echo") || Has("Fool", "harmony"))) return null;
        if (_echoUsed && _harmonyThisTurn) return null;
        var player = MyPlayer();
        var me = player?.Creature;
        if (player == null || me == null) return null;
        return async () =>
        {
            _melodyCmd ??= Dyn.GameAssembly.GetType("MegaCrit.Sts2.Core.Commands.MelodyCmd") ?? Dyn.GameType("MelodyCmd");
            var r = Dyn.Call(_melodyCmd, "MelodiesThisTurn", new object?[] { player });
            if (r is not int n)
            {
                _melodyBroken = true;
                ModEntry.Log.Warn("Melody count is not available in this game version; echo/harmony cannot trigger");
                return;
            }

            if (n <= _melodiesSeen) return;
            if (MelodyCountsLogged.Add(n)) ModEntry.Log.Info($"Fool melodies this turn: {n}");
            _melodiesSeen = n;
            var work = MelodyWork(player, me);
            if (work != null) await work();
        };
    }

    private static bool _arrowHookFound;

    /// <summary>失而复得：每场战斗第一次拔出箭矢时，获得 1 点能量（游戏的“拔出箭矢”事件）。</summary>
    private static Func<Task>? OnArrowDislodged(MethodBase m, object?[] args)
    {
        if (!Has("Fool", "recovered") || _recoveredUsed) return null;
        var player = MyPlayer();
        if (player == null) return null;
        _recoveredUsed = true;
        Note("失而复得：第一次拔出箭矢 +1 能量");
        return () => Cmds.Energy(player, 1);
    }

    /// <summary>浴血：每场战斗第一次因自己的牌失去生命时，获得 2 点力量。</summary>
    private static Func<Task>? OnDamageReceived(MethodBase m, object?[] args)
    {
        if (!Has("Ironclad", "bloodbath") || _bloodbathUsed) return null;
        var me = Me();
        var target = Dyn.Arg(m, args, "target") as Creature;
        var dealer = Dyn.Arg(m, args, "dealer") as Creature;
        if (me == null || !ReferenceEquals(target, me) || !ReferenceEquals(dealer, me)) return null;
        var result = Dyn.Arg(m, args, "result");
        var lost = 1;
        foreach (var prop in new[] { "UnblockedDamage", "HpLost", "HpLoss", "DamageTaken", "TotalDamage" })
        {
            var v = Compat.Prop(result, prop);
            if (v == null) continue;
            lost = Convert.ToInt32(v);
            break;
        }

        if (lost <= 0) return null;
        _bloodbathUsed = true;
        Note("浴血：第一次自残得 2 力量");
        return () => Cmds.Power(me, "StrengthPower", 2, me);
    }

    private static Func<Task> Combine(Func<Task>? a, Func<Task> b) =>
        a == null ? b : async () =>
        {
            await a();
            await b();
        };
}
