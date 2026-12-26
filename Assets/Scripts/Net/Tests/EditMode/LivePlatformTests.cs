using System;
using System.IO;
using NUnit.Framework;
using WorldIsMine.Net.Platform;
using WorldIsMine.Net.Platform.Dy;

namespace WorldIsMine.Net.Tests
{
    /// <summary>验证 SDK 和 WSS 的乱序、重复与履约条件，不连接真实直播平台。</summary>
    public sealed class LivePlatformTests
    {
        /// <summary>SDK 先到可以显示；游戏服务器未确认前不得上报入账礼物的完成状态。</summary>
        [Test]
        public void SdkFirstNeedsGameConfirmation()
        {
            var ledger = new LiveInteractionLedger();
            var gift = new LiveInteraction(InteractionKind.Gift, "9223372036854775810", "观众");
            int rendered = 0, reports = 0;
            ledger.Receive(gift, false);
            ledger.Receive(gift, false);
            ledger.PresentFrame(_ => { rendered++; return true; });
            ledger.AfterRender((_, id) => { reports++; return true; });
            Assert.AreEqual(1, rendered);
            Assert.AreEqual(0, reports);
            ledger.Receive(gift, true);
            ledger.Receive(gift, true);
            ledger.PresentFrame(_ => { rendered++; return true; });
            ledger.AfterRender((kind, id) =>
            {
                Assert.AreEqual(InteractionKind.Gift, kind);
                Assert.AreEqual(gift.Id, id);
                reports++;
                return true;
            });
            Assert.AreEqual(1, rendered);
            Assert.AreEqual(1, reports);
        }

        /// <summary>主服先到时只展示和上报一次，迟到的 SDK 消息不能覆盖权威数据。</summary>
        [Test]
        public void ServerFirstDoesNotRepeatEffects()
        {
            var ledger = new LiveInteractionLedger();
            int rendered = 0, reports = 0;
            ledger.Receive(new LiveInteraction(InteractionKind.Gift, "g1", "观众", count: 5, giftId: 8), true);
            ledger.PresentFrame(gift =>
            {
                Assert.AreEqual(5, gift.Count);
                Assert.AreEqual(8, gift.GiftId);
                rendered++;
                return true;
            });
            ledger.AfterRender((_, id) => { reports++; return true; });
            ledger.Receive(new LiveInteraction(InteractionKind.Gift, "g1", "观众"), false);
            ledger.PresentFrame(_ => { rendered++; return true; });
            ledger.AfterRender((_, id) => { reports++; return true; });
            Assert.AreEqual(1, rendered);
            Assert.AreEqual(1, reports);
        }

        /// <summary>无 UI 时暂停履约，恢复后区分不同类型的同号消息，只重试失败的上报。</summary>
        [Test]
        public void ReportsRequireAFrameAndAreScopedByMessageType()
        {
            var ledger = new LiveInteractionLedger();
            int likes = 0, comments = 0;
            ledger.Receive(new LiveInteraction(InteractionKind.Comment, "42", "观众", "加入"), false);
            ledger.Receive(new LiveInteraction(InteractionKind.Like, "42", "观众"), false);
            ledger.PresentFrame(_ => false);
            ledger.AfterRender((_, id) => throw new InvalidOperationException("未展示不可上报"));
            ledger.PresentFrame(_ => true);
            ledger.AfterRender((kind, id) =>
            {
                if (kind == InteractionKind.Like) { likes++; return true; }
                comments++;
                return false;
            });
            ledger.AfterRender((kind, id) =>
            {
                Assert.AreEqual(InteractionKind.Comment, kind);
                comments++;
                return true;
            });
            ledger.AfterRender((_, id) => throw new InvalidOperationException("已成功不可重发"));
            Assert.AreEqual(1, likes);
            Assert.AreEqual(2, comments);
        }

