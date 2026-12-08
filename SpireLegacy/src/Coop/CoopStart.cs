using System.Reflection;

namespace SpireLegacy;

/// <summary>
/// 联机时的开局奖励和老主顾的赠品。
/// 单人时这些要玩家自己在界面里选；联机时别人的电脑没法知道你选了什么，所以改成“自动选”：
/// 用这一局的种子 + 玩家编号算随机数，每台电脑算出来一样，在游戏“进入房间”的流程里给全队按顺序一起发。
/// </summary>
internal static class CoopStart
{
    /// <summary>游戏的“进入房间”钩子：联机新开的局在第一个房间发开局奖励；进商店时发老主顾的赠品。</summary>
    internal static Func<Task>? OnRoomEnteredHook(MethodBase m, object?[] args)
    {
        var state = RunFlow.LiveState();
        if (state == null) return null;
        var rec = RunFlow.Ensure(state);
        if (rec == null || !rec.Multiplayer) return null;
        var room = args.OfType<AbstractRoom>().FirstOrDefault();
        Func<Task>? work = null;
        if (!rec.CoopStartDone && RunFlow.Floor(state) <= 1) work = () => StartBonuses(state, rec);
        if (Compat.RoomKind(room) == "Shop") work = TalentEffects.Combine(work, () => PatronGifts(state, rec));
        return work;
    }

    private static async Task StartBonuses(RunState state, ActiveRunRecord rec)
    {
        if (rec.CoopStartDone) return;
        // 房主：再发一次名单（万一队友刚才还没接上联机通道）
        if (CoopSync.IsHost()) CoopSync.PublishRoster(rec.RunKey, rec.Coop);
        // 队友：先等房主的名单（最多 8 秒），保证大家按同一份发
        else if (!rec.CoopFinal)
        {
            if (!await CoopSync.WaitForHostRoster(rec.RunKey, 8))
                ModEntry.Log.Warn("Coop: no roster from the host after 8 s; using my own (the run may desync if they differ)");
            RunFlow.UseHostRosterIfAny(state, rec);
        }

        if (rec.CoopStartDone) return;
        rec.CoopStartDone = true;
        LegacyStore.Save();
        ModEntry.Log.Info($"Coop start bonuses: talents {(rec.CoopOn ? "on" : "off")}, roster hash {CoopCodec.Hash(rec.Coop)}");
        if (!rec.CoopOn) return;

        foreach (var p in Who.Players())
        {
            var levels = Who.LevelsOf(p);
            if (levels == null) continue;
            try
            {
                await GiveStart(state, p, levels);
            }
            catch (Exception e)
            {
                ModEntry.Log.Error($"Coop start bonuses for player {Who.NetIdOf(p)} failed: {e}");
            }
        }
    }

    private static async Task GiveStart(RunState state, Player p, IReadOnlyDictionary<string, int> levels)
    {
        var key = RunFlow.KeyOf(state);
        var id = Who.NetIdOf(p);
        var ch = Who.CharOf(p);
        var local = Who.IsLocal(p);
        var got = new List<string>();
        int L(string talent) => Talents.LevelIn(levels, talent);

        var gold = Talents.StashGold[Math.Min(L(Talents.Stash), Talents.StashGold.Length - 1)];
        if (gold > 0)
        {
            await Cmds.Gold(p, gold);
            got.Add($"金币 +{gold}");
        }

        var hp = Talents.ToughHp[Math.Min(L(Talents.Tough), Talents.ToughHp.Length - 1)];
        if (hp > 0)
        {
            await Cmds.MaxHp(p, hp);
            got.Add($"最大生命 +{hp}");
        }

        if (L(Talents.Pouch) > 0)
        {
            await Cmds.PotionSlots(p, 1);
            got.Add("药水栏 +1");
        }

        if (L(Talents.Medkit) > 0)
        {
            var potion = StartChoices.AutoPotion(state, p, Compat.StableRandom(key, "coop-potion:" + id));
            if (potion != null && p.HasOpenPotionSlots)
            {
                await PotionCmd.TryToProcure(potion.ToMutable(), p);
                got.Add($"药水「{Compat.NameOf(potion)}」");
            }
        }

        if (L(Talents.Heirloom) > 0)
        {
            var relic = StartChoices.AutoRelic(state, p, Compat.StableRandom(key, "coop-relic:" + id));
            if (relic != null)
            {
                await RelicCmd.Obtain(relic.ToMutable(), p, -1);
                got.Add($"遗物「{Compat.NameOf(relic)}」");
            }
        }

        if (L(Talents.Specialty(ch)) > 0)
        {
            var card = StartChoices.AutoCard(state, p, Compat.StableRandom(key, "coop-card:" + id), "Common");
            if (card != null)
            {
                var created = state.CreateCard(card.CanonicalInstance, p);
                var result = await CardPileCmd.Add(created, PileType.Deck);
                if (local) CardCmd.PreviewCardPileAdd(result);
                got.Add($"新牌「{Compat.NameOf(card)}」");
            }
        }

        if (L(Talents.Slim(ch)) > 0)
        {
            var basic = StartChoices.AutoRemoveTarget(p);
            if (basic != null)
            {
                var name = Compat.NameOf(basic);
                await CardPileCmd.RemoveFromDeck(new List<CardModel> { basic }, local);
                got.Add($"移除「{name}」");
            }
        }

        var upgrades = Talents.ReviewUpgrades[Math.Min(L(Talents.Review), Talents.ReviewUpgrades.Length - 1)];
        if (upgrades > 0)
        {
            var list = StartChoices.AutoUpgradeTargets(p, upgrades, Compat.StableRandom(key, "coop-upgrade:" + id));
            if (list.Count > 0)
            {
                CardCmd.Upgrade(list, CardPreviewStyle.HorizontalLayout);
                got.Add($"升级 {list.Count} 张初始牌");
            }
        }

        ModEntry.Log.Info($"Coop start bonuses for player {id} ({ch}): {string.Join(", ", got)}");
        if (local && got.Count > 0) LgUi.Toast("传承（联机）开局奖励：" + string.Join("，", got), 8);
    }

    private static async Task PatronGifts(RunState state, ActiveRunRecord rec)
    {
        if (!rec.CoopOn) return;
        foreach (var p in Who.Players())
        {
            if (Who.Level(p, "wealth.patron") <= 0) continue;
            var flags = Who.FlagsOf(p);
            if (flags == null || flags.PatronUsed) continue;
            flags.PatronUsed = true;
            LegacyStore.Save();
            var id = Who.NetIdOf(p);
            var card = StartChoices.AutoCard(state, p, Compat.StableRandom(RunFlow.KeyOf(state), "coop-patron:" + id), "Common", "Uncommon");
            if (card == null) continue;
            var created = state.CreateCard(card.CanonicalInstance, p);
            var result = await CardPileCmd.Add(created, PileType.Deck);
            ModEntry.Log.Info($"Coop patron gift for player {id}: {Compat.IdOf(card)}");
            if (!Who.IsLocal(p)) continue;
            CardCmd.PreviewCardPileAdd(result);
            LgUi.Toast($"传承·老主顾的赠品（联机自动选）：「{Compat.NameOf(card)}」加入牌组", 6);
        }
    }
}
