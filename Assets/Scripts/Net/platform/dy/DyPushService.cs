using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using ByteDance.LiveOpenSdk.Push;
using ByteDance.LiveOpenSdk.Report;
using ByteDance.LiveOpenSdk.Utilities;
using ByteDance.LiveOpenSdk;
using UnityEngine;

namespace WorldIsMine.Net.Platform.Dy
{
    /// <summary>管理本场四类推送。只重试未成功的任务，游戏连接重建不重置 SDK 订阅。</summary>
    internal sealed class DyPushService : IDisposable
    {
        private static readonly string[] Types =
        {
            PushMessageTypes.LiveEnterRoom, PushMessageTypes.LiveComment,
            PushMessageTypes.LiveGift, PushMessageTypes.LiveLike
        };

        private readonly IMessagePushService _service;
        private readonly IMessageAckService _ack;
        private readonly LiveInteractionLedger _ledger = new LiveInteractionLedger(
            (kind, id) => LivePlatform.FinishPresentation?.Invoke(kind, id) == true,
            () => Debug.LogError("[DY] 已完成礼物的展示队列已满，超出容量的礼物未上报，请核对聊天面板与履约记录。"),
            reason => Debug.LogError("[DY] " + reason));
        private readonly HashSet<string> _active = new HashSet<string>();
        private readonly Action _onDisconnected;
        private readonly Func<bool> _acceptGift;
        private int _connectionVersion;
        private bool _recovering;
        private bool _subscribed;
        private readonly Dictionary<string, Task> _starting = new Dictionary<string, Task>();
        private readonly Dictionary<string, float> _retryAt = new Dictionary<string, float>();
        private readonly Dictionary<string, float> _backoff = new Dictionary<string, float>();

        /// <summary>获取 SDK 的推送和履约服务，房间就绪后才可创建。</summary>
        internal DyPushService(ILiveOpenSdk sdk, Action onDisconnected, Func<bool> acceptGift)
        {
            _service = sdk.GetMessagePushService();
            _ack = sdk.GetMessageAckService();
            _onDisconnected = onDisconnected;
            _acceptGift = acceptGift;
        }

        /// <summary>两种关键互动必须都已启动才能进入游戏。</summary>
        internal bool Ready => _subscribed && _service.ConnectionState == ConnectionState.Connected &&
            _active.Contains(PushMessageTypes.LiveComment) && _active.Contains(PushMessageTypes.LiveGift);

        /// <summary>先监听再启动。游戏服单独重连保留 SDK 任务，SDK 自身断线后重新确认任务。</summary>
        internal void EnsureStarted(CancellationToken cancellation)
        {
            if (!_subscribed)
            {
                _service.OnMessage += OnMessage;
                _service.OnConnectionStateChanged += OnConnectionChanged;
                _subscribed = true;
            }
            if (_active.Count == Types.Length) return;
            foreach (string type in Types)
            {
                if (_active.Contains(type) ||
                    (_starting.TryGetValue(type, out Task previous) && !previous.IsCompleted)) continue;
                if (_retryAt.TryGetValue(type, out float time) && Time.unscaledTime < time) continue;
                _starting[type] = StartMissingAsync(type, cancellation);
            }
        }

        /// <summary>只尝试缺失任务。单个未授权的可选能力不阻塞评论、礼物的启动。</summary>
        private async Task StartMissingAsync(string type, CancellationToken cancellation)
        {
            int version = _connectionVersion;
            try
            {
                await _service.StartPushTaskAsync(type, MultiPushType.HTTPWithSDK);
                if (version != _connectionVersion || cancellation.IsCancellationRequested) return;
                _active.Add(type);
                _retryAt.Remove(type);
                _backoff.Remove(type);
            }
            catch (Exception)
            {
                if (version != _connectionVersion || cancellation.IsCancellationRequested) return;
                float delay = _backoff.TryGetValue(type, out float previous) ? Mathf.Min(previous * 2, 60) : 1;
                _backoff[type] = delay;
                _retryAt[type] = Time.unscaledTime + delay;
                Debug.LogWarning($"[DY] 订阅 {type} 失败，将延迟重试。");
            }
        }

        /// <summary>断线前的启动结果不能使新连接就绪。恢复后仍按原类型使用双推方式幂等启动。</summary>
        private void OnConnectionChanged(ConnectionState state)
        {
            if (!_subscribed) return;
            if (state == ConnectionState.Connected)
            {
                // 断线前的请求可能一直不返回。新连接不能被它占住启动名额，也不接受迟到的就绪结果。
                if (_recovering)
                {
                    _recovering = false;
                    _connectionVersion++;
                    _starting.Clear();
                    _active.Clear();
                }
                _retryAt.Clear();
                _backoff.Clear();
                return;
            }
            _recovering = true;
            _connectionVersion++;
            _active.Clear();
            _onDisconnected();
        }

        /// <summary>平台事件只进入展示队列，禁止在这里生成玩家或操作礼物账户。</summary>
        private void OnMessage(IPushMessage message)
        {
            if (!_subscribed) return;
            switch (message)
            {
                case ICommentMessage comment:
                    _ledger.Receive(new LiveInteraction(InteractionKind.Comment, message.MsgId,
                        comment.Sender?.Nickname, comment.Content), false);
                    break;
                case ILikeMessage like:
                    _ledger.Receive(new LiveInteraction(InteractionKind.Like, message.MsgId,
                        like.Sender?.Nickname, count: ToCount(like.LikeCount)), false);
                    break;
                case IGiftMessage gift when !gift.IsTestData && string.IsNullOrEmpty(gift.AudienceSecOpenId) && _acceptGift():
                    _ledger.Receive(new LiveInteraction(InteractionKind.Gift, message.MsgId,
                        gift.Sender?.Nickname, count: ToCount(gift.GiftCount)), false);
                    break;
                case IEnterRoomMessage visitor:
                    _ledger.Receive(new LiveInteraction(InteractionKind.Visitor, message.MsgId,
                        visitor.NickName), false);
                    break;
            }
        }

