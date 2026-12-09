namespace SpireLegacy;

/// <summary>
/// 一局游戏的流程：开局时决定天赋开不开、发放开局奖励；读档时核对；
/// 进入非战斗房间时弹出需要玩家选择的开局奖励。
/// </summary>
internal static class RunFlow
{
    private static bool _newRunPending;
    private static bool _savedRunPending;
    private static string _handledKey = "";
    private static bool _stepsScheduled;
    private static bool _stepsRunning;
    private static readonly HashSet<string> FinishedKeys = new();

    /// <summary>当前这一局的记录（天赋效果从这里读等级）。</summary>
    internal static ActiveRunRecord? Active { get; private set; }

    // ---------- 游戏通知我们的时刻 ----------

    /// <summary>游戏开始准备一局新游戏。</summary>
    internal static void NoteNewRun()
    {
        _newRunPending = true;
        _savedRunPending = false;
        _handledKey = "";
        Active = null;
        FinishedKeys.Clear();
    }

    /// <summary>游戏开始读取一个存档里的局。</summary>
    internal static void NoteSavedRun()
    {
        _savedRunPending = true;
        _newRunPending = false;
        _handledKey = "";
        Active = null;
        FinishedKeys.Clear();
    }

    /// <summary>一局结束（结算完成）：之后这一局不再发放或核对任何东西。</summary>
    internal static void NoteRunFinished(params string[] keys)
    {
        foreach (var k in keys)
        {
            if (!string.IsNullOrEmpty(k)) FinishedKeys.Add(k);
        }

        if (_handledKey.Length > 0) FinishedKeys.Add(_handledKey);
        _newRunPending = false;
        _savedRunPending = false;
        Active = null;
    }

    internal static void OnLaunch(RunState? state)
    {
        CombatWatcher.EnsureWired();
        Ensure(state);
    }

    internal static void OnRoomEntered(AbstractRoom? room)
    {
        LastRoomKind = Compat.RoomKind(room);
        CombatWatcher.EnsureWired();
        var state = LiveState();
        var rec = Ensure(state);
        if (state == null || rec == null) return;

        var floor = Floor(state);
        if (!rec.Confirmed && rec.StepsFloor >= 0 && floor > rec.StepsFloor)
        {
            rec.Confirmed = true;
            LegacyStore.Save();
        }

        var kind = Compat.RoomKind(room);
        // 单人：第一次进商店弹出老主顾的赠品（联机时由 CoopStart 自动发）
        if (rec.TalentsOn && !rec.Multiplayer && kind == "Shop" && !rec.FlagsFor("local").PatronUsed && rec.Level("wealth.patron") > 0)
            SchedulePatron();
        if (!rec.TalentsOn || rec.Steps.All(s => s.Done)) return;
        if (!Compat.IsCalmRoom(kind)) return;
        ScheduleSteps(1.6);
    }

    // ---------- 基础信息 ----------

    /// <summary>最近一次进入的房间类型（游戏的“进入房间”通知里记下的）。</summary>
    internal static string LastRoomKind { get; private set; } = "";

    /// <summary>当前所在房间的类型（Monster / Elite / Boss / Shop / RestSite ……）。</summary>
    internal static string RoomKindNow()
    {
        var kind = Compat.RoomKind(Compat.Prop(LiveState(), "CurrentRoom"));
        return kind.Length > 0 ? kind : LastRoomKind;
    }

    internal static RunState? LiveState()
    {
        try
        {
            return RunManager.Instance?.DebugOnlyGetState();
        }
        catch
        {
            return null;
        }
    }

    /// <summary>这一局的“身份证”：游戏种子。</summary>
    internal static string KeyOf(RunState? state)
    {
        if (state == null) return "";
        try
        {
            return state.Rng?.StringSeed ?? "";
        }
        catch
        {
            return "";
        }
    }

    internal static int Floor(RunState state)
    {
        try
        {
            return state.TotalFloor;
        }
        catch
        {
            return 0;
        }
    }

    internal static Player? LocalPlayer(RunState? state)
    {
        if (state == null) return null;
        try
        {
            var me = LocalContext.GetMe(state.Players);
            if (me != null) return me;
        }
        catch
        {
            // 退回到第一个玩家（单人时就是自己）
        }

        return state.Players.FirstOrDefault();
    }

