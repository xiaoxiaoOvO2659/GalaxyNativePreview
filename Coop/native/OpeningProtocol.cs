using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace GalaxyCoop.Native
{
    internal enum OpeningPhase : byte { Waiting, Map, Generating, Crew, Launching, Playing }
    internal enum OpeningAction : byte { Read, ToggleWorld, MakePrimary, Seed, OpenCrew, Reroll, Rename, Focus, Model, Withdraw, Distance, Options, RerollAll, Resume, Leave, Acknowledge, Ready }

    internal sealed class OpeningEdit
    {
        internal Guid Draft, Client;
        internal int Ping;
        internal int Revision;
        internal byte Available;
        internal OpeningAction Action;
        internal string Key = "";
        internal string Value = "";
        internal string Nickname = "";
    }

    internal sealed class OpeningRow
    {
        internal string Key;
        internal string Label;
        internal string Detail;
        internal string Summary="";
        internal int Slot;
    }

    internal sealed class OpeningSnapshot
    {
        internal Guid Draft;
        internal int Revision;
        internal byte Common;
        internal OpeningPhase Phase;
        internal bool GuestReady, Split, HostReady, Continuing;
        internal string Receipt = "";
        internal string Seed = "";
        internal string Error = "";
        internal OpeningRow[] Rows = new OpeningRow[0];
    }

    internal static class OpeningProtocol
    {
        private const int Signature = 0x3154474C;
        // Seat IDs are bytes on the wire. Steam limits CreateLobby separately.
        internal const int SeatCapacity=byte.MaxValue;
        internal const int MaxRequest = 100*1024;
        internal const int TeamBudget=96*1024;
        private const int MaxRows = 512;
        // Bit zero identifies Spaced Out. Bits 1..4 are the optional world packs.
        internal static byte Local = 1;
        internal const string DlcError="已启用的 DLC 不一致 / Enabled DLC differ";
        internal static void CheckEnabled(byte remote){
            Shared(Local,remote);
            if(remote==Local)return;
            string[] labels={"眼冒金星/Spaced Out!","冰霜大陆/Frosty Planet","仿生/Bionic Booster","史前/Prehistoric Planet","水生/Aquatic"};
            string diff="";
            for(int i=0;i<labels.Length;i++)
                if(((Local^remote)&(1<<i))!=0)diff+=" "+labels[i]+(((Local>>i)&1)==1?" (请启用/enable)":" (请关闭/disable)");
            throw new InvalidDataException(DlcError+diff);
        }
        internal static byte Shared(byte a,byte b)
        {
            if((a&1)==0 || (b&1)==0 || (a|b)>31)
                throw new InvalidDataException("双方都需启用眼冒金星，且不能包含未知 DLC");
            return (byte)(a & b);
        }

        internal static bool Matches(byte[] data)
        {
            return data.Length >= 4 && BitConverter.ToInt32(data, 0) == Signature;
        }

        internal static byte[] Request(OpeningEdit edit)
        {
            return Encode(writer =>
            {
                writer.Write(Signature);
                writer.Write(PairProtocol.Version);
                writer.Write(PairProtocol.Profile);
                writer.Write(Shared(Local,Local));
                writer.Write(edit.Client.ToByteArray());
                writer.Write(edit.Draft.ToByteArray());
                writer.Write(edit.Revision);
                writer.Write((byte)edit.Action);
                writer.Write(edit.Key);
                writer.Write(edit.Value);writer.Write(edit.Nickname);writer.Write((ushort)Math.Max(0,Math.Min(60000,edit.Ping)));
            });
        }

        internal static OpeningEdit ReadRequest(byte[] bytes)
        {
            if (bytes.Length > MaxRequest) throw new InvalidDataException("Opening edit exceeds the request limit");
            using (var reader = new BinaryReader(new MemoryStream(bytes, false)))
            {
                Header(reader);
                byte available=reader.ReadByte();
                CheckEnabled(available);
                var edit = new OpeningEdit
                {
                    Client = new Guid(Wire.Read(reader.BaseStream, 16)),
                    Draft = new Guid(Wire.Read(reader.BaseStream, 16)),
                    Available=available,
                    Revision = reader.ReadInt32(),
                    Action = (OpeningAction)reader.ReadByte(),
                    Key = ReadText(reader, 256),
                    Value = ReadText(reader, TeamBudget),Nickname = ReadText(reader, 16),Ping=reader.ReadUInt16()
                };
                End(reader);
                if(edit.Value.Length>128 && !(edit.Action==OpeningAction.Read && edit.Key.StartsWith("chat392/",StringComparison.Ordinal) && PairProtocol.ValidMessage(edit.Value)) && (edit.Action!=OpeningAction.Ready || edit.Key!="roster"))throw new InvalidDataException("Opening text exceeds the field limit");
                if (edit.Client == Guid.Empty || edit.Action > OpeningAction.Ready || edit.Revision < 0 ||
                    (edit.Action != OpeningAction.Read && edit.Draft == Guid.Empty))
                    throw new InvalidDataException("Invalid opening edit");
                return edit;
            }
        }

        // A menu poll must get a valid opening envelope even after the host
        // loads a save. No slot credentials or save data travel in this hint.
        internal static byte[] ContinueRoom(Guid room,int size,byte required=0){
            if(room==Guid.Empty || size<2 || size>SeatCapacity)throw new InvalidDataException("多人档标记无效");
            return Reply(new OpeningSnapshot{Draft=room,Continuing=true,Revision=size,
                Receipt="resume",Seed="observer1",Error="房主正在续玩，请读取自己的多人档",
                Rows=required==0?new OpeningRow[0]:new[]{new OpeningRow{Key="@save-packs",Label="",Detail="",Slot=required}}});
        }
        internal static byte[] Reply(OpeningSnapshot snapshot)
        {
            return Encode(writer =>
            {
                writer.Write(Signature);
                writer.Write(PairProtocol.Version);
                writer.Write(PairProtocol.Profile);
                writer.Write(snapshot.Common);
                writer.Write(snapshot.Draft.ToByteArray());
                writer.Write(snapshot.Revision);
                writer.Write((byte)snapshot.Phase);
                writer.Write(snapshot.GuestReady);
                writer.Write(snapshot.Split);writer.Write(snapshot.Continuing);
                writer.Write(snapshot.HostReady);
                writer.Write(snapshot.Receipt);
                writer.Write(snapshot.Seed);
                writer.Write(snapshot.Error);
                writer.Write(snapshot.Rows.Length);
                foreach (var row in snapshot.Rows)
                {
                    writer.Write(row.Key);
                    writer.Write(row.Label);
                    writer.Write(row.Detail);
                    writer.Write(row.Slot);
                    writer.Write(row.Summary);
                }
            });
        }

        internal static OpeningSnapshot ReadReply(byte[] bytes)
        {
            if (bytes.Length > SteamPacket.MaxBodySize) throw new InvalidDataException("Opening view exceeds the room packet limit");
            using (var reader = new BinaryReader(new MemoryStream(bytes, false)))
            {
                Header(reader);
                byte common=reader.ReadByte();
                var result = new OpeningSnapshot
                {
                    Draft = new Guid(Wire.Read(reader.BaseStream, 16)),
                    Revision = reader.ReadInt32(),
                    Common=common,
                    Phase = (OpeningPhase)reader.ReadByte(),
                    GuestReady = reader.ReadBoolean(),
                    Split = reader.ReadBoolean(), Continuing=reader.ReadBoolean(),
                    HostReady = reader.ReadBoolean(),
                    Receipt = ReadText(reader, 32),
                    Seed = ReadText(reader, 32),
                    Error = ReadText(reader, 512)
                };
                if(common==0 && result.Error.Length==0 || common!=0 && Shared(Local,common)!=common)
                    throw new InvalidDataException("房主星图需要本机未启用的 DLC，请重新建房");
                int count = reader.ReadInt32();
                if (result.Draft == Guid.Empty || result.Revision < 0 || result.Phase > OpeningPhase.Playing ||
                    count < 0 || count > MaxRows)
                    throw new InvalidDataException("Invalid opening view");
                var rows = new OpeningRow[count];
                for (int i = 0; i < rows.Length; i++)
                    rows[i] = new OpeningRow { Key = ReadText(reader, 256), Label = ReadText(reader, 256),
                        Detail = ReadText(reader, 1024), Slot = reader.ReadInt32(), Summary = ReadText(reader,2048) };
                End(reader);
                if (rows.Select(row => row.Key).Distinct(StringComparer.Ordinal).Count() != count)
                    throw new InvalidDataException("Duplicate opening entries");
                result.Rows = rows;
                return result;
            }
        }

        private static string ReadText(BinaryReader reader, int limit)
        {
            string value = reader.ReadString();
            if (value.Length > limit) throw new InvalidDataException("Opening text exceeds the field limit");
            return value;
        }

        private static void Header(BinaryReader reader)
        {
            if (reader.ReadInt32() != Signature || reader.ReadInt32()!=PairProtocol.Version ||
                reader.ReadUInt64()!=PairProtocol.Profile)
                throw new InvalidDataException("开局版本或 DLC 不一致，请双方核对联机面板");
        }

        private static void End(BinaryReader reader)
        {
            if (reader.BaseStream.Position != reader.BaseStream.Length)
                throw new InvalidDataException("Unexpected opening room data");
        }

        private static byte[] Encode(Action<BinaryWriter> write)
        {
            using (var stream = new MemoryStream())
            using (var writer = new BinaryWriter(stream))
            {
                write(writer);
                writer.Flush();
                return stream.ToArray();
            }
        }
    }

    // One opening participant per room. A TCP request has its own socket, so the
    // socket lifetime cannot identify the guest or revoke an old confirmation.
    internal sealed class OpeningSeat
    {
        private readonly OpeningDraft draft;
        private readonly HashSet<Guid> retired = new HashSet<Guid>();
        private Guid client;
        private float contact;
        internal bool Online { get; private set; }

        internal OpeningSeat(OpeningDraft draft) { this.draft = draft; }

        internal void Disconnect()
        {
            if (!Online) return;
            Online = false;
            draft.Invalidate();
        }

        internal void Expire(float now)
        {
            if (Online && now - contact >= 8f) Disconnect();
        }

        internal void Accept(OpeningEdit edit, float now, Action<byte> agree)
        {
            Expire(now);
            bool poll = edit.Action == OpeningAction.Read || edit.Action == OpeningAction.Resume;
            if (edit.Draft != Guid.Empty && !draft.Matches(edit.Draft))
                throw new InvalidDataException("开局房间已更换，请重新加入");
            if (retired.Contains(edit.Client))
                throw new InvalidDataException("这次连接已结束，请重新加入");
            if (edit.Client != client)
            {
                if (Online) throw new InvalidDataException("已有好友正在共同开局");
                if (edit.Action != OpeningAction.Read || edit.Draft != Guid.Empty)
                    throw new InvalidDataException("请先加入当前开局房间");
                agree(edit.Available);
                if (client != Guid.Empty) retired.Add(client);
                client = edit.Client;
            }
            else if (edit.Action == OpeningAction.Leave)
            {
                Disconnect();
                retired.Add(client);
                client = Guid.Empty;
                return;
            }
            else agree(edit.Available);

            // Edits never re-open an expired connection. The host checks the
            // revision again against the current map/cards before applying them.
            if (!poll) return;
            if (edit.Action == OpeningAction.Resume && draft.Current(edit))
                draft.Invalidate();
            Online = true;
            contact = now;
        }

        internal void Edited(float now)
        {
            if (Online) contact = now;
        }
    }

    internal sealed class OpeningDraft
    {
        private readonly Guid id = Guid.NewGuid();
        private byte[] contents;
        private string context,personalVote395;
        private int revision;
        private int guestReady = -1, hostReady = -1;
        private string receipt;

        // Only a guest who saw this exact response can finish the confirmation.
        internal string Offer(OpeningEdit edit)
        {
            DemandCurrent(edit);
            return receipt = Guid.NewGuid().ToString("N");
        }

        internal void Acknowledge(OpeningEdit edit)
        {
            DemandCurrent(edit);
            if (receipt == null || receipt != edit.Key)
                throw new InvalidDataException("确认回执已过期，请核对后再次确认。");
            receipt = null;
            guestReady = revision;
        }
        internal void ConfirmHost(int seen,bool ready)
        {
            if(seen!=revision || revision==0)throw new InvalidDataException("开局设置已变化，请核对后再确认");
            hostReady=ready?revision:-1;
        }
        internal bool Matches(Guid room) { return id == room; }
        internal bool Current(OpeningEdit edit) { return Matches(edit.Draft) && edit.Revision == revision; }

        internal void Withdraw(OpeningEdit edit)
        {
            DemandCurrent(edit);
            bool keepHost = hostReady == revision;
            Invalidate();
            if (keepHost) hostReady = revision;
        }

        internal void Invalidate()
        {
            revision = checked(revision + 1);
            receipt = null;
            guestReady = hostReady = -1;
        }

        internal OpeningSnapshot Observe(OpeningSnapshot view, string currentContext = null, string vote395 = null)
        {
            byte[] next = OpeningProtocol.Reply(view);
            if (contents == null || context != currentContext || !next.SequenceEqual(contents))
            {
                bool keep=vote395!=null && vote395==personalVote395 && guestReady==revision;
                Invalidate();
                if(keep)guestReady=revision;
                personalVote395=vote395;
                contents = next;
                context = currentContext;
            }
            view.Draft = id;
            view.Revision = revision;
            view.GuestReady = guestReady == revision;
            view.HostReady = hostReady == revision;
            return view;
        }

        internal void DemandCurrent(OpeningEdit edit)
        {
            if (!Current(edit))
                throw new InvalidDataException("开局设置已更新，请核对当前选择并重新确认。");
        }

    }
}
