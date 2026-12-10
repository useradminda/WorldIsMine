using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class BattleHeroOperateSkillPanel : MonoBehaviour
{

    [SerializeField] private float skillDisplayDuration = 1.2f;

    [SerializeField] private float hardDisplayDuration = 0.5f;

    [SerializeField] private UseSkillItem redSkillItem;
    [SerializeField] private UseSkillItem blueSkillItem;

    private readonly Queue<HeroSkillQueueData> redQueue = new Queue<HeroSkillQueueData>();
    private readonly Queue<HeroSkillQueueData> blueQueue = new Queue<HeroSkillQueueData>();
    private Coroutine redDisplayCoroutine;
    private Coroutine blueDisplayCoroutine;

    private sealed class HeroSkillQueueData
    {
        public readonly int HeroCfgId;
        public readonly BattlePlayer Player;
        public readonly string SkillName;
        public readonly Sprite HeroIcon;

        public HeroSkillQueueData(int heroCfgId, BattlePlayer player, string skillName, Sprite heroIcon)
        {
            HeroCfgId = heroCfgId;
            Player = player;
            SkillName = skillName ?? string.Empty;
            HeroIcon = heroIcon;
        }
    }

    public void EnqueueSkill(ECampType campType, int heroCfgId, BattlePlayer player, string skillName, Sprite heroIcon = null)
    {
        HeroSkillQueueData queueData = new HeroSkillQueueData(heroCfgId, player, skillName, heroIcon);
        if (campType == ECampType.Red)
        {
            redQueue.Enqueue(queueData);
            if (redDisplayCoroutine == null) redDisplayCoroutine = StartCoroutine(DisplayQueue(ECampType.Red));
            return;
        }

        blueQueue.Enqueue(queueData);
        if (blueDisplayCoroutine == null) blueDisplayCoroutine = StartCoroutine(DisplayQueue(ECampType.Blue));
    }

    private IEnumerator DisplayQueue(ECampType campType)
    {
        Queue<HeroSkillQueueData> queue = campType == ECampType.Red ? redQueue : blueQueue;
        UseSkillItem displayItem = campType == ECampType.Red ? redSkillItem : blueSkillItem;

        while (queue.Count > 0)
        {
            HeroSkillQueueData queueData = queue.Dequeue();
            if (displayItem == null) continue;

            ShowSkillItem(displayItem, queueData);
            yield return WaitForDisplayOrNextEvent(queue, Mathf.Max(0f, skillDisplayDuration));
            HideSkillItem(displayItem);
        }

        if (campType == ECampType.Red) redDisplayCoroutine = null;
        else blueDisplayCoroutine = null;
    }

    private IEnumerator WaitForDisplayOrNextEvent(Queue<HeroSkillQueueData> queue, float duration)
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

    private void ShowSkillItem(UseSkillItem displayItem, HeroSkillQueueData queueData)
    {
        SoliderCfg heroCfg = SoliderCfgConfig.Ins.SearchById(queueData.HeroCfgId);
        string heroName = heroCfg != null ? heroCfg.name : queueData.HeroCfgId.ToString();
        string playerName = queueData.Player != null ? queueData.Player.Name : string.Empty;
        displayItem.ClearData();
        displayItem.SetData(heroCfg, heroName, playerName, queueData.SkillName);
        displayItem.transform.SetAsLastSibling();
        displayItem.gameObject.SetActive(false);
        displayItem.gameObject.SetActive(true);
    }

    private void HideSkillItem(UseSkillItem displayItem)
    {
        displayItem.ClearData();
        displayItem.gameObject.SetActive(false);
    }

    private void OnDestroy()
    {
        ClearBattle();
    }

    public void ClearBattle()
    {
        if (redDisplayCoroutine != null) StopCoroutine(redDisplayCoroutine);
        if (blueDisplayCoroutine != null) StopCoroutine(blueDisplayCoroutine);
        redDisplayCoroutine = null;
        blueDisplayCoroutine = null;
        redQueue.Clear();
        blueQueue.Clear();
        if (redSkillItem != null) HideSkillItem(redSkillItem);
        if (blueSkillItem != null) HideSkillItem(blueSkillItem);
    }
}
