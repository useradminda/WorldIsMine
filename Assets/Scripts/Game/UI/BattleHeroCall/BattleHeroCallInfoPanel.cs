using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class BattleHeroCallInfoPanel : MonoBehaviour
{

    [SerializeField] private float heroDisplayDuration = 1.9f;

    [SerializeField] private BattleHeroCallInfoItem redHeroCallItem;
    [SerializeField] private BattleHeroCallInfoItem blueHeroCallItem;

    private readonly Queue<HeroCallQueueData> redQueue = new Queue<HeroCallQueueData>();
    private readonly Queue<HeroCallQueueData> blueQueue = new Queue<HeroCallQueueData>();
    private Coroutine redDisplayCoroutine;
    private Coroutine blueDisplayCoroutine;

    private sealed class HeroCallQueueData
    {
        public readonly int HeroCfgId;
        public readonly BattlePlayer Player;

        public HeroCallQueueData(int heroCfgId, BattlePlayer player)
        {
            HeroCfgId = heroCfgId;
            Player = player;
        }
    }

    private void OnDestroy()
    {
        ClearBattle();
    }

    public void ClearBattle()
    {
        StopDisplayCoroutine(ref redDisplayCoroutine);
        StopDisplayCoroutine(ref blueDisplayCoroutine);
        redQueue.Clear();
        blueQueue.Clear();
        if (redHeroCallItem != null) HideHeroCallItem(redHeroCallItem);
        if (blueHeroCallItem != null) HideHeroCallItem(blueHeroCallItem);
    }

    public void EnqueueHero(ECampType campType, int heroCfgId, BattlePlayer player)
    {
        HeroCallQueueData queueData = new HeroCallQueueData(heroCfgId, player);
        if (campType == ECampType.Red)
        {
            redQueue.Enqueue(queueData);
            if (redDisplayCoroutine == null)
            {
                redDisplayCoroutine = StartCoroutine(DisplayQueue(ECampType.Red));
            }
            return;
        }

        blueQueue.Enqueue(queueData);
        if (blueDisplayCoroutine == null)
        {
            blueDisplayCoroutine = StartCoroutine(DisplayQueue(ECampType.Blue));
        }
    }

    private IEnumerator DisplayQueue(ECampType campType)
    {
        Queue<HeroCallQueueData> queue = campType == ECampType.Red ? redQueue : blueQueue;
        BattleHeroCallInfoItem displayItem = campType == ECampType.Red ? redHeroCallItem : blueHeroCallItem;

        while (queue.Count > 0)
        {
            HeroCallQueueData queueData = queue.Dequeue();
            if (displayItem == null)
            {
                continue;
            }

            ShowHeroCallItem(displayItem, queueData);
            yield return new WaitForSecondsRealtime(Mathf.Max(0f, heroDisplayDuration));
            HideHeroCallItem(displayItem);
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

    private void ShowHeroCallItem(BattleHeroCallInfoItem displayItem, HeroCallQueueData queueData)
    {
        SoliderCfg heroCfg = SoliderCfgConfig.Ins.SearchById(queueData.HeroCfgId);
        displayItem.gameObject.SetActive(true);
        displayItem.ClearData();
        displayItem.SetData(queueData.HeroCfgId, heroCfg, queueData.Player);

        displayItem.transform.SetAsLastSibling();
        displayItem.RestartDisplay();
    }

    private void HideHeroCallItem(BattleHeroCallInfoItem displayItem)
    {
        displayItem.gameObject.SetActive(false);
        displayItem.ClearData();
        displayItem.gameObject.SetActive(false);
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
