using System;
using System.Collections.Generic;

namespace WorldIsMine.Net.Platform
{
    /// <summary>在主线程合并本场的 SDK 与主服展示，独立于主服的入账、出兵和计分。</summary>
    public sealed class LiveInteractionLedger
    {
        /// <summary>只跟踪最近消息的展示和履约。原始消息在展示后即可释放。</summary>
        private sealed class Entry
        {
            public readonly InteractionKind Kind;
            public readonly string Id;
            public LiveInteraction Message;
            public bool Confirmed;
            public bool Rendered;
            public int PresentedCount;
            public bool Rejected;
            public bool Remembered;
            public int Attempts;
            public int Checks;
            public bool Checking;
            public int FailedChecks;
            public float CheckAfter;
            public float RetryAfter;
            public LinkedListNode<Entry> Waiting;
            public LinkedListNode<Entry> Queued;
            public LinkedListNode<Entry> Reporting;

            /// <summary>展示后只保留去重和履约所需的标识，不再保留观众昵称和消息正文。</summary>
            public Entry(LiveInteraction message, bool confirmed)
            {
                Kind = message.Kind;
                Id = message.Id;
                Message = message;
                Confirmed = confirmed || Kind != InteractionKind.Gift;
            }

            /// <summary>游戏层先报告出兵失败时，只记下消息号，不产生新的显示请求。</summary>
            public Entry(string rejectedGiftId)
            {
                Kind = InteractionKind.Gift;
                Id = rejectedGiftId;
            }
        }

        private const int HistoryLimit = 16384;
        private const int DisplayLimit = 512;
        private readonly Func<InteractionKind, string, bool> _finishPresentation;
        private readonly Action _onGiftOverflow;
        private readonly Action<string> _onGiftFailure;
        private bool _overflowReported;
        private bool _checkOverflowReported;
        private bool _ended;
        private bool _returnToLatest;
        private readonly Dictionary<(InteractionKind, string), Entry> _history =
            new Dictionary<(InteractionKind, string), Entry>();
        private readonly Queue<(InteractionKind, string)> _order = new Queue<(InteractionKind, string)>();
        private readonly Queue<(InteractionKind, string)> _giftOrder = new Queue<(InteractionKind, string)>();
        private readonly LinkedList<Entry> _pending = new LinkedList<Entry>();
        private readonly LinkedList<Entry> _gifts = new LinkedList<Entry>();
        private readonly LinkedList<Entry> _completedGifts = new LinkedList<Entry>();
        private readonly List<Entry> _frame = new List<Entry>(6);
        private readonly LinkedList<Entry> _reports = new LinkedList<Entry>();
        private readonly LinkedList<Entry> _unconfirmed = new LinkedList<Entry>();

        /// <summary>要求展示层在帧末确认该消息已可见，不能仅凭分配了聊天节点就上报。</summary>
        public LiveInteractionLedger(Func<InteractionKind, string, bool> finishPresentation, Action onGiftOverflow = null,
            Action<string> onGiftFailure = null)
        {
            _finishPresentation = finishPresentation ?? throw new ArgumentNullException(nameof(finishPresentation));
            _onGiftOverflow = onGiftOverflow;
            _onGiftFailure = onGiftFailure;
        }

        /// <summary>顶号、撤权或退出时终止本场。迟到的补查和下一帧均不能再触发上报。</summary>
        public void EndSession()
        {
            _ended = true;
            _history.Clear();
            _order.Clear();
            _giftOrder.Clear();
            _pending.Clear();
            _gifts.Clear();
            _completedGifts.Clear();
            _frame.Clear();
            _reports.Clear();
            _unconfirmed.Clear();
        }

        /// <summary>与主服收件和补查接口使用相同的编号范围，避免一个非法编号导致整批补查失败。</summary>
        private static bool IsGiftIdValid(string id)
        {
            if (id.Length > 128 || id.StartsWith("pkevt:", StringComparison.OrdinalIgnoreCase)) return false;
            foreach (char c in id)
                if (c < '!' || c > '~') return false;
            return true;
        }

