using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class BattleSoldierCallPanel : MonoBehaviour
{

    [SerializeField] private float soldierDisplayDuration = 1.5f;

    [SerializeField] private float hardDisplayDuration = 0.5f;
    [SerializeField] private BattleSoldierCallInfoItem redSoldierCallItem;
    [SerializeField] private BattleSoldierCallInfoItem blueSoldierCallItem;

    private readonly Queue<SoldierCallQueueData> redQueue = new Queue<SoldierCallQueueData>();
    private readonly Queue<SoldierCallQueueData> blueQueue = new Queue<SoldierCallQueueData>();
    private Coroutine redDisplayCoroutine;
    private Coroutine blueDisplayCoroutine;

    private sealed class SoldierCallQueueData
    {
        public readonly int SoldierCfgId;
        public readonly int Count;
        public readonly BattlePlayer Player;
        public readonly string IconPath;

        public SoldierCallQueueData(int soldierCfgId, int count, BattlePlayer player, string iconPath)
        {
            SoldierCfgId = soldierCfgId;
            Count = count;
            Player = player;
            IconPath = iconPath;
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
        if (redSoldierCallItem != null) HideItem(redSoldierCallItem);
        if (blueSoldierCallItem != null) HideItem(blueSoldierCallItem);
    }

    public void EnqueueSoldier(ECampType campType, int soldierCfgId, int count, BattlePlayer player, string iconPath)
    {
        SoldierCallQueueData data = new SoldierCallQueueData(soldierCfgId, count, player, iconPath);
        if (campType == ECampType.Red)
        {
            redQueue.Enqueue(data);
            if (redDisplayCoroutine == null) redDisplayCoroutine = StartCoroutine(DisplayQueue(ECampType.Red));
            return;
        }

        blueQueue.Enqueue(data);
        if (blueDisplayCoroutine == null) blueDisplayCoroutine = StartCoroutine(DisplayQueue(ECampType.Blue));
    }

    private IEnumerator DisplayQueue(ECampType campType)
    {
        Queue<SoldierCallQueueData> queue = campType == ECampType.Red ? redQueue : blueQueue;
        BattleSoldierCallInfoItem item = campType == ECampType.Red ? redSoldierCallItem : blueSoldierCallItem;
        while (queue.Count > 0)
        {
            SoldierCallQueueData data = queue.Dequeue();
            if (item == null) continue;
            ShowItem(item, data);
            yield return WaitForDisplayOrNextEvent(queue, Mathf.Max(0f, soldierDisplayDuration));
            HideItem(item);
        }

        if (campType == ECampType.Red) redDisplayCoroutine = null;
        else blueDisplayCoroutine = null;
    }

    private IEnumerator WaitForDisplayOrNextEvent(Queue<SoldierCallQueueData> queue, float duration)
    {
        float elapsed = 0f;
        while (elapsed < duration)
        {
            if (elapsed >= Mathf.Max(0f, hardDisplayDuration) && queue.Count > 0)
            {
                yield break;
            }
            yield return null;
            elapsed += Time.unscaledDeltaTime;
        }
    }

    private void ShowItem(BattleSoldierCallInfoItem item, SoldierCallQueueData data)
    {
        SoliderCfg cfg = SoliderCfgConfig.Ins.SearchById(data.SoldierCfgId);
        string iconPath = data.IconPath;
        if (string.IsNullOrWhiteSpace(iconPath) && cfg != null) iconPath = cfg.headImg;
        item.gameObject.SetActive(true);
        item.ClearData();
        item.SetData(data.SoldierCfgId, cfg, data.Count, data.Player, iconPath);
        item.transform.SetAsLastSibling();
        item.RestartDisplay();
    }

    private void HideItem(BattleSoldierCallInfoItem item)
    {
        item.ClearData();
        item.gameObject.SetActive(false);
    }

    private void StopDisplayCoroutine(ref Coroutine coroutine)
    {
        if (coroutine == null) return;
        StopCoroutine(coroutine);
        coroutine = null;
    }
}
