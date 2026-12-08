using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace SpireLegacy;

/// <summary>传承存档的全部内容（单独存一个文件，不碰游戏原版存档）。</summary>
public sealed class LegacySaveData
{
    public int Version { get; set; } = 1;
    public int Embers { get; set; }
    public int TotalEarned { get; set; }
    public Dictionary<string, int> Levels { get; set; } = new();
    public List<string> CharactersWon { get; set; } = new();
    public bool EnabledForNextRun { get; set; } = true;
    public List<ActiveRunRecord> ActiveRuns { get; set; } = new();
    public List<SettlementRecord> History { get; set; } = new();
    public List<string> SettledKeys { get; set; } = new();
}

/// <summary>正在进行的一局：开局时记下当时的天赋等级，这局就一直按这份来。</summary>
public sealed class ActiveRunRecord
{
    public string RunKey { get; set; } = "";
    public string Character { get; set; } = "";
    public bool Multiplayer { get; set; }
    public bool TalentsOn { get; set; }
    public string OffReason { get; set; } = "";
    public Dictionary<string, int> Levels { get; set; } = new();
    public string StartedUtc { get; set; } = "";
    public List<StartStep> Steps { get; set; } = new();

    /// <summary>做完开局选择后，游戏已经存过档（进入了更高的楼层）。</summary>
    public bool Confirmed { get; set; } = true;

    /// <summary>最后一次做开局选择时所在的楼层。</summary>
    public int StepsFloor { get; set; } = -1;

    /// <summary>不屈（每局一次）已经用掉了。</summary>
    public bool UndyingUsed { get; set; }

    /// <summary>老主顾的赠品（每局第一次进商店）已经领过了。</summary>
    public bool PatronUsed { get; set; }

    /// <summary>再想想：记次数的是第几幕（换幕后次数重新算）。</summary>
    public int RethinkAct { get; set; } = -1;

    /// <summary>再想想：这一幕已经刷新了几次卡牌奖励。</summary>
    public int RethinkUsed { get; set; }

    /// <summary>联机：全队每名玩家的天赋（每台电脑都按这份名单算，保证结果一样）。</summary>
    public List<CoopEntry> Coop { get; set; } = new();

    /// <summary>联机：全队都装了同版本 MOD，天赋生效。</summary>
    public bool CoopOn { get; set; }

    /// <summary>联机：名单已经是房主定下的最终版。</summary>
    public bool CoopFinal { get; set; }

    /// <summary>联机：全队的开局奖励已经发过（新开的局在进入第一个房间时发；读档的局不再发）。</summary>
    public bool CoopStartDone { get; set; }

    /// <summary>每名玩家这一局的状态。单人时用 "local"，联机时用玩家编号。</summary>
    public Dictionary<string, PlayerRunFlags> PlayerFlags { get; set; } = new();

    public PlayerRunFlags FlagsFor(string key)
    {
        if (PlayerFlags.TryGetValue(key, out var f)) return f;
        // 旧版本的记录：单人状态存在上面几个字段里
        f = key == "local"
            ? new PlayerRunFlags { UndyingUsed = UndyingUsed, PatronUsed = PatronUsed, RethinkAct = RethinkAct, RethinkUsed = RethinkUsed }
            : new PlayerRunFlags();
        PlayerFlags[key] = f;
        return f;
    }

    public CoopEntry? CoopEntryFor(string netId) => Coop.FirstOrDefault(e => e.NetId == netId);

    public int Level(string id) => Talents.LevelIn(Levels, id);
}

/// <summary>需要玩家在局内操作的开局奖励（选牌、选遗物等）。</summary>
public sealed class StartStep
{
    public string Kind { get; set; } = "";
    public int Amount { get; set; } = 1;
    public bool Done { get; set; }
    public bool Failed { get; set; }

    /// <summary>拿到/移除的东西的编号，读档时用来核对是否真的生效了。</summary>
    public string Detail { get; set; } = "";
    public int CountBefore { get; set; }
    public int Chosen { get; set; }
}

/// <summary>一局的余烬结算明细。</summary>
public sealed class SettlementRecord
{
    public string WhenUtc { get; set; } = "";
    public string Character { get; set; } = "";
    public bool Victory { get; set; }
    public bool Abandoned { get; set; }
    public int Ascension { get; set; }
    public bool TalentsOn { get; set; }
    public string OffReason { get; set; } = "";
    public int Floors { get; set; }
    public int Elites { get; set; }
    public int Bosses { get; set; }
    public int ActsCleared { get; set; }
    public bool FirstWin { get; set; }
    public int BaseTotal { get; set; }
    public double Multiplier { get; set; }
    public int Total { get; set; }
}

[JsonSourceGenerationOptions(WriteIndented = true)]
[JsonSerializable(typeof(LegacySaveData))]
internal partial class LegacyJsonContext : JsonSerializerContext
{
}

/// <summary>读写传承存档，以及买天赋、重置、加余烬这些操作。</summary>
internal static class LegacyStore
{
    public static LegacySaveData Data { get; private set; } = new();

    internal static string Dir => Path.Combine(Godot.OS.GetUserDataDir(), "SpireLegacy");
    internal static string FilePath => Path.Combine(Dir, "legacy_save.json");
    private static string BackupPath => FilePath + ".bak";

