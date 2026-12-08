using System.Reflection;

namespace SpireLegacy;

/// <summary>
/// 需要玩家动手的开局奖励：应急药囊、传家之宝、专长、精简、温故。
/// 都使用游戏自带的选择界面。
/// </summary>
internal static class StartChoices
{
    public static string StepName(StartStep s) => s.Kind switch
    {
        "potion" => "应急药囊",
        "relic" => "传家之宝",
        "card" => "专长",
        "remove" => "精简",
        "upgrade" => "温故",
        _ => s.Kind,
    };

    public static async Task Run(StartStep step, RunState state, Player player)
    {
        ModEntry.Log.Info($"Running start step {step.Kind}");
        switch (step.Kind)
        {
            case "potion":
                await GivePotion(step, state, player);
                break;
            case "relic":
                await ChooseRelic(step, state, player);
                break;
            case "card":
                await ChooseCard(step, state, player);
                break;
            case "remove":
                await RemoveBasic(step, player);
                break;
            case "upgrade":
                await UpgradeBasics(step, player);
                break;
            default:
                ModEntry.Log.Warn($"Unknown start step {step.Kind}");
                break;
        }
    }

    // ---------- 应急药囊：随机 1 瓶药水 ----------

    private static async Task GivePotion(StartStep step, RunState state, Player player)
    {
        if (!player.HasOpenPotionSlots)
        {
            LgUi.Toast("传承·应急药囊：药水栏已满，这次没有发放");
            return;
        }

        var pool = PotionCandidates(state, player);
        if (pool.Count == 0)
        {
            ModEntry.Log.Warn("No potion candidates");
            LgUi.Toast("传承·应急药囊：没找到可用的药水");
            return;
        }

        var rng = Compat.StableRandom(RunFlow.KeyOf(state), "potion");
        var potion = pool[rng.Next(pool.Count)];
        await PotionCmd.TryToProcure(potion.ToMutable(), player);
        step.Detail = Compat.IdOf(potion);
        LgUi.Toast($"传承·应急药囊：获得药水「{Compat.NameOf(potion)}」");
    }

    private static List<PotionModel> PotionCandidates(RunState state, Player player, bool coop = false)
    {
        var all = Compat.FromPools<PotionModel>(Compat.ModelDbCollection("AllSharedPotionPools"), "AllPotions");
        all.AddRange(Compat.FromPools<PotionModel>(new[] { Compat.Prop(player.Character, "PotionPool") }, "AllPotions"));
        if (all.Count == 0) all = ModelDb.AllPotions.ToList();

        var good = all
            .Where(p => Compat.RarityOf(p) is "Common" or "Uncommon")
            .GroupBy(Compat.IdOf).Select(g => g.First())
            .ToList();
        // 联机：不按本机解锁情况筛选，并按编号排好，保证每台电脑的候选完全一样
        if (coop) return good.OrderBy(Compat.IdOf, StringComparer.Ordinal).ToList();
        var allowed = good.Where(p => Compat.Allowed(p, state)).ToList();
        return allowed.Count > 0 ? allowed : good;
    }

    // ---------- 传家之宝：3 个随机普通遗物选 1 ----------

    private static async Task ChooseRelic(StartStep step, RunState state, Player player)
    {
        var pool = RelicCandidates(state, player);
        if (pool.Count == 0)
        {
            ModEntry.Log.Warn("No relic candidates");
            LgUi.Toast("传承·传家之宝：没找到可用的普通遗物");
            return;
        }

        var rng = Compat.StableRandom(RunFlow.KeyOf(state), "relic");
        var picks = pool.OrderBy(_ => rng.Next()).Take(3).ToList();
        LgUi.Toast("传承·传家之宝：从 3 个普通遗物中选 1 个");

        RelicModel? chosen = null;
        var screen = NChooseARelicSelection.ShowScreen((IReadOnlyList<RelicModel>)picks);
        if (screen != null)
        {
            var selected = await screen.RelicsSelected();
            chosen = selected?.FirstOrDefault(r => r != null);
            await Task.Yield();
        }
        else
        {
            chosen = picks[rng.Next(picks.Count)];
            ModEntry.Log.Warn("Relic choice screen unavailable; picked one at random");
        }

        if (chosen == null)
        {
            LgUi.Toast("传承·传家之宝：跳过了");
            return;
        }

        await RelicCmd.Obtain(chosen.ToMutable(), player, -1);
        step.Detail = Compat.IdOf(chosen);
        LgUi.Toast($"传承·传家之宝：获得遗物「{Compat.NameOf(chosen)}」");
    }

