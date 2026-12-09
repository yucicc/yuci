// 手写的接口替身：只为在没有游戏文件时检查 MOD 代码能否编译。
// 这里没有任何游戏代码，方法体全部是 throw。
#pragma warning disable CS1591
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace MegaCrit.Sts2.Core.Modding
{
    [AttributeUsage(AttributeTargets.Class)]
    public sealed class ModInitializerAttribute : Attribute
    {
        public ModInitializerAttribute(string methodName) { }
    }
}

namespace MegaCrit.Sts2.Core.Logging
{
    public enum LogType { Generic }

    public enum LogLevel { VeryDebug, Debug, Info, Warn, Error }

    public class Logger
    {
        public Logger(string name, LogType type) { }
        public void Info(string message, int skipFrames = 0) { }
        public void Warn(string message, int skipFrames = 0) { }
        public void Error(string message, int skipFrames = 0) { }
    }
}

namespace MegaCrit.Sts2.Core.Ids
{
    public class ModelId
    {
        public string Entry => throw null!;
    }
}

namespace MegaCrit.Sts2.Core.Models
{
    using MegaCrit.Sts2.Core.Ids;

    public abstract class AbstractModel
    {
        public ModelId Id => throw null!;
    }

    public class CardModel : AbstractModel
    {
        public CardModel CanonicalInstance => throw null!;
        public bool IsUpgradable => throw null!;
    }

    public class RelicModel : AbstractModel
    {
        public RelicModel ToMutable() => throw null!;
    }

    public class PotionModel : AbstractModel
    {
        public PotionModel ToMutable() => throw null!;
    }

    public class PowerModel : AbstractModel
    {
        public PowerModel ToMutable(int initialAmount = 0) => throw null!;
    }

    public class CharacterModel : AbstractModel { }

    public static class ModelDb
    {
        public static void Init() => throw null!;
        public static IEnumerable<CardModel> AllCards => throw null!;
        public static IEnumerable<RelicModel> AllRelics => throw null!;
        public static IEnumerable<PotionModel> AllPotions => throw null!;
        public static IEnumerable<PowerModel> AllPowers => throw null!;
    }
}

namespace MegaCrit.Sts2.Core.Entities.Creatures
{
    public class Creature
    {
        public int MaxHp => throw null!;
        public int CurrentHp => throw null!;
        public MegaCrit.Sts2.Core.Combat.CombatState? CombatState => throw null!;
    }
}

namespace MegaCrit.Sts2.Core.Entities.Cards
{
    using MegaCrit.Sts2.Core.Models;

    public enum PileType { None, Draw, Hand, Discard, Exhaust, Play, Deck }

    public class CardPile
    {
        public IReadOnlyList<CardModel> Cards => throw null!;
    }
}

namespace MegaCrit.Sts2.Core.Entities.Players
{
    using MegaCrit.Sts2.Core.Entities.Cards;
    using MegaCrit.Sts2.Core.Entities.Creatures;
    using MegaCrit.Sts2.Core.Models;

    public class Player
    {
        public int Gold { get; set; }
        public Creature Creature => throw null!;
        public CharacterModel Character => throw null!;
        public CardPile Deck => throw null!;
        public IReadOnlyList<RelicModel> Relics => throw null!;
        public int MaxPotionCount => throw null!;
        public bool HasOpenPotionSlots => throw null!;
        public PotionModel? GetPotionAtSlotIndex(int index) => throw null!;
        public void AddToMaxPotionCount(int amount) => throw null!;
    }
}

namespace MegaCrit.Sts2.Core.Context
{
    using MegaCrit.Sts2.Core.Entities.Players;

    public static class LocalContext
    {
        public static Player? GetMe(IEnumerable<Player> players) => throw null!;
    }
}

namespace MegaCrit.Sts2.Core.Saves
{
    public class SerializableRun { }
}

namespace MegaCrit.Sts2.Core.Rooms
{
    public abstract class AbstractRoom { }

    public class CombatRoom : AbstractRoom { }

    public enum RoomType { Unassigned, Monster, Elite, Boss, Treasure, Shop, Event, RestSite, Map }
}

namespace MegaCrit.Sts2.Core.Runs.History
{
    public class MapPointHistoryEntry { }
}

namespace MegaCrit.Sts2.Core.Random
{
    public class RunRngSet
    {
        public string StringSeed => throw null!;
    }
}

namespace MegaCrit.Sts2.Core.Runs
{
    using MegaCrit.Sts2.Core.Entities.Players;
    using MegaCrit.Sts2.Core.Models;
    using MegaCrit.Sts2.Core.Random;
    using MegaCrit.Sts2.Core.Runs.History;
    using MegaCrit.Sts2.Core.Saves;

