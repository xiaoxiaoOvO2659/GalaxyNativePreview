using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;

namespace GalaxyCoop.Native
{
    internal struct DigOrder
    {
        public readonly int X;
        public readonly int Y;

        public DigOrder(int x, int y) { X = x; Y = y; }
        public override string ToString() { return X + "," + Y; }
    }

    internal sealed class Session
    {
        internal const int Port = 39762;
        private const int Version = 1;
        private const int GameBuild = 766861;
        internal const int Limit = 8192;
        internal const int PageSize = 64;
        private readonly List<DigOrder> log = new List<DigOrder>();
        private readonly Guid id = Guid.NewGuid();
        private readonly byte[] checkpoint;

        internal Session(byte[] checkpoint) { this.checkpoint = checkpoint; }
        internal bool HasSpace { get { return log.Count < Limit; } }
        internal void Record(DigOrder order) { log.Add(order); }

        internal byte[] Handle(byte[] input, Func<DigOrder, bool> designate)
        {
            try
            {
                Guid requested;
                int cursor;
                DigOrder? order;
                using (var reader = new BinaryReader(new MemoryStream(input)))
                {
                    if (reader.ReadInt32() != Version || reader.ReadInt32() != GameBuild)
                        throw new InvalidDataException("Game or protocol version mismatch");
                    if (!Equal(checkpoint, Wire.Read(reader.BaseStream, 32)))
                        throw new InvalidDataException("Starting save differs from the host");
                    requested = ReadGuid(reader);
                    cursor = reader.ReadInt32();
                    byte operation = reader.ReadByte();
                    if (operation > 1) throw new InvalidDataException("Unknown operation");
                    order = operation == 1 ? ReadOrder(reader) : (DigOrder?)null;
                    RequireEnd(reader);
                }

                if (requested == Guid.Empty)
                {
                    if (cursor != 0 || order.HasValue)
                        throw new InvalidDataException("Join before sending orders");
                }
                else if (requested != id || cursor < 0 || cursor > log.Count)
                    throw new InvalidDataException("Host session or log cursor changed");

                bool rejected = order.HasValue && (!HasSpace || !designate(order.Value));
                return Encode(writer =>
                {
                    writer.Write(true);
                    writer.Write(id.ToByteArray());
                    writer.Write(rejected);
                    int count = Math.Min(PageSize, log.Count - cursor);
                    writer.Write(count);
                    for (int index = cursor; index < cursor + count; index++)
                        WriteOrder(writer, log[index]);
                });
            }
            catch (InvalidDataException error) { return Failure(error.Message); }
            catch (IOException error) { return Failure(error.Message); }
        }

        internal static byte[] Failure(string message)
        {
            return Encode(writer => { writer.Write(false); writer.Write(message); });
        }

        internal static Reply Exchange(IPAddress address, string secret, byte[] checkpoint,
            Guid id, int cursor, DigOrder? order)
        {
            byte[] request = EncodeRequest(checkpoint, id, cursor, order);
            return DecodeReply(Wire.Exchange(address, Port, secret, request), id);
        }

        internal static byte[] EncodeRequest(byte[] checkpoint, Guid id, int cursor, DigOrder? order)
        {
            return Encode(writer =>
            {
                writer.Write(Version);
                writer.Write(GameBuild);
                writer.Write(checkpoint);
                writer.Write(id.ToByteArray());
                writer.Write(cursor);
                writer.Write((byte)(order.HasValue ? 1 : 0));
                if (order.HasValue) WriteOrder(writer, order.Value);
            });
        }

        internal static Reply DecodeReply(byte[] response, Guid id)
        {
            using (var reader = new BinaryReader(new MemoryStream(response)))
            {
                if (!reader.ReadBoolean()) throw new InvalidDataException(reader.ReadString());
                var result = new Reply { Id = ReadGuid(reader), Rejected = reader.ReadBoolean() };
                if (result.Id == Guid.Empty || (id != Guid.Empty && result.Id != id))
                    throw new InvalidDataException("Host session changed");
                int count = reader.ReadInt32();
                if (count < 0 || count > PageSize) throw new InvalidDataException("Invalid order count");
                result.Orders = new DigOrder[count];
                for (int index = 0; index < count; index++)
                    result.Orders[index] = ReadOrder(reader);
                RequireEnd(reader);
                return result;
            }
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

        private static bool Equal(byte[] first, byte[] second)
        {
            int difference = first.Length ^ second.Length;
            for (int index = 0; index < Math.Min(first.Length, second.Length); index++)
                difference |= first[index] ^ second[index];
            return difference == 0;
        }

        private static void RequireEnd(BinaryReader reader)
        {
            if (reader.BaseStream.Position != reader.BaseStream.Length)
                throw new InvalidDataException("Unexpected packet data");
        }

        private static Guid ReadGuid(BinaryReader reader) { return new Guid(Wire.Read(reader.BaseStream, 16)); }
        private static DigOrder ReadOrder(BinaryReader reader) { return new DigOrder(reader.ReadInt32(), reader.ReadInt32()); }
        private static void WriteOrder(BinaryWriter writer, DigOrder order) { writer.Write(order.X); writer.Write(order.Y); }

        internal sealed class Reply
        {
            internal Guid Id;
            internal bool Rejected;
            internal DigOrder[] Orders;
        }
    }