    private static List<RelicModel> RelicCandidates(RunState state, Player player, bool coop = false)
    {
        var all = Compat.FromPools<RelicModel>(Compat.ModelDbCollection("AllSharedRelicPools"), "AllRelics");
        all.AddRange(Compat.FromPools<RelicModel>(new[] { Compat.Prop(player.Character, "RelicPool") }, "AllRelics"));
        if (all.Count == 0) all = ModelDb.AllRelics.ToList();

        var owned = new HashSet<string>(player.Relics.Select(Compat.IdOf));
        var commons = all
            .Where(r => Compat.RarityOf(r) == "Common" && !owned.Contains(Compat.IdOf(r)))
            .GroupBy(Compat.IdOf).Select(g => g.First())
            .ToList();
        if (coop) return commons.OrderBy(Compat.IdOf, StringComparer.Ordinal).ToList();
        var allowed = commons.Where(r => Compat.Allowed(r, state)).ToList();
        return allowed.Count > 0 ? allowed : commons;
    }

    // ---------- 专长：3 张本角色普通牌选 1 ----------

    private static async Task ChooseCard(StartStep step, RunState state, Player player)
    {
        var pool = CardCandidates(state, player, false);
        if (pool.Count == 0)
        {
            ModEntry.Log.Warn("No card candidates");
            LgUi.Toast("传承·专长：没找到可用的普通牌");
            return;
        }

        var rng = Compat.StableRandom(RunFlow.KeyOf(state), "card");
        var picks = pool.OrderBy(_ => rng.Next()).Take(3).ToList();
        var offered = picks.Select(c => state.CreateCard(c.CanonicalInstance, player)).ToList();
        var charName = Talents.CharacterName(RunFlow.CharacterKeyOf(player.Character));
        LgUi.Toast($"传承·专长：从 3 张{charName}普通牌中选 1 张加入牌组（可以跳过）");

        var (shown, chosen) = await ChooseOneCard(offered, player);
        if (!shown)
        {
            chosen = offered[rng.Next(offered.Count)];
            ModEntry.Log.Warn("Card choice screen unavailable; picked one at random");
        }

        foreach (var c in offered)
        {
            if (!ReferenceEquals(c, chosen)) Forget(state, c);
        }

        if (chosen == null)
        {
            LgUi.Toast("传承·专长：跳过了");
            return;
        }

        var id = Compat.IdOf(chosen);
        step.CountBefore = RunFlow.CountCards(player, id);
        var result = await CardPileCmd.Add(chosen, PileType.Deck);
        CardCmd.PreviewCardPileAdd(result);
        step.Detail = id;
        LgUi.Toast($"传承·专长：「{Compat.NameOf(chosen)}」加入牌组");
    }

    /// <summary>老主顾的赠品：从 3 张本角色的普通/罕见牌里免费选 1 张（可以跳过）。</summary>
    public static async Task PatronGift(RunState state, Player player)
    {
        var pool = CardCandidates(state, player, false, "Common", "Uncommon");
        if (pool.Count == 0)
        {
            LgUi.Toast("传承·老主顾的赠品：没找到可用的牌");
            return;
        }

        var rng = Compat.StableRandom(RunFlow.KeyOf(state), "patron");
        var offered = pool.OrderBy(_ => rng.Next()).Take(3).Select(c => state.CreateCard(c.CanonicalInstance, player)).ToList();
        LgUi.Toast("传承·老主顾的赠品：老板送你一张牌，从 3 张里选 1 张（可以跳过）");
        var (shown, chosen) = await ChooseOneCard(offered, player);
        if (!shown) chosen = offered[rng.Next(offered.Count)];
        foreach (var c in offered)
        {
            if (!ReferenceEquals(c, chosen)) Forget(state, c);
        }

        if (chosen == null) return;
        var result = await CardPileCmd.Add(chosen, PileType.Deck);
        CardCmd.PreviewCardPileAdd(result);
        LgUi.Toast($"传承·老主顾的赠品：「{Compat.NameOf(chosen)}」加入牌组");
    }

