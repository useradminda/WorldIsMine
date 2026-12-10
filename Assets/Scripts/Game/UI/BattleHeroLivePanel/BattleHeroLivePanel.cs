using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class BattleHeroLivePanel : MonoBehaviour
{

    [SerializeField] private float displayDuration = 2f;

    [SerializeField] private float hardDisplayDuration = 0.5f;

    [SerializeField] private HeroLiveItem redHeroLiveItem;
    [SerializeField] private HeroLiveItem blueHeroLiveItem;

    private readonly Queue<HeroLiveEventData> redQueue = new Queue<HeroLiveEventData>();
    private readonly Queue<HeroLiveEventData> blueQueue = new Queue<HeroLiveEventData>();
    private Coroutine redCoroutine;
    private Coroutine blueCoroutine;

    private sealed class HeroLiveEventData
    {
        public readonly ECampType CampType;
        public readonly int HeroCfgId;
        public readonly BattlePlayer Player;
        public readonly bool IsRevive;
        public readonly float ReviveSeconds;

        public HeroLiveEventData(ECampType campType, int heroCfgId, BattlePlayer player, bool isRevive, float reviveSeconds)
        {
            CampType = campType;
            HeroCfgId = heroCfgId;
            Player = player;
            IsRevive = isRevive;
            ReviveSeconds = reviveSeconds;
        }
    }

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

    private void OnDestroy()
    {
        ClearBattle();
    }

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
