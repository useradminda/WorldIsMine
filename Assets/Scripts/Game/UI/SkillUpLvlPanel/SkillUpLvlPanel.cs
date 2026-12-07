using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 红蓝双方英雄升级提示面板。
/// 每个阵营独立维护先进先出的升级事件队列，并按顺序展示绑定的 UpLvlItem。
/// </summary>
public class SkillUpLvlPanel : MonoBehaviour
{
    [SerializeField] private UpLvlItem redUpLvlItem;
    [SerializeField] private UpLvlItem blueUpLvlItem;
    [SerializeField] private float displayDuration = 2f;

    private readonly Queue<HeroLevelUpQueueData> redQueue = new Queue<HeroLevelUpQueueData>();
    private readonly Queue<HeroLevelUpQueueData> blueQueue = new Queue<HeroLevelUpQueueData>();
    private Coroutine redDisplayCoroutine;
    private Coroutine blueDisplayCoroutine;

    /// <summary>一条英雄升级提示数据。</summary>
    private sealed class HeroLevelUpQueueData
    {
        public readonly int HeroCfgId;
        public readonly BattlePlayer Player;
        public readonly int Level;
        public readonly int KillCount;
        public readonly string AvatarAddress;

        /// <summary>创建一条英雄升级提示数据。</summary>
        public HeroLevelUpQueueData(int heroCfgId, BattlePlayer player, int level, int killCount, string avatarAddress)
        {
            HeroCfgId = heroCfgId;
            Player = player;
            Level = level;
            KillCount = killCount;
            AvatarAddress = avatarAddress ?? string.Empty;
        }
    }

    /// <summary>将一次英雄升级事件加入对应阵营的先进先出队列。</summary>
    public void EnqueueLevelUp(ECampType campType, int heroCfgId, BattlePlayer player, int level, int killCount)
    {
        string avatarAddress = player != null ? player.AvatarAddress : string.Empty;
        HeroLevelUpQueueData data = new HeroLevelUpQueueData(heroCfgId, player, level, killCount, avatarAddress);
        Queue<HeroLevelUpQueueData> queue = campType == ECampType.Red ? redQueue : blueQueue;
        queue.Enqueue(data);

        if (campType == ECampType.Red)
        {
            if (redDisplayCoroutine == null) redDisplayCoroutine = StartCoroutine(DisplayQueue(ECampType.Red));
        }
        else if (blueDisplayCoroutine == null)
        {
            blueDisplayCoroutine = StartCoroutine(DisplayQueue(ECampType.Blue));
        }
    }

    /// <summary>按阵营依次展示英雄升级提示。</summary>
    private IEnumerator DisplayQueue(ECampType campType)
    {
        Queue<HeroLevelUpQueueData> queue = campType == ECampType.Red ? redQueue : blueQueue;
        UpLvlItem displayItem = campType == ECampType.Red ? redUpLvlItem : blueUpLvlItem;

        while (queue.Count > 0)
        {
            HeroLevelUpQueueData data = queue.Dequeue();
            if (displayItem == null) continue;

            SoliderCfg heroCfg = SoliderCfgConfig.Ins.SearchById(data.HeroCfgId);
            string playerName = data.Player != null ? data.Player.Name : string.Empty;
            displayItem.ClearData();
            displayItem.SetData(heroCfg, playerName, data.Level, data.KillCount, data.AvatarAddress);
            displayItem.transform.SetAsLastSibling();
            displayItem.gameObject.SetActive(false);
            displayItem.gameObject.SetActive(true);

            yield return new WaitForSeconds(Mathf.Max(0f, displayDuration));

            displayItem.ClearData();
            displayItem.gameObject.SetActive(false);
        }

        if (campType == ECampType.Red) redDisplayCoroutine = null;
        else blueDisplayCoroutine = null;
    }

    /// <summary>清理红蓝升级队列并关闭当前提示。</summary>
    public void ClearAll()
    {
        redQueue.Clear();
        blueQueue.Clear();
        if (redDisplayCoroutine != null) StopCoroutine(redDisplayCoroutine);
        if (blueDisplayCoroutine != null) StopCoroutine(blueDisplayCoroutine);
        redDisplayCoroutine = null;
        blueDisplayCoroutine = null;
        if (redUpLvlItem != null) { redUpLvlItem.ClearData(); redUpLvlItem.gameObject.SetActive(false); }
        if (blueUpLvlItem != null) { blueUpLvlItem.ClearData(); blueUpLvlItem.gameObject.SetActive(false); }
    }

    /// <summary>销毁面板时停止未完成的展示协程并清空队列。</summary>
    private void OnDestroy()
    {
        ClearAll();
    }
}
