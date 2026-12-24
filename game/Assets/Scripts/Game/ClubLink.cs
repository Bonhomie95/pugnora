using System;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using Pugnora.Controls;
using Pugnora.Sim;

namespace Pugnora.Game
{
    /// Two phones on a trusted local network. No cloud account or public listener
    /// outside the host screen. Poll and all traffic stay nonblocking in Update.
    public sealed class ClubLink : IDisposable
    {
        enum Packet : byte { Join, Welcome, Ready, Start, Input, Frame, Heartbeat }
        const int Port = 38572, Version = 0x50474E03;
        readonly byte[] receive = new byte[16384], send = new byte[65536];
        readonly MemoryStream output = new MemoryStream(1024);
        readonly BinaryWriter writer;
        Socket peer;
        TcpListener listener;
        IAsyncResult connecting;
        int got, pending;
        float silence, pulse;
        bool remoteReady, sentEnd;
        public bool Host { get; private set; }
        public bool Series { get; private set; }
        public bool Connected { get; private set; }
        public bool Ready { get; private set; }
        public bool Start { get; private set; }
        public int Code { get; private set; }
        public bool Female { get; private set; }
        public string Error { get; private set; }
        public FightEngine Bout { get; private set; }
        public int Wins, Losses;
        public bool Finished => !Series || Wins >= 2 || Losses >= 2;

        public ClubLink() { writer = new BinaryWriter(output); }

        static bool Private(IPAddress address)
        {
            var b = address.GetAddressBytes();
            return b.Length == 4 && (b[0] == 10 || b[0] == 127 || b[0] == 192 && b[1] == 168 ||
                b[0] == 172 && b[1] >= 16 && b[1] <= 31 || b[0] == 169 && b[1] == 254);
        }

        public static string LocalAddress()
        {
            try
            {
                string first = null;
                foreach (var net in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (net.OperationalStatus != OperationalStatus.Up) continue;
                    foreach (var ip in net.GetIPProperties().UnicastAddresses)
                    {
                        if (!Private(ip.Address) || IPAddress.IsLoopback(ip.Address)) continue;
                        if (net.Name == "en0" || net.Name.StartsWith("wlan")) return ip.Address.ToString();
                        first ??= ip.Address.ToString();
                    }
                }
                if (first != null) return first;
            }
            catch (Exception) { /* Some phone runtimes do not enumerate adapters. */ }
            return "See Wi-Fi settings for your IP";
        }

        public void Create(bool series, bool female, int code)
        {
            Host = true; Series = series; Female = female; Code = code;
            try { listener = new TcpListener(IPAddress.Any, Port); listener.Start(1); }
            catch (SocketException) { Fail("Can't open room. Check local network access."); }
        }

        public void Join(string ip, int code)
        {
            if (!IPAddress.TryParse(ip, out var address) || !Private(address) || code < 1000 || code > 9999)
            { Fail("Enter the host's local IPv4 address and four digits."); return; }
            Code = code;
            try
            {
                peer = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
                connecting = peer.BeginConnect(address, Port, null, null);
            }
            catch (SocketException) { Fail("Can't reach that room."); }
        }

        void Send(Packet type, Action<BinaryWriter> payload = null)
        {
            if (peer == null || Error != null) return;
            output.SetLength(0);
            writer.Write((ushort)0); writer.Write((byte)type);
            payload?.Invoke(writer);
            int size = (int)output.Length;
            if (size > 4096 || pending + size > send.Length) { Fail("The network is too slow."); return; }
            output.Position = 0; writer.Write((ushort)size);
            Buffer.BlockCopy(output.GetBuffer(), 0, send, pending, size);
            pending += size;
        }

        public void Confirm()
        {
            if (!Connected || Ready || Bout != null) return;
            Ready = true; Send(Packet.Ready);
        }

        public void Attach(FightEngine engine)
        {
            Bout = engine; Start = Ready = remoteReady = sentEnd = false;
            if (!Host) engine.Events.Clear();
        }

        public void Complete()
        {
            if (Bout == null || Bout.Result == null) return;
            if (Bout.Result.Winner == 0) Wins++;
            if (Bout.Result.Winner == 1) Losses++;
            Bout = null;
        }

        public void Publish()
        {
            if (!Host || Bout == null || sentEnd) return;
            Send(Packet.Frame, Bout.WriteFrame);
            sentEnd = Bout.Phase == Phase.Over;
        }

        public void Control(Intent move = Intent.None, float power = 1, bool body = false, bool mash = false, int care = -1, bool towel = false)
        {
            if (Host || Bout == null || Bout.Phase == Phase.Over) return;
            var f = Bout.F[0];
            Send(Packet.Input, w => {
                w.Write(f.Advance); w.Write(f.Strafe); w.Write(f.GuardInput);
                w.Write((byte)move); w.Write(power); w.Write(body); w.Write(mash); w.Write((sbyte)care); w.Write(towel);
            });
        }

