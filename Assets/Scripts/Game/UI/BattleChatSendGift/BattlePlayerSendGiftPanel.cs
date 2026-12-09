using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 左右两侧的送礼详情面板。
/// 由 BattlePanel 挂载并转发，红蓝各自排队展示送礼人头像、礼物和数量。
/// </summary>
public class BattlePlayerSendGiftPanel : MonoBehaviour
{
    /// <summary>单条送礼详情的完整展示时长，单位为秒。</summary>
    [SerializeField] private float displayDuration = 1f;
    /// <summary>队列里还有下一条时，当前详情至少展示的时长，单位为秒。</summary>
    [SerializeField] private float hardDisplayDuration = 0.5f;

    [SerializeField] private PlayerSendGiftItem redGiftItem;
    [SerializeField] private PlayerSendGiftItem blueGiftItem;

    private readonly Queue<GiftQueueData> redQueue = new Queue<GiftQueueData>();
    private readonly Queue<GiftQueueData> blueQueue = new Queue<GiftQueueData>();
    private Coroutine redDisplayCoroutine;
    private Coroutine blueDisplayCoroutine;

    /// <summary>一条待展示的送礼详情。</summary>
    private sealed class GiftQueueData
    {
        public readonly BattlePlayer Player;
        public readonly int GiftCfgId;
        public readonly int GiftCount;

        /// <summary>创建一条送礼详情数据。</summary>
        public GiftQueueData(BattlePlayer player, int giftCfgId, int giftCount)
        {
            Player = player;
            GiftCfgId = giftCfgId;
            GiftCount = giftCount;
        }
    }

    /// <summary>初始时隐藏左右两侧的送礼详情。</summary>
    private void Awake()
    {
        if (redGiftItem != null)
        {
            redGiftItem.ClearData();
        }

        if (blueGiftItem != null)
        {
            blueGiftItem.ClearData();
        }
    }

    /// <summary>销毁时停止两侧队列。</summary>
    private void OnDestroy()
    {
        ClearBattle();
    }

    /// <summary>把一次送礼放入对应阵营队列，并在该阵营空闲时开始播放。</summary>
    public void EnqueueGift(ECampType campType, BattlePlayer player, int giftCfgId, int giftCount)
    {
        GiftQueueData data = new GiftQueueData(player, giftCfgId, giftCount);
        if (campType == ECampType.Red)
        {
            redQueue.Enqueue(data);
            if (redDisplayCoroutine == null)
            {
                redDisplayCoroutine = StartCoroutine(DisplayQueue(ECampType.Red));
            }
            return;
        }

        blueQueue.Enqueue(data);
        if (blueDisplayCoroutine == null)
        {
            blueDisplayCoroutine = StartCoroutine(DisplayQueue(ECampType.Blue));
        }
    }

    /// <summary>按阵营依次展示送礼详情。</summary>
    private IEnumerator DisplayQueue(ECampType campType)
    {
        Queue<GiftQueueData> queue = campType == ECampType.Red ? redQueue : blueQueue;
        PlayerSendGiftItem displayItem = campType == ECampType.Red ? redGiftItem : blueGiftItem;

        while (queue.Count > 0)
        {
            GiftQueueData data = queue.Dequeue();
            if (displayItem == null)
            {
                continue;
            }

            displayItem.SetData(data.Player, data.GiftCfgId, data.GiftCount);
            yield return WaitForDisplayOrNext(queue);
            displayItem.ClearData();
        }

        if (campType == ECampType.Red)
        {
            redDisplayCoroutine = null;
        }
        else
        {
            blueDisplayCoroutine = null;
        }
    }

    /// <summary>保证送礼详情至少展示最短时长；到时后如果队列里还有下一条就立刻切换。</summary>
    private IEnumerator WaitForDisplayOrNext(Queue<GiftQueueData> queue)
    {
        float duration = Mathf.Max(0f, displayDuration);
        float hardDuration = Mathf.Max(0f, hardDisplayDuration);
        float elapsed = 0f;
        while (elapsed < duration)
        {
            if (elapsed >= hardDuration && queue.Count > 0)
            {
                yield break;
            }

            yield return null;
            elapsed += Time.unscaledDeltaTime;
        }
    }

    /// <summary>清空左右送礼队列并隐藏当前详情。</summary>
    public void ClearBattle()
    {
        StopDisplayCoroutine(ref redDisplayCoroutine);
        StopDisplayCoroutine(ref blueDisplayCoroutine);
        redQueue.Clear();
        blueQueue.Clear();
        if (redGiftItem != null)
        {
            redGiftItem.ClearData();
        }

        if (blueGiftItem != null)
        {
            blueGiftItem.ClearData();
        }
    }

    /// <summary>停止指定阵营的展示协程。</summary>
    private void StopDisplayCoroutine(ref Coroutine coroutine)
    {
        if (coroutine == null)
        {
            return;
        }

        StopCoroutine(coroutine);
        coroutine = null;
    }
}
