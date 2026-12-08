using System.Collections;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace SpireLegacy;

/// <summary>
/// 卡牌奖励相关的天赋，尽量借用游戏自带的功能：
/// · 再想想：游戏的卡牌奖励本来就有“可以重新随机”的开关（平时关着）。本幕还有次数时我们替玩家打开它，
///   奖励界面上就会出现游戏自己的刷新按钮；万一这个版本的游戏不显示按钮，就在奖励界面上补一个我们自己的按钮。
/// · 慧眼：Boss 战后生成卡牌奖励时多要 1 张。
/// · 取舍：跳过卡牌奖励时给 15 金币；之后又回去拿了牌，就把这 15 金币退回。
/// 每一处都单独保护：找不到对应的游戏功能只写日志，不影响游戏。
/// </summary>
internal static class RewardEffects
{
    private const BindingFlags Declared =
        BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;

    private static readonly object Mark = new();

    /// <summary>我们替玩家打开了“重新随机”的卡牌奖励。</summary>
    private static readonly ConditionalWeakTable<object, object> OpenedByUs = new();

    /// <summary>游戏不显示刷新按钮、需要我们自己补按钮的卡牌奖励。</summary>
    private static readonly ConditionalWeakTable<object, object> NeedsOwnButton = new();

    /// <summary>已经因为“跳过”给过金币的卡牌奖励。</summary>
    private static readonly ConditionalWeakTable<object, object> SkipPaid = new();

    private static readonly HashSet<string> LoggedLists = new();

    private static Type? _altType;

    /// <summary>游戏会不会因为开关自己显示刷新按钮（第一次用到时检测一次）。</summary>
    private static bool? _gameShowsButton;

    /// <summary>游戏规定每份奖励只能刷新一次（发现后就不再给同一份奖励开第二次）。</summary>
    private static bool _oncePerReward;

    private static bool _probing;
    private static WeakReference? _lastReward;
    private static Button? _ownButton;

    private static ActiveRunRecord? Rec => RunFlow.Active is { TalentsOn: true } r ? r : null;

    private static Player? MyPlayer() => RunFlow.LocalPlayer(RunFlow.LiveState());

    // ======================================================================
    // 挂钩
    // ======================================================================

    public static void Install(Harmony harmony)
    {
        var reward = Find("MegaCrit.Sts2.Core.Rewards.CardReward", "CardReward");
        _altType = Find("MegaCrit.Sts2.Core.Entities.CardRewardAlternatives.CardRewardAlternative", "CardRewardAlternative");
        var screen = Find("MegaCrit.Sts2.Core.Nodes.Screens.CardSelection.NCardRewardSelectionScreen", "NCardRewardSelectionScreen");

        // 再想想：生成奖励界面的按钮前打开开关；刷新时记次数；游戏不显示按钮时自己补
        Report("刷新卡牌奖励（再想想）",
            Patch(harmony, _altType, "Generate", nameof(BeforeAlternatives), nameof(AfterAlternatives)),
            Patch(harmony, reward, "OnSelect", nameof(BeforeOpen)),
            Patch(harmony, reward, "Reroll", nameof(BeforeReroll), nameof(AfterReroll)),
            Patch(harmony, screen, "RefreshOptions", postfix: nameof(AfterScreenShown)),
            Patch(harmony, screen, "_Ready", postfix: nameof(AfterScreenShown)));

        Report("卡牌奖励选项数（慧眼）", PatchCountCtors(harmony, reward));
        Report("跳过卡牌奖励（取舍）", Patch(harmony, reward, "OnSkipped", postfix: nameof(AfterSkipped)));
    }

    private static Type? Find(string fullName, string simpleName) =>
        Dyn.GameAssembly.GetType(fullName) ?? Dyn.GameType(simpleName);