        /// <summary>礼物等候显示时，过量点赞不能挤掉礼物或提前触发履约。</summary>
        [Test]
        public void LikeBurstDoesNotEvictPendingGift()
        {
            var ledger = new LiveInteractionLedger();
            var gift = new LiveInteraction(InteractionKind.Gift, "gift", "观众");
            ledger.Receive(gift, false);
            for (int i = 0; i < 600; i++)
                ledger.Receive(new LiveInteraction(InteractionKind.Like, i.ToString(), "观众"), false);
            ledger.Receive(gift, true);
            int displays = 0, reports = 0;
            ledger.PresentFrame(message =>
            {
                if (message.Kind == InteractionKind.Gift) displays++;
                return true;
            });
            ledger.AfterRender((kind, id) =>
            {
                if (kind == InteractionKind.Gift && id == gift.Id) reports++;
                return true;
            });
            Assert.AreEqual(1, displays);
            Assert.AreEqual(1, reports);
        }

        /// <summary>断线礼物只在画面已交付后补查，查到确认与正常下发竞态时只履约一次。</summary>
        [Test]
        public void RecoverDisplayedGiftWithoutReplay()
        {
            var ledger = new LiveInteractionLedger();
            var gift = new LiveInteraction(InteractionKind.Gift, "9876543210987654321", "观众");
            int displays = 0, reports = 0;
            ledger.Receive(gift, false);
            ledger.ConfirmDisplayedGift(gift.Id);
            CollectionAssert.IsEmpty(ledger.TakeDueGiftChecks(10));
            ledger.PresentFrame(_ => { displays++; return true; });
            ledger.AfterRender((_, _) => throw new InvalidOperationException(), 10);
            CollectionAssert.IsEmpty(ledger.TakeDueGiftChecks(14));
            CollectionAssert.AreEqual(new[] { gift.Id }, ledger.TakeDueGiftChecks(15));
            CollectionAssert.IsEmpty(ledger.TakeDueGiftChecks(16));
            ledger.ConfirmDisplayedGift("unrelated");
            ledger.ConfirmDisplayedGift(gift.Id);
            ledger.Receive(gift, true);
            ledger.ConfirmDisplayedGift(gift.Id);
            ledger.PresentFrame(_ => { displays++; return true; });
            ledger.AfterRender((_, id) => { Assert.AreEqual(gift.Id, id); reports++; return true; });
            CollectionAssert.IsEmpty(ledger.TakeDueGiftChecks(100));
            Assert.AreEqual(1, displays);
            Assert.AreEqual(1, reports);
        }

        /// <summary>高峰期即使普通互动超过整段去重历史，也不能让同一礼物重播或漏掉补查。</summary>
        [Test]
        public void OrdinaryTrafficCannotEvictDisplayedGift()
        {
            var ledger = new LiveInteractionLedger();
            var gift = new LiveInteraction(InteractionKind.Gift, "keep", "观众");
            int displayed = 0, reports = 0;
            // 统计实际交付的礼物，忽略压力场景的点赞。
            bool Display(LiveInteraction item)
            {
                if (item.Kind == InteractionKind.Gift) displayed++;
                return true;
            }
            // 只统计礼物履约。
            bool Report(InteractionKind kind, string id)
            {
                if (kind == InteractionKind.Gift) reports++;
                return true;
            }
            ledger.Receive(gift, false);
            ledger.PresentFrame(Display);
            ledger.AfterRender(Report);
            for (int i = 0; i < 16385; ++i)
            {
                ledger.Receive(new LiveInteraction(InteractionKind.Like, i.ToString(), "观众"), false);
                ledger.PresentFrame(Display);
                ledger.AfterRender(Report);
            }
            CollectionAssert.AreEqual(new[] { gift.Id }, ledger.TakeDueGiftChecks(6));
            ledger.Receive(gift, true);
            ledger.PresentFrame(Display);
            ledger.AfterRender(Report, 7);
            ledger.ConfirmDisplayedGift(gift.Id);
            ledger.AfterRender(Report, 8);
            Assert.AreEqual(1, displayed);
            Assert.AreEqual(1, reports);
        }

