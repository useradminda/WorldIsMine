using System;
using System.Collections.Generic;
using System.IO;
using System.Linq.Expressions;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using WorldIsMine.Net.Platform;
using WorldIsMine.Net.Platform.Dy;
using WorldIsMine.Net.Runtime;
using WorldIsMine.Net.Services;

namespace WorldIsMine.Net.Tests
{
    /// <summary>验证 SDK 和 WSS 的乱序、重复与履约条件，不连接真实直播平台。</summary>
    public sealed class LivePlatformTests
    {
        /// <summary>无映射、缺兵、错兵、截断或溢出均不能视为完整履约。只用合成编号。</summary>
        [Test]
        public void DeliveryMatchesTheWholeGift()
        {
            var gift = new ClientProtocol.GameGiftConfig();
            Assert.IsFalse(GameConfigValidator.MatchesDelivery(gift, 1, null));
            gift.DisplayId = int.MaxValue;
            Assert.IsTrue(GameConfigValidator.MatchesDelivery(gift, 1, null));
            var spawn = new PlayerProtocol.GiftTroopSpawnData { TroopId = uint.MaxValue, TroopCount = 6 };
            Assert.IsFalse(GameConfigValidator.MatchesDelivery(gift, 1, spawn));
            gift.TroopId = spawn.TroopId;
            gift.TroopCount = 2;
            gift.RedUnitId = int.MaxValue;
            Assert.IsFalse(GameConfigValidator.MatchesDelivery(gift, 3, spawn));
            gift.BlueUnitId = int.MaxValue - 1;
            Assert.IsTrue(GameConfigValidator.MatchesDelivery(gift, 3, spawn));
            Assert.IsFalse(GameConfigValidator.MatchesDelivery(gift, 3, null));
            Assert.IsFalse(GameConfigValidator.MatchesDelivery(gift, 4, spawn));
            spawn.TroopId--;
            Assert.IsFalse(GameConfigValidator.MatchesDelivery(gift, 3, spawn));
            spawn.TroopId = gift.TroopId;
            gift.TroopCount = int.MaxValue;
            spawn.TroopCount = int.MaxValue - 2;
            Assert.IsFalse(GameConfigValidator.MatchesDelivery(gift, 3, spawn));
        }