    private static string? Patch(Harmony harmony, Type? type, string name, string? prefix = null, string? postfix = null)
    {
        if (type == null) return null;
        var done = new List<string>();
        foreach (var m in type.GetMethods(Declared).Where(m => m.Name == name && !m.IsAbstract && !m.ContainsGenericParameters))
        {
            try
            {
                harmony.Patch(m,
                    prefix: prefix == null ? null : new HarmonyMethod(typeof(RewardEffects).GetMethod(prefix, Dyn.Statics)),
                    postfix: postfix == null ? null : new HarmonyMethod(typeof(RewardEffects).GetMethod(postfix, Dyn.Statics)));
                done.Add($"{type.Name}.{Dyn.Describe(m)}");
            }
            catch (Exception e)
            {
                ModEntry.Log.Warn($"Patching {type.Name}.{name} failed: {e.GetBaseException().Message}");
            }
        }

        return done.Count > 0 ? string.Join("; ", done) : null;
    }

    /// <summary>慧眼：在“卡牌奖励（规则, 张数, 玩家…）”生成时把张数 +1。</summary>
    private static string? PatchCountCtors(Harmony harmony, Type? type)
    {
        if (type == null) return null;
        var done = new List<string>();
        var prefix = new HarmonyMethod(typeof(RewardEffects).GetMethod(nameof(KeenEyePrefix), Dyn.Statics));
        foreach (var c in type.GetConstructors(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance))
        {
            if (!c.GetParameters().Any(p => p.Name == "cardCount" && p.ParameterType == typeof(int)) ||
                !c.GetParameters().Any(p => p.Name == "player" && p.ParameterType == typeof(Player))) continue;
            try
            {
                harmony.Patch(c, prefix: prefix);
                done.Add($"{type.Name}.ctor({string.Join(", ", c.GetParameters().Select(p => $"{p.ParameterType.Name} {p.Name}"))})");
            }
            catch (Exception e)
            {
                ModEntry.Log.Warn($"Patching {type.Name} constructor failed: {e.GetBaseException().Message}");
            }
        }

        return done.Count > 0 ? string.Join("; ", done) : null;
    }

    private static void Report(string what, params string?[] parts)
    {
        var ok = parts.Where(p => p != null).ToList();
        ModEntry.Log.Info(ok.Count > 0
            ? $"Talent hook {what}: {string.Join("; ", ok)}"
            : $"Talent hook {what}: NOT FOUND in this game version");
    }

    // ======================================================================
    // 再想想：每幕可以刷新卡牌奖励 1/2 次
    // ======================================================================

    private static int CurrentAct() => RunFlow.LiveState()?.CurrentActIndex ?? -1;

    /// <summary>本幕还能刷新几次（联机时暂不生效）。</summary>
    internal static int RethinkLeft()
    {
        var rec = Rec;
        var lv = rec?.Level("mind.rethink") ?? 0;
        if (rec == null || rec.Multiplayer || lv <= 0) return 0;
        var f = rec.FlagsFor("local");
        var used = f.RethinkAct == CurrentAct() ? f.RethinkUsed : 0;
        return Math.Max(0, lv - used);
    }

    private static bool IsMine(object reward)
    {
        var owner = Compat.Prop(reward, "Player") ?? Compat.Prop(reward, "Owner");
        return owner == null || ReferenceEquals(owner, MyPlayer());
    }

    /// <summary>根据剩余次数打开/关上这份奖励的“重新随机”开关。只动我们自己打开的，不碰遗物等给的。</summary>
    private static void Sync(object reward)
    {
        if (_probing) return;
        var rec = Rec;
        if (rec == null || rec.Multiplayer || rec.Level("mind.rethink") <= 0 || !IsMine(reward)) return;

        var can = Compat.Bool(reward, "CanReroll");
        var left = RethinkLeft();
        if (left > 0 && !can)
        {
            if (_oncePerReward && Compat.Bool(reward, "_hasBeenRerolled")) return;
            // 没有“重新随机用的规则”的奖励（比如事件里指定的几张牌）不能刷新
            if (Compat.Prop(reward, "RerollOptions") == null && Compat.Prop(reward, "Options") == null) return;
            if (SetBool(reward, "CanReroll", true)) OpenedByUs.AddOrUpdate(reward, Mark);
        }
        else if (left <= 0 && can && OpenedByUs.TryGetValue(reward, out _))
        {
            SetBool(reward, "CanReroll", false);
        }
    }