    public class RunState
    {
        public IReadOnlyList<Player> Players => throw null!;
        public RunRngSet? Rng => throw null!;
        public int TotalFloor => throw null!;
        public int CurrentActIndex => throw null!;
        public int AscensionLevel => throw null!;
        public IReadOnlyList<IReadOnlyList<MapPointHistoryEntry>> MapPointHistory => throw null!;
        public CardModel CreateCard(CardModel canonical, Player owner) => throw null!;
        public bool ContainsCard(CardModel card) => throw null!;
        public void RemoveCard(CardModel card) => throw null!;
    }

    public class RunManager
    {
        public static RunManager? Instance => throw null!;
        public RunState? DebugOnlyGetState() => throw null!;
        public RunState Launch() => throw null!;
    }

    public static class RunHistoryUtilities
    {
        public static void CreateRunHistoryEntry(SerializableRun run, bool victory, bool isAbandoned) => throw null!;
    }
}

namespace MegaCrit.Sts2.Core.Hooks
{
    using MegaCrit.Sts2.Core.Rooms;

    public static class Hook
    {
        public static Task AfterRoomEntered(AbstractRoom room) => throw null!;
    }
}

namespace MegaCrit.Sts2.Core.Combat
{
    using MegaCrit.Sts2.Core.Rooms;

    public enum CombatSide { None, Player, Enemy }

    public class CombatState
    {
        public MegaCrit.Sts2.Core.Models.CardModel CreateCard(MegaCrit.Sts2.Core.Models.CardModel canonical, MegaCrit.Sts2.Core.Entities.Players.Player owner) => throw null!;
        public CombatSide CurrentSide => throw null!;
        public int RoundNumber => throw null!;
    }

    public class CombatManager
    {
        public static CombatManager? Instance => throw null!;
        public bool IsInProgress => throw null!;
        public Task SetUpCombat(CombatState state) => throw null!;
        public event Action<CombatState>? CombatSetUp;
        public event Action<CombatState>? TurnStarted;
        public event Action<CombatState>? TurnEnded;
        public CombatState? DebugOnlyGetState() => throw null!;
        public event Action<CombatRoom>? CombatEnded;
    }
}

namespace MegaCrit.Sts2.Core.GameActions.Multiplayer
{
    public abstract class PlayerChoiceContext { }

    public class BlockingPlayerChoiceContext : PlayerChoiceContext { }
}

namespace MegaCrit.Sts2.Core.Helpers
{
    public static class TaskHelper
    {
        public static void RunSafely(Task task) => throw null!;
    }
}

namespace MegaCrit.Sts2.Core.Localization
{
    public class LocString
    {
        public string GetFormattedText() => throw null!;
    }
}

namespace MegaCrit.Sts2.Core.CardSelection
{
    using MegaCrit.Sts2.Core.Localization;

    public class CardSelectorPrefs
    {
        public CardSelectorPrefs(LocString prompt, int minSelect, int maxSelect) { }
        public bool Cancelable { get; set; }
        public bool RequireManualConfirmation { get; set; }
        public static LocString RemoveSelectionPrompt => throw null!;
        public static LocString UpgradeSelectionPrompt => throw null!;
    }
}

namespace MegaCrit.Sts2.Core.Nodes.CommonUi
{
    public enum CardPreviewStyle { HorizontalLayout, GridLayout }
}

namespace MegaCrit.Sts2.Core.Commands
{
    using MegaCrit.Sts2.Core.Entities.Cards;
    using MegaCrit.Sts2.Core.Entities.Creatures;
    using MegaCrit.Sts2.Core.Entities.Players;
    using MegaCrit.Sts2.Core.GameActions.Multiplayer;
    using MegaCrit.Sts2.Core.Models;
    using MegaCrit.Sts2.Core.Nodes.CommonUi;

    public struct CardPileAddResult { }

    public static class PlayerCmd
    {
        public static Task GainGold(decimal amount, Player player) => throw null!;
        public static Task GainEnergy(decimal amount, Player player) => throw null!;
    }

    public static class CreatureCmd
    {
        public static Task SetMaxHp(Creature creature, decimal amount) => throw null!;
        public static Task SetCurrentHp(Creature creature, decimal amount) => throw null!;
    }

    public static class PotionCmd
    {
        public static Task<bool> TryToProcure(PotionModel potion, Player player) => throw null!;
    }

    public static class RelicCmd
    {
        public static Task<RelicModel> Obtain(RelicModel relic, Player player, int index = -1) => throw null!;
    }

