using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace SpireLegacy;

/// <summary>传承存档的全部内容（单独存一个文件，不碰游戏原版存档）。</summary>
public sealed class LegacySaveData
{
    /// <summary>存档格式版本。2 = 0.4.0 起的负重版本（旧存档读进来时会自动更新）。</summary>
    public const int CurrentVersion = 2;

    public int Version { get; set; } = CurrentVersion;
    public int Embers { get; set; }
    public int TotalEarned { get; set; }
    public Dictionary<string, int> Levels { get; set; } = new();
    public List<string> CharactersWon { get; set; } = new();
    public bool EnabledForNextRun { get; set; } = true;
    public List<ActiveRunRecord> ActiveRuns { get; set; } = new();
    public List<SettlementRecord> History { get; set; } = new();
    public List<string> SettledKeys { get; set; } = new();

    /// <summary>每个角色的携带方案：这一局带哪些天赋（键 = 角色编号）。</summary>
    public Dictionary<string, List<string>> Loadouts { get; set; } = new();

    /// <summary>负重上限（4 起，用余烬提高，最高 10）。</summary>
    public int LoadLimit { get; set; } = Loadout.StartLimit;

    /// <summary>下次打开传承界面时要告诉玩家的话（比如更新带来的变化），看过就清空。</summary>
    public string Notice { get; set; } = "";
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

    /// <summary>这局带了多少负重（关闭传承时为 0）。</summary>
    public int LoadUsed { get; set; }

    /// <summary>轻装奖励（0.09 = +9%）。</summary>
    public double LightBonus { get; set; }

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
        Data.Loadouts ??= new Dictionary<string, List<string>>();
        Data.Notice ??= "";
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

        var migrated = Data.Version < LegacySaveData.CurrentVersion && MigrateToLoadouts();
        Data.LoadLimit = Loadout.ClampLimit(Data.LoadLimit);
        foreach (var c in Talents.Characters)
        {
            Data.Loadouts.TryGetValue(c.Key, out var list);
            Data.Loadouts[c.Key] = Loadout.Clean(list, Data.Levels, Data.LoadLimit, c.Key);
        }