    // 游戏在给奖励界面准备按钮（跳过等）之前
    private static void BeforeAlternatives(object[] __args, out object? __state)
    {
        __state = __args.Length > 0 ? __args[0] : null;
        if (_probing || __state is not { } reward) return;
        ModEntry.Safe("rethink sync", () => Sync(reward));
    }

    // 玩家点开卡牌奖励时
    private static void BeforeOpen(object __instance)
    {
        ModEntry.Safe("rethink open", () =>
        {
            _lastReward = new WeakReference(__instance);
            Sync(__instance);
        });
    }

    // 按钮准备好之后：记日志；第一次用时检测游戏会不会自己显示刷新按钮
    private static void AfterAlternatives(object? __state, object? __result)
    {
        if (_probing || __state is not { } reward) return;
        ModEntry.Safe("rethink check", () => Check(reward, __result));
    }

    private static void Check(object reward, object? alternatives)
    {
        _lastReward = new WeakReference(reward);
        var ids = Compat.Items(alternatives).Select(a => Compat.Text(a, "OptionId")).ToList();
        var list = string.Join(", ", ids);
        if (LoggedLists.Add(list))
            ModEntry.Log.Info($"Card reward options: [{list}], canReroll={Compat.Bool(reward, "CanReroll")}, rethink left={RethinkLeft()}");

        NeedsOwnButton.Remove(reward);
        if (!OpenedByUs.TryGetValue(reward, out _) || !Compat.Bool(reward, "CanReroll")) return;

        if (_gameShowsButton == null)
        {
            // 关上开关再问一次游戏：按钮少了一个，说明游戏会自己显示刷新按钮
            var without = -1;
            _probing = true;
            try
            {
                SetBool(reward, "CanReroll", false);
                without = Compat.Items(Dyn.Call(_altType, "Generate", new object?[] { reward })).Count();
            }
            finally
            {
                SetBool(reward, "CanReroll", true);
                _probing = false;
            }

            _gameShowsButton = ids.Count > without;
            ModEntry.Log.Info(_gameShowsButton == true
                ? $"Rethink: the game shows its own reroll option ({ids.Count} options with it, {without} without)"
                : $"Rethink: the game shows no reroll option ({ids.Count} vs {without}); the mod adds its own button");
        }

        if (_gameShowsButton == false) NeedsOwnButton.AddOrUpdate(reward, Mark);
    }

    private sealed class RerollRun
    {
        public List<object> Before = new();
        public bool WasRerolled;
    }

    private static List<object> Cards(object reward) => Compat.Items(Compat.Prop(reward, "Cards")).ToList();

    // 刷新之前：记一次次数（次数用完就不让刷）
    private static bool BeforeReroll(object __instance, out object? __state)
    {
        __state = null;
        try
        {
            // 不是我们打开的刷新（比如遗物给的），不算次数
            if (!OpenedByUs.TryGetValue(__instance, out _)) return true;
            var rec = Rec;
            if (rec == null) return true;
            if (RethinkLeft() <= 0)
            {
                SetBool(__instance, "CanReroll", false);
                LgUi.Toast("传承·再想想：本幕的刷新次数已经用完了");
                return false;
            }

            // 万一这份奖励没有单独的“重新随机用的规则”，就用它生成时的规则
            if (Compat.Prop(__instance, "RerollOptions") == null && Compat.Prop(__instance, "Options") is { } options)
                SetField(__instance, "<RerollOptions>k__BackingField", options);

            var act = CurrentAct();
            var f = rec.FlagsFor("local");
            if (f.RethinkAct != act)
            {
                f.RethinkAct = act;
                f.RethinkUsed = 0;
            }

            f.RethinkUsed++;
            LegacyStore.Save();
            __state = new RerollRun { Before = Cards(__instance), WasRerolled = Compat.Bool(__instance, "_hasBeenRerolled") };
        }
        catch (Exception e)
        {
            ModEntry.Log.Error($"Rethink (before reroll) failed: {e}");
        }

        return true;
    }

