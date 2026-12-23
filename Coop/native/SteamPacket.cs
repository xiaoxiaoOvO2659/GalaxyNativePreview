using System;
using System.IO;

namespace GalaxyCoop.Native
{
    internal enum SteamPacketKind : byte
    {
        Probe = 1,
        ProbeReply,
        Request,
        Reply
    }

    internal sealed class SteamPacket
    {
        private const uint Signature = 0x3154474F;
        internal const int HeaderSize = 17;
        internal const int MaxBodySize = 128 * 1024;
        internal readonly SteamPacketKind Kind;
        internal readonly ulong Lobby;
        internal readonly uint Sequence;
        internal readonly byte[] Body;

        internal SteamPacket(SteamPacketKind kind, ulong lobby, uint sequence, byte[] body)
        {
            if (kind < SteamPacketKind.Probe || kind > SteamPacketKind.Reply ||
                lobby == 0 || sequence == 0 || body == null || body.Length > MaxBodySize ||
                ((kind == SteamPacketKind.Probe || kind == SteamPacketKind.ProbeReply) != (body.Length == 0)))
                throw new InvalidDataException("Malformed Steam room packet");
            Kind = kind;
            Lobby = lobby;
            Sequence = sequence;
            Body = body;
        }

        internal byte[] Encode()
        {
            using (var buffer = new MemoryStream(HeaderSize + Body.Length))
            using (var writer = new BinaryWriter(buffer))
            {
                writer.Write(Signature);
                writer.Write((byte)Kind);
                writer.Write(Lobby);
                writer.Write(Sequence);
                writer.Write(Body);
                return buffer.ToArray();
            }
        }

        internal static SteamPacket Decode(byte[] packet)
        {
            if (packet.Length < HeaderSize || packet.Length > HeaderSize + MaxBodySize)
                throw new InvalidDataException("Invalid Steam packet size");
            using (var reader = new BinaryReader(new MemoryStream(packet, false)))
            {
                if (reader.ReadUInt32() != Signature) throw new InvalidDataException("Invalid Steam packet protocol");
                return new SteamPacket((SteamPacketKind)reader.ReadByte(), reader.ReadUInt64(), reader.ReadUInt32(),
                    reader.ReadBytes(packet.Length - HeaderSize));
            }
        }

        internal static ulong LaunchLobby(string[] arguments)
        {
            for (int index = 1; index < arguments.Length - 1; index++)
            {
                ulong lobby;
                if (arguments[index] == "+connect_lobby" && ulong.TryParse(arguments[index + 1], out lobby))
                    return lobby;
            }
            return 0;
        }
    }
}
