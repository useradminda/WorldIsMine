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
    private const float DisplayDuration = 2f;
    private const float HardDisplayDuration = 0.5f;

    [SerializeField] private HeroLiveItem redHeroLiveItem;
    [SerializeField] private HeroLiveItem blueHeroLiveItem;

    private readonly Queue<HeroLiveEventData> eventQueue = new Queue<HeroLiveEventData>();
    private Coroutine displayCoroutine;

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
        if (displayCoroutine != null)
        {
            StopCoroutine(displayCoroutine);
            displayCoroutine = null;
        }

        eventQueue.Clear();
    }

    /// <summary>将英雄死亡或重生事件加入全局 FIFO 队列。</summary>
    public void EnqueueHeroLive(ECampType campType, int heroCfgId, BattlePlayer player, bool isRevive, float reviveSeconds)
    {
        eventQueue.Enqueue(new HeroLiveEventData(campType, heroCfgId, player, isRevive, reviveSeconds));
        if (displayCoroutine == null)
        {
            displayCoroutine = StartCoroutine(DisplayQueue());
        }
    }

    /// <summary>按先进先出顺序展示英雄死亡和重生提示。</summary>
    private IEnumerator DisplayQueue()
    {
        while (eventQueue.Count > 0)
        {
            HeroLiveEventData eventData = eventQueue.Dequeue();
            HeroLiveItem displayItem = eventData.CampType == ECampType.Red ? redHeroLiveItem : blueHeroLiveItem;
            if (displayItem == null)
            {
                continue;
            }

            displayItem.gameObject.SetActive(true);
            displayItem.SetData(eventData.HeroCfgId, eventData.Player, eventData.IsRevive, eventData.ReviveSeconds);
            yield return WaitForDisplayOrNextEvent(DisplayDuration);
            displayItem.ClearData();
            displayItem.gameObject.SetActive(false);
        }

        displayCoroutine = null;
    }

    /// <summary>保证提示至少展示硬性时长；硬性时长后有新事件则立即切换，否则展示至完整时长。</summary>
    private IEnumerator WaitForDisplayOrNextEvent(float duration)
    {
        float elapsed = 0f;
        while (elapsed < duration)
        {
            if (elapsed >= HardDisplayDuration && eventQueue.Count > 0)
            {
                yield break;
            }
            yield return null;
            elapsed += Time.unscaledDeltaTime;
        }
    }

}