    // 刷新之后：提示剩余次数
    private static void AfterReroll(object __instance, object? __state)
    {
        if (__state is not RerollRun run) return;
        ModEntry.Safe("rethink after reroll", () =>
        {
            var rec = Rec;
            var changed = !Cards(__instance).SequenceEqual(run.Before, ReferenceEqualityComparer.Instance);
            if (!changed && run.WasRerolled && rec != null)
            {
                // 游戏规定每份奖励只能刷新一次：这次没换成，次数退回去
                _oncePerReward = true;
                rec.FlagsFor("local").RethinkUsed = Math.Max(0, rec.FlagsFor("local").RethinkUsed - 1);
                LegacyStore.Save();
                SetBool(__instance, "CanReroll", false);
                ModEntry.Log.Info("Rethink: this game version allows one reroll per reward; use refunded");
                LgUi.Toast("传承·再想想：这份奖励已经刷新过了，次数没有扣");
                return;
            }

            var left = RethinkLeft();
            if (left <= 0) SetBool(__instance, "CanReroll", false);
            TalentEffects.Note("再想想：刷新了卡牌奖励");
            LgUi.Toast(left > 0
                ? $"传承·再想想：换了一批牌（本幕还能刷新 {left} 次）"
                : "传承·再想想：换了一批牌（本幕的刷新次数用完了）");
        });
    }

    // ---- 备用：游戏不显示刷新按钮时，在奖励界面的按钮区补一个我们的按钮 ----

    private static void AfterScreenShown(object __instance)
    {
        if (_gameShowsButton != false) return;
        ModEntry.Safe("rethink button", () => UpdateOwnButton(__instance as Control));
    }

    private static void UpdateOwnButton(Control? screen)
    {
        if (screen == null) return;
        var reward = _lastReward?.Target;
        var left = RethinkLeft();
        var want = reward != null && NeedsOwnButton.TryGetValue(reward, out _) && left > 0;
        var valid = _ownButton != null && GodotObject.IsInstanceValid(_ownButton);
        if (!want)
        {
            if (valid) _ownButton!.QueueFree();
            _ownButton = null;
            return;
        }

        if (Compat.Prop(screen, "_rewardAlternativesContainer") is not Control container)
        {
            ModEntry.Log.Warn("Rethink: the card reward screen has no button area");
            return;
        }

        var text = $"再想想（本幕还剩 {left} 次）";
        if (valid && _ownButton!.GetParent() == container)
        {
            _ownButton.Text = text;
            return;
        }

        if (valid) _ownButton!.QueueFree();
        var target = reward!;
        _ownButton = LgUi.Btn(text, () => OwnReroll(screen, target), 24, 0, 64);
        _ownButton.Name = "SpireLegacyRethink";
        container.AddChild(_ownButton);
    }

    private static void OwnReroll(Control screen, object reward)
    {
        if (RethinkLeft() <= 0) return;
        var before = Compat.Prop(screen, "_options");
        var reroll = AccessTools.Method(reward.GetType(), "Reroll");
        if (reroll == null) return;
        reroll.Invoke(reward, null); // 次数在 BeforeReroll 里记
        if (!GodotObject.IsInstanceValid(screen) || !ReferenceEquals(before, Compat.Prop(screen, "_options"))) return; // 游戏自己刷新了界面
        RefreshScreen(screen, reward);
    }

    /// <summary>把刷新后的牌交给奖励界面重新显示。</summary>
    private static void RefreshScreen(Control screen, object reward)
    {
        var refresh = AccessTools.Method(screen.GetType(), "RefreshOptions");
        var ps = refresh?.GetParameters();
        if (refresh == null || ps == null || ps.Length != 2) return;
        var options = AsList(Compat.Prop(reward, "_cards"), ps[0].ParameterType) ?? AsList(Compat.Prop(reward, "Cards"), ps[0].ParameterType);
        var extras = Dyn.Call(_altType, "Generate", new object?[] { reward });
        if (options == null || extras == null || !ps[1].ParameterType.IsInstanceOfType(extras))
        {
            ModEntry.Log.Warn("Rethink: could not show the new cards on the reward screen");
            return;
        }

        refresh.Invoke(screen, new[] { options, extras });
    }

