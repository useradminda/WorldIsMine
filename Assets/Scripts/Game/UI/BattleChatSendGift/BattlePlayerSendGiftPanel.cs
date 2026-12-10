using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class BattlePlayerSendGiftPanel : MonoBehaviour
{

    [SerializeField] private float displayDuration = 1f;

    [SerializeField] private float hardDisplayDuration = 0.5f;

    [SerializeField] private PlayerSendGiftItem redGiftItem;
    [SerializeField] private PlayerSendGiftItem blueGiftItem;

    private readonly Queue<GiftQueueData> redQueue = new Queue<GiftQueueData>();
    private readonly Queue<GiftQueueData> blueQueue = new Queue<GiftQueueData>();
    private Coroutine redDisplayCoroutine;
    private Coroutine blueDisplayCoroutine;

    private sealed class GiftQueueData
    {
        public readonly BattlePlayer Player;
        public readonly int GiftCfgId;
        public readonly int GiftCount;

        public GiftQueueData(BattlePlayer player, int giftCfgId, int giftCount)
        {
            Player = player;
            GiftCfgId = giftCfgId;
            GiftCount = giftCount;
        }
    }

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

    private void OnDestroy()
    {
        ClearBattle();
    }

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
