namespace SpireLegacy;

/// <summary>联机时一名玩家在这一局的天赋（存进本局记录，读档时也用它）。</summary>
public sealed class CoopEntry
{
    /// <summary>玩家在联机里的编号（游戏的 NetId，存成文字）。</summary>
    public string NetId { get; set; } = "";

    public string ModVersion { get; set; } = "";

    /// <summary>这名玩家选角时有没有开传承效果。</summary>
    public bool Enabled { get; set; }

    public Dictionary<string, int> Levels { get; set; } = new();
}

/// <summary>一名玩家在这一局里的状态：不屈用过没有、老主顾的赠品领过没有、再想想用了几次。</summary>
public sealed class PlayerRunFlags
{
    public bool UndyingUsed { get; set; }
    public bool PatronUsed { get; set; }
    public int RethinkAct { get; set; } = -1;
    public int RethinkUsed { get; set; }
}

/// <summary>
/// 联机名单和文字之间的转换（放进联机消息、写日志、做校验都用它）。
/// 只用游戏自带的字符串收发，格式简单：天赋 = “编号=等级;编号=等级”，按编号排序。
/// </summary>
internal static class CoopCodec
{
    public static string EncodeLevels(IReadOnlyDictionary<string, int> levels) =>
        string.Join(";", levels
            .Where(kv => kv.Value > 0 && IsPlainId(kv.Key))
            .OrderBy(kv => kv.Key, StringComparer.Ordinal)
            .Select(kv => $"{kv.Key}={kv.Value}"));

    public static Dictionary<string, int> DecodeLevels(string? text)
    {
        var result = new Dictionary<string, int>();
        if (string.IsNullOrEmpty(text)) return result;
        foreach (var part in text.Split(';'))
        {
            var eq = part.IndexOf('=');
            if (eq <= 0) continue;
            var id = part.Substring(0, eq);
            if (!IsPlainId(id) || !int.TryParse(part.Substring(eq + 1), out var lv) || lv <= 0) continue;
            result[id] = Math.Min(lv, 9);
        }

        return result;
    }

    /// <summary>全队名单：第一行是这一局的种子，后面每行一名玩家：编号|版本|是否开启|天赋。</summary>
    public static string EncodeRoster(string runKey, IEnumerable<CoopEntry> entries)
    {
        var lines = new List<string> { runKey };
        lines.AddRange(Sorted(entries).Select(e => $"{e.NetId}|{e.ModVersion}|{(e.Enabled ? 1 : 0)}|{EncodeLevels(e.Levels)}"));
        return string.Join("\n", lines);
    }

    public static (string RunKey, List<CoopEntry> Entries) DecodeRoster(string? text)
    {
        var entries = new List<CoopEntry>();
        if (string.IsNullOrEmpty(text)) return ("", entries);
        var lines = text.Replace("\r", "").Split('\n');
        for (var i = 1; i < lines.Length; i++)
        {
            var f = lines[i].Split('|');
            if (f.Length < 4 || f[0].Length == 0) continue;
            entries.Add(new CoopEntry { NetId = f[0], ModVersion = f[1], Enabled = f[2] == "1", Levels = DecodeLevels(f[3]) });
        }

        return (lines[0], Sorted(entries).ToList());
    }

    /// <summary>名单校验码：两台电脑的日志里对比这个，就知道大家算的名单是否一样。</summary>
    public static string Hash(IEnumerable<CoopEntry> entries)
    {
        unchecked
        {
            var h = 2166136261u;
            foreach (var ch in EncodeRoster("", entries))
            {
                h ^= ch;
                h *= 16777619;
            }

            return h.ToString("x8");
        }
    }

    /// <summary>全队每名玩家都有名单、而且 MOD 版本一样，才让天赋生效。</summary>
    public static bool AllReady(IEnumerable<string> playerIds, IReadOnlyCollection<CoopEntry> entries, string modVersion) =>
        playerIds.All(id => entries.Any(e => e.NetId == id && e.ModVersion == modVersion));

    public static IEnumerable<CoopEntry> Sorted(IEnumerable<CoopEntry> entries) =>
        entries.OrderBy(e => e.NetId.Length).ThenBy(e => e.NetId, StringComparer.Ordinal);

    private static bool IsPlainId(string id) =>
        id.Length > 0 && id.All(c => char.IsLetterOrDigit(c) || c == '.' || c == '_' || c == '-');
}
