using System;
using System.Threading;
using System.Threading.Tasks;
using WorldIsMine.Net.Protocol;

namespace WorldIsMine.Net.Transport
{
    /// <summary>
    /// 客户端底层传输层统一抽象接口，供 TCP 与 WebSocket (WS/WSS) 双栈传输共同实现，
    /// 使上层 Bind、心跳、PK 与玩家业务服务与具体连接协议解耦。
    /// </summary>
    public interface ITransport : IDisposable
    {
        /// <summary>连接状态变化时触发。</summary>
        event Action<TransportState> StateChanged;

        /// <summary>数据包成功写入传输层后触发。</summary>
        event Action<NetPacket> PacketSent;

        /// <summary>从传输层完整解析出一个协议包时触发。</summary>
        event Action<NetPacket> PacketReceived;

        /// <summary>底层读写或连接发生异常时触发。</summary>
        event Action<Exception> Error;

        /// <summary>获取当前传输层连接状态。</summary>
        TransportState State { get; }

        /// <summary>编码并串行发送一条二进制协议消息，返回本次连接内递增的消息编号。</summary>
        Task<long> SendAsync(
            RequestCode requestCode,
            ActionCode actionCode,
            byte[] body,
            CancellationToken cancellationToken = default);

        /// <summary>在接收回调内标记本次包处理完毕后立即停止读取循环，避免回调内自等待死锁。</summary>
        void DisconnectAfterPacket();

        /// <summary>平滑停止并关闭当前底层连接。</summary>
        Task StopAsync();
    }
}
