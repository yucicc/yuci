using System.Globalization;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace SpireLegacy;

/// <summary>
/// 联机时交换天赋：
/// 1. 进联机大厅、开始一局时，用游戏自带的联机通道把“我学了哪些天赋、开没开传承”发给队友；
///    在大厅里每隔几秒再发一次，保证晚进来的人也能收到。
/// 2. 收到新队友的消息时，马上再报一次自己的。
/// 3. 开局时，房主把全队名单定下来发给所有人，大家都按这一份算——每台电脑结果一样，才不会不同步。
/// 游戏的联机接口都按名字去找；找不到只写日志，联机时天赋不生效，不影响游戏本身。
/// </summary>
internal static class CoopSync
{
    private const BindingFlags Declared =
        BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;

    private static readonly object Mark = new();
    private static readonly ConditionalWeakTable<object, object> Registered = new();

    /// <summary>收到的队友信息：玩家编号 → MOD 版本、开关（天赋放在 PeerLoadouts）。</summary>
    private static readonly Dictionary<string, CoopEntry> Peers = new();

    /// <summary>收到的队友携带方案：玩家编号 → 角色 → 天赋。开局时按队友实际玩的角色挑。</summary>
    private static readonly Dictionary<string, Dictionary<string, Dictionary<string, int>>> PeerLoadouts = new();

    /// <summary>收到的原文（用来判断队友的天赋有没有变）。</summary>
    private static readonly Dictionary<string, string> PeerPayloads = new();

    /// <summary>房主发来的全队名单：这一局的种子 → 名单。</summary>
    private static readonly Dictionary<string, List<CoopEntry>> HostRosters = new();

    private static readonly HashSet<string> Warned = new();
    private static object? _service;
    private static bool _announcing;

    // ======================================================================
    // 接上游戏的联机通道
    // ======================================================================

    public static void Install(Harmony harmony)
    {
        var done = new List<string>();
        // 联机大厅（聊天类 MOD 也是在这里拿到大厅的联机通道）
        Patch(harmony, Dyn.GameType("NReactionContainer"), "InitializeNetworking", done);
        // 开始一局 / 读取联机存档
        Patch(harmony, typeof(RunManager), "InitializeShared", done);
        ModEntry.Log.Info(done.Count > 0
            ? $"Coop hooks: {string.Join("; ", done)}"
            : "Coop hooks: NOT FOUND in this game version (co-op talents stay off)");
    }

    private static void Patch(Harmony harmony, Type? type, string name, List<string> done)
    {
        if (type == null) return;
        var prefix = new HarmonyMethod(typeof(CoopSync).GetMethod(nameof(SeeServicePrefix), Dyn.Statics));
        foreach (var m in type.GetMethods(Declared).Where(m =>
                     m.Name == name && !m.IsAbstract && !m.ContainsGenericParameters &&
                     m.GetParameters().Any(p => IsNetService(p.ParameterType))))
        {
            try
            {
                harmony.Patch(m, prefix: prefix);
                done.Add($"{type.Name}.{Dyn.Describe(m)}");
            }
            catch (Exception e)
            {
                ModEntry.Log.Warn($"Coop: patching {type.Name}.{name} failed: {e.GetBaseException().Message}");
            }
        }
    }

    private static bool IsNetService(Type? t) =>
        t != null && (t.Name == "INetGameService" || t.GetInterfaces().Any(i => i.Name == "INetGameService"));

    // 游戏准备联机通道时（大厅、开局）：记下这个通道
    private static void SeeServicePrefix(object[] __args)
    {
        foreach (var a in __args)
        {
            if (a == null || !IsNetService(a.GetType())) continue;
            var service = a;
            ModEntry.Safe("coop attach", () => Attach(service));
        }
    }

    /// <summary>选角界面打开时：从大厅里拿联机通道（有的版本大厅不经过上面的入口）。</summary>
    public static void AttachLobby(object? characterSelectScreen)
    {
        var service = Compat.Prop(Compat.Prop(characterSelectScreen, "Lobby"), "NetService");
        if (service != null && IsNetService(service.GetType())) Attach(service);
    }

    public static void Attach(object service)
    {
        if (!LooksMultiplayer(service)) return;
        _service = service;
        if (!Registered.TryGetValue(service, out _))
        {
            if (!RegisterHandler(service)) return;
            Registered.Add(service, Mark);
            ModEntry.Log.Info($"Coop: listening on {service.GetType().Name} (me={MyNetId()}, host={IsHost()})");
        }

        Announce(1);
        KeepAnnouncing();
    }

