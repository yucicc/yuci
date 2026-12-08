namespace SpireLegacy;

/// <summary>
/// 战斗时间点（游戏的战斗事件）。
/// 天赋效果本身放在游戏流程里的钩子上做（见 TalentEffects：回合开始、回合结束、战斗胜利），
/// 这里只负责：每场战斗开始时清空每名玩家的战斗状态、确认本局记录已经读好；
/// 万一这个版本的游戏没有那些钩子，才退回到“战斗事件 + 稍等一下”的老办法。
/// </summary>
internal static class CombatWatcher
{
    private static CombatManager? _wired;
    private static bool _freshCombat;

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
                if (!TalentEffects.VictoryHookFound) ModEntry.Safe("combat end", () => TalentEffects.FallbackCombatEnd(room));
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
        RunFlow.Ensure(RunFlow.LiveState());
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
        if (!TalentEffects.TurnHookFound) ModEntry.Safe("player turn start", () => TalentEffects.FallbackTurnStart(first));
    }

    private static void OnTurnEnded(object? state)
    {
        if (TalentEffects.TurnEndHookFound) return;
        var side = state is CombatState cs ? cs.CurrentSide.ToString() : Compat.Text(state, "CurrentSide");
        if (side == "Player") TalentEffects.FallbackTurnEnd();
    }
}