    /// <summary>角色编号：Fool / Ironclad / Silent / Defect / Regent / Necrobinder。</summary>
    internal static string CharacterKeyOf(CharacterModel? character)
    {
        if (character == null) return "";
        var typeName = character.GetType().Name;
        var hit = Talents.Character(typeName);
        if (hit != null) return hit.Key;
        return CharacterKeyFromId(Compat.IdOf(character), typeName);
    }

    internal static string CharacterKeyFromId(string id, string fallback = "")
    {
        var flat = id.Replace("_", "").Replace("-", "");
        if (flat.Length > 0)
        {
            var hit = Talents.Characters.FirstOrDefault(c => flat.Contains(c.Key, StringComparison.OrdinalIgnoreCase));
            if (hit != null) return hit.Key;
        }

        return fallback.Length > 0 ? fallback : id;
    }

    // ---------- 开局 / 读档 ----------

    /// <summary>确保这一局已经处理过（开局奖励或读档核对），返回这一局的记录。</summary>
    internal static ActiveRunRecord? Ensure(RunState? state)
    {
        if (state == null) return null;
        var key = KeyOf(state);
        if (key.Length == 0) key = "obj:" + System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(state);
        if (FinishedKeys.Contains(key)) return null;
        if (key == _handledKey) return Active = LegacyStore.FindRun(key);

        _handledKey = key;
        var isNew = _newRunPending;
        var isSaved = _savedRunPending;
        _newRunPending = false;
        _savedRunPending = false;
        _stepsScheduled = false;

        var rec = LegacyStore.FindRun(key);
        ModEntry.Log.Info($"Run {key}: new={isNew}, saved={isSaved}, record={(rec != null)}, floor={Floor(state)}");

        // 新开的局：发放开局奖励。
        if (isNew) return Active = StartRun(state, key);
        // 我们记录过的局：读档核对。
        if (rec != null) return Active = ResumeRun(state, key, rec);
        // 没有记录、但还在第一层：当作新开的局（比如游戏改了内部名字，没收到“新开局”通知）。
        if (LooksFresh(state)) return Active = StartRun(state, key);
        return Active = ResumeRun(state, key, null);
    }

    private static bool LooksFresh(RunState state) => Floor(state) <= 1;

    private static string OffReason(RunState state, int players)
    {
        if (!LegacyStore.Data.EnabledForNextRun) return "选角时关闭了传承效果";
        return ModeOffReason(state);
    }

    /// <summary>每日挑战、自定义等特殊模式里不生效（联机时全队一样）。</summary>
    private static string ModeOffReason(RunState state)
    {
        var mode = Compat.GameModeName(state);
        if (mode.Contains("Daily", StringComparison.OrdinalIgnoreCase)) return "每日挑战";
        if (mode.Contains("Blitz", StringComparison.OrdinalIgnoreCase)) return "Blitz 模式";
        if (mode.Contains("Dread", StringComparison.OrdinalIgnoreCase)) return "Dread 模式";
        if (mode.Length > 0 && mode != "None" && mode != "Standard") return $"特殊模式（{mode}）";
        if (Compat.IsCustomGame(state)) return "自定义模式";
        return "";
    }

