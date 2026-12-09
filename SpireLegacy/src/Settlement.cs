namespace SpireLegacy;

/// <summary>
/// 一局结束时结算余烬。
/// 每层 1、精英 3、Boss 8、通关一幕 5、最终胜利 15、角色首胜 25；
/// 进阶每级 +5%；本局关闭传承 ×1.3；中途放弃 ×0.5。
/// </summary>
internal static class Settlement
{
    private sealed class RunStats
    {
        public int Floors;
        public int Elites;
        public int Bosses;
        public int ActIndex;
        public int Ascension;
        public int HistoryCount;
        public bool Multiplayer;
        public string Character = "";
        public string LastKind = "";
    }

    internal static void OnRunEnded(SerializableRun run, bool victory, bool abandoned)
    {
        var live = RunFlow.LiveState();
        var savedSeed = Compat.Text(Compat.Prop(run, "SerializableRng"), "Seed");
        var liveSeed = RunFlow.KeyOf(live);
        if (live != null && savedSeed.Length > 0 && liveSeed.Length > 0 && liveSeed != savedSeed)
        {
            ModEntry.Log.Info($"Live run {liveSeed} is not the ended run {savedSeed}; using saved data");
            live = null;
        }

        var key = live != null && liveSeed.Length > 0 ? liveSeed : savedSeed;
        if (key.Length == 0) key = "unknown-seed";

        var stats = live != null ? FromLive(live) : FromSave(run);
        var died = !victory && !abandoned;
        if (died && stats.LastKind == "Elite" && stats.Elites > 0) stats.Elites--;
        if (died && stats.LastKind == "Boss" && stats.Bosses > 0) stats.Bosses--;

        var guard = $"{key}|{stats.Floors}|{victory}|{abandoned}|{stats.Ascension}";
        if (AlreadySettled(guard))
        {
            ModEntry.Log.Info($"Run {key} was already settled; skipping");
            return;
        }

        var data = LegacyStore.Data;
        var rec = LegacyStore.FindRun(key)
                  ?? (data.ActiveRuns.Count == 1
                      ? data.ActiveRuns[0]
                      : data.ActiveRuns.LastOrDefault(r => r.Multiplayer == stats.Multiplayer));

        var character = stats.Character.Length > 0 ? stats.Character : rec?.Character ?? "";
        var r = new SettlementRecord
        {
            WhenUtc = DateTime.UtcNow.ToString("o"),
            Character = character,
            Victory = victory,
            Abandoned = abandoned,
            Ascension = Math.Max(0, stats.Ascension),
            TalentsOn = rec?.TalentsOn ?? false,
            OffReason = rec == null ? "这局开始时还没有装传承 MOD" : rec.OffReason,
            Floors = Math.Max(0, stats.Floors),
            Elites = stats.Elites,
            Bosses = stats.Bosses,
            ActsCleared = Math.Max(0, victory ? stats.ActIndex + 1 : stats.ActIndex),
        };

        r.FirstWin = victory && character.Length > 0 && !data.CharactersWon.Contains(character);
        r.BaseTotal = EmberMath.Base(r.Floors, r.Elites, r.Bosses, r.ActsCleared, victory, r.FirstWin);
        // 轻装奖励：这局带的负重越少，余烬越多（关闭传承 = 什么都没带）
        r.LoadUsed = r.TalentsOn && rec != null ? Loadout.LoadOf(rec.Levels.Keys) : 0;
        r.LightBonus = Math.Round(EmberMath.LightBonus(r.LoadUsed), 3);
        var mult = EmberMath.Multiplier(r.Ascension, r.LoadUsed, abandoned);
        r.Multiplier = Math.Round(mult, 3);
        r.Total = EmberMath.Total(r.BaseTotal, mult);

        data.Embers += r.Total;
        data.TotalEarned += r.Total;
        if (r.FirstWin) data.CharactersWon.Add(character);
        data.History.Insert(0, r);
        while (data.History.Count > 20) data.History.RemoveAt(data.History.Count - 1);
        RememberSettled(guard);
        if (rec != null) LegacyStore.RemoveRun(rec);
        LegacyStore.Save();
        RunFlow.NoteRunFinished(key, liveSeed, savedSeed);

        ModEntry.Log.Info(
            $"Settled run {key}: victory={victory}, abandoned={abandoned}, floors={r.Floors}, elites={r.Elites}, " +
            $"bosses={r.Bosses}, acts={r.ActsCleared}, asc={r.Ascension}, talents={(r.TalentsOn ? "on" : "off")}, load={r.LoadUsed}, " +
            $"base={r.BaseTotal}, x{r.Multiplier} => +{r.Total} (balance {data.Embers})");

        LgUi.Delay(1.2, () => SettlementPopup.Show(r));
    }

    private static RunStats FromLive(RunState state)
    {
        var s = new RunStats
        {
            Floors = state.TotalFloor,
            ActIndex = state.CurrentActIndex,
            Ascension = state.AscensionLevel,
            Multiplayer = state.Players.Count() > 1,
            Character = RunFlow.CharacterKeyOf(RunFlow.LocalPlayer(state)?.Character),
        };
        CountHistory(state.MapPointHistory, s);
        return s;
    }

    private static RunStats FromSave(SerializableRun run)
    {
        var players = Compat.Items(Compat.Prop(run, "Players")).ToList();
        var charId = Compat.Text(Compat.Prop(players.FirstOrDefault(), "CharacterId"), "Entry");
        var s = new RunStats
        {
            ActIndex = Compat.Int(run, "CurrentActIndex"),
            Ascension = Compat.Int(run, "Ascension"),
            Multiplayer = players.Count > 1,
            Character = RunFlow.CharacterKeyFromId(charId),
        };
        CountHistory(Compat.Prop(run, "MapPointHistory"), s);
        s.Floors = Compat.Int(run, "TotalFloor", s.HistoryCount);
        return s;
    }

    private static void CountHistory(object? history, RunStats s)
    {
        foreach (var act in Compat.Items(history))
        {
            foreach (var entry in Compat.Items(act))
            {
                s.HistoryCount++;
                var kind = Compat.HistoryEntryKind(entry);
                if (kind == "Elite") s.Elites++;
                else if (kind == "Boss") s.Bosses++;
                s.LastKind = kind;
            }
        }
    }

    private static bool AlreadySettled(string guard)
    {
        var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds() / 60;
        foreach (var entry in LegacyStore.Data.SettledKeys)
        {
            var at = entry.LastIndexOf('@');
            if (at <= 0 || entry[..at] != guard) continue;
            if (long.TryParse(entry[(at + 1)..], out var minute) && now - minute < 60) return true;
        }

        return false;
    }

    private static void RememberSettled(string guard)
    {
        var list = LegacyStore.Data.SettledKeys;
        list.Add($"{guard}@{DateTimeOffset.UtcNow.ToUnixTimeSeconds() / 60}");
        while (list.Count > 30) list.RemoveAt(0);
    }
}