    private static List<CardModel> CardCandidates(RunState state, Player player, bool coop, params string[] rarities)
    {
        if (rarities.Length == 0) rarities = new[] { "Common" };
        var pool = Compat.Prop(player.Character, "CardPool");
        List<CardModel> cards;
        if (pool != null)
        {
            cards = ModelDb.AllCards.Where(c => Equals(Compat.Prop(c, "Pool"), pool)).ToList();
            if (cards.Count == 0) cards = Compat.Items(Compat.Prop(pool, "AllCards")).OfType<CardModel>().ToList();
        }
        else
        {
            cards = new List<CardModel>();
        }

        var commons = cards
            .Where(c => rarities.Contains(Compat.RarityOf(c)))
            .GroupBy(Compat.IdOf).Select(g => g.First())
            .ToList();
        if (coop) return commons.OrderBy(Compat.IdOf, StringComparer.Ordinal).ToList();
        var allowed = commons.Where(c => Compat.Allowed(c, state)).ToList();
        return allowed.Count >= 3 ? allowed : commons;
    }

    /// <summary>
    /// 用游戏的“三选一卡牌”界面让玩家选。
    /// 返回 (界面是否成功显示, 选中的牌；跳过时为 null)。
    /// </summary>
    private static async Task<(bool shown, CardModel? chosen)> ChooseOneCard(List<CardModel> cards, Player player)
    {
        var methods = typeof(CardSelectCmd)
            .GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)
            .Where(m => m.Name == "FromChooseACardScreen" && !m.IsGenericMethodDefinition)
            .OrderBy(m => m.GetParameters().Length)
            .ToList();

        foreach (var m in methods)
        {
            var ps = m.GetParameters();
            var args = new object?[ps.Length];
            var ok = true;
            for (var i = 0; i < ps.Length && ok; i++)
            {
                var p = ps[i];
                var t = p.ParameterType;
                var name = p.Name ?? "";
                if (t.IsAssignableFrom(typeof(BlockingPlayerChoiceContext))) args[i] = new BlockingPlayerChoiceContext();
                else if (t.IsAssignableFrom(typeof(List<CardModel>))) args[i] = cards;
                else if (t.IsAssignableFrom(typeof(Player))) args[i] = player;
                else if (t == typeof(bool)) args[i] = name.Contains("skip", StringComparison.OrdinalIgnoreCase) || (p.HasDefaultValue && p.DefaultValue is true);
                else if (p.HasDefaultValue) args[i] = p.DefaultValue;
                else if (!t.IsValueType) args[i] = null;
                else ok = false;
            }

            if (!ok) continue;

            object? result;
            try
            {
                result = m.Invoke(null, args);
            }
            catch (Exception e)
            {
                ModEntry.Log.Warn($"FromChooseACardScreen({ps.Length} args) failed: {e.GetBaseException().Message}");
                continue;
            }

            if (result is not Task task) continue;
            try
            {
                await task;
            }
            catch (Exception e)
            {
                ModEntry.Log.Warn($"Card choice screen failed: {e.GetBaseException().Message}");
                return (false, null);
            }

            var chosen = task.GetType().GetProperty("Result")?.GetValue(task) as CardModel;
            await Task.Yield();
            return (true, chosen);
        }