        /// <summary>已经收到主服确认的礼物不占用补查名额，非法编号不能连累同批其他礼物。</summary>
        [Test]
        public void CompletedAndInvalidIdsDoNotDisplacePendingGiftChecks()
        {
            var ledger = new LiveInteractionLedger();
            foreach (string id in new[] { "valid", "PKEVT:local", "bad id", new string('x', 129) })
                ledger.Receive(new LiveInteraction(InteractionKind.Gift, id, "观众"), false);
            ledger.PresentFrame(_ => true);
            ledger.AfterRender((_, _) => true);
            for (int i = 0; i < 513; ++i)
            {
                var gift = new LiveInteraction(InteractionKind.Gift, i.ToString(), "观众");
                ledger.Receive(gift, false);
                ledger.PresentFrame(_ => true);
                ledger.AfterRender((_, _) => true);
                ledger.Receive(gift, true);
            }
            CollectionAssert.AreEqual(new[] { "valid" }, ledger.TakeDueGiftChecks(5));
        }

        /// <summary>渲染与帧末之间到达的确认只入队一次，瞬时上报故障不会在连续三帧耗尽重试。</summary>
        [Test]
        public void GiftReportRetriesWithDelayWithoutRedisplay()
        {
            var ledger = new LiveInteractionLedger();
            var gift = new LiveInteraction(InteractionKind.Gift, "gift", "观众");
            int attempts = 0;
            ledger.Receive(gift, false);
            ledger.PresentFrame(_ => true);
            ledger.Receive(gift, true);
            ledger.AfterRender((_, _) => ++attempts == 3, 10);
            ledger.Receive(gift, true);
            ledger.PresentFrame(_ => throw new InvalidOperationException("不能重复展示"));
            ledger.AfterRender((_, _) => ++attempts == 3, 10.5f);
            Assert.AreEqual(1, attempts);
            ledger.AfterRender((_, _) => ++attempts == 3, 11);
            ledger.AfterRender((_, _) => ++attempts == 3, 12);
            Assert.AreEqual(2, attempts);
            ledger.AfterRender((_, _) => ++attempts == 3, 13);
            ledger.AfterRender((_, _) => ++attempts == 3, 20);
            Assert.AreEqual(3, attempts);
        }

        /// <summary>短票过期和临时故障允许换票，顶号、撤权、封禁或身份冲突绝不能自动抢回房间。</summary>
        [TestCase("auth_ticket_expired", true)]
        [TestCase("room_closing", true)]
        [TestCase("anchor_bind_failed", true)]
        [TestCase("session_replaced", false)]
        [TestCase("session_kicked", false)]
        [TestCase("account_banned", false)]
        [TestCase("auth_ticket_revoked", false)]
        [TestCase("auth_identity_mismatch", false)]
        [TestCase("room_owned_by_other_anchor", false)]
        [TestCase("unknown", false)]
        public void RetryOnlyTransientBindFailures(string code, bool retry)
        {
            Assert.AreEqual(retry, DyLiveSession.CanRetryBind(code));
        }

        /// <summary>登录地址始终派生自安全 WebSocket 地址，拒绝额外的身份和查询参数。</summary>
        [Test]
        public void AuthGatewayRequiresWssAndRetainsPort()
        {
            Assert.AreEqual("https://game.test:8443/", DyLoginService.GetGateway("wss://game.test:8443/ws").AbsoluteUri);
            Assert.Throws<InvalidDataException>(() => DyLoginService.GetGateway("ws://game.test/ws"));
            Assert.Throws<InvalidDataException>(() => DyLoginService.GetGateway("wss://user@game.test/ws"));
            Assert.Throws<InvalidDataException>(() => DyLoginService.GetGateway("wss://game.test/ws?token=x"));
        }
    }
}
