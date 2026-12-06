namespace SpireLegacy;

/// <summary>
/// 战斗里的天赋。第一版只有愚者的「稳弓」：每场战斗第一个玩家回合开始时，瞄准 +2。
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
            cm.CombatEnded += OnCombatEnded;
            ModEntry.Log.Info("Combat events wired");
        }
        catch (Exception e)
        {
            ModEntry.Log.Error($"Wiring combat events failed: {e}");
        }
    }

    private static void OnCombatSetUp(CombatState state) => _freshCombat = true;

    private static void OnCombatEnded(CombatState state) => _freshCombat = false;

    private static void OnTurnStarted(CombatState state)
    {
        if (!_freshCombat) return;
        try
        {
            if (state.CurrentSide != CombatSide.Player) return;
        }
        catch
        {
            return;
        }

        _freshCombat = false;
        ModEntry.Safe("first player turn", ApplyFirstTurnTalents);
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