    private static ActiveRunRecord? StartRun(RunState state, string key)
    {
        var player = LocalPlayer(state);
        if (player == null)
        {
            ModEntry.Log.Warn("StartRun: no local player");
            return null;
        }

        SettlementPopup.Close();
        LegacyPanel.Close();

        var players = state.Players.Count();
        if (players > 1) return StartCoopRun(state, key, player);
        var off = OffReason(state, players);
        var character = CharacterKeyOf(player.Character);
        var rec = new ActiveRunRecord
        {
            RunKey = key,
            Character = character,
            Multiplayer = players > 1,
            TalentsOn = off.Length == 0,
            OffReason = off,
            // 只带这个角色携带方案里的天赋（负重规则见 Loadout.cs）
            Levels = LegacyStore.EquippedLevels(character),
            StartedUtc = DateTime.UtcNow.ToString("o"),
            Confirmed = true,
        };

        var gains = new List<string>();
        if (rec.TalentsOn)
        {
            ApplyInstant(player, rec, gains);
            QueueSteps(rec);
        }

        LegacyStore.PutRun(rec);
        LegacyStore.Save();
        var used = rec.TalentsOn ? Loadout.LoadOf(rec.Levels.Keys) : 0;
        var light = (int)Math.Round(EmberMath.LightBonus(used) * 100);
        ModEntry.Log.Info(
            $"New run {key}: character={rec.Character}, talents={(rec.TalentsOn ? "on" : "off (" + off + ")")}, " +
            $"load {used}/{LegacyStore.Data.LoadLimit} [{CoopCodec.EncodeLevels(rec.Levels)}], " +
            $"instant=[{string.Join(", ", gains)}], steps=[{string.Join(", ", rec.Steps.Select(s => s.Kind))}]");

        string msg;
        if (!rec.TalentsOn)
        {
            msg = $"尖塔传承：本局传承效果关闭（{off}），结束时余烬 +{light}%";
        }
        else if (rec.Levels.Count == 0)
        {
            msg = LegacyStore.Data.Levels.Count > 0
                ? $"尖塔传承：这个角色没有带天赋（主菜单「传承」里可以搭配），结束时余烬 +{light}%"
                : $"尖塔传承已启用：本局结束时结算余烬（没带天赋 +{light}%），去主菜单「传承」里学天赋";
        }
        else
        {
            msg = $"尖塔传承生效（负重 {used}/{LegacyStore.Data.LoadLimit}）" + (gains.Count > 0 ? "：" + string.Join("，", gains) : "");
            if (rec.Steps.Count > 0) msg += $"。还有 {rec.Steps.Count} 项开局选择，稍后弹出";
            if (light > 0) msg += $"。少带的负重：结束时余烬 +{light}%";
        }

        LgUi.Delay(2.5, () => LgUi.Toast(msg, 6));
        return rec;
    }

    // ---------- 联机 ----------

    /// <summary>
    /// 联机开局：列出全队名单（自己的天赋 + 收到的队友天赋），房主把名单发给所有人。
    /// 开局奖励不在这里发，而是进入第一个房间时、在游戏自己的流程里给全队一起发（见 CoopStart）。
    /// </summary>
    private static ActiveRunRecord StartCoopRun(RunState state, string key, Player local)
    {
        var character = CharacterKeyOf(local.Character);
        var rec = new ActiveRunRecord
        {
            RunKey = key,
            Character = character,
            Multiplayer = true,
            Levels = LegacyStore.EquippedLevels(character),
            StartedUtc = DateTime.UtcNow.ToString("o"),
            Confirmed = true,
            Coop = CoopSync.BuildRoster(state, local),
            CoopFinal = CoopSync.IsHost(),
            CoopStartDone = false,
        };
        DecideCoop(state, rec);
        LegacyStore.PutRun(rec);
        LegacyStore.Save();

        if (CoopSync.IsHost()) CoopSync.PublishRoster(key, rec.Coop);
        else if (CoopSync.TryHostRoster(key, out var hostRoster)) AdoptHostRoster(state, rec, hostRoster);
        LogCoop(rec, "New co-op run");

        var players = state.Players.Count();
        var msg = rec.CoopOn
            ? rec.TalentsOn
                ? $"尖塔传承（联机）：全队 {players} 人都装了同版本 MOD，各自带的天赋都生效（你的负重 {Loadout.LoadOf(rec.Levels.Keys)}/{LegacyStore.Data.LoadLimit}）。开局奖励在进入第一个房间时发放"
                : $"尖塔传承（联机）：你关闭了自己的传承效果，队友的天赋照常生效；结束时你的余烬 +30%"
            : $"尖塔传承（联机）：本局天赋不生效（{rec.OffReason}），结束时余烬 +30%";
        LgUi.Delay(2.5, () => LgUi.Toast(msg, 7));
        return rec;
    }

    /// <summary>根据全队名单决定联机天赋开不开。每台电脑按同一份名单算，结论一样。</summary>
    private static void DecideCoop(RunState state, ActiveRunRecord rec)
    {
        var mode = ModeOffReason(state);
        var ids = state.Players.Select(Who.NetIdOf).ToList();
        var ready = mode.Length == 0 && ids.All(id => id.Length > 0) && CoopCodec.AllReady(ids, rec.Coop, ModEntry.Version);
        var me = rec.CoopEntryFor(Who.NetIdOf(LocalPlayer(state)));
        rec.CoopOn = ready;
        rec.TalentsOn = ready && me is { Enabled: true };
        if (me != null) rec.Levels = new Dictionary<string, int>(me.Levels);
        if (rec.TalentsOn) rec.OffReason = "";
        else if (!ready) rec.OffReason = mode.Length > 0 ? mode : CoopMissingReason(ids, rec);
        else rec.OffReason = "选角时关闭了传承效果";
    }