        return (false, null);
    }

    // ---------- 联机：自动选（用这一局的种子 + 玩家编号算随机数，每台电脑算出来一样） ----------

    internal static PotionModel? AutoPotion(RunState state, Player player, System.Random rng)
    {
        var pool = PotionCandidates(state, player, coop: true);
        return pool.Count == 0 ? null : pool[rng.Next(pool.Count)];
    }

    internal static RelicModel? AutoRelic(RunState state, Player player, System.Random rng)
    {
        var pool = RelicCandidates(state, player, coop: true);
        return pool.Count == 0 ? null : pool[rng.Next(pool.Count)];
    }

    internal static CardModel? AutoCard(RunState state, Player player, System.Random rng, params string[] rarities)
    {
        var pool = CardCandidates(state, player, true, rarities);
        return pool.Count == 0 ? null : pool[rng.Next(pool.Count)];
    }

    /// <summary>精简：优先移除一张基础打击，没有就移除基础防御。</summary>
    internal static CardModel? AutoRemoveTarget(Player player)
    {
        var basics = player.Deck.Cards.Where(c => Compat.RarityOf(c) == "Basic").ToList();
        return basics.FirstOrDefault(c => Compat.IdOf(c).ToUpperInvariant().Contains("STRIKE"))
               ?? basics.FirstOrDefault(c => Compat.IdOf(c).ToUpperInvariant().Contains("DEFEND"))
               ?? basics.FirstOrDefault();
    }

    /// <summary>温故：在能升级的初始牌里随机挑几张。</summary>
    internal static List<CardModel> AutoUpgradeTargets(Player player, int count, System.Random rng)
    {
        var candidates = player.Deck.Cards.Where(c => Compat.RarityOf(c) == "Basic" && c.IsUpgradable).ToList();
        return candidates
            .Select(c => (card: c, key: rng.Next()))
            .ToList()
            .OrderBy(x => x.key)
            .Take(count)
            .Select(x => x.card)
            .ToList();
    }

    private static void Forget(RunState state, CardModel card)
    {
        try
        {
            if (state.ContainsCard(card)) state.RemoveCard(card);
        }
        catch (Exception e)
        {
            ModEntry.Log.Warn($"Could not discard offered card: {e.Message}");
        }
    }

    // ---------- 精简：移除 1 张基础打击或防御 ----------

    private static async Task RemoveBasic(StartStep step, Player player)
    {
        var basics = player.Deck.Cards.Where(c => Compat.RarityOf(c) == "Basic").ToList();
        var candidates = basics.Where(c =>
        {
            var id = Compat.IdOf(c).ToUpperInvariant();
            return id.Contains("STRIKE") || id.Contains("DEFEND");
        }).ToList();
        if (candidates.Count == 0) candidates = basics;
        if (candidates.Count == 0)
        {
            LgUi.Toast("传承·精简：牌组里没有基础牌了");
            return;
        }

        LgUi.Toast("传承·精简：从牌组移除 1 张基础打击或防御");
        var selected = await PickFromDeck(candidates, CardSelectorPrefs.RemoveSelectionPrompt, 1);
        if (selected.Count == 0) return;

        step.Detail = Compat.IdOf(selected[0]);
        step.CountBefore = RunFlow.CountCards(player, step.Detail);
        await CardPileCmd.RemoveFromDeck((IReadOnlyList<CardModel>)selected, true);
    }

    // ---------- 温故：升级 1~2 张初始牌 ----------

    private static async Task UpgradeBasics(StartStep step, Player player)
    {
        var candidates = player.Deck.Cards
            .Where(c => Compat.RarityOf(c) == "Basic" && c.IsUpgradable)
            .ToList();
        if (candidates.Count == 0)
        {
            LgUi.Toast("传承·温故：没有可以升级的初始牌");
            return;
        }

        var n = Math.Min(Math.Max(1, step.Amount), candidates.Count);
        LgUi.Toast($"传承·温故：选 {n} 张初始牌升级");
        step.CountBefore = RunFlow.CountUpgraded(player);
        var selected = await PickFromDeck(candidates, CardSelectorPrefs.UpgradeSelectionPrompt, n);
        if (selected.Count == 0) return;

        CardCmd.Upgrade(selected, CardPreviewStyle.HorizontalLayout);
        step.Chosen = selected.Count;
        step.Detail = string.Join(",", selected.Select(Compat.IdOf));
    }

    /// <summary>打开游戏的“从牌组里选牌”界面，必须选满 count 张。</summary>
    private static async Task<List<CardModel>> PickFromDeck(List<CardModel> candidates, LocString prompt, int count)
    {
        var prefs = new CardSelectorPrefs(prompt, count, count)
        {
            Cancelable = false,
            RequireManualConfirmation = true,
        };

        var stack = NOverlayStack.Instance;
        var screen = NDeckCardSelectScreen.Create((IReadOnlyList<CardModel>)candidates, prefs);
        if (stack == null || screen == null)
        {
            ModEntry.Log.Warn("Card select screen unavailable");
            return new List<CardModel>();
        }

        stack.Push((IOverlayScreen)screen);
        var picked = await screen.CardsSelected();
        var selected = (picked ?? Enumerable.Empty<CardModel>()).Where(c => c != null).Distinct().ToList();
        await Task.Yield();
        return selected;
    }
}
