using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 英雄败走与重生提示子面板。
/// 由 BattlePanel 统一管理，所有事件进入同一个先进先出队列，确保同一时间只展示一条提示。
/// </summary>
public class BattleHeroLivePanel : MonoBehaviour
{
    /// <summary>单条英雄生存状态提示的展示时长，单位为秒。</summary>
    [SerializeField] private float displayDuration = 2f;
    /// <summary>队列里还有下一条时，当前提示至少展示的时长，单位为秒。</summary>
    [SerializeField] private float hardDisplayDuration = 0.5f;

    [SerializeField] private HeroLiveItem redHeroLiveItem;
    [SerializeField] private HeroLiveItem blueHeroLiveItem;

    private readonly Queue<HeroLiveEventData> redQueue = new Queue<HeroLiveEventData>();
    private readonly Queue<HeroLiveEventData> blueQueue = new Queue<HeroLiveEventData>();
    private Coroutine redCoroutine;
    private Coroutine blueCoroutine;

    /// <summary>英雄死亡或重生提示事件数据。</summary>
    private sealed class HeroLiveEventData
    {
        public readonly ECampType CampType;
        public readonly int HeroCfgId;
        public readonly BattlePlayer Player;
        public readonly bool IsRevive;
        public readonly float ReviveSeconds;

        /// <summary>创建一条英雄生存状态提示事件。</summary>
        public HeroLiveEventData(ECampType campType, int heroCfgId, BattlePlayer player, bool isRevive, float reviveSeconds)
        {
            CampType = campType;
            HeroCfgId = heroCfgId;
            Player = player;
            IsRevive = isRevive;
            ReviveSeconds = reviveSeconds;
        }
    }

    /// <summary>初始化面板并自动查找场景中红蓝双方的提示组件。</summary>
    private void Awake()
    {
        if (redHeroLiveItem == null)
        {
            Debug.LogError("BattleHeroLivePanel 未挂载红方 HeroLiveItem，请在 Inspector 中绑定 RedHeroBeKillInfo。", this);
        }

        if (blueHeroLiveItem == null)
        {
            Debug.LogError("BattleHeroLivePanel 未挂载蓝方 HeroLiveItem，请在 Inspector 中绑定 BlueHeroBeKillInfo。", this);
        }
    }

    /// <summary>销毁面板时停止尚未完成的事件展示协程。</summary>
    private void OnDestroy()
    {
        ClearBattle();
    }

    /// <summary>将英雄死亡或重生事件加入全局 FIFO 队列。</summary>
    public void EnqueueHeroLive(ECampType campType, int heroCfgId, BattlePlayer player, bool isRevive, float reviveSeconds)
    {
        Queue<HeroLiveEventData> queue = campType == ECampType.Red ? redQueue : blueQueue;
        queue.Enqueue(new HeroLiveEventData(campType, heroCfgId, player, isRevive, reviveSeconds));
        if (campType == ECampType.Red && redCoroutine == null)
        {
            redCoroutine = StartCoroutine(DisplayQueue(campType));
        }
        else if (campType == ECampType.Blue && blueCoroutine == null)
        {
            blueCoroutine = StartCoroutine(DisplayQueue(campType));
        }
    }

    /// <summary>按先进先出顺序展示英雄死亡和重生提示。</summary>
    private IEnumerator DisplayQueue(ECampType campType)
    {
        Queue<HeroLiveEventData> queue = campType == ECampType.Red ? redQueue : blueQueue;
        while (queue.Count > 0)
        {
            HeroLiveEventData eventData = queue.Dequeue();
            HeroLiveItem displayItem = eventData.CampType == ECampType.Red ? redHeroLiveItem : blueHeroLiveItem;
            if (displayItem == null)
            {
                continue;
            }

            displayItem.gameObject.SetActive(true);
            displayItem.SetData(eventData.HeroCfgId, eventData.Player, eventData.IsRevive, eventData.ReviveSeconds);
            yield return WaitForDisplayOrNextEvent(queue, Mathf.Max(0f, displayDuration));
            displayItem.ClearData();
            displayItem.gameObject.SetActive(false);
        }

        if (campType == ECampType.Red) redCoroutine = null;
        else blueCoroutine = null;
    }

    /// <summary>保证提示至少展示硬性时长；硬性时长后有新事件则立即切换，否则展示至完整时长。</summary>
    private IEnumerator WaitForDisplayOrNextEvent(Queue<HeroLiveEventData> queue, float duration)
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

    /// <summary>清理双方死亡和复活提示队列及正在展示的内容。</summary>
    public void ClearBattle()
    {
        if (redCoroutine != null) StopCoroutine(redCoroutine);
        if (blueCoroutine != null) StopCoroutine(blueCoroutine);
        redCoroutine = null;
        blueCoroutine = null;
        redQueue.Clear();
        blueQueue.Clear();
        if (redHeroLiveItem != null) { redHeroLiveItem.ClearData(); redHeroLiveItem.gameObject.SetActive(false); }
        if (blueHeroLiveItem != null) { blueHeroLiveItem.ClearData(); blueHeroLiveItem.gameObject.SetActive(false); }
    }

}
