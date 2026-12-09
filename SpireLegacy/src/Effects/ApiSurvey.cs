using System.Reflection;
using System.Text;

namespace SpireLegacy;

/// <summary>
/// 把游戏里和天赋效果有关的“接口清单”写进日志（每次启动一次）。
/// 某个天赋没生效时，作者看这份清单就能找到游戏里正确的名字，下一版修好。
/// </summary>
internal static class ApiSurvey
{
    public static void Log()
    {
        try
        {
            var sb = new StringBuilder();
            sb.Append("== Hook ==\n");
            foreach (var m in typeof(Hook).GetMethods(BindingFlags.Public | BindingFlags.Static).OrderBy(m => m.Name))
                sb.Append("  ").Append(Dyn.Describe(m)).Append('\n');

            sb.Append("== Commands ==\n");
            foreach (var t in Dyn.GameTypes().Where(t => t.Namespace == "MegaCrit.Sts2.Core.Commands" && t.IsClass).OrderBy(t => t.Name))
            {
                var methods = t.GetMethods(BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly);
                if (methods.Length == 0) continue;
                sb.Append("  ").Append(t.Name).Append(": ")
                    .Append(string.Join(" | ", methods.Select(Dyn.Describe).Distinct())).Append('\n');
            }

            sb.Append("== Related types ==\n");
            var names = new[]
            {
                "NCardRewardSelectionScreen", "CardRewardAlternative", "CardReward", "Reward", "NRewardsScreen", "PlayerCombatState", "OrbQueue",
                "INetGameService", "NetHostGameService", "NetClientGameService", "NetMessageBus", "RunLobby", "NReactionContainer",
            };
            foreach (var t in names.Select(Dyn.GameType).Where(t => t != null).Cast<Type>()
                         .Concat(Dyn.GameTypes().Where(t => t.Name.StartsWith("Merchant", StringComparison.Ordinal) ||
                                                            t.Name.Contains("RestSiteOption") || t.Name.Contains("Osty"))
                             .Take(24)))
            {
                var members = t.GetMembers(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly)
                    .Where(mm => mm is MethodInfo { IsSpecialName: false } or PropertyInfo or FieldInfo or ConstructorInfo)
                    .Select(mm => mm switch
                    {
                        MethodInfo mi => Dyn.Describe(mi),
                        PropertyInfo pi => $"{pi.PropertyType.Name} {pi.Name} {{get;{(pi.CanWrite ? "set;" : "")}}}",
                        FieldInfo fi => $"{fi.FieldType.Name} {fi.Name}",
                        ConstructorInfo ci => $"ctor({string.Join(", ", ci.GetParameters().Select(p => $"{p.ParameterType.Name} {p.Name}"))})",
                        _ => mm.Name,
                    })
                    .Distinct()
                    .Take(60);
                sb.Append("  ").Append(t.FullName).Append(":\n    ").Append(string.Join("\n    ", members)).Append('\n');
            }

            sb.Append("== Enums ==\n");
            foreach (var t in new[] { "PostAlternateCardRewardAction", "CardTag", "GoldLossType", "RoomType", "NetGameType", "NetTransferMode" }.Select(Dyn.GameType))
            {
                if (t is { IsEnum: true }) sb.Append("  ").Append(t.Name).Append(": ").Append(string.Join(", ", Enum.GetNames(t))).Append('\n');
            }

            ModEntry.Log.Info("API survey (for fixing talents that did not attach):\n" + sb);
        }
        catch (Exception e)
        {
            ModEntry.Log.Warn($"API survey failed: {e.Message}");
        }
    }
}
