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
            public int Attempts;
            public int Checks;
            public float CheckAfter;
            public float RetryAfter;
            public LinkedListNode<Entry> Waiting;

            /// <summary>展示后只保留去重和履约所需的标识，不再保留观众昵称和消息正文。</summary>
            public Entry(LiveInteraction message, bool confirmed)
            {
                Kind = message.Kind;
                Id = message.Id;
                Message = message;
                Confirmed = confirmed || Kind != InteractionKind.Gift;
            }
        }

        private const int HistoryLimit = 16384;
        private const int DisplayLimit = 512;
        private readonly Dictionary<(InteractionKind, string), Entry> _history =
            new Dictionary<(InteractionKind, string), Entry>();
        private readonly Queue<(InteractionKind, string)> _order = new Queue<(InteractionKind, string)>();
        private readonly Queue<(InteractionKind, string)> _giftOrder = new Queue<(InteractionKind, string)>();
        private readonly Queue<Entry> _pending = new Queue<Entry>();
        private readonly Queue<Entry> _gifts = new Queue<Entry>();
        private readonly Queue<Entry> _frame = new Queue<Entry>();
        private readonly Queue<Entry> _reports = new Queue<Entry>();
        private readonly LinkedList<Entry> _unconfirmed = new LinkedList<Entry>();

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
            if (string.IsNullOrWhiteSpace(message.Id) ||
                (message.Kind == InteractionKind.Gift && !IsGiftIdValid(message.Id))) return;
            var key = (message.Kind, message.Id);
            if (_history.TryGetValue(key, out Entry entry))
            {
                if (serverConfirmed && !entry.Confirmed)
                {
                    if (entry.Rendered)
                    {
                        ConfirmDisplayedGift(message.Id);
                        return;
                    }
                    entry.Confirmed = true;
                    entry.Message = new LiveInteraction(message.Kind, message.Id, entry.Message.Name,
                        count: message.Count, giftId: message.GiftId);
                }
                return;
            }

            entry = new Entry(message, serverConfirmed);
            _history.Add(key, entry);
            Enqueue(entry);
        }

        /// <summary>普通互动突发时不挤掉礼物，只保留最近的展示请求。</summary>
        private void Enqueue(Entry entry)
        {
            var queue = entry.Kind == InteractionKind.Gift ? _gifts : _pending;
            if (queue.Count >= DisplayLimit)
            {
                Entry dropped = queue.Dequeue();
                // 尚未展示，后续收到主服消息或重投时允许重新排队。
                _history.Remove((dropped.Kind, dropped.Id));
            }
            queue.Enqueue(entry);
        }

        /// <summary>交给聊天面板。面板尚未激活时等待下一帧，限制同帧创建的节点数。</summary>
        public void PresentFrame(Func<LiveInteraction, bool> show)
        {
            if (show == null) return;
            for (int i = 0; i < 6 && (_pending.Count > 0 || _gifts.Count > 0); i++)
            {
                // 同帧有弹幕时保留两个展示位，避免持续送礼导致弹幕完全停顿。
                var queue = _gifts.Count > 0 && (i < 4 || _pending.Count == 0) ? _gifts : _pending;
                if (!show(queue.Peek().Message)) return;
                _frame.Enqueue(queue.Dequeue());
            }
        }

        /// <summary>只在绘制后记入去重历史。点赞和评论不能淘汰礼物，礼物上报失败时隔一秒、两秒各重试一次。</summary>
        public void AfterRender(Func<InteractionKind, string, bool> report, float now = 0)
        {
            while (_frame.Count > 0)
            {
                Entry e = _frame.Dequeue();
                e.Rendered = true;
                e.Message = null;
                var order = e.Kind == InteractionKind.Gift ? _giftOrder : _order;
                if (order.Count >= HistoryLimit) _history.Remove(order.Dequeue());
                order.Enqueue((e.Kind, e.Id));
                if (e.Confirmed) _reports.Enqueue(e);
                else
                {
                    // 先给 WSS 正常下发留时间。仅查已展示的 SDK 礼物，不补放历史表现。
                    if (_unconfirmed.Count >= DisplayLimit)
                    {
                        _unconfirmed.First.Value.Waiting = null;
                        _unconfirmed.RemoveFirst();
                    }
                    e.CheckAfter = now + 5;
                    e.Waiting = _unconfirmed.AddLast(e);
                }
            }
            int remaining = _reports.Count;
            while (remaining-- > 0)
            {
                Entry e = _reports.Dequeue();
                if (now < e.RetryAfter)
                {
                    _reports.Enqueue(e);
                    continue;
                }
                if (report(e.Kind, e.Id) || ++e.Attempts >= 3) continue;
                if (e.Kind == InteractionKind.Gift) e.RetryAfter = now + e.Attempts;
                _reports.Enqueue(e);
            }
        }

        /// <summary>仅在主服连接可用时取一批待核实的礼物，按原始消息号限次查询。</summary>
        public string[] TakeDueGiftChecks(float now)
        {
            List<string> ids = null;
            int remaining = _unconfirmed.Count;
            while (remaining-- > 0)
            {
                var node = _unconfirmed.First;
                _unconfirmed.RemoveFirst();
                Entry entry = node.Value;
                entry.Waiting = null;
                if (!_history.TryGetValue((InteractionKind.Gift, entry.Id), out Entry current) ||
                    current != entry) continue;
                if (now >= entry.CheckAfter)
                {
                    (ids ??= new List<string>()).Add(entry.Id);
                    entry.CheckAfter = now + (10 << entry.Checks);
                    entry.Checks++;
                }
                if (entry.Checks < 4)
                {
                    _unconfirmed.AddLast(node);
                    entry.Waiting = node;
                }
                if (ids?.Count == 32) break;
            }
            return ids?.ToArray() ?? Array.Empty<string>();
        }

        /// <summary>仅补回已显示礼物的履约确认，查询结果不创建展示或战斗事件。</summary>
        public void ConfirmDisplayedGift(string id)
        {
            if (string.IsNullOrEmpty(id) || !_history.TryGetValue((InteractionKind.Gift, id), out Entry entry) ||
                !entry.Rendered || entry.Confirmed) return;
            entry.Confirmed = true;
            if (entry.Waiting != null)
            {
                _unconfirmed.Remove(entry.Waiting);
                entry.Waiting = null;
            }
            _reports.Enqueue(entry);
        }
    }
}