        void Input(BinaryReader r)
        {
            float ahead = r.ReadSingle(), across = r.ReadSingle();
            bool guard = r.ReadBoolean(); var move = (Intent)r.ReadByte(); float power = r.ReadSingle();
            bool body = r.ReadBoolean(), mash = r.ReadBoolean(); int care = r.ReadSByte(); bool towel = r.ReadBoolean();
            if (!(ahead * ahead + across * across <= 1.01f && power >= 0 && power <= 1) || (int)move > (int)Intent.StepRight)
                throw new InvalidDataException();
            if (Bout == null || Bout.Phase == Phase.Over) return;
            if (towel) Bout.ThrowTowel(1);
            if (mash) Bout.Mash(1);
            if (care >= 0 && care <= 2 && Bout.BreakLeft >= 3) Bout.CornerWork(1, (Corner)care);
            if (Bout.Phase != Phase.Fighting) return;
            Bout.F[1].Advance = ahead; Bout.F[1].Strafe = across; Bout.SetGuard(1, guard);
            if (move != Intent.None) Bout.Act(1, move, power, body);
        }

        void Read(BinaryReader r)
        {
            var packet = (Packet)r.ReadByte();
            if (!Connected)
            {
                if (packet != (Host ? Packet.Join : Packet.Welcome) || r.ReadInt32() != Version || r.ReadInt32() != Code)
                { Fail("Room code or game version didn't match."); return; }
                if (Host)
                {
                    listener.Stop(); listener = null;
                    Send(Packet.Welcome, w => { w.Write(Version); w.Write(Code); w.Write(Series); w.Write(Female); });
                }
                else { Series = r.ReadBoolean(); Female = r.ReadBoolean(); }
                Connected = true;
                return;
            }
            switch (packet)
            {
                case Packet.Ready: remoteReady = true; break;
                case Packet.Start when !Host && Ready && Bout == null: Start = true; break;
                case Packet.Input when Host: Input(r); break;
                case Packet.Frame when !Host && Bout != null: Bout.ReadFrame(r); break;
                case Packet.Heartbeat: break;
                default: throw new InvalidDataException();
            }
        }

        public void Poll(float seconds)
        {
            if (Error != null) return;
            try
            {
                if (peer == null)
                {
                    if (listener == null || !listener.Pending()) return;
                    peer = listener.AcceptSocket();
                    if (!Private(((IPEndPoint)peer.RemoteEndPoint).Address)) { peer.Dispose(); peer = null; return; }
                    peer.NoDelay = true; peer.Blocking = false;
                }
                silence += seconds;
                if (silence > 12) { Fail("Connection timed out. Check Wi-Fi and local network access."); return; }
                if (connecting != null)
                {
                    if (!connecting.IsCompleted) return;
                    peer.EndConnect(connecting); connecting = null;
                    peer.NoDelay = true; peer.Blocking = false;
                    Send(Packet.Join, w => { w.Write(Version); w.Write(Code); });
                }
                if (peer.Poll(0, SelectMode.SelectRead))
                {
                    int count = peer.Receive(receive, got, receive.Length - got, SocketFlags.None);
                    if (count == 0) { Fail("The other player left the room."); return; }
                    got += count;
                }
                int consumed = 0;
                while (got - consumed >= 2 && !Start)
                {
                    int size = receive[consumed] | (receive[consumed+1] << 8);
                    if (size < 3 || size > 4096) throw new InvalidDataException();
                    if (size > got - consumed) break;
                    using var input = new BinaryReader(new MemoryStream(receive, consumed + 2, size - 2, false));
                    Read(input);
                    if (Error != null) return;
                    consumed += size; silence = 0;
                }
                got -= consumed;
                if (consumed > 0 && got > 0) Buffer.BlockCopy(receive, consumed, receive, 0, got);
                if (Host && Ready && remoteReady && !Start) { Start = true; Send(Packet.Start); }
                pulse += seconds;
                if (Connected && pulse >= 1) { pulse = 0; Send(Packet.Heartbeat); }
                if (pending > 0 && peer.Poll(0, SelectMode.SelectWrite))
                {
                    int count = peer.Send(send, 0, pending, SocketFlags.None);
                    pending -= count;
                    if (pending > 0) Buffer.BlockCopy(send, count, send, 0, pending);
                }
            }
            catch (SocketException e) when (e.SocketErrorCode == SocketError.WouldBlock) { }
            catch (Exception e) when (e is SocketException || e is IOException || e is InvalidDataException || e is ArgumentException)
            { Fail("Room unavailable. Check the address, code and Wi-Fi."); }
        }

        void Fail(string reason) { Error = reason; Dispose(); }
        public void Dispose()
        {
            Connected = false;
            peer?.Dispose(); peer = null;
            listener?.Stop(); listener = null;
        }
    }
}
