using System.Reflection;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Modding;

namespace SpireLegacy;

/// <summary>
/// MOD 的入口：游戏启动时会调用 Initialize。
/// 这里做三件事：读取传承存档、挂上所有“补丁”（让游戏在特定时刻通知我们）、写日志。
/// </summary>
[ModInitializer(nameof(Initialize))]
public static class ModEntry
{
    public const string ModId = "SpireLegacy";
    public const string Version = "0.3.0";

    internal static Logger Log { get; } = new(ModId, LogType.Generic);

    private static Harmony? _harmony;

    public static void Initialize()
    {
        Log.Info($"SpireLegacy {Version} loading");
        LegacyStore.Load();

        _harmony = new Harmony("yuci.spirelegacy");
        var ok = 0;
        var failed = 0;
        foreach (var type in typeof(ModEntry).Assembly.GetTypes())
        {
            if (!type.IsDefined(typeof(HarmonyPatch), false)) continue;
            try
            {
                // 每个补丁单独挂：某一个失败（比如游戏更新改了名字）不会连累其他功能。
                _harmony.CreateClassProcessor(type).Patch();
                ok++;
            }
            catch (Exception e)
            {
                failed++;
                Log.Error($"Patch {type.Name} failed: {e.GetBaseException().Message}");
            }
        }

        Safe("talent effects", () => TalentEffects.Install(_harmony));
        Safe("co-op", () => CoopSync.Install(_harmony));
        Safe("api survey", ApiSurvey.Log);
        Log.Info($"SpireLegacy ready: {ok} patches ok, {failed} failed. Save file: {LegacyStore.FilePath}");
    }

    /// <summary>执行一段代码；出错只写日志，绝不让游戏崩溃。</summary>
    internal static void Safe(string what, Action action)
    {
        try
        {
            action();
        }
        catch (Exception e)
        {
            Log.Error($"{what} failed: {e}");
        }
    }

    internal static T Safe<T>(string what, Func<T> func, T fallback)
    {
        try
        {
            return func();
        }
        catch (Exception e)
        {
            Log.Error($"{what} failed: {e}");
            return fallback;
        }
    }

    internal static async Task SafeAsync(string what, Func<Task> func)
    {
        try
        {
            await func();
        }
        catch (Exception e)
        {
            Log.Error($"{what} failed: {e}");
        }
    }

    internal static string Describe(MethodBase? m) => m == null ? "(null)" : $"{m.DeclaringType?.Name}.{m.Name}";
}