    internal sealed class RoomServer : IDisposable
    {
        private sealed class Request
        {
            internal IPAddress Address;
            internal byte[] Bytes;
            internal readonly TaskCompletionSource<byte[]> Result = new TaskCompletionSource<byte[]>();
        }

        private readonly TcpListener listener;
        private readonly string secret;
        private readonly int maxRequest;
        private readonly int socketWaitMs;
        // The worker accepts one client at a time. Expired requests are
        // removed even when the game thread is still saving.
        private Request pending;
        internal volatile int ReplyWaitMs=15000;
        private volatile bool closed;

        internal RoomServer(IPAddress address, string secret, int maxRequest = 96, int port = Session.Port, int socketWaitMs = 5000)
        {
            this.socketWaitMs=socketWaitMs;
            this.secret = secret;
            this.maxRequest = maxRequest;
            listener = new TcpListener(address, port);
            listener.Start(4);
            new Thread(Run) { IsBackground = true, Name = "Galaxy native room" }.Start();
        }

        internal int BoundPort { get { return ((IPEndPoint)listener.LocalEndpoint).Port; } }

        // This read-only probe uses the same authenticated framing as gameplay.
        // Never dispatch a probe as a player command or reserve the guest seat.
        internal IPAddress RemoteAddress;
        internal string JoinLabel;
        internal static readonly byte[] JoinProbe=System.Text.Encoding.ASCII.GetBytes("GT-ROOM?");

        internal void Tick(Func<byte[], byte[]> dispatch)
        {
            var request=Interlocked.Exchange(ref pending,null);
            if (!closed && request!=null && !request.Result.Task.IsCompleted)
            {
                try {
                    RemoteAddress=request.Address;
                    if(JoinLabel!=null && ArrayEquals(request.Bytes,JoinProbe))
                        request.Result.TrySetResult(System.Text.Encoding.ASCII.GetBytes(JoinLabel));
                    else request.Result.TrySetResult(dispatch(request.Bytes));
                }
                catch
                {
                    request.Result.TrySetResult(Session.Failure("Host stopped processing orders"));
                    throw;
                }
            }
        }

        private static bool ArrayEquals(byte[] a,byte[] b){
            if(a.Length!=b.Length)return false;
            for(int i=0;i<a.Length;i++)if(a[i]!=b[i])return false;
            return true;
        }

        private void Run()
        {
            while (!closed)
            {
                try
                {
                    using (var client = listener.AcceptTcpClient())
                    {
                        client.NoDelay = true;
                        client.ReceiveTimeout = client.SendTimeout = socketWaitMs;
                        // A peer can reset immediately after accept, before GetStream.
                        var remote=client.Client.RemoteEndPoint as IPEndPoint;
                        if(remote==null)continue;
                        NetworkStream stream;
                        try{stream=client.GetStream();}
                        catch(InvalidOperationException){continue;}
                        byte[] nonce = Wire.Nonce();
                        stream.Write(nonce, 0, nonce.Length);
                        byte[] responseNonce = Wire.Read(stream, 32);
                        var request = new Request { Address=remote.Address, Bytes = Wire.Receive(stream, secret, nonce, maxRequest) };
                        Interlocked.Exchange(ref pending,request);
                        if (closed || !request.Result.Task.Wait(ReplyWaitMs)){
                            Interlocked.CompareExchange(ref pending,null,request);
                            request.Result.TrySetCanceled();
                            continue;
                        }
                        // A torn-down TCP connection must not produce an old
                        // room's error packet in the next paired session.
                        if(!closed)Wire.Send(stream, secret, responseNonce, request.Result.Task.Result);
                    }
                }
                catch (InvalidDataException) { }
                catch (IOException) { }
                catch (SocketException) { }
                catch (InvalidOperationException) { if (!closed) throw; }
            }
        }

        public void Dispose()
        {
            closed = true;
            listener.Stop();
            var request=Interlocked.Exchange(ref pending,null);
            if(request!=null)request.Result.TrySetResult(Session.Failure("Room closed"));
        }
    }
}