    private static string CoopMissingReason(List<string> ids, ActiveRunRecord rec)
    {
        if (ids.Any(id => id.Length == 0)) return "读不到队友的联机编号";
        var missing = ids.Count(id => rec.CoopEntryFor(id) == null);
        if (missing > 0) return $"有 {missing} 名队友没装传承 MOD，或者还没收到他的天赋";
        if (rec.Coop.Any(e => e.ModVersion != ModEntry.Version)) return "队友的传承 MOD 版本和你不一样";
        return "联机名单不完整";
    }

    /// <summary>用房主定下的名单（所有人都以它为准）。</summary>
    private static void AdoptHostRoster(RunState state, ActiveRunRecord rec, List<CoopEntry> entries)
    {
        var mine = CoopCodec.Hash(rec.Coop);
        var host = CoopCodec.Hash(entries);
        rec.Coop = entries;
        rec.CoopFinal = true;
        DecideCoop(state, rec);
        LegacyStore.Save();
        ModEntry.Log.Info($"Coop: using the host's roster for run {rec.RunKey} (mine {mine}, host {host}); talents {(rec.CoopOn ? "on" : "off")}");
        if (rec.CoopStartDone && mine != host)
            ModEntry.Log.Warn("Coop: the host's roster differs from mine and arrived after the start bonuses; this run may desync");
    }

    /// <summary>收到房主发来的名单。</summary>
    internal static void OnHostRoster(string key, List<CoopEntry> entries)
    {
        var rec = Active;
        var state = LiveState();
        if (rec == null || state == null || !rec.Multiplayer || rec.RunKey != key || CoopSync.IsHost()) return;
        if (rec.CoopFinal && CoopCodec.Hash(rec.Coop) == CoopCodec.Hash(entries)) return;
        AdoptHostRoster(state, rec, entries);
    }

    /// <summary>发开局奖励前：如果房主的名单已经到了，就用房主的。</summary>
    internal static void UseHostRosterIfAny(RunState state, ActiveRunRecord rec)
    {
        if (!rec.CoopFinal && CoopSync.TryHostRoster(rec.RunKey, out var entries)) AdoptHostRoster(state, rec, entries);
    }

    private static void LogCoop(ActiveRunRecord rec, string what)
    {
        ModEntry.Log.Info($"{what} {rec.RunKey}: host={CoopSync.IsHost()}, me={CoopSync.MyNetId()}, talents {(rec.CoopOn ? "on" : "off (" + rec.OffReason + ")")}, " +
                          $"roster hash {CoopCodec.Hash(rec.Coop)}, final={rec.CoopFinal}");
        foreach (var e in rec.Coop)
            ModEntry.Log.Info($"  player {e.NetId}: SpireLegacy {e.ModVersion}, enabled={e.Enabled}, talents=[{CoopCodec.EncodeLevels(e.Levels)}]");
    }

    private static ActiveRunRecord ResumeRun(RunState state, string key, ActiveRunRecord? rec)
    {
        if (rec == null)
        {
            var player = LocalPlayer(state);
            var coop = state.Players.Count() > 1;
            rec = new ActiveRunRecord
            {
                RunKey = key,
                Character = CharacterKeyOf(player?.Character),
                Multiplayer = coop,
                TalentsOn = false,
                OffReason = coop ? "这台电脑上没有这一局的联机名单" : "这局开始时还没有装传承 MOD",
                StartedUtc = DateTime.UtcNow.ToString("o"),
                Confirmed = true,
                CoopStartDone = true,
            };
            LegacyStore.PutRun(rec);
            LegacyStore.Save();
            ModEntry.Log.Info($"Continuing run {key} that has no legacy record; talents off for this run");
            if (coop && CoopSync.TryHostRoster(key, out var hostRoster))
            {
                AdoptHostRoster(state, rec, hostRoster);
            }
            else if (!coop)
            {
                LgUi.Delay(2.5, () => LgUi.Toast("尖塔传承：这局开始时还没装 MOD，本局天赋不生效，结束时照常结算余烬", 6));
            }

            return rec;
        }

        if (rec.Multiplayer)
        {
            // 读联机存档：房主再发一次全队名单（队友的电脑上万一没有记录，可以用房主的）
            CoopSync.PublishRoster(key, rec.Coop);
            LogCoop(rec, "Continuing co-op run");
            return rec;
        }

        if (!rec.Confirmed && rec.Steps.Any(s => s.Done))
        {
            Verify(state, rec);
            LegacyStore.Save();
        }

        var pending = rec.Steps.Count(s => !s.Done);
        ModEntry.Log.Info($"Continuing run {key}: talents={(rec.TalentsOn ? "on" : "off")}, pending steps={pending}");
        if (rec.TalentsOn && pending > 0)
            LgUi.Delay(2.5, () => LgUi.Toast($"尖塔传承：还有 {pending} 项开局奖励没领，进入下一个非战斗房间时弹出", 6));
        return rec;
    }