    private static bool LooksMultiplayer(object service)
    {
        var n = service.GetType().Name;
        if (n.Contains("Host") || n.Contains("Client")) return true;
        if (n.Contains("Single") || n.Contains("Local")) return false;
        var type = Compat.Text(service, "Type");
        return !type.Contains("Single", StringComparison.OrdinalIgnoreCase) && !type.Contains("None", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>本机是不是房主（游戏的联机通道分“房主用”和“队友用”两种）。</summary>
    public static bool IsHost()
    {
        var s = _service;
        if (s == null) return false;
        var n = s.GetType().Name;
        if (n.Contains("Host")) return true;
        if (n.Contains("Client")) return false;
        return Compat.Text(s, "Type").Contains("Host", StringComparison.OrdinalIgnoreCase);
    }

    private static bool Connected(object service) => Compat.Bool(service, "IsConnected", true);

    public static string MyNetId()
    {
        var v = Compat.Prop(_service, "NetId");
        if (v != null) return Convert.ToString(v, CultureInfo.InvariantCulture) ?? "";
        return Who.NetIdOf(Who.Local());
    }

    // 在大厅里每 4 秒再报一次自己的天赋（进了对局就停）
    private static void KeepAnnouncing()
    {
        if (_announcing) return;
        _announcing = true;
        LgUi.Delay(4, Tick);
    }

    private static void Tick()
    {
        if (_service == null || Compat.Bool(RunManager.Instance, "IsInProgress"))
        {
            _announcing = false;
            return;
        }

        Announce(1, quiet: true);
        LgUi.Delay(4, Tick);
    }

    // ======================================================================
    // 收发消息（游戏的方法按名字找）
    // ======================================================================

    private static IEnumerable<MethodInfo> MethodsNamed(object o, string name)
    {
        var t = o.GetType();
        foreach (var m in t.GetMethods(BindingFlags.Public | BindingFlags.Instance).Where(m => m.Name == name)) yield return m;
        foreach (var i in t.GetInterfaces())
        {
            foreach (var m in i.GetMethods().Where(m => m.Name == name)) yield return m;
        }
    }

    private static bool RegisterHandler(object service)
    {
        var target = typeof(CoopSync).GetMethod(nameof(OnMessage), Dyn.Statics)!;
        foreach (var m in MethodsNamed(service, "RegisterMessageHandler"))
        {
            if (!m.IsGenericMethodDefinition || m.GetParameters().Length != 1) continue;
            try
            {
                var gm = m.MakeGenericMethod(typeof(SpireLegacyCoopMessage));
                var handler = Delegate.CreateDelegate(gm.GetParameters()[0].ParameterType, target);
                gm.Invoke(service, new object[] { handler });
                return true;
            }
            catch (Exception e)
            {
                WarnOnce("register:" + m, $"Coop: registering the message handler failed: {e.GetBaseException().Message}");
            }
        }

        WarnOnce("register", "Coop: could not register a message handler; co-op talents stay off");
        return false;
    }

    private static bool Send(SpireLegacyCoopMessage message)
    {
        var service = _service;
        if (service == null) return false;
        foreach (var m in MethodsNamed(service, "SendMessage"))
        {
            if (m.GetParameters().Length != 1) continue;
            try
            {
                var target = m.IsGenericMethodDefinition ? m.MakeGenericMethod(typeof(SpireLegacyCoopMessage)) : m;
                if (!target.GetParameters()[0].ParameterType.IsInstanceOfType(message)) continue;
                target.Invoke(service, new object[] { message });
                return true;
            }
            catch (Exception e)
            {
                WarnOnce("send:" + m, $"Coop: sending failed: {e.GetBaseException().Message}");
            }
        }

        WarnOnce("send", "Coop: SendMessage not found; co-op talents stay off");
        return false;
    }

    /// <summary>把自己的天赋发给所有队友。</summary>
    public static void Announce(byte kind, bool quiet = false)
    {
        if (_service == null || !Connected(_service)) return;
        var data = LegacyStore.Data;
        var message = new SpireLegacyCoopMessage
        {
            Kind = kind,
            ModVersion = ModEntry.Version,
            Enabled = data.EnabledForNextRun ? 1 : 0,
            Payload = CoopCodec.EncodeLoadouts(LegacyStore.AllEquippedLevels()),
        };
        if (Send(message) && !quiet)
            ModEntry.Log.Info($"Coop: announced my loadouts (kind {kind}, enabled={data.EnabledForNextRun}): {message.Payload}");
    }

    // 游戏收到我们的消息时调用（参数：消息、发送者编号）
    private static void OnMessage(SpireLegacyCoopMessage message, ulong senderId) =>
        ModEntry.Safe("coop message", () => Handle(message, senderId.ToString(CultureInfo.InvariantCulture)));

    private static void Handle(SpireLegacyCoopMessage m, string sender)
    {
        if (sender == MyNetId()) return;
        if (m.Protocol != SpireLegacyCoopMessage.CurrentProtocol)
            WarnOnce("protocol:" + sender, $"Coop: player {sender} uses message protocol {m.Protocol}, mine is {SpireLegacyCoopMessage.CurrentProtocol}");

        switch (m.Kind)
        {
            case 1:
            case 2:
            {
                var entry = new CoopEntry
                {
                    NetId = sender,
                    ModVersion = m.ModVersion,
                    Enabled = m.Enabled == 1,
                };
                var isNew = !Peers.TryGetValue(sender, out var old);
                var changed = isNew || old!.ModVersion != entry.ModVersion || old.Enabled != entry.Enabled ||
                              !PeerPayloads.TryGetValue(sender, out var oldPayload) || oldPayload != m.Payload;
                Peers[sender] = entry;
                PeerPayloads[sender] = m.Payload;
                // 旧版本（0.3.x）发的是另一种格式，解出来是空的；版本不一样本来也不会生效
                PeerLoadouts[sender] = CoopCodec.DecodeLoadouts(m.Payload);
                if (changed)
                    ModEntry.Log.Info($"Coop: player {sender} has SpireLegacy {entry.ModVersion}, enabled={entry.Enabled}, loadouts=[{m.Payload}]");
                if (m.Kind == 1 && isNew) Announce(2);
                break;
            }
            case 4:
            {
                var (key, entries) = CoopCodec.DecodeRoster(m.Payload);
                if (key.Length == 0) return;
                HostRosters[key] = entries;
                ModEntry.Log.Info($"Coop: host roster for run {key}: {entries.Count} players, hash {CoopCodec.Hash(entries)}");
                RunFlow.OnHostRoster(key, entries);
                break;
            }
            default:
                WarnOnce("kind:" + m.Kind, $"Coop: unknown message kind {m.Kind} from {sender}");
                break;
        }
    }

    // ======================================================================
    // 开局名单
    // ======================================================================

    /// <summary>
    /// 开局时列出全队名单：自己的用本机的携带方案，队友的用收到的；
    /// 都按这一局每个人实际玩的角色挑出那一套。
    /// </summary>
    public static List<CoopEntry> BuildRoster(RunState state, Player? local)
    {
        var list = new List<CoopEntry>();
        foreach (var p in state.Players)
        {
            var id = Who.NetIdOf(p);
            var character = RunFlow.CharacterKeyOf(p.Character);
            if (ReferenceEquals(p, local))
            {
                list.Add(new CoopEntry
                {
                    NetId = id,
                    ModVersion = ModEntry.Version,
                    Enabled = LegacyStore.Data.EnabledForNextRun,
                    Levels = LegacyStore.EquippedLevels(character),
                });
            }
            else if (Peers.TryGetValue(id, out var e))
            {
                PeerLoadouts.TryGetValue(id, out var loadouts);
                list.Add(new CoopEntry
                {
                    NetId = e.NetId,
                    ModVersion = e.ModVersion,
                    Enabled = e.Enabled,
                    Levels = CoopCodec.PickLoadout(loadouts ?? new Dictionary<string, Dictionary<string, int>>(), character),
                });
            }
        }

        return CoopCodec.Sorted(list).ToList();
    }

    /// <summary>房主把这一局的全队名单发给所有人。</summary>
    public static void PublishRoster(string runKey, IEnumerable<CoopEntry> entries)
    {
        if (!IsHost()) return;
        var list = entries.ToList();
        var message = new SpireLegacyCoopMessage
        {
            Kind = 4,
            ModVersion = ModEntry.Version,
            Enabled = 1,
            Payload = CoopCodec.EncodeRoster(runKey, list),
        };
        if (Send(message)) ModEntry.Log.Info($"Coop: published the roster for run {runKey} ({list.Count} players, hash {CoopCodec.Hash(list)})");
    }

    public static bool TryHostRoster(string runKey, out List<CoopEntry> entries) => HostRosters.TryGetValue(runKey, out entries!);

    /// <summary>等房主的名单（最多等 seconds 秒）。</summary>
    public static async Task<bool> WaitForHostRoster(string runKey, double seconds)
    {
        for (var waited = 0.0; waited < seconds; waited += 0.25)
        {
            if (HostRosters.ContainsKey(runKey)) return true;
            await LgUi.Wait(0.25);
        }

        return HostRosters.ContainsKey(runKey);
    }

    private static void WarnOnce(string key, string message)
    {
        if (Warned.Add(key)) ModEntry.Log.Warn(message);
    }
}
