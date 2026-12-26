using System;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using ClientProtocol;
using Google.Protobuf;
using NUnit.Framework;
using WorldIsMine.Net.Config;
using WorldIsMine.Net.Protocol;
using WorldIsMine.Net.Runtime;
using WorldIsMine.Net.Services;
using WorldIsMine.Net.Transport;

namespace WorldIsMine.Net.Tests
{
    public sealed class AnchorSessionTests
    {
        [TestCase("account_banned", false)]
        [TestCase("account_banned", true)]
        [TestCase("session_kicked", true)]
        [TestCase("session_replaced", true)]
        public void TerminalBind_StopsSessionAndAllowsFreshLogin(string reason, bool online)
        {
            var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            try
            {
                var config = new NetworkConfig
                {
                    TransportMode = NetworkTransportMode.Tcp,
                    Port = ((IPEndPoint)listener.LocalEndpoint).Port,
                    RequestTimeoutSeconds = 3
                };
                var dispatcher = new MainThreadDispatcher();
                using var client = new NetworkClient(config, dispatcher);
                AnchorSessionStartResult terminated = null;
                int notifications = 0;
                client.SessionTerminated += result =>
                {
                    terminated = result;
                    notifications++;
                };
                Exception error = null;
                client.Error += ex => error = ex;

                using var peer = BeginLogin(listener, client, out var start);
                if (online)
                {
                    AcceptLogin(peer, start);
                    Send(peer, RequestCode.S2CPkStart, new PKStartClientResponse
                    {
                        Accepted = true,
                        Snapshot = new SessionSnapshot { SessionId = "running" }
                    });
                    Assert.IsTrue(SpinWait.SpinUntil(() => client.Pk.CurrentSession != null, 3000));
                }

                Send(peer, RequestCode.Bind, new ClientBindResponse { Accepted = false, Reason = reason });
                Assert.IsTrue(SpinWait.SpinUntil(() => client.State == TransportState.Disconnected, 3000));
                Assert.IsNull(client.Pk.CurrentSession);
                Assert.IsFalse(client.LastStartResult.Success);
                Assert.AreEqual(reason, client.LastStartResult.Reason);
                if (!online)
                    Assert.AreEqual(reason, start.GetAwaiter().GetResult().Reason);

                Assert.IsNull(terminated);
                dispatcher.Drain();
                Assert.AreEqual(1, notifications);
                Assert.AreEqual(reason, terminated.Reason);
                Assert.IsNotEmpty(terminated.TerminationMessage);
                Assert.IsNull(error);

                using var next = BeginLogin(listener, client, out var retry);
                AcceptLogin(next, retry);
                Assert.IsTrue(client.LastStartResult.Success);
                Assert.IsNull(client.LastStartResult.TerminationMessage);
                client.StopAsync().GetAwaiter().GetResult();
            }
            finally
            {
                listener.Stop();
            }
        }

        [Test]
        public void AnchorCannotRequestPkForfeit()
        {
            Assert.IsNull(typeof(PkService).GetMethod("EndAsync"));
            Assert.IsNull(typeof(NetworkRuntime).GetMethod("EndPkAsync"));
        }

        /// <summary>验证双栈 NetworkConfig 默认启用公网 WSS 模式，支持空地址回退，并严格校验 ws/wss 协议头。</summary>
        [Test]
        public void NetworkConfig_DefaultsToWebSocketAndValidatesWebSocketUrl()
        {
            var defaultConfig = new NetworkConfig();
            Assert.AreEqual(NetworkTransportMode.WebSocket, defaultConfig.TransportMode);
            Assert.AreEqual(NetworkConfig.DefaultWebSocketUrl, defaultConfig.GetEffectiveWebSocketUrl());
            Assert.DoesNotThrow(() => defaultConfig.Validate());

            var legacyEmptyUrl = new NetworkConfig
            {
                TransportMode = NetworkTransportMode.WebSocket,
                WebSocketUrl = string.Empty
            };
            Assert.AreEqual(NetworkConfig.DefaultWebSocketUrl, legacyEmptyUrl.GetEffectiveWebSocketUrl());
            Assert.DoesNotThrow(() => legacyEmptyUrl.Validate());

            var invalidHttp = new NetworkConfig
            {
                TransportMode = NetworkTransportMode.WebSocket,
                WebSocketUrl = "https://skbz.cgtrow.cn/ws"
            };
            Assert.Throws<InvalidOperationException>(() => invalidHttp.Validate());
        }

        private static TcpClient BeginLogin(
            TcpListener listener, NetworkClient client, out Task<AnchorSessionStartResult> start)
        {
            var bind = new BindOptions { AnchorId = "anchor", RoomId = "room", AuthTicket = "test-ticket" };
            start = client.ConnectAndBindAsync(bind);
            var accept = listener.AcceptTcpClientAsync();
            Assert.IsTrue(accept.Wait(3000));
            TcpClient peer = accept.Result;
            peer.ReceiveTimeout = 3000;
            NetPacket packet = ReadPacket(peer);
            Assert.AreEqual(RequestCode.Bind, packet.RequestCode);
            Assert.AreEqual(bind.AuthTicket, ClientBindRequest.Parser.ParseFrom(packet.Body).AuthTicket);
            return peer;
        }

        private static NetPacket ReadPacket(TcpClient peer)
        {
            var reader = new PacketReader();
            byte[] buffer = new byte[512];
            NetPacket packet;
            PacketReadStatus status;
            do
            {
                int count = peer.GetStream().Read(buffer, 0, buffer.Length);
                Assert.Greater(count, 0);
                reader.Append(buffer, 0, count);
                status = reader.TryRead(out packet);
            } while (status == PacketReadStatus.NeedMoreData);

            Assert.AreEqual(PacketReadStatus.Success, status);
            return packet;
        }

        private static void AcceptLogin(TcpClient peer, Task<AnchorSessionStartResult> start)
        {
            Send(peer, RequestCode.Bind, new ClientBindResponse
            {
                Accepted = true,
                AnchorId = "anchor",
                RoomId = "room"
            });
            Assert.IsTrue(start.GetAwaiter().GetResult().Success);
        }

        private static void Send(TcpClient peer, RequestCode route, IMessage message)
        {
            byte[] frame = PacketCodec.Encode(route, ActionCode.None, 1, message.ToByteArray());
            peer.GetStream().Write(frame, 0, frame.Length);
        }
    }
}