        if (migrated) Save();
    }

    /// <summary>
    /// 旧存档（0.3.x）更新到负重版本：退还已删除的「精简」，
    /// 再按学过的天赋给每个角色自动搭配一套（上限 4），打开界面时告诉玩家。
    /// </summary>
    private static bool MigrateToLoadouts()
    {
        var refund = 0;
        foreach (var c in Talents.Characters)
        {
            var id = Talents.LegacySlimId(c.Key);
            if (Data.Levels.TryGetValue(id, out var lv) && lv > 0) refund += Talents.LegacySlimCost;
            Data.Levels.Remove(id);
        }

        Data.Embers += refund;
        Data.LoadLimit = Loadout.StartLimit;
        Data.Loadouts = new Dictionary<string, List<string>>();
        foreach (var c in Talents.Characters)
            Data.Loadouts[c.Key] = Loadout.AutoFill(Data.Levels, c.Key, Data.LoadLimit);

        var learned = Data.Levels.Keys.Count(k => Talents.Get(k) != null);
        if (learned > 0 || refund > 0)
        {
            Data.Notice = "传承更新：现在每局按「负重」带天赋。天赋占 1 / 3 / 6 点，终极每局只能带 1 个；" +
                          $"上限从 {Loadout.StartLimit} 点开始，可以用余烬提高到 {Loadout.MaxLimit}。已经按你学过的天赋自动搭配好，点天赋可以「带上 / 卸下」。" +
                          (refund > 0 ? $"「精简」已删除，退回 {refund} 余烬。" : "");
        }

        ModEntry.Log.Info($"Updated legacy save to loadouts: {learned} talents learned, refunded {refund} for the removed 精简, limit {Data.LoadLimit}");
        Data.Version = LegacySaveData.CurrentVersion;
        return true;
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
        var equipped = lv == 0 ? AutoEquipNew(t) : "";
        Save();
        message = lv > 0
            ? $"「{t.Name}」升到 {lv + 1} 级：{t.Effects[lv]}（下一局开始生效）"
            : $"学会「{t.Name}」：{t.Effects[0]}。{equipped}";
        ModEntry.Log.Info($"Bought {t.Id} -> {lv + 1} for {cost}{(equipped.Length > 0 ? " (" + equipped + ")" : "")}");
        return true;
    }

    /// <summary>刚学会的天赋：负重放得下的搭配里自动带上（通用天赋给每个角色都试一次）。</summary>
    private static string AutoEquipNew(TalentDef t)
    {
        var chars = Talents.Characters.Select(c => c.Key).Where(k => Loadout.Belongs(t, k)).ToList();
        var put = 0;
        foreach (var ch in chars)
        {
            var list = LoadoutOf(ch);
            if (Loadout.CannotEquip(t, Data.Levels, list, Data.LoadLimit, ch) != null) continue;
            list.Add(t.Id);
            put++;
        }

        if (put == 0) return "负重已满，没有自动带上，可以先卸下别的再带";
        if (put == chars.Count) return chars.Count == 1 ? "已自动带上，下一局生效" : "所有角色都已自动带上，下一局生效";
        return $"已给 {put} 个角色自动带上（其余角色负重已满）";
    }

    // ---------- 负重 / 携带方案 ----------

    /// <summary>
    /// 某个角色的携带方案（返回的列表可以直接改，改完记得 Save）。
    /// 不是游戏自带 6 个角色的（MOD 角色）：没有自己的方案，按学过的通用天赋自动搭配。
    /// </summary>
    public static List<string> LoadoutOf(string character)
    {
        var info = Talents.Character(character);
        if (info == null) return Loadout.AutoFill(Data.Levels, character, Data.LoadLimit, generalOnly: true);
        if (!Data.Loadouts.TryGetValue(info.Key, out var list) || list == null)
            Data.Loadouts[info.Key] = list = new List<string>();
        return list;
    }

    /// <summary>这个角色下一局实际会带的天赋和等级。</summary>
    public static Dictionary<string, int> EquippedLevels(string character) => Loadout.EquippedLevels(Data.Levels, LoadoutOf(character));

    /// <summary>每个角色下一局会带的天赋（联机时发给队友；"*" 是 MOD 角色用的）。</summary>
    public static Dictionary<string, Dictionary<string, int>> AllEquippedLevels()
    {
        var result = new Dictionary<string, Dictionary<string, int>>();
        foreach (var c in Talents.Characters) result[c.Key] = EquippedLevels(c.Key);
        result[Loadout.OtherCharacters] = EquippedLevels(Loadout.OtherCharacters);
        return result;
    }

    public static int UsedLoad(string character) => Loadout.LoadOf(LoadoutOf(character));

    public static bool IsEquipped(string character, string id) => LoadoutOf(character).Contains(id);

    /// <summary>把天赋放进某个角色的携带方案（终极天赋会顶掉已经带着的另一个终极）。</summary>
    public static bool TryEquip(TalentDef t, string character, out string message)
    {
        var list = LoadoutOf(character);
        if (Talents.Character(character) == null || list.Contains(t.Id))
        {
            message = "";
            return false;
        }

        var reason = Loadout.CannotEquip(t, Data.Levels, list, Data.LoadLimit, character, replaceCapstone: true);
        if (reason != null)
        {
            message = $"带不上「{t.Name}」：{reason}";
            return false;
        }

        var replaced = t.Capstone ? Loadout.CapstoneIn(list) : null;
        if (replaced != null) list.Remove(replaced.Id);
        list.Add(t.Id);
        Save();
        var name = Talents.CharacterName(character);
        message = replaced != null
            ? $"{name}下一局带「{t.Name}」，换下了「{replaced.Name}」。"
            : $"{name}下一局带上「{t.Name}」。";
        ModEntry.Log.Info($"Loadout {character}: +{t.Id}{(replaced != null ? " -" + replaced.Id : "")} ({Loadout.LoadOf(list)}/{Data.LoadLimit})");
        return true;
    }

    public static bool Unequip(TalentDef t, string character, out string message)
    {
        var list = LoadoutOf(character);
        if (Talents.Character(character) == null || !list.Remove(t.Id))
        {
            message = "";
            return false;
        }

        Save();
        message = $"{Talents.CharacterName(character)}下一局不带「{t.Name}」。";
        ModEntry.Log.Info($"Loadout {character}: -{t.Id} ({Loadout.LoadOf(list)}/{Data.LoadLimit})");
        return true;
    }

    /// <summary>花余烬把负重上限提高 1 点。</summary>
    public static bool TryRaiseLimit(out string message)
    {
        var price = Loadout.RaisePrice(Data.LoadLimit);
        if (price <= 0)
        {
            message = $"负重上限已经是最高的 {Loadout.MaxLimit} 点";
            return false;
        }

        if (Data.Embers < price)
        {
            message = $"余烬不够：提高负重上限需要 {price}，你有 {Data.Embers}";
            return false;
        }

        Data.Embers -= price;
        Data.LoadLimit = Loadout.ClampLimit(Data.LoadLimit + 1);
        Save();
        message = $"负重上限提高到 {Data.LoadLimit} 点，可以多带天赋了。";
        ModEntry.Log.Info($"Raised load limit to {Data.LoadLimit} for {price}");
        return true;
    }

    /// <summary>免费重置：已花的余烬全额退回。返回退回的数量。</summary>
    public static int ResetAll()
    {
        var refund = Talents.SpentOn(Data.Levels);
        foreach (var t in Talents.All) Data.Levels.Remove(t.Id);
        foreach (var key in Data.Loadouts.Keys.ToList()) Data.Loadouts[key] = new List<string>();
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
