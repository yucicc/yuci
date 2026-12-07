namespace SpireLegacy;

/// <summary>
/// 战斗时间点：战斗准备、玩家回合开始/结束、战斗结束。
/// 愚者的「稳弓」在这里直接处理，其他角色和通用天赋交给 TalentEffects。
/// </summary>
internal static class CombatWatcher
{
    private static CombatManager? _wired;
    private static bool _freshCombat;
    private static PowerModel? _aim;
    private static bool _aimSearched;

    internal static void EnsureWired()
    {
        try
        {
            var cm = CombatManager.Instance;
            if (cm == null || ReferenceEquals(cm, _wired)) return;
            _wired = cm;
            cm.CombatSetUp += OnCombatSetUp;
            cm.TurnStarted += OnTurnStarted;
            cm.TurnEnded += state => ModEntry.Safe("turn end", () => OnTurnEnded(state));
            // 战斗结束事件传的是“战斗房间”（不是战斗状态）
            cm.CombatEnded += room =>
            {
                _freshCombat = false;
                ModEntry.Safe("combat end", () => TalentEffects.OnCombatEnded(room));
            };
            ModEntry.Log.Info("Combat events wired");
        }
        catch (Exception e)
        {
            ModEntry.Log.Error($"Wiring combat events failed: {e}");
        }
    }

    private static void OnCombatSetUp(CombatState state)
    {
        _freshCombat = true;
        ModEntry.Safe("combat setup", TalentEffects.OnCombatSetUp);
    }

    private static void OnTurnStarted(CombatState state)
    {
        try
        {
            if (state.CurrentSide != CombatSide.Player) return;
        }
        catch
        {
            return;
        }

        var first = _freshCombat;
        _freshCombat = false;
        RunFlow.Ensure(RunFlow.LiveState());
        if (first) ModEntry.Safe("first player turn", ApplyFirstTurnTalents);
        ModEntry.Safe("player turn start", () => TalentEffects.OnPlayerTurnStart(first));
    }

    private static void OnTurnEnded(object? state)
    {
        var side = state is CombatState cs ? cs.CurrentSide.ToString() : Compat.Text(state, "CurrentSide");
        if (side == "Player") TalentEffects.OnPlayerTurnEnd();
    }

    private static void ApplyFirstTurnTalents()
    {
        var run = RunFlow.LiveState();
        var rec = RunFlow.Ensure(run);
        if (run == null || rec == null || !rec.TalentsOn) return;

        if (rec.Character == "Fool" && rec.Level(Talents.FoolSteadyBow) > 0)
        {
            var creature = RunFlow.LocalPlayer(run)?.Creature;
            var aim = FindAim();
            if (creature == null || aim == null) return;
            LgUi.Delay(0.3, () => TaskHelper.RunSafely(ModEntry.SafeAsync("steady bow", () => ApplyPower(aim, creature, Talents.SteadyBowAim))));
        }
    }

    private static async Task ApplyPower(PowerModel power, Creature target, int amount)
    {
        if (!Compat.InCombat()) return;
        await PowerCmd.Apply(new BlockingPlayerChoiceContext(), power.ToMutable(0), target, amount, target, cardSource: null);
        ModEntry.Log.Info($"Applied {amount} {power.GetType().Name}");
    }

    private static PowerModel? FindAim()
    {
        if (_aimSearched) return _aim;
        _aimSearched = true;
        try
        {
            var all = ModelDb.AllPowers.ToList();
            _aim = all.FirstOrDefault(p => p.GetType().Name == "AimPower")
                   ?? all.FirstOrDefault(p => Compat.IdOf(p) is "AIM" or "AIM_POWER")
                   ?? all.FirstOrDefault(p =>
                   {
                       var n = p.GetType().Name;
                       return n.StartsWith("Aim", StringComparison.Ordinal) && n.EndsWith("Power", StringComparison.Ordinal);
                   });
        }
        catch (Exception e)
        {
            ModEntry.Log.Error($"Looking up Aim failed: {e}");
        }

        ModEntry.Log.Info(_aim == null ? "Aim power NOT found; 稳弓 will do nothing" : $"Aim power: {_aim.GetType().Name}");
        return _aim;
    }
}
