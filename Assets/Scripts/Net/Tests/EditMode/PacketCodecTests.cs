using System;
using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using NUnit.Framework;
using WorldIsMine.Net.Protocol;
using WorldIsMine.Net.Transport;

namespace WorldIsMine.Net.Tests
{
    public sealed class PacketCodecTests
    {
        [Test]
        public void WebSocket_EnforcesRequestBudgetAndReceivesFullConfig()
        {
            using var server = new LoopbackWebSocketServer();
            using var transport = new WebSocketTransport();
            var connecting = transport.ConnectAsync(server.Uri, TimeSpan.FromSeconds(5));
            using var peer = server.AcceptPeer();
            connecting.GetAwaiter().GetResult();
            CheckBudgets(transport, peer.ReadPacket, peer.SendRawBinaryFrame);
        }

        [Test]
        public void Tcp_EnforcesRequestBudgetAndReceivesFullConfig()
        {
            var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            try
            {
                using var transport = new TcpTransport();
                transport.ConnectAsync("127.0.0.1", ((IPEndPoint)listener.LocalEndpoint).Port,
                    TimeSpan.FromSeconds(5)).GetAwaiter().GetResult();
                using var peer = listener.AcceptTcpClient();
                peer.ReceiveTimeout = peer.SendTimeout = 5000;
                var stream = peer.GetStream();
                var reader = new PacketReader();
                NetPacket Read()
                {
                    var bytes = new byte[4096];
                    while (true)
                    {
                        var status = reader.TryRead(out var packet);
                        if (status == PacketReadStatus.Success) return packet;
                        Assert.AreEqual(PacketReadStatus.NeedMoreData, status);
                        int count = stream.Read(bytes, 0, bytes.Length);
                        Assert.Greater(count, 0);
                        reader.Append(bytes, 0, count);
                    }
                }
                CheckBudgets(transport, Read, frame => stream.Write(frame, 0, frame.Length));
            }
            finally { listener.Stop(); }
        }

        private static void CheckBudgets(ITransport transport, Func<NetPacket> read, Action<byte[]> write)
        {
            const int maxBody = 16 * 1024 - 16;
            long Send(byte[] body) =>
                transport.SendAsync(RequestCode.User, ActionCode.Login, body).GetAwaiter().GetResult();
            long id = Send(new byte[maxBody]);
            Assert.AreEqual(maxBody, read().Body.Length);
            Assert.Throws<InvalidOperationException>(() => Send(new byte[maxBody + 1]));
            Assert.AreEqual(id + 1, Send(null));
            Assert.IsEmpty(read().Body);

            var received = new ConcurrentQueue<NetPacket>();
            transport.PacketReceived += received.Enqueue;
            const int maxConfig = 2 * 1024 * 1024 - 16;
            byte[] frame = PacketCodec.Encode(RequestCode.S2CGameConfig, ActionCode.None, 11, new byte[maxConfig]);
            byte[] next = PacketCodec.Encode(RequestCode.Beat, ActionCode.Beat, 12, null);
            int offset = frame.Length;
            Array.Resize(ref frame, offset + next.Length);
            Buffer.BlockCopy(next, 0, frame, offset, next.Length);
            write(frame);
            Assert.IsTrue(SpinWait.SpinUntil(() => received.Count == 2, 5000));
            Assert.IsTrue(received.TryDequeue(out var config));
            Assert.AreEqual(maxConfig, config.Body.Length);
            Assert.IsTrue(received.TryDequeue(out var beat));
            Assert.AreEqual(12, beat.MessageId);
        }

        [Test]
        public void Reader_RejectsTotalLengthBeyondTwoMiB()
        {
            var reader = new PacketReader();
            reader.Append(new byte[] { 1, 0, 32, 0 }, 0, 4);
            Assert.AreEqual(PacketReadStatus.InvalidPacket, reader.TryRead(out _));
        }

        [Test]
        public void EncodeAndRead_RoundTripsHeaderAndBody()
        {
            byte[] body = { 1, 2, 3, 4 };
            byte[] frame = PacketCodec.Encode(RequestCode.User, ActionCode.Login, 42, body);
            var reader = new PacketReader();

            reader.Append(frame, 0, frame.Length);

            Assert.AreEqual(PacketReadStatus.Success, reader.TryRead(out NetPacket packet));
            Assert.AreEqual(RequestCode.User, packet.RequestCode);
            Assert.AreEqual(ActionCode.Login, packet.ActionCode);
            Assert.AreEqual(42, packet.MessageId);
            CollectionAssert.AreEqual(body, packet.Body);
            Assert.AreEqual(0, reader.BufferedLength);
        }

        [Test]
        public void Reader_HandlesEveryFragmentBoundary()
        {
            byte[] frame = PacketCodec.Encode(RequestCode.Beat, ActionCode.Beat, 7, Array.Empty<byte>());

            for (int split = 1; split < frame.Length; split++)
            {
                var reader = new PacketReader();
                reader.Append(frame, 0, split);
                Assert.AreEqual(PacketReadStatus.NeedMoreData, reader.TryRead(out _), $"split={split}");
                reader.Append(frame, split, frame.Length - split);
                Assert.AreEqual(PacketReadStatus.Success, reader.TryRead(out NetPacket packet), $"split={split}");
                Assert.AreEqual(7, packet.MessageId);
            }
        }

        [Test]
        public void Reader_HandlesMultipleFramesInOneRead()
        {
            byte[] first = PacketCodec.Encode(RequestCode.Beat, ActionCode.Beat, 1, Array.Empty<byte>());
            byte[] second = PacketCodec.Encode(RequestCode.User, ActionCode.Login, 2, new byte[] { 9 });
            byte[] joined = new byte[first.Length + second.Length];
            Buffer.BlockCopy(first, 0, joined, 0, first.Length);
            Buffer.BlockCopy(second, 0, joined, first.Length, second.Length);
            var reader = new PacketReader();

            reader.Append(joined, 0, joined.Length);

            Assert.AreEqual(PacketReadStatus.Success, reader.TryRead(out NetPacket firstPacket));
            Assert.AreEqual(1, firstPacket.MessageId);
            Assert.AreEqual(PacketReadStatus.Success, reader.TryRead(out NetPacket secondPacket));
            Assert.AreEqual(2, secondPacket.MessageId);
            Assert.AreEqual(PacketReadStatus.NeedMoreData, reader.TryRead(out _));
        }

        [Test]
        public void Reader_RejectsLengthSmallerThanFixedHeader()
        {
            byte[] invalid = { 15, 0, 0, 0 };
            var reader = new PacketReader();
            reader.Append(invalid, 0, invalid.Length);

            Assert.AreEqual(PacketReadStatus.InvalidPacket, reader.TryRead(out _));
            Assert.AreEqual(0, reader.BufferedLength);
        }
    }
}