    public static class CardPileCmd
    {
        public static Task<CardPileAddResult> Add(CardModel card, PileType pile, bool skipVisuals = false) => throw null!;
        public static Task RemoveFromDeck(IReadOnlyList<CardModel> cards, bool showPreview = true) => throw null!;
        public static Task AddGeneratedCardToCombat(CardModel card, PileType pile, Player player, bool addedByPlayer = true) => throw null!;
    }

    public static class CardCmd
    {
        public static void PreviewCardPileAdd(CardPileAddResult result) => throw null!;
        public static void Upgrade(IEnumerable<CardModel> cards, CardPreviewStyle style) => throw null!;
    }

    public static class PowerCmd
    {
        public static Task Apply(PlayerChoiceContext choiceContext, PowerModel power, Creature target, decimal amount,
            Creature? applier, CardModel? cardSource = null, bool silent = false) => throw null!;
    }

    public static class CardSelectCmd
    {
        public static Task<CardModel?> FromChooseACardScreen(PlayerChoiceContext context, IReadOnlyList<CardModel> cards,
            Player player, bool canSkip = false) => throw null!;
    }
}

namespace MegaCrit.Sts2.Core.Nodes.GodotExtensions
{
    public partial class NClickableControl : Godot.Control
    {
        public new class SignalName : Godot.Control.SignalName
        {
            public static readonly Godot.StringName Released = "Released";
        }
    }

    public partial class NButton : NClickableControl { }
}

namespace MegaCrit.Sts2.Core.Nodes.Screens.Overlays
{
    public interface IOverlayScreen { }

    public partial class NOverlayStack : Godot.Control
    {
        public static NOverlayStack? Instance => throw null!;
        public void Push(IOverlayScreen screen) => throw null!;
        public IOverlayScreen? Peek() => throw null!;
    }
}

namespace MegaCrit.Sts2.Core.Nodes.Screens.CardSelection
{
    using MegaCrit.Sts2.Core.CardSelection;
    using MegaCrit.Sts2.Core.Models;
    using MegaCrit.Sts2.Core.Nodes.Screens.Overlays;

    public partial class NDeckCardSelectScreen : Godot.Control, IOverlayScreen
    {
        public static NDeckCardSelectScreen Create(IReadOnlyList<CardModel> cards, CardSelectorPrefs prefs) => throw null!;
        public Task<IEnumerable<CardModel>> CardsSelected() => throw null!;
    }
}

namespace MegaCrit.Sts2.Core.Nodes.Screens
{
    using MegaCrit.Sts2.Core.Models;
    using MegaCrit.Sts2.Core.Nodes.Screens.Overlays;

    public partial class NChooseARelicSelection : Godot.Control, IOverlayScreen
    {
        public static NChooseARelicSelection? ShowScreen(IReadOnlyList<RelicModel> relics) => throw null!;
        public Task<IEnumerable<RelicModel>> RelicsSelected() => throw null!;
    }
}

namespace MegaCrit.Sts2.Core.Nodes.Screens.Map
{
    public partial class NMapScreen : Godot.Control
    {
        public static NMapScreen? Instance => throw null!;
        public bool IsOpen => throw null!;
    }
}

namespace MegaCrit.Sts2.Core.Nodes.Screens.MainMenu
{
    using MegaCrit.Sts2.Core.Nodes.GodotExtensions;

    public partial class NMainMenuTextButton : NButton
    {
        public Godot.Label? label;
    }

    public partial class NMainMenu : Godot.Control
    {
        public override void _Ready() => throw null!;
    }
}

namespace MegaCrit.Sts2.Core.Nodes.Screens.CharacterSelect
{
    public partial class NCharacterSelectScreen : Godot.Control
    {
        public void OnSubmenuOpened() => throw null!;
    }
}

// 联机消息（名字和写法来自公开的联机 MOD：HostResync、sts2_typing）
namespace MegaCrit.Sts2.Core.Multiplayer.Serialization
{
    public class PacketWriter
    {
        public void WriteByte(byte value) => throw null!;
        public void WriteInt(int value) => throw null!;
        public void WriteULong(ulong value) => throw null!;
        public void WriteString(string value) => throw null!;
    }

    public class PacketReader
    {
        public byte ReadByte() => throw null!;
        public int ReadInt() => throw null!;
        public ulong ReadULong() => throw null!;
        public string ReadString() => throw null!;
    }

    public interface IPacketSerializable
    {
        void Serialize(PacketWriter writer);
        void Deserialize(PacketReader reader);
    }
}

namespace MegaCrit.Sts2.Core.Multiplayer.Transport
{
    public enum NetTransferMode { Unreliable, Reliable }

    public interface INetMessage
    {
        bool ShouldBroadcast { get; }
        bool ShouldBuffer { get; }
        NetTransferMode Mode { get; }
        MegaCrit.Sts2.Core.Logging.LogLevel LogLevel { get; }
    }
}
