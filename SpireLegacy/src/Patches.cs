using System.Reflection;

namespace SpireLegacy;

// 这里是所有“补丁”：让游戏在某个时刻顺便通知我们。
// 每个补丁都很薄，只是把消息转给对应的模块，并且出错时只写日志。

/// <summary>开始准备新的一局。</summary>
[HarmonyPatch]
internal static class Patch_NewRun
{
    private static IEnumerable<MethodBase> TargetMethods() =>
        AccessTools.GetDeclaredMethods(typeof(RunManager))
            .Where(m => m.Name.StartsWith("SetUpNew", StringComparison.Ordinal) && !m.IsAbstract && !m.ContainsGenericParameters)
            .Cast<MethodBase>();

    private static void Prefix() => RunFlow.NoteNewRun();
}

/// <summary>开始读取存档里的一局（继续游戏）。</summary>
[HarmonyPatch]
internal static class Patch_SavedRun
{
    private static IEnumerable<MethodBase> TargetMethods() =>
        AccessTools.GetDeclaredMethods(typeof(RunManager))
            .Where(m => (m.Name.StartsWith("SetUpSaved", StringComparison.Ordinal) || m.Name == "InitializeSavedRun")
                        && !m.IsAbstract && !m.ContainsGenericParameters)
            .Cast<MethodBase>();

    private static void Prefix() => RunFlow.NoteSavedRun();
}

/// <summary>一局正式开始。</summary>
[HarmonyPatch(typeof(RunManager), nameof(RunManager.Launch))]
internal static class Patch_Launch
{
    private static void Postfix(RunState __result) => ModEntry.Safe("Launch", () => RunFlow.OnLaunch(__result));
}

/// <summary>进入一个房间。</summary>
[HarmonyPatch(typeof(Hook), nameof(Hook.AfterRoomEntered))]
internal static class Patch_RoomEntered
{
    private static void Postfix(AbstractRoom room) => ModEntry.Safe("AfterRoomEntered", () => RunFlow.OnRoomEntered(room));
}

/// <summary>一局结束（胜利、死亡或放弃），游戏写对局记录之前。</summary>
[HarmonyPatch(typeof(RunHistoryUtilities), nameof(RunHistoryUtilities.CreateRunHistoryEntry))]
internal static class Patch_RunEnded
{
    private static void Prefix(SerializableRun run, bool victory, bool isAbandoned) =>
        ModEntry.Safe("settlement", () => Settlement.OnRunEnded(run, victory, isAbandoned));
}

/// <summary>主菜单出现：加上「传承」按钮。</summary>
[HarmonyPatch(typeof(NMainMenu), nameof(NMainMenu._Ready))]
internal static class Patch_MainMenu
{
    private static void Postfix(NMainMenu __instance) => ModEntry.Safe("main menu button", () => MainMenuEntry.Inject(__instance));
}

/// <summary>打开选角界面：加上「传承效果 开/关」。</summary>
[HarmonyPatch(typeof(NCharacterSelectScreen), nameof(NCharacterSelectScreen.OnSubmenuOpened))]
internal static class Patch_CharacterSelect
{
    private static void Postfix(NCharacterSelectScreen __instance) =>
        ModEntry.Safe("character select toggle", () => CharSelectToggle.Attach(__instance));
}

/// <summary>游戏加载完卡牌、遗物等数据之后：尽早订阅战斗事件。</summary>
[HarmonyPatch(typeof(ModelDb), nameof(ModelDb.Init))]
internal static class Patch_ModelDbInit
{
    private static void Postfix() => ModEntry.Safe("wire combat events", CombatWatcher.EnsureWired);
}

/// <summary>每场战斗准备时：确认战斗事件已经订阅（兜底）。</summary>
[HarmonyPatch(typeof(CombatManager), nameof(CombatManager.SetUpCombat))]
internal static class Patch_SetUpCombat
{
    private static void Postfix() => ModEntry.Safe("wire combat events", CombatWatcher.EnsureWired);
}
