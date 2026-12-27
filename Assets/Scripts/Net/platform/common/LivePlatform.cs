using System;
using System.Threading;
using System.Threading.Tasks;

namespace WorldIsMine.Net.Platform
{
    /// <summary>平台身份通过游戏服务核验后取得的本场凭据。仅在内存中流转。</summary>
    [Serializable]
    public sealed class PlatformSession
    {
        public string anchorId;
        public string anchorName;
        public string platform;
        public string roomId;
        public string authTicket;
        public string refreshToken;
    }

    /// <summary>启动时换取游戏票据。网络重连只使用本场续登凭据。</summary>
    public interface IPlatformLogin : IDisposable
    {
        /// <summary>用启动凭据换取首次游戏登录票据。</summary>
        Task<PlatformSession> LoginAsync(string startupToken, string roomId, CancellationToken cancellation);
        /// <summary>仅对同一游戏会话续登。</summary>
        Task<PlatformSession> RefreshAsync(PlatformSession current, CancellationToken cancellation);
        /// <summary>仅查询本场已展示礼物。返回 null 表示当前在线凭据已到补查时限，临时故障抛异常。</summary>
        Task<string[]> GetAppliedGiftsAsync(PlatformSession current, string[] messageIds, int[] displayedCounts,
            CancellationToken cancellation);
        /// <summary>注销当前会话并返回停推权限。换房只释放旧游戏凭据，永不申请停推。</summary>
        Task<bool> LogoutAsync(PlatformSession current, CancellationToken cancellation, bool releaseOnly = false);
    }

    /// <summary>展示层可识别的互动类型，绝不由展示层决定游戏数值。</summary>
    public enum InteractionKind { Comment, Like, Gift, Visitor }

    /// <summary>平台直推或主服下发的一条展示消息。礼物 ID 为客户端展示编号，未映射的 SDK 消息为零。</summary>
    public sealed class LiveInteraction
    {
        public readonly InteractionKind Kind;
        public readonly string Id;
        public readonly string Name;
        public readonly string Content;
        public readonly int Count;
        public readonly int GiftId;
        public bool CorrectsGift { get; internal set; }
        /// <summary>已完成礼物积压时，允许聊天面板回到列表底部。</summary>
        public bool ReturnToLatest { get; internal set; }

        /// <summary>构建单条消息，保留原始消息编号以关联两路结果。</summary>
        public LiveInteraction(InteractionKind kind, string id, string name, string content = "", int count = 1, int giftId = 0)
        {
            Kind = kind;
            Id = id;
            Name = string.IsNullOrEmpty(name) ? "观众" : name;
            Content = content;
            Count = Math.Max(1, count);
            GiftId = giftId;
        }
    }

    /// <summary>直播平台与游戏 UI 的边界。由当前游戏场景在主线程注册显示函数。</summary>
    public static class LivePlatform
    {
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        public static bool Required => !UnityEngine.Application.isBatchMode;
#else
        public static bool Required => false;
#endif
        // 主服断开到下一次平台轮询之间，也不能用上一帧的就绪状态开局。
        public static bool CanStart => !Required || (Ready && Runtime.NetworkRuntime.Instance?.IsAnchorSessionReady == true);
        public static bool Ready { get; private set; }
        public static string Status { get; private set; } = "正在连接直播间…";
        public static Func<LiveInteraction, bool> Present { get; set; }
        public static Func<InteractionKind, string, bool> FinishPresentation { get; set; }

        /// <summary>同步开局权限和提示文字，已有对局继续通过主服快照校正。</summary>
        internal static void SetStatus(bool ready, string status)
        {
            Ready = ready;
            Status = status;
        }
    }
}