        /// <summary>按消息种类和原始编号合并。只有主服送达才能令礼物进入可履约状态。</summary>
        public void Receive(LiveInteraction message, bool serverConfirmed)
        {
            if (_ended || string.IsNullOrWhiteSpace(message.Id) ||
                (message.Kind == InteractionKind.Gift && !IsGiftIdValid(message.Id))) return;
            var key = (message.Kind, message.Id);
            if (_history.TryGetValue(key, out Entry entry))
            {
                if (serverConfirmed && !entry.Confirmed && !entry.Rejected)
                {
                    if (entry.Rendered && entry.PresentedCount == message.Count)
                    {
                        ConfirmDisplayedGift(message.Id);
                        return;
                    }
                    bool correct = entry.Rendered;
                    if (correct)
                    {
                        // 已展示的旧数量不能证明这笔礼物已履约。撤销旧补查，仅更新展示。
                        StopChecking(entry);
                        entry.Rendered = false;
                    }
                    entry.Confirmed = true;
                    entry.Message = new LiveInteraction(message.Kind, message.Id, entry.Message?.Name ?? message.Name,
                        count: message.Count, giftId: message.GiftId) { CorrectsGift = correct };
                    if (correct)
                    {
                        Enqueue(entry);
                        return;
                    }
                    // 同帧已交给面板的消息由帧末处理，仍在排队的礼物立即转入受保护队列。
                    if (entry.Queued != null)
                    {
                        Unqueue(entry);
                        Enqueue(entry);
                    }
                }
                return;
            }

            entry = new Entry(message, serverConfirmed);
            _history.Add(key, entry);
            Enqueue(entry);
        }

        /// <summary>已完成礼物独占与礼物去重窗口等大的队列。过载时保留先到的凭据并告警，未展示不履约。</summary>
        private void Enqueue(Entry entry, bool retry = false)
        {
            var queue = entry.Kind != InteractionKind.Gift ? _pending : entry.Confirmed ? _completedGifts : _gifts;
            if (retry)
            {
                entry.Queued = queue.AddFirst(entry);
                return;
            }
            if (queue == _completedGifts)
            {
                // 本帧已分配的行可能被裁切，需要预留重试位置。
                if (queue.Count + _frame.Count >= HistoryLimit)
                {
                    RejectGift(entry.Id);
                    if (!_overflowReported) _onGiftOverflow?.Invoke();
                    _overflowReported = true;
                    return;
                }
                _overflowReported = false;
            }
            else if (queue.Count >= DisplayLimit)
            {
                Entry dropped = queue.First.Value;
                Unqueue(dropped);
                _history.Remove((dropped.Kind, dropped.Id));
            }
            entry.Queued = queue.AddLast(entry);
        }

        /// <summary>转入已完成队列、交给面板或明确拒绝时移除原排队位置。</summary>
        private static void Unqueue(Entry entry)
        {
            if (entry.Queued == null) return;
            entry.Queued.List.Remove(entry.Queued);
            entry.Queued = null;
        }

        /// <summary>先交付已完成礼物。积压时请求视口回到最新消息，仍由帧末核实是否真正上屏。</summary>
        public void PresentFrame(Func<LiveInteraction, bool> show)
        {
            if (show == null || _frame.Count > 0) return;
            if (_completedGifts.Count >= DisplayLimit) _returnToLatest = true;
            while (_frame.Count < 6)
            {
                var gifts = _completedGifts.Count > 0 ? _completedGifts : _gifts;
                var queue = gifts.Count > 0 && (_frame.Count < 4 || _pending.Count == 0) ? gifts : _pending;
                if (queue.Count == 0) return;
                Entry entry = queue.First.Value;
                entry.Message.ReturnToLatest = queue == _completedGifts && _returnToLatest;
                var presented = entry.Message;
                if (!show(presented)) return;
                entry.PresentedCount = presented.Count;
                Unqueue(entry);
                _frame.Add(entry);
            }
        }