    private static void ApplyInstant(Player player, ActiveRunRecord rec, List<string> gains)
    {
        var gold = Talents.StashGold[Math.Min(rec.Level(Talents.Stash), Talents.StashGold.Length - 1)];
        if (gold > 0)
        {
            ModEntry.Safe("bonus gold", () =>
            {
                player.Gold += gold;
                gains.Add($"金币 +{gold}");
            });
        }

        var hp = Talents.ToughHp[Math.Min(rec.Level(Talents.Tough), Talents.ToughHp.Length - 1)];
        if (hp > 0)
        {
            TaskHelper.RunSafely(ModEntry.SafeAsync("bonus max hp", () => AddMaxHp(player, hp)));
            gains.Add($"最大生命 +{hp}");
        }

        if (rec.Level(Talents.Pouch) > 0)
        {
            ModEntry.Safe("bonus potion slot", () =>
            {
                player.AddToMaxPotionCount(1);
                gains.Add("药水栏 +1");
            });
        }
    }

    private static async Task AddMaxHp(Player player, int amount)
    {
        var creature = player.Creature;
        var max = creature.MaxHp;
        var current = creature.CurrentHp;
        await CreatureCmd.SetMaxHp(creature, max + amount);
        await CreatureCmd.SetCurrentHp(creature, current + amount);
    }

    private static void QueueSteps(ActiveRunRecord rec)
    {
        if (rec.Level(Talents.Medkit) > 0) rec.Steps.Add(new StartStep { Kind = "potion" });
        if (rec.Level(Talents.Heirloom) > 0) rec.Steps.Add(new StartStep { Kind = "relic" });
        if (rec.Level(Talents.Specialty(rec.Character)) > 0) rec.Steps.Add(new StartStep { Kind = "card" });
        var upgrades = Talents.ReviewUpgrades[Math.Min(rec.Level(Talents.Review), Talents.ReviewUpgrades.Length - 1)];
        if (upgrades > 0) rec.Steps.Add(new StartStep { Kind = "upgrade", Amount = upgrades });
    }

    /// <summary>
    /// 读档时核对：做过的开局选择，如果游戏存档里其实没有（比如做完马上退出了），就重新排队。
    /// </summary>
    private static void Verify(RunState state, ActiveRunRecord rec)
    {
        var player = LocalPlayer(state);
        if (player == null) return;
        foreach (var s in rec.Steps.Where(s => s.Done && !s.Failed && s.Detail.Length > 0))
        {
            bool ok;
            try
            {
                ok = s.Kind switch
                {
                    "relic" => player.Relics.Any(r => Compat.IdOf(r) == s.Detail),
                    "card" => CountCards(player, s.Detail) >= s.CountBefore + 1,
                    "remove" => CountCards(player, s.Detail) <= s.CountBefore - 1,
                    "upgrade" => UpgradesStillThere(player, s),
                    "potion" => HasPotion(player, s.Detail),
                    _ => true,
                };
            }
            catch (Exception e)
            {
                ModEntry.Log.Warn($"Verify {s.Kind} failed: {e.Message}");
                ok = true;
            }

            if (ok) continue;
            ModEntry.Log.Info($"Start step {s.Kind} ({s.Detail}) is not in the loaded save; queueing it again");
            s.Done = false;
            s.Detail = "";
            s.Chosen = 0;
        }
    }