    public static void Load()
    {
        LegacySaveData? loaded = null;
        try
        {
            loaded = TryRead(FilePath);
            if (loaded == null && File.Exists(FilePath))
            {
                // 主存档坏了：先把坏文件改名留底，再用备份。
                var broken = Path.Combine(Dir, $"legacy_save.broken-{DateTime.UtcNow:yyyyMMddHHmmss}.json");
                File.Move(FilePath, broken);
                ModEntry.Log.Warn($"Save file was unreadable, moved to {broken}");
            }

            loaded ??= TryRead(BackupPath);
        }
        catch (Exception e)
        {
            ModEntry.Log.Error($"Load failed: {e}");
        }

        Data = loaded ?? new LegacySaveData();
        Normalize();
        ModEntry.Log.Info($"Loaded legacy save: embers={Data.Embers}, talents={Data.Levels.Count(kv => kv.Value > 0)}");
    }

    private static LegacySaveData? TryRead(string path)
    {
        try
        {
            if (!File.Exists(path)) return null;
            var json = File.ReadAllText(path, Encoding.UTF8);
            return JsonSerializer.Deserialize(json, LegacyJsonContext.Default.LegacySaveData);
        }
        catch (Exception e)
        {
            ModEntry.Log.Warn($"Could not read {path}: {e.Message}");
            return null;
        }
    }

    private static readonly object Gate = new();

    public static void Save()
    {
        lock (Gate)
        {
            SaveLocked();
        }
    }

    private static void SaveLocked()
    {
        try
        {
            Directory.CreateDirectory(Dir);
            var json = JsonSerializer.Serialize(Data, LegacyJsonContext.Default.LegacySaveData);
            var tmp = FilePath + ".tmp";
            File.WriteAllText(tmp, json, new UTF8Encoding(false));
            if (File.Exists(FilePath)) File.Copy(FilePath, BackupPath, true);
            File.Move(tmp, FilePath, true);
        }
        catch (Exception e)
        {
            ModEntry.Log.Error($"Save failed: {e}");
        }
    }

    private static void Normalize()
    {
        Data.Levels ??= new Dictionary<string, int>();
        Data.CharactersWon ??= new List<string>();
        Data.ActiveRuns ??= new List<ActiveRunRecord>();
        Data.History ??= new List<SettlementRecord>();
        Data.SettledKeys ??= new List<string>();
        if (Data.Embers < 0) Data.Embers = 0;

        foreach (var key in Data.Levels.Keys.ToList())
        {
            var t = Talents.Get(key);
            var v = Data.Levels[key];
            if (t != null) v = Math.Clamp(v, 0, t.MaxLevel);
            if (v <= 0) Data.Levels.Remove(key);
            else Data.Levels[key] = v;
        }

        foreach (var r in Data.ActiveRuns)
        {
            r.Levels ??= new Dictionary<string, int>();
            r.Steps ??= new List<StartStep>();
        }
    }

    public static int Level(string id) => Talents.LevelIn(Data.Levels, id);

    public static bool TryBuy(TalentDef t, out string message)
    {
        var lv = Level(t.Id);
        if (lv >= t.MaxLevel)
        {
            message = $"「{t.Name}」已经满级";
            return false;
        }

        var reason = Talents.LockReason(t, Data.Levels);
        if (reason != null)
        {
            message = $"「{t.Name}」还不能学：{reason}";
            return false;
        }

        var cost = t.Costs[lv];
        if (Data.Embers < cost)
        {
            message = $"余烬不够：「{t.Name}」需要 {cost}，你有 {Data.Embers}";
            return false;
        }

        Data.Embers -= cost;
        Data.Levels[t.Id] = lv + 1;
        Save();
        message = t.MaxLevel > 1
            ? $"「{t.Name}」升到 {lv + 1} 级：{t.Effects[lv]}（下一局开始生效）"
            : $"学会「{t.Name}」：{t.Effects[0]}（下一局开始生效）";
        ModEntry.Log.Info($"Bought {t.Id} -> {lv + 1} for {cost}");
        return true;
    }

    /// <summary>免费重置：已花的余烬全额退回。返回退回的数量。</summary>
    public static int ResetAll()
    {
        var refund = Talents.SpentOn(Data.Levels);
        foreach (var t in Talents.All) Data.Levels.Remove(t.Id);
        Data.Embers += refund;
        Save();
        ModEntry.Log.Info($"Reset all talents, refunded {refund}");
        return refund;
    }

    public static ActiveRunRecord? FindRun(string key) =>
        string.IsNullOrEmpty(key) ? null : Data.ActiveRuns.FirstOrDefault(r => r.RunKey == key);

    public static void PutRun(ActiveRunRecord rec)
    {
        Data.ActiveRuns.RemoveAll(r => r.RunKey == rec.RunKey);
        Data.ActiveRuns.Add(rec);
        while (Data.ActiveRuns.Count > 4) Data.ActiveRuns.RemoveAt(0);
    }

    public static void RemoveRun(ActiveRunRecord rec) => Data.ActiveRuns.Remove(rec);
}