        /// <summary>展示完成和明确拒绝的记录共享同一个有界去重窗口，普通互动不能淘汰礼物。</summary>
        private void Remember(Entry entry)
        {
            if (entry.Remembered) return;
            entry.Remembered = true;
            var order = entry.Kind == InteractionKind.Gift ? _giftOrder : _order;
            if (order.Count >= HistoryLimit)
            {
                var key = order.Dequeue();
                Entry retired = _history[key];
                _history.Remove(key);
                if (retired.Reporting != null)
                {
                    StopReporting(retired);
                    if (retired.Kind == InteractionKind.Gift)
                        _onGiftFailure?.Invoke($"礼物履约队列达到上限，消息 {retired.Id} 未上报。");
                }
            }
            order.Enqueue((entry.Kind, entry.Id));
        }

        /// <summary>仅将帧末可见的消息记为已展示，待核账队列独立于展示缓冲和已完成历史。</summary>
        public void AfterRender(Func<InteractionKind, string, bool> report, float now = 0, bool canRetryReports = true)
        {
            foreach (Entry e in _frame)
            {
                // 已拒绝的条目也要通知面板释放本帧的节点引用。
                bool visible = _finishPresentation(e.Kind, e.Id);
                if (e.Rejected || !visible) continue;
                if (e.Kind == InteractionKind.Gift && e.PresentedCount != e.Message.Count)
                {
                    // 主服回包可能在交给面板之后、帧末之前到达。下一帧按新数量更正原行。
                    e.Message.CorrectsGift = true;
                    continue;
                }
                e.Rendered = true;
                e.Message = null;
                if (e.Confirmed) QueueReport(e);
                else if (_unconfirmed.Count >= HistoryLimit)
                {
                    // 保留最早的待查请求。溢出项仍接受迟到的主服确认，不重复展示。
                    Remember(e);
                    if (!_checkOverflowReported)
                        _onGiftFailure?.Invoke($"已展示礼物待查队列已满，从消息 {e.Id} 起部分礼物只能等待主服下发。");
                    _checkOverflowReported = true;
                }
                else
                {
                    // 先给 WSS 正常下发留时间。仅查已展示的 SDK 礼物，不补放历史表现。
                    _checkOverflowReported = false;
                    e.CheckAfter = now + 5;
                    e.Waiting = _unconfirmed.AddLast(e);
                }
            }
            // 逆序放回队首，保留被裁掉的行相互之间的次序。
            for (int i = _frame.Count - 1; i >= 0; i--)
                if (!_frame[i].Rendered && !_frame[i].Rejected) Enqueue(_frame[i], retry: true);
            _frame.Clear();
            if (_completedGifts.Count == 0) _returnToLatest = false;
            // 异常积压时限制每帧扫描量，避免恢复连接后在一帧内重发整场礼物。
            int remaining = Math.Min(_reports.Count, 64);
            while (remaining-- > 0 && _reports.Count > 0)
            {
                var node = _reports.First;
                Entry e = node.Value;
                StopReporting(e);
                if (e.Kind == InteractionKind.Gift && e.Attempts > 0 && !canRetryReports)
                {
                    // 只暂停已抛错的礼物。未尝试的上报仍交给 SDK，恢复时优先补报。
                    e.RetryAfter = 0;
                }
                else if (now >= e.RetryAfter)
                {
                    if (report(e.Kind, e.Id) || _ended || e.Rejected) continue;
                    if (++e.Attempts >= (e.Kind == InteractionKind.Gift ? 6 : 3))
                    {
                        if (e.Kind == InteractionKind.Gift)
                            _onGiftFailure?.Invoke($"礼物消息 {e.Id} 履约上报连续失败 {e.Attempts} 次，请核对。");
                        continue;
                    }
                    if (e.Kind == InteractionKind.Gift) e.RetryAfter = now + (1 << (e.Attempts - 1));
                }
                _reports.AddLast(node);
                e.Reporting = node;
            }
        }

        /// <summary>主服已确认且已展示的消息才进入上报队列；队列与去重历史一同过期。</summary>
        private void QueueReport(Entry entry)
        {
            Remember(entry);
            entry.Reporting = _reports.AddLast(entry);
        }

        /// <summary>移除即将尝试、已失效或已被拒绝的上报。</summary>
        private void StopReporting(Entry entry)
        {
            if (entry.Reporting == null) return;
            _reports.Remove(entry.Reporting);
            entry.Reporting = null;
        }