    private static bool UpgradesStillThere(Player player, StartStep s)
    {
        if (s.CountBefore < 0) return true; // 开局时就读不到升级信息：不核对
        var now = CountUpgraded(player);
        return now < 0 || now >= s.CountBefore + s.Chosen;
    }

    internal static int CountCards(Player player, string id) =>
        player.Deck.Cards.Count(c => Compat.IdOf(c) == id);

    /// <summary>牌组里所有牌的升级次数之和；读不到时返回 -1（表示无法核对）。</summary>
    internal static int CountUpgraded(Player player)
    {
        var total = 0;
        foreach (var c in player.Deck.Cards)
        {
            var level = Compat.Prop(c, "CurrentUpgradeLevel");
            if (level != null)
            {
                total += Convert.ToInt32(level);
                continue;
            }

            if (Compat.Prop(c, "IsUpgraded") is bool up)
            {
                if (up) total++;
                continue;
            }

            return -1;
        }

        return total;
    }

    internal static bool HasPotion(Player player, string id)
    {
        for (var i = 0; i < player.MaxPotionCount; i++)
        {
            var p = player.GetPotionAtSlotIndex(i);
            if (p != null && Compat.IdOf(p) == id) return true;
        }

        return false;
    }

    // ---------- 需要玩家选择的开局奖励 ----------

    private static void ScheduleSteps(double delay)
    {
        if (_stepsScheduled || _stepsRunning) return;
        _stepsScheduled = true;
        LgUi.Delay(delay, () =>
        {
            _stepsScheduled = false;
            TaskHelper.RunSafely(ModEntry.SafeAsync("start choices", RunPendingSteps));
        });
    }

    /// <summary>老主顾的赠品：每局第一次进商店，从 3 张非稀有牌里免费选 1 张。</summary>
    private static void SchedulePatron()
    {
        LgUi.Delay(1.8, () => TaskHelper.RunSafely(ModEntry.SafeAsync("patron gift", async () =>
        {
            for (var i = 0; i < 20 && ScreenBusy(); i++) await LgUi.Wait(1.0);
            var state = LiveState();
            var rec = Active;
            var player = LocalPlayer(state);
            if (state == null || rec == null || player == null || rec.FlagsFor("local").PatronUsed || Compat.InCombat()) return;
            rec.FlagsFor("local").PatronUsed = true;
            LegacyStore.Save();
            await StartChoices.PatronGift(state, player);
        })));
    }

    private static bool ScreenBusy()
    {
        if (Compat.MapOpen()) return true;
        var top = Compat.TopOverlay();
        if (top == null) return false;
        var n = top.GetType().Name;
        return top is NDeckCardSelectScreen || top is NChooseARelicSelection ||
               n.Contains("Reward") || n.Contains("Select") || n.Contains("Choose");
    }

    private static async Task RunPendingSteps()
    {
        if (_stepsRunning) return;
        _stepsRunning = true;
        try
        {
            var waited = 0;
            while (true)
            {
                var state = LiveState();
                var rec = state == null ? null : LegacyStore.FindRun(KeyOf(state));
                if (state == null || rec == null || !rec.TalentsOn) return;

                var step = rec.Steps.FirstOrDefault(s => !s.Done);
                if (step == null) return;
                if (Compat.InCombat()) return;

                if (ScreenBusy())
                {
                    if (++waited > 20)
                    {
                        ModEntry.Log.Info("Screen stayed busy; start choices will retry in the next calm room");
                        return;
                    }

                    await LgUi.Wait(1.0);
                    continue;
                }

                var player = LocalPlayer(state);
                if (player == null) return;

                try
                {
                    await StartChoices.Run(step, state, player);
                }
                catch (Exception e)
                {
                    step.Failed = true;
                    ModEntry.Log.Error($"Start step {step.Kind} failed: {e}");
                    LgUi.Toast($"尖塔传承：「{StartChoices.StepName(step)}」发放失败，请把游戏日志发给作者");
                }

                step.Done = true;
                rec.StepsFloor = Floor(state);
                rec.Confirmed = false;
                LegacyStore.Save();

                if (rec.Steps.All(s => s.Done))
                {
                    LgUi.Toast("尖塔传承：开局奖励已全部领取");
                    return;
                }

                await LgUi.Wait(0.6);
            }
        }
        finally
        {
            _stepsRunning = false;
        }
    }
}