        /// <summary>SDK 先到可以显示；游戏服务器未确认前不得上报入账礼物的完成状态。</summary>
        [Test]
        public void SdkFirstNeedsGameConfirmation()
        {
            var ledger = new LiveInteractionLedger((_, _) => true);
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

        [TestCase(true)]
        [TestCase(false)]
        public void SdkQuantityCorrectionRequiresNewVisibleFrame(bool sameFrame)
        {
            bool visible = true;
            var ledger = new LiveInteractionLedger((_, _) => visible);
            var sdk = new LiveInteraction(InteractionKind.Gift, "g", "viewer", count: 1);
            var server = new LiveInteraction(InteractionKind.Gift, "g", "viewer", count: 3, giftId: 2);
            int reports = 0;
            bool Report(InteractionKind kind, string id) { reports++; return true; }
            ledger.Receive(sdk, false);
            ledger.PresentFrame(x => { Assert.AreEqual(1, x.Count); return true; });
            if (!sameFrame)
            {
                ledger.AfterRender(Report);
                CollectionAssert.AreEqual(new[] { "g" }, ledger.TakeDueGiftChecks(5, out var shown));
                CollectionAssert.AreEqual(new[] { 1 }, shown);
            }
            ledger.Receive(server, true);
            ledger.Receive(server, true);
            if (!sameFrame) ledger.CompleteGiftChecks(new[] { "g" }, new[] { "g" }, 6);
            ledger.AfterRender(Report);
            Assert.AreEqual(0, reports);
            int corrections = 0;
            bool Correct(LiveInteraction x)
            {
                Assert.IsTrue(x.CorrectsGift);
                Assert.AreEqual(3, x.Count);
                Assert.AreEqual(2, x.GiftId);
                corrections++;
                return true;
            }
            visible = false;
            ledger.PresentFrame(Correct);
            ledger.AfterRender(Report);
            Assert.AreEqual(0, reports);
            visible = true;
            ledger.PresentFrame(Correct);
            ledger.AfterRender(Report);
            ledger.Receive(server, true);
            ledger.PresentFrame(Correct);
            ledger.AfterRender(Report);
            Assert.AreEqual(2, corrections);
            Assert.AreEqual(1, reports);
            CollectionAssert.IsEmpty(ledger.TakeDueGiftChecks(100));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void GiftQueryFitsUtf8LimitWithoutLosingDisplayedCounts(bool escaped)
        {
            var ledger = new LiveInteractionLedger((_, _) => true);
            string token = new string('t', 43);
            var ids = new string[32];
            for (int i = 0; i < ids.Length; i++)
            {
                ids[i] = new string(escaped ? '\\' : 'a', 126) + i.ToString("D2");
                ledger.Receive(new LiveInteraction(InteractionKind.Gift, ids[i], "viewer", count: i + 1), false);
                ledger.PresentFrame(_ => true);
                ledger.AfterRender((_, _) => throw new InvalidOperationException());
            }
            var seen = new HashSet<string>();
            int batches = 0;
            while (seen.Count < ids.Length)
            {
                var due = ledger.TakeDueGiftChecks(6, out var counts,
                    (batch, shown) => DyLoginService.FitGiftQuery(token, batch, shown));
                Assert.IsNotEmpty(due);
                Assert.AreEqual(due.Length, counts.Length);
                int bytes = System.Text.Encoding.UTF8.GetByteCount(JsonUtility.ToJson(
                    new QuerySizeSample { refreshToken = token, messageIds = due, displayedCounts = counts }));
                Assert.LessOrEqual(bytes, 8192);
                for (int i = 0; i < due.Length; i++)
                {
                    Assert.IsTrue(seen.Add(due[i]));
                    Assert.AreEqual(Array.IndexOf(ids, due[i]) + 1, counts[i]);
                }
                batches++;
            }
            Assert.AreEqual(escaped, batches > 1);
            CollectionAssert.IsEmpty(ledger.TakeDueGiftChecks(6));
        }

        [TestCase(8192)]
        [TestCase(8193)]
        public void EscapedGiftQuerySplitsOnlyAboveExactByteLimit(int target)
        {
            var sample = new QuerySizeSample
            {
                refreshToken = new string('t', 43),
                messageIds = new string[32],
                displayedCounts = new int[32]
            };
            for (int i = 0; i < 32; ++i)
            {
                sample.messageIds[i] = new string('\\', 126) + i.ToString("D2");
                sample.displayedCounts[i] = i + 1;
            }
            int Bytes() => System.Text.Encoding.UTF8.GetByteCount(JsonUtility.ToJson(sample));
            // 反斜线换成普通字符，转义后的 JSON 每个少一个字节。
            int excess = Bytes() - target;
            for (int i = 0; excess > 0 && i < 32; ++i)
            {
                int count = Math.Min(excess, 126);
                sample.messageIds[i] = new string('a', count) + sample.messageIds[i].Substring(count);
                excess -= count;
            }
            Assert.AreEqual(target, Bytes());
            int fit = DyLoginService.FitGiftQuery(sample.refreshToken, sample.messageIds, sample.displayedCounts);
            Assert.AreEqual(target == 8192, fit == 32);
            Assert.Greater(fit, 0);
        }

        [Serializable]
        private sealed class QuerySizeSample
        {
            public string refreshToken;
            public string[] messageIds;
            public int[] displayedCounts;
        }

        /// <summary>主服先到时只展示和上报一次，迟到的 SDK 消息不能覆盖权威数据。</summary>
        [Test]
        public void ServerFirstDoesNotRepeatEffects()
        {
            var ledger = new LiveInteractionLedger((_, _) => true);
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
            var ledger = new LiveInteractionLedger((_, _) => true);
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
            var ledger = new LiveInteractionLedger((_, _) => true);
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
            var ledger = new LiveInteractionLedger((_, _) => true);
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
            var ledger = new LiveInteractionLedger((_, _) => true);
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
            var ledger = new LiveInteractionLedger((_, _) => true);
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

        /// <summary>断线时的第 513 条不能挤掉已经展示的首件，补查和迟到的主服确认只能履约一次。</summary>
        [Test]
        public void DisplayedGiftsKeepTheirOwnLookupCapacity()
        {
            var ledger = new LiveInteractionLedger((_, _) => true);
            for (int i = 0; i < 513; i++)
            {
                ledger.Receive(new LiveInteraction(InteractionKind.Gift, i.ToString(), "观众"), false);
                ledger.PresentFrame(_ => true);
                ledger.AfterRender((_, _) => throw new InvalidOperationException("无主服确认"));
            }
            var firstBatch = ledger.TakeDueGiftChecks(5);
            Assert.AreEqual(32, firstBatch.Length);
            Assert.AreEqual("0", firstBatch[0]);
            ledger.CompleteGiftChecks(firstBatch, new[] { "0", "512" }, 5);
            ledger.Receive(new LiveInteraction(InteractionKind.Gift, "0", "观众"), true);
            ledger.PresentFrame(_ => throw new InvalidOperationException("不应补放"));
            var reports = new List<string>();
            ledger.AfterRender((_, id) => { reports.Add(id); return true; });
            CollectionAssert.AreEqual(new[] { "0" }, reports);
        }

        /// <summary>旧连接被拒和临时故障不能触发在线会话到期。</summary>
        [Test]
        public void OnlyConfirmedOnlineLimitEndsGiftLookups()
        {
            const string expired = "{\"error\":\"session_limit_reached\"}";
            var checks = new DyGiftChecks();
            var limit = DyLoginService.ReadGiftResult(HttpStatusCode.Unauthorized, expired);
            Assert.IsNull(checks.Accept(limit, current: false));
            Assert.IsNull(checks.Accept(new[] { "old" }, current: false));
            Assert.IsFalse(checks.LimitReached);
            CollectionAssert.IsEmpty(checks.Accept(
                DyLoginService.ReadGiftResult(HttpStatusCode.OK, "{\"applied\":[]}"), current: true));
            Assert.IsFalse(checks.LimitReached);
            Assert.Throws<HttpRequestException>(() =>
                DyLoginService.ReadGiftResult(HttpStatusCode.Unauthorized, "{\"error\":\"refresh_expired\"}"));
            Assert.Throws<HttpRequestException>(() =>
                DyLoginService.ReadGiftResult(HttpStatusCode.ServiceUnavailable, expired));
            Assert.Throws<InvalidDataException>(() => DyLoginService.ReadGiftResult(HttpStatusCode.OK, "{}"));
            Assert.IsNull(checks.Accept(limit, current: true));
            Assert.IsTrue(checks.LimitReached);
            StringAssert.Contains("重新启动", checks.Status);
            Assert.IsFalse(new DyGiftChecks().LimitReached);
        }

        /// <summary>补查到期不清空待重试的回执，也不能提前确认 SDK 礼物。随后主服直达仍可各履约一次。</summary>
        [Test]
        public void GiftLookupLimitKeepsReportRetriesAndLiveConfirmations()
        {
            var ledger = new LiveInteractionLedger((_, _) => true);
            var checks = new DyGiftChecks();
            var pending = new LiveInteraction(InteractionKind.Gift, "pending", "观众");
            ledger.Receive(pending, false);
            ledger.Receive(new LiveInteraction(InteractionKind.Gift, "retry", "观众"), true);
            ledger.PresentFrame(_ => true);
            ledger.AfterRender((_, id) => { Assert.AreEqual("retry", id); return false; });
            var batch = ledger.TakeDueGiftChecks(5);
            CollectionAssert.AreEqual(new[] { "pending" }, batch);
            var result = DyLoginService.ReadGiftResult(HttpStatusCode.Unauthorized,
                "{\"error\":\"session_limit_reached\"}");
            ledger.CompleteGiftChecks(batch, checks.Accept(result, current: true), 5);
            Assert.IsTrue(checks.LimitReached);
            var reports = new List<string>();
            bool Report(InteractionKind kind, string id) { reports.Add(id); return true; }
            ledger.AfterRender(Report, 5);
            CollectionAssert.AreEqual(new[] { "retry" }, reports);
            ledger.Receive(pending, true);
            ledger.Receive(pending, true);
            ledger.AfterRender(Report, 6);
            ledger.AfterRender(Report, 100);
            CollectionAssert.AreEqual(new[] { "retry", "pending" }, reports);
        }

        /// <summary>连续服务异常及一次换票作废都不扣核账次数，退避后原消息仍可确认。</summary>
        [Test]
        public void FailedOrStaleLookupsKeepTheGiftEligible()
        {
            var ledger = new LiveInteractionLedger((_, _) => true);
            var gift = new LiveInteraction(InteractionKind.Gift, "original", "观众");
            ledger.Receive(gift, false);
            ledger.PresentFrame(_ => true);
            ledger.AfterRender((_, _) => throw new InvalidOperationException("无主服确认"));
            float due = 5;
            for (int i = 0; i < 7; i++)
            {
                var batch = ledger.TakeDueGiftChecks(due);
                CollectionAssert.AreEqual(new[] { gift.Id }, batch);
                CollectionAssert.IsEmpty(ledger.TakeDueGiftChecks(due + 1));
                if (i < 6)
                    Assert.Throws<HttpRequestException>(() =>
                        DyLoginService.ReadGiftResult(HttpStatusCode.ServiceUnavailable, "{}"));
                // 异常与换票作废均按无有效结果交还原批次。
                ledger.CompleteGiftChecks(batch, null, due);
                due += Math.Min(60, 2 << i);
                CollectionAssert.IsEmpty(ledger.TakeDueGiftChecks(due - 1));
            }
            var recovered = ledger.TakeDueGiftChecks(due);
            CollectionAssert.AreEqual(new[] { gift.Id }, recovered);
            ledger.CompleteGiftChecks(recovered,
                DyLoginService.ReadGiftResult(HttpStatusCode.OK, "{\"applied\":[\"original\"]}"), due);
            ledger.Receive(gift, true);
            int reports = 0;
            ledger.AfterRender((_, _) => { reports++; return true; }, due);
            ledger.AfterRender((_, _) => throw new InvalidOperationException("不能重复履约"), due + 60);
            Assert.AreEqual(1, reports);
        }

        /// <summary>只有四次有效空回应才停止补查；后到的主服确认仍可履约，明确拒绝的礼物不能恢复。</summary>
        [Test]
        public void FourValidMissesStopLookupAndInFlightRejectionWins()
        {
            var ledger = new LiveInteractionLedger((_, _) => true);
            var gift = new LiveInteraction(InteractionKind.Gift, "valid", "观众");
            ledger.Receive(gift, false);
            ledger.Receive(new LiveInteraction(InteractionKind.Gift, "rejected", "观众"), false);
            ledger.PresentFrame(_ => true);
            ledger.AfterRender((_, _) => throw new InvalidOperationException("无主服确认"));
            var first = ledger.TakeDueGiftChecks(5);
            ledger.RejectGift("rejected");
            ledger.CompleteGiftChecks(first, new[] { "rejected" }, 5);
            var empty = DyLoginService.ReadGiftResult(HttpStatusCode.OK, "{\"applied\":[]}");
            foreach (int now in new[] { 15, 35, 75 })
            {
                var batch = ledger.TakeDueGiftChecks(now);
                CollectionAssert.AreEqual(new[] { gift.Id }, batch);
                ledger.CompleteGiftChecks(batch, empty, now);
            }
            CollectionAssert.IsEmpty(ledger.TakeDueGiftChecks(500));
            ledger.Receive(gift, true);
            var reports = new List<string>();
            ledger.AfterRender((_, id) => { reports.Add(id); return true; }, 501);
            CollectionAssert.AreEqual(new[] { gift.Id }, reports);
        }

        /// <summary>待查队列达到硬上限时告警，保留最早凭据，超限项仍可接收主服确认。</summary>
        [Test]
        public void LookupOverflowWarnsWithoutReplacingOldestGift()
        {
            var warnings = new List<string>();
            var ledger = new LiveInteractionLedger((_, _) => true, onGiftFailure: warnings.Add);
            for (int i = 0; i < 16386; i++)
            {
                ledger.Receive(new LiveInteraction(InteractionKind.Gift, i.ToString(), "观众"), false);
                ledger.PresentFrame(_ => true);
                ledger.AfterRender((_, _) => throw new InvalidOperationException("无主服确认"));
            }
            Assert.AreEqual(1, warnings.Count);
            Assert.AreEqual("0", ledger.TakeDueGiftChecks(5)[0]);
            ledger.Receive(new LiveInteraction(InteractionKind.Gift, "16384", "观众"), true);
            var reports = new List<string>();
            ledger.AfterRender((_, id) => { reports.Add(id); return true; });
            CollectionAssert.AreEqual(new[] { "16384" }, reports);
        }

        /// <summary>三次上报抛错后，SDK 恢复只补报一次；顶号或撤权后即使 SDK 恢复也不能再报。</summary>
        [TestCase(false)]
        [TestCase(true)]
        public void FailedGiftReportRecoversOnlyInTheOriginalSession(bool terminated)
        {
            var ledger = new LiveInteractionLedger((_, _) => true);
            var gift = new LiveInteraction(InteractionKind.Gift, "ack", "观众");
            ledger.Receive(gift, true);
            ledger.PresentFrame(_ => true);
            int attempts = 0;
            foreach (int now in new[] { 0, 1, 3 })
                ledger.AfterRender((_, _) => { attempts++; return false; }, now);
            Assert.AreEqual(3, attempts);
            if (terminated) ledger.EndSession();
            ledger.Receive(gift, true);
            ledger.PresentFrame(_ => throw new InvalidOperationException("不得重复展示"));
            ledger.AfterRender((_, _) => throw new InvalidOperationException("SDK 尚未恢复"), 10, false);
            ledger.AfterRender((_, _) => { attempts++; return true; }, 11);
            ledger.AfterRender((_, _) => throw new InvalidOperationException("不得重复上报"), 80);
            Assert.AreEqual(terminated ? 3 : 4, attempts);
        }

        /// <summary>持续异常时按指数退避限次尝试，最终保留可供核对的原始消息号。</summary>
        [Test]
        public void ExhaustedGiftReportIdentifiesItsMessage()
        {
            var warnings = new List<string>();
            var ledger = new LiveInteractionLedger((_, _) => true, onGiftFailure: warnings.Add);
            var gift = new LiveInteraction(InteractionKind.Gift, "failed-ack", "观众");
            ledger.Receive(gift, true);
            ledger.PresentFrame(_ => true);
            int attempts = 0;
            for (int now = 0; now <= 120; now++)
                ledger.AfterRender((_, _) => { attempts++; return false; }, now);
            Assert.AreEqual(6, attempts);
            Assert.AreEqual(1, warnings.Count);
            StringAssert.Contains(gift.Id, warnings[0]);
        }

        /// <summary>渲染与帧末之间到达的确认只入队一次，瞬时上报故障不会在连续三帧耗尽重试。</summary>
        [Test]
        public void GiftReportRetriesWithDelayWithoutRedisplay()
        {
            var ledger = new LiveInteractionLedger((_, _) => true);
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

        /// <summary>结算面板关闭后再断线，只有原场次能继续这次开局。初始场景、终止和跨局不得自启。</summary>
        [TestCase("ready")]
        [TestCase("replaced")]
        [TestCase("terminated")]
        [TestCase("pk")]
        public void LocalRestartDuringDisconnectOnlySurvivesSameSession(string outcome)
        {
            var type = Type.GetType("LiveBattleLifecycle, Assembly-CSharp", true);
            var battle = Activator.CreateInstance(type, true);
            bool ShouldStart() => (bool)type.GetProperty("ShouldStart").GetValue(battle);
            Assert.IsFalse(ShouldStart());
            bool same = true;
            type.GetMethod("RequestLocalRestart").Invoke(battle, new object[] { (Func<bool>)(() => same) });
            Assert.IsTrue(ShouldStart());
            Assert.IsTrue(ShouldStart());
            switch (outcome)
            {
                case "ready":
                    type.GetMethod("CancelRestart").Invoke(battle, null);
                    break;
                case "replaced":
                    same = false;
                    Assert.IsFalse(ShouldStart());
                    same = true;
                    break;
                case "terminated":
                    type.GetMethod("CancelRestart").Invoke(battle, null);
                    break;
                case "pk":
                    type.GetMethod("BeginPk").Invoke(battle, new object[] { "pk" });
                    Assert.IsTrue(ShouldStart());
                    type.GetMethod("EndPk").Invoke(battle, new object[] { "pk" });
                    break;
            }
            Assert.IsFalse(ShouldStart());
        }

        [Test]
        public void NoGiftCarriesThroughTheLobbyOrSettlement()
        {
            var rounds = new LocalGiftRounds();
            Assert.IsFalse(rounds.AcceptsSdkGift);
            var before = rounds.Capture("");
            Assert.IsTrue(rounds.RequestStart());
            string first = rounds.CurrentId;
            Assert.IsTrue(Guid.TryParseExact(first, "N", out _));
            Assert.IsTrue(rounds.StartPending);
            Assert.IsFalse(rounds.TryStart());
            Assert.IsFalse(rounds.AcceptsSdkGift);
            var unconfirmed = rounds.Capture(first);
            rounds.ConfirmStart(first);
            Assert.IsFalse(rounds.AcceptsSdkGift);
            Assert.IsTrue(rounds.TryStart());
            Assert.IsFalse(rounds.StartPending);
            Assert.IsFalse(rounds.CanDeliver(unconfirmed));
            Assert.IsTrue(rounds.AcceptsSdkGift);
            Assert.IsFalse(rounds.CanDeliver(before));
            Assert.IsFalse(rounds.CanDeliver(rounds.Capture("")));
            Assert.IsFalse(rounds.CanDeliver(rounds.Capture("wrong")));
            var inside = rounds.Capture(first);
            Assert.IsTrue(rounds.CanDeliver(inside));
            rounds.Finish();
            Assert.IsFalse(rounds.AcceptsSdkGift);
            var after = rounds.Capture(first);
            Assert.IsFalse(rounds.CanDeliver(inside));
            Assert.IsTrue(rounds.RequestStart());
            Assert.AreNotEqual(first, rounds.CurrentId);
            rounds.ConfirmStart(first);
            Assert.IsFalse(rounds.TryStart());
            rounds.ConfirmStart(rounds.CurrentId);
            Assert.IsTrue(rounds.TryStart());
            Assert.IsFalse(rounds.CanDeliver(after));
            Assert.IsFalse(rounds.CanDeliver(rounds.Capture(first)));
            Assert.IsTrue(rounds.CanDeliver(rounds.Capture(rounds.CurrentId)));
        }

        [Test]
        public void OnlyMatchingTerminalEndsCurrentPkOnce()
        {
            var type = Type.GetType("LiveBattleLifecycle, Assembly-CSharp", true);
            var battle = Activator.CreateInstance(type, true);
            bool Transition(string name, string session) =>
                (bool)type.GetMethod(name).Invoke(battle, new object[] { session });
            Assert.IsTrue(Transition("BeginPk", "first"));
            Assert.IsFalse(Transition("BeginPk", "first"));
            Assert.IsTrue(Transition("BeginPk", "second"));
            Assert.IsFalse(Transition("EndPk", "first"));
            Assert.AreEqual(true, type.GetProperty("IsPk").GetValue(battle));
            Assert.IsTrue(Transition("EndPk", "second"));
            Assert.IsFalse(Transition("EndPk", "second"));
            Assert.AreEqual(false, type.GetProperty("IsPk").GetValue(battle));
        }

        [TestCase("takeover")]
        [TestCase("partial")]
        [TestCase("pending")]
        [TestCase("changed")]
        [TestCase("expired")]
        [TestCase("replaced")]
        public async Task OnlyGrantedOwnerStopsAllRoomTasksAfterTakeover(string scenario)
        {
            var type = typeof(DyLoginService).Assembly.GetType("WorldIsMine.Net.Platform.Dy.DyPushService", true);
            var flags = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static;
            var stop = type.GetMethod("StopRoomTasksAsync", flags);
            var types = (string[])type.GetField("Types", flags).GetValue(null);
            var starting = new Dictionary<string, Task>();
            var stopped = new List<string>();
            using var grant = new CancellationTokenSource();
            var delayed = new TaskCompletionSource<bool>();
            if (scenario == "partial") starting.Add(types[0], Task.CompletedTask);
            if (scenario == "changed" || scenario == "pending") starting.Add(types[0], delayed.Task);
            if (scenario == "expired") grant.Cancel();
            bool owner = scenario != "replaced";
            Func<string, Task> record = name => { stopped.Add(name); return Task.CompletedTask; };
            Task all = (Task)stop.Invoke(null, new object[] { starting, record, grant.Token, (Func<bool>)(() => owner) });
            if (scenario == "changed")
            {
                owner = false;
                delayed.SetResult(true);
            }
            await all;
            if (scenario == "pending") delayed.SetResult(true);
            if (scenario == "changed")
            {
                Assert.AreEqual(types.Length - 1, stopped.Count);
                CollectionAssert.DoesNotContain(stopped, types[0]);
            }
            else if (scenario == "expired" || scenario == "replaced") Assert.IsEmpty(stopped);
            else CollectionAssert.AreEquivalent(types, stopped);
        }

        [Test]
        public async Task UnfinishedPushStopsWaitingOnGrantExpiry()
        {
            var type = typeof(DyLoginService).Assembly.GetType("WorldIsMine.Net.Platform.Dy.DyPushService", true);
            var wait = type.GetMethod("WaitWithinGrantAsync",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
            using var grant = new CancellationTokenSource();
            Task<bool> Wait(Task operation) => (Task<bool>)wait.Invoke(null, new object[] { operation, grant.Token });
            Assert.IsTrue(await Wait(Task.CompletedTask));
            var unfinished = new TaskCompletionSource<bool>();
            Task<bool> waiting = Wait(unfinished.Task);
            Assert.IsFalse(waiting.IsCompleted);
            grant.Cancel();
            Assert.AreSame(waiting, await Task.WhenAny(waiting, Task.Delay(2000)));
            Assert.IsFalse(await waiting);
            unfinished.SetResult(true);
            Assert.IsFalse(await Wait(unfinished.Task));
        }

        /// <summary>用独立的战斗队列和计数回调模拟两批创建，中途暂停一帧。撤权时即使暂停也应撤销余量。</summary>
        [TestCase(false)]
        [TestCase(true)]
        public void PartialSpawnWaitsWithoutLosingOrRepeatingCreatedUnits(bool revoked)
        {
            CheckBatches(revoked, 0);
        }

        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public void PartialSpawnRetriesKnownZeroOnlyWithinLimit(int stalls)
        {
            CheckBatches(false, stalls);
        }

        private static void CheckBatches(bool revoked, int stalls)
        {
            var type = Type.GetType("UnitManager, Assembly-CSharp", true);
            var manager = Activator.CreateInstance(type);
            var setter = type.GetMethod("SetSpawnHandler");
            var handler = setter.GetParameters()[0].ParameterType;
            var parameters = Array.ConvertAll(handler.GetMethod("Invoke").GetParameters(),
                x => Expression.Parameter(x.ParameterType));
            int spawned = 0;
            int emptyFrames = 0;
            Func<int, int> create = count =>
            {
                if (spawned > 0 && emptyFrames < stalls)
                {
                    emptyFrames++;
                    return 0;
                }
                spawned += count;
                return count;
            };
            var record = Expression.Invoke(Expression.Constant(create), parameters[2]);
            setter.Invoke(manager, new object[] { Expression.Lambda(handler, record, parameters).Compile() });

            bool valid = true, paused = false;
            var completed = new List<bool>();
            var enqueue = type.GetMethod("EnqueueSpawn");
            var camp = Enum.Parse(enqueue.GetParameters()[1].ParameterType, "Red");
            var args = Array.ConvertAll(enqueue.GetParameters(), p => p.DefaultValue);
            args[0] = int.MaxValue;
            args[1] = camp;
            args[2] = 3;
            args[3] = true;
            args[10] = (Func<bool>)(() => valid);
            args[11] = (Action<bool>)completed.Add;
            args[12] = 2;
            args[13] = (Func<bool>)(() => paused);
            enqueue.Invoke(manager, args);
            void Frame() => type.GetMethod("ManagerUpdate").Invoke(manager, new object[] { 0.016f });
            Frame();
            Assert.AreEqual(2, spawned);
            paused = true;
            Frame();
            Assert.AreEqual(2, spawned);
            Assert.IsEmpty(completed);
            Assert.AreEqual(1, type.GetMethod("GetWaitingUnitCount").Invoke(manager, new[] { camp }));
            valid = !revoked;
            paused = revoked;
            Frame();
            paused = false;
            for (int i = 0; i < 4; i++) Frame();
            bool success = !revoked && stalls < 3;
            Assert.AreEqual(success ? 3 : 2, spawned);
            CollectionAssert.AreEqual(new[] { success }, completed);
        }

        /// <summary>按聊天面板的实际资源路径和序列化引用取得行模板。</summary>
        private static Component LoadGiftRow()
        {
            const string path = "UI/UI_BattleChatSendGift_Panel/UI_BattleChatSendGift_Panel";
            var prefab = Resources.Load<GameObject>(path);
            Assert.IsNotNull(prefab, path);
            using var panel = new SerializedObject(prefab.GetComponent("BattleChatSendGiftPanel"));
            var template = (Component)panel.FindProperty("chatGiftItemPrefab").objectReferenceValue;
            Assert.IsNotNull(template, "chatGiftItemPrefab");
            return template;
        }

        /// <summary>借用实际预制体的序列化行模板核实长昵称和最大数量，缩窄至省略数量时必须拒绝履约。</summary>
        [Test]
        public void GiftNoticeRequiresVisibleActionAndFullCount()
        {
            var template = LoadGiftRow();
            var canvas = new GameObject("礼物可见性", typeof(RectTransform), typeof(Canvas));
            try
            {
                var viewport = (RectTransform)canvas.transform;
                viewport.sizeDelta = new Vector2(900, 1600);
                var item = UnityEngine.Object.Instantiate(template, viewport, false);
                item.gameObject.SetActive(true);
                using var row = new SerializedObject(item);
                var label = (Component)row.FindProperty("commentText").objectReferenceValue;
                var show = item.GetType().GetMethod("SetGiftNotice");
                var visible = item.GetType().GetMethod("IsVisibleIn");
                var draw = label.GetType().GetMethod("ForceMeshUpdate", new[] { typeof(bool), typeof(bool) });
                show.Invoke(item, new object[] { new string('观', 30), int.MaxValue });
                draw.Invoke(label, new object[] { false, true });
                StringAssert.StartsWith("送出了礼物 x2147483647", (string)label.GetType().GetProperty("text").GetValue(label));
                Assert.IsTrue((bool)visible.Invoke(item, new object[] { viewport }));
                ((RectTransform)label.transform).SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, 96);
                draw.Invoke(label, new object[] { false, true });
                Assert.IsFalse((bool)visible.Invoke(item, new object[] { viewport }));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(canvas);
            }
        }

        /// <summary>主服先到和排队中确认均使用展示表。动作与数量隐藏或末位裁切时等待，恢复后只履约一次。</summary>
        [TestCase(true)]
        [TestCase(false)]
        public void MappedGiftRequiresVisibleActionNameAndEntireCount(bool serverFirst)
        {
            var template = LoadGiftRow();
            var canvas = new GameObject("礼物可见性", typeof(RectTransform), typeof(Canvas));
            try
            {
                var viewport = (RectTransform)canvas.transform;
                viewport.sizeDelta = new Vector2(558, 300);
                var item = UnityEngine.Object.Instantiate(template, viewport, false);
                item.gameObject.SetActive(true);
                using var row = new SerializedObject(item);
                Component Label(string field) => (Component)row.FindProperty(field).objectReferenceValue;
                var action = Label("actionText");
                var name = Label("giftNameText");
                var count = Label("giftCountText");
                var player = Label("playerNameText");
                var draw = count.GetType().GetMethod("ForceMeshUpdate", new[] { typeof(bool), typeof(bool) });
                var visible = item.GetType().GetMethod("IsVisibleIn");
                var show = item.GetType().GetMethod("SetData");
                var ledger = new LiveInteractionLedger((_, _) => (bool)visible.Invoke(item, new object[] { viewport }));
                // 取现有展示表首项作为样本，不假设任何平台礼物和出兵映射。
                var config = item.GetType().Assembly.GetType("GiftCfgConfig").GetProperty("Ins").GetValue(null);
                var entries = (System.Collections.IList)config.GetType().GetProperty("ConfigDataList").GetValue(config);
                int displayId = (int)entries[0].GetType().GetField("id").GetValue(entries[0]);
                string nickname = new string('观', 30);
                var sdk = new LiveInteraction(InteractionKind.Gift, "gift", nickname);
                var confirmed = new LiveInteraction(InteractionKind.Gift, "gift", nickname,
                    count: int.MaxValue, giftId: displayId);
                ledger.Receive(serverFirst ? confirmed : sdk, serverFirst);
                ledger.Receive(serverFirst ? sdk : confirmed, !serverFirst);
                int reports = 0;
                void Frame(Component hidden = null)
                {
                    ledger.PresentFrame(message =>
                    {
                        Assert.AreEqual(displayId, message.GiftId);
                        Assert.AreEqual(int.MaxValue, message.Count);
                        show.Invoke(item, new object[] { message.Name, message.GiftId, message.Count });
                        foreach (var label in new[] { player, action, name, count })
                            draw.Invoke(label, new object[] { false, true });
                        if (hidden != null) hidden.gameObject.SetActive(false);
                        return true;
                    });
                    ledger.AfterRender((_, _) => { reports++; return true; });
                }
                Frame(action);
                Frame(name);
                Frame(count);
                Assert.AreEqual(0, reports);
                var nickRect = (RectTransform)player.transform;
                var actionRect = (RectTransform)action.transform;
                Assert.Less(nickRect.localPosition.x + nickRect.rect.xMax, actionRect.localPosition.x + actionRect.rect.xMin);
                viewport.sizeDelta = new Vector2(490, 300);
                Frame();
                Assert.AreEqual(0, reports);
                viewport.sizeDelta = new Vector2(558, 300);
                Frame();
                Frame();
                Assert.AreEqual(1, reports);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(canvas);
            }
        }

        /// <summary>视口一帧只容五行时，第六条延后。滚动导致首行被遮挡时优先重试该行。</summary>
        [Test]
        public void ClippedAndOverflowRowsWaitForAVisibleFrame()
        {
            bool scrolled = true;
            var ledger = new LiveInteractionLedger((_, id) => !scrolled || id != "0");
            var reports = new System.Collections.Generic.List<string>();
            for (int i = 0; i < 6; i++)
                ledger.Receive(new LiveInteraction(InteractionKind.Gift, i.ToString(), "观众"), true);
            int placed = 0;
            ledger.PresentFrame(_ => placed++ < 5);
            ledger.PresentFrame(_ => throw new InvalidOperationException("帧末前不能覆盖聊天行"));
            ledger.AfterRender((_, id) => { reports.Add(id); return true; });
            CollectionAssert.AreEqual(new[] { "1", "2", "3", "4" }, reports);
            ledger.PresentFrame(_ => false);
            ledger.AfterRender((_, _) => throw new InvalidOperationException("浏览历史时不得上报"));
            scrolled = false;
            ledger.PresentFrame(_ => true);
            ledger.AfterRender((_, id) => { reports.Add(id); return true; });
            CollectionAssert.AreEqual(new[] { "1", "2", "3", "4", "0", "5" }, reports);
        }

        /// <summary>滚动时已完成的礼物跨过普通队列上限，迟到的 SDK 消息不能挤掉排队中的出兵证明。</summary>
        [Test]
        public void ConfirmedGiftBacklogWaitsForVisibleRowsAndReportsOnce()
        {
            bool visible = false;
            var ledger = new LiveInteractionLedger((_, _) => visible);
            var first = new LiveInteraction(InteractionKind.Gift, "first", "观众");
            ledger.Receive(first, false);
            ledger.PresentFrame(row => { Assert.IsFalse(row.ReturnToLatest); return true; });
            ledger.AfterRender((_, _) => throw new InvalidOperationException("裁切时不得上报"));
            ledger.Receive(first, true);
            for (int i = 0; i < 512; ++i)
                ledger.Receive(new LiveInteraction(InteractionKind.Gift, "done" + i, "观众"), true);
            for (int i = 0; i < 600; ++i)
                ledger.Receive(new LiveInteraction(InteractionKind.Gift, "sdk" + i, "观众"), false);
            ledger.PresentFrame(row => { Assert.IsTrue(row.ReturnToLatest); return true; });
            ledger.AfterRender((_, _) => throw new InvalidOperationException("回到底部仍需核实可见"));
            visible = true;
            var reports = new HashSet<string>();
            for (int frame = 0; frame < 86; ++frame)
            {
                ledger.PresentFrame(row => row.ReturnToLatest);
                ledger.AfterRender((_, id) =>
                {
                    if (reports.Count == 0) Assert.AreEqual(first.Id, id);
                    Assert.IsTrue(reports.Add(id));
                    return true;
                });
            }
            Assert.AreEqual(513, reports.Count);
            ledger.Receive(first, true);
            ledger.PresentFrame(row => { Assert.IsFalse(row.ReturnToLatest); return true; });
            ledger.AfterRender((_, _) => throw new InvalidOperationException("已上报或未经主服确认"));
        }

        /// <summary>达到已完成礼物的硬上限时保留最早的凭据，连续溢出只告警一次。</summary>
        [Test]
        public void CompletedQueueOverflowIsExplicitAndPreservesOldestGift()
        {
            int warnings = 0;
            var ledger = new LiveInteractionLedger((_, _) => true, () => warnings++);
            for (int i = 0; i < 16386; ++i)
                ledger.Receive(new LiveInteraction(InteractionKind.Gift, i.ToString(), "观众"), true);
            Assert.AreEqual(1, warnings);
            ledger.PresentFrame(row => row.Id == "0");
            int reports = 0;
            ledger.AfterRender((_, id) => { Assert.AreEqual("0", id); reports++; return true; });
            Assert.AreEqual(1, reports);
        }

        /// <summary>隐藏期间保留 SDK 消息和迟到的主服结果，补查和上报均从真正展示后开始。</summary>
        [Test]
        public void HiddenGiftDoesNotBecomeEligibleForLookup()
        {
            bool visible = false;
            var ledger = new LiveInteractionLedger((_, _) => visible);
            var gift = new LiveInteraction(InteractionKind.Gift, "hidden", "观众");
            ledger.Receive(gift, false);
            ledger.PresentFrame(_ => true);
            ledger.AfterRender((_, _) => throw new InvalidOperationException("不可见"), 1);
            CollectionAssert.IsEmpty(ledger.TakeDueGiftChecks(100));
            ledger.ConfirmDisplayedGift(gift.Id);
            ledger.Receive(new LiveInteraction(InteractionKind.Gift, gift.Id, "观众", count: 3, giftId: 2), true);
            visible = true;
            ledger.PresentFrame(item => { Assert.AreEqual(2, item.GiftId); Assert.AreEqual(3, item.Count); return true; });
            int reports = 0;
            ledger.AfterRender((_, _) => { reports++; return true; }, 101);
            Assert.AreEqual(1, reports);
        }

        /// <summary>明确出兵失败后，无论 SDK、主服和补查以何种顺序到达，礼物都不能履约。</summary>
        [TestCase("before")]
        [TestCase("queued")]
        [TestCase("placed")]
        [TestCase("lookup")]
        [TestCase("report")]
        [TestCase("retry")]
        public void RejectedGiftCannotBeConfirmedAgain(string stage)
        {
            var ledger = new LiveInteractionLedger((_, _) => true);
            var gift = new LiveInteraction(InteractionKind.Gift, "failed", "观众");
            if (stage != "before") ledger.Receive(gift, false);
            if (stage != "before" && stage != "queued") ledger.PresentFrame(_ => true);
            if (stage is "lookup" or "report" or "retry")
            {
                ledger.AfterRender((_, _) => throw new InvalidOperationException("缺主服确认"));
                CollectionAssert.AreEqual(new[] { gift.Id }, ledger.TakeDueGiftChecks(5));
                if (stage != "lookup") ledger.ConfirmDisplayedGift(gift.Id);
                if (stage == "retry") ledger.AfterRender((_, _) => false, 6);
            }
            ledger.RejectGift(gift.Id);
            ledger.RejectGift(gift.Id);
            ledger.Receive(gift, false);
            ledger.Receive(gift, true);
            ledger.ConfirmDisplayedGift(gift.Id);
            ledger.AfterRender((_, _) => throw new InvalidOperationException("不可上报或重试"), 20);
            CollectionAssert.IsEmpty(ledger.TakeDueGiftChecks(100));
            ledger.Receive(new LiveInteraction(InteractionKind.Like, gift.Id, "观众"), false);
            ledger.PresentFrame(item => { Assert.AreEqual(InteractionKind.Like, item.Kind); return true; });
            int likes = 0;
            ledger.AfterRender((kind, _) => { Assert.AreEqual(InteractionKind.Like, kind); likes++; return true; });
            Assert.AreEqual(1, likes);
        }

        /// <summary>拒绝记录与已履约礼物共用有界历史，反复拒绝同一编号不挤出其他记录。</summary>
        [Test]
        public void RejectedGiftsUseBoundedGiftHistory()
        {
            var ledger = new LiveInteractionLedger((_, _) => true);
            var gift = new LiveInteraction(InteractionKind.Gift, "first", "观众");
            ledger.RejectGift(gift.Id);
            for (int i = 0; i < 16383; ++i)
            {
                ledger.RejectGift(i.ToString());
                ledger.RejectGift(i.ToString());
            }
            ledger.Receive(gift, true);
            ledger.PresentFrame(_ => throw new InvalidOperationException("拒绝记录仍在窗口内"));
            ledger.RejectGift("next");
            ledger.Receive(gift, true);
            ledger.PresentFrame(_ => true);
            int reports = 0;
            ledger.AfterRender((_, _) => { reports++; return true; });
            Assert.AreEqual(1, reports);
        }

        /// <summary>短票过期和临时故障允许换票，顶号、撤权、封禁或身份冲突绝不能自动抢回房间。</summary>
        [TestCase("auth_ticket_expired", true)]
        [TestCase("room_closing", true)]
        [TestCase("anchor_bind_failed", true)]
        [TestCase("server_unavailable", true)]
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
            var identity = new BindOptions { AnchorId = "host", RoomId = "room" };
            var previous = new AnchorSessionStartResult(new ClientProtocol.ClientBindResponse
            {
                Accepted = true, AnchorId = identity.AnchorId, RoomId = identity.RoomId, Platform = identity.Platform
            });
            var refusal = new AnchorSessionStartResult(new ClientProtocol.ClientBindResponse { Reason = code });
            using var lifetime = new CancellationTokenSource();
            Assert.IsFalse(NetworkRuntime.CanConfirmGift(identity, refusal, lifetime.Token, "room"));
            Assert.IsTrue(NetworkRuntime.CanConfirmGift(identity, null, lifetime.Token, "room", previous));
            Assert.AreEqual(retry, NetworkRuntime.CanConfirmGift(identity, refusal, lifetime.Token, "room", previous));
            Assert.IsFalse(NetworkRuntime.CanConfirmGift(identity, refusal, lifetime.Token, "other", previous));
            identity.AnchorId = "other";
            Assert.IsFalse(NetworkRuntime.CanConfirmGift(identity, refusal, lifetime.Token, "room", previous));
            identity.AnchorId = "host";
            lifetime.Cancel();
            Assert.IsFalse(NetworkRuntime.CanConfirmGift(identity, refusal, lifetime.Token, "room", previous));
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