        /// <summary>仅在主服连接可用时取一批待核实的礼物，按原始消息号限次查询。</summary>
        public string[] TakeDueGiftChecks(float now) => TakeDueGiftChecks(now, out _);

        /// <summary>仅占用本次能写入请求的编号。剩余条目保持到期，不消耗重试机会。</summary>
        public string[] TakeDueGiftChecks(float now, out int[] displayedCounts,
            Func<string[], int[], int> fit = null)
        {
            List<Entry> batch = null;
            int remaining = _unconfirmed.Count;
            while (remaining-- > 0)
            {
                var node = _unconfirmed.First;
                _unconfirmed.RemoveFirst();
                Entry entry = node.Value;
                _unconfirmed.AddLast(node);
                if (!entry.Checking && now >= entry.CheckAfter)
                {
                    (batch ??= new List<Entry>()).Add(entry);
                }
                if (batch?.Count == 32) break;
            }
            if (batch == null)
            {
                displayedCounts = Array.Empty<int>();
                return Array.Empty<string>();
            }
            var ids = new string[batch.Count];
            displayedCounts = new int[batch.Count];
            for (int i = 0; i < batch.Count; ++i)
            {
                ids[i] = batch[i].Id;
                displayedCounts[i] = batch[i].PresentedCount;
            }
            int count = fit?.Invoke(ids, displayedCounts) ?? ids.Length;
            if (count < 1 || count > ids.Length) throw new ArgumentOutOfRangeException(nameof(fit));
            Array.Resize(ref ids, count);
            Array.Resize(ref displayedCounts, count);
            for (int i = 0; i < count; ++i) batch[i].Checking = true;
            return ids;
        }

        /// <summary>仅有效空结果消耗四次核账机会。传输失败或换票时传入空引用，退避至最多一分钟。</summary>
        public void CompleteGiftChecks(string[] requested, string[] applied, float now)
        {
            foreach (string id in requested)
            {
                if (!_history.TryGetValue((InteractionKind.Gift, id), out Entry entry) ||
                    entry.Waiting == null || !entry.Checking) continue;
                entry.Checking = false;
                if (applied == null)
                {
                    entry.FailedChecks = Math.Min(entry.FailedChecks + 1, 6);
                    entry.CheckAfter = now + Math.Min(60, 1 << entry.FailedChecks);
                    continue;
                }
                if (Array.IndexOf(applied, id) >= 0)
                {
                    ConfirmDisplayedGift(id);
                    continue;
                }
                entry.FailedChecks = 0;
                entry.CheckAfter = now + (10 << entry.Checks);
                if (++entry.Checks < 4) continue;
                StopChecking(entry);
                Remember(entry);
            }
        }

        /// <summary>仅补回已显示礼物的履约确认，查询结果不创建展示或战斗事件。</summary>
        public void ConfirmDisplayedGift(string id)
        {
            if (string.IsNullOrEmpty(id) || !_history.TryGetValue((InteractionKind.Gift, id), out Entry entry) ||
                !entry.Rendered || entry.Confirmed || entry.Rejected) return;
            entry.Confirmed = true;
            StopChecking(entry);
            QueueReport(entry);
        }

        /// <summary>出兵明确失败后，迟到的主服通知、补查响应和已排队的上报均不能恢复履约资格。</summary>
        public void RejectGift(string id)
        {
            if (_ended || string.IsNullOrWhiteSpace(id) || !IsGiftIdValid(id)) return;
            var key = (InteractionKind.Gift, id);
            if (!_history.TryGetValue(key, out Entry entry))
            {
                entry = new Entry(id);
                _history.Add(key, entry);
            }
            if (entry.Rejected) return;
            entry.Rejected = true;
            entry.Confirmed = false;
            entry.Message = null;
            Unqueue(entry);
            StopChecking(entry);
            StopReporting(entry);
            Remember(entry);
        }

        /// <summary>已确认或拒绝的礼物不再占用补查名额。</summary>
        private void StopChecking(Entry entry)
        {
            if (entry.Waiting != null)
            {
                _unconfirmed.Remove(entry.Waiting);
                entry.Waiting = null;
            }
        }
    }
}