    /// <summary>把一串东西转成界面要的列表类型；类型对不上返回 null。</summary>
    private static object? AsList(object? source, Type wanted)
    {
        if (source == null) return null;
        if (wanted.IsInstanceOfType(source)) return source;
        if (!wanted.IsGenericType) return null;
        var elem = wanted.GetGenericArguments()[0];
        var list = (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(elem))!;
        foreach (var x in Compat.Items(source))
        {
            if (!elem.IsInstanceOfType(x)) return null;
            list.Add(x);
        }

        return wanted.IsInstanceOfType(list) ? list : null;
    }

    // ======================================================================
    // 慧眼：Boss 战后的卡牌奖励多 1 个选项
    // ======================================================================

    private static void KeenEyePrefix(ref int cardCount, Player? player)
    {
        try
        {
            // 联机时每名玩家的奖励各算各的：看这份奖励属于谁
            if (cardCount <= 0 || Who.Level(player ?? Who.Local(), "mind.keeneye") <= 0) return;
            if (RunFlow.RoomKindNow() != "Boss") return;
            cardCount += 1;
            TalentEffects.Note("慧眼：Boss 卡牌奖励 +1 选项");
        }
        catch (Exception e)
        {
            ModEntry.Log.Error($"Keen eye failed: {e}");
        }
    }

    // ======================================================================
    // 取舍：跳过卡牌奖励时获得 15 金币（之后又拿了牌就退回）
    // ======================================================================

    private const int TradeoffGold = 15;

    private static void AfterSkipped(object __instance)
    {
        ModEntry.Safe("tradeoff", () =>
        {
            var rec = Rec;
            if (rec == null || rec.Multiplayer || rec.Level("mind.tradeoff") <= 0 || !IsMine(__instance)) return;
            if (SkipPaid.TryGetValue(__instance, out _)) return;
            var player = MyPlayer();
            if (player == null) return;
            SkipPaid.AddOrUpdate(__instance, Mark);
            TalentEffects.Note("取舍：跳过卡牌奖励 +15 金币");
            LgUi.Delay(0.2, () => TaskHelper.RunSafely(ModEntry.SafeAsync("tradeoff gold", async () =>
            {
                await Cmds.Gold(player, TradeoffGold);
                LgUi.Toast($"传承·取舍：跳过卡牌奖励，获得 {TradeoffGold} 金币");
            })));
        });
    }

    /// <summary>游戏的“领取了奖励”事件：跳过后又回去拿了牌，把金币退回。</summary>
    internal static Func<Task>? OnRewardTaken(MethodBase m, object?[] args)
    {
        if (Who.Coop) return null;
        var reward = args.FirstOrDefault(a => a != null && !a.GetType().IsValueType && SkipPaid.TryGetValue(a, out _));
        if (reward == null) return null;
        SkipPaid.Remove(reward);
        var player = MyPlayer();
        if (player == null) return null;
        return async () =>
        {
            var gold = Compat.Int(player, "Gold");
            var back = Math.Min(TradeoffGold, gold);
            if (back <= 0) return;
            if (await Dyn.CallAsync(Dyn.GameType("PlayerCmd"), "SetGold", new object?[] { (decimal)(gold - back), player }))
                LgUi.Toast($"传承·取舍：回头拿了牌，退回刚才的 {back} 金币");
        };
    }

    // ======================================================================
    // 小工具
    // ======================================================================

    private static bool SetBool(object o, string name, bool value)
    {
        try
        {
            var p = AccessTools.Property(o.GetType(), name);
            if (p?.SetMethod != null)
            {
                p.SetValue(o, value);
                return true;
            }

            return SetField(o, $"<{name}>k__BackingField", value) || SetField(o, name, value);
        }
        catch (Exception e)
        {
            ModEntry.Log.Warn($"Setting {o.GetType().Name}.{name} failed: {e.GetBaseException().Message}");
            return false;
        }
    }

    private static bool SetField(object o, string name, object? value)
    {
        try
        {
            var f = AccessTools.Field(o.GetType(), name);
            if (f == null) return false;
            f.SetValue(o, value);
            return true;
        }
        catch (Exception e)
        {
            ModEntry.Log.Warn($"Setting {o.GetType().Name}.{name} failed: {e.GetBaseException().Message}");
            return false;
        }
    }
}
