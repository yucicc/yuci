using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Multiplayer.Serialization;
using MegaCrit.Sts2.Core.Multiplayer.Transport;

namespace SpireLegacy;

/// <summary>
/// 联机时在玩家之间传的消息。写法和其他公开的联机 MOD 一样：
/// 实现游戏的 INetMessage，游戏会自动认出这种消息，用游戏自带的联机通道收发。
/// 内容：
///   Kind 1 = 我的天赋（进大厅、改开关时广播）：每个角色的携带方案，见 CoopCodec.EncodeLoadouts
///   Kind 2 = 我的天赋（收到新队友的天赋后再报一次，让他也知道我的）
///   Kind 4 = 房主定下的这一局全队名单（所有人以它为准，保证每台电脑算的一样）
/// 以后改格式时只往 Payload 里加内容，前面几项的顺序不变。
/// </summary>
public sealed class SpireLegacyCoopMessage : INetMessage, IPacketSerializable
{
    // 2 = 0.4.0 起：Kind 1/2 发的是每个角色的携带方案（以前是全部学过的天赋）
    public const byte CurrentProtocol = 2;

    public byte Protocol = CurrentProtocol;
    public byte Kind;
    public string ModVersion = "";
    public int Enabled;
    public string Payload = "";

    public bool ShouldBroadcast => true;

    public bool ShouldBuffer => false;

    public NetTransferMode Mode => NetTransferMode.Reliable;

    public LogLevel LogLevel => LogLevel.Info;

    public void Serialize(PacketWriter writer)
    {
        writer.WriteByte(Protocol);
        writer.WriteByte(Kind);
        writer.WriteString(ModVersion ?? "");
        writer.WriteInt(Enabled);
        writer.WriteString(Payload ?? "");
    }

    public void Deserialize(PacketReader reader)
    {
        Protocol = reader.ReadByte();
        Kind = reader.ReadByte();
        ModVersion = reader.ReadString();
        Enabled = reader.ReadInt();
        Payload = reader.ReadString();
    }
}