        /// <summary>限制显示数量的整数范围，实际数量由服务器核定。</summary>
        private static int ToCount(long count) => (int)Math.Max(1L, Math.Min(count, int.MaxValue));

        /// <summary>主服礼物结果独立于展示去重，先到时可直接展示已映射的礼物。</summary>
        internal void ConfirmGift(string id, string name, string giftId, int count)
        {
            int.TryParse(giftId, out int mappedId);
            _ledger.Receive(new LiveInteraction(InteractionKind.Gift, id, name, count: count, giftId: mappedId), true);
        }

        /// <summary>场景准备好后按帧交付消息。</summary>
        internal void PresentFrame() => _ledger.PresentFrame(LivePlatform.Present);

        /// <summary>等待当前帧完成并核对聊天行后才允许发送处理完成回执，切场时保留未展示消息。</summary>
        internal void AfterRender() => _ledger.AfterRender(Report, Time.unscaledTime, Ready);

        /// <summary>游戏层确认出兵失败后撤销本场该礼物的履约资格。</summary>
        internal void RejectGift(string id) => _ledger.RejectGift(id);

        /// <summary>只补查已展示且未收到主服确认的礼物，原始消息编号保持字符串精度。</summary>
        internal string[] TakeDueGiftChecks(PlatformSession session, out int[] displayedCounts) =>
            _ledger.TakeDueGiftChecks(Time.unscaledTime, out displayedCounts,
                (ids, counts) => DyLoginService.FitGiftQuery(session.refreshToken, ids, counts));

        /// <summary>补查只更新履约条件。请求无效时释放整批占用，下一次按退避时间重查。</summary>
        internal void CompleteGiftChecks(string[] requested, string[] applied) =>
            _ledger.CompleteGiftChecks(requested, applied, Time.unscaledTime);

        /// <summary>按抖音原始消息编号和类型上报，覆盖仅主服先到的场景。</summary>
        private bool Report(InteractionKind kind, string id)
        {
            string type = kind switch
            {
                InteractionKind.Comment => PushMessageTypes.LiveComment,
                InteractionKind.Gift => PushMessageTypes.LiveGift,
                InteractionKind.Like => PushMessageTypes.LiveLike,
                InteractionKind.Visitor => PushMessageTypes.LiveEnterRoom,
                _ => throw new ArgumentOutOfRangeException(nameof(kind))
            };
            try
            {
                _ack.ReportAck(id, type);
                return true;
            }
            catch (Exception)
            {
                Debug.LogWarning("[DY] 互动履约上报失败。");
                return false;
            }
        }

        /// <summary>仅由取得本房停推授权的最后一个客户端调用，覆盖接管前已启动的四类任务。</summary>
        internal Task StopGrantedTasksAsync(CancellationToken timeout, Func<bool> stillOwner) =>
            StopRoomTasksAsync(_starting, type => _service.StopPushTaskAsync(type), timeout, stillOwner);

        internal static Task StopRoomTasksAsync(IReadOnlyDictionary<string, Task> starting,
            Func<string, Task> stop, CancellationToken timeout, Func<bool> stillOwner)
        {
            var requests = new List<Task>();
            foreach (string type in Types) requests.Add(StopTypeAsync(type));
            return Task.WhenAll(requests);

            async Task StopTypeAsync(string type)
            {
                if (timeout.IsCancellationRequested || !stillOwner()) return;
                if (starting.TryGetValue(type, out Task start) && !start.IsCompleted)
                {
                    // 新端的启动请求可能一直挂起，仍给原房间任务预留停推时间。
                    using var startingWindow = CancellationTokenSource.CreateLinkedTokenSource(timeout);
                    startingWindow.CancelAfter(500);
                    await WaitWithinGrantAsync(start, startingWindow.Token);
                }
                if (!timeout.IsCancellationRequested && stillOwner())
                    await WaitWithinGrantAsync(stop(type), timeout);
            }
        }

        /// <summary>SDK 调用不能取消。授权到期后解除等待，迟到的启动结果不能再触发停推。</summary>
        internal static async Task<bool> WaitWithinGrantAsync(Task operation, CancellationToken timeout)
        {
            if (!operation.IsCompleted)
            {
                var expired = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                using var registration = timeout.Register(() => expired.TrySetResult(true));
                if (await Task.WhenAny(operation, expired.Task) != operation)
                {
                    _ = operation.ContinueWith(t => { _ = t.Exception; }, TaskContinuationOptions.OnlyOnFaulted);
                    return false;
                }
            }
            await operation;
            return !timeout.IsCancellationRequested;
        }

        /// <summary>释放本地监听。被顶号时只执行此方法，不影响新连接的全房推送。</summary>
        public void Dispose()
        {
            _ledger.EndSession();
            if (!_subscribed) return;
            _subscribed = false;
            _service.OnMessage -= OnMessage;
            _service.OnConnectionStateChanged -= OnConnectionChanged;
        }
    }
}
