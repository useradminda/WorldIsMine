using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class BattlePlayerEnterPanel : MonoBehaviour
{
    [SerializeField] private BattlePlayerEnterItem redEnterItem;
    [SerializeField] private BattlePlayerEnterItem blueEnterItem;
    [SerializeField] private float displayDuration = 1f;

    private readonly Queue<PlayerEnterQueueData> redQueue = new Queue<PlayerEnterQueueData>();
    private readonly Queue<PlayerEnterQueueData> blueQueue = new Queue<PlayerEnterQueueData>();
    private readonly HashSet<ulong> enteredPlayerIds = new HashSet<ulong>();
    private Coroutine redDisplayCoroutine;
    private Coroutine blueDisplayCoroutine;

    /// <summary>缓存入场展示所需的玩家名称和头像。</summary>
    private sealed class PlayerEnterQueueData
    {
        public readonly string PlayerName;
        public readonly string AvatarAddress;

        /// <summary>记录玩家入队时的显示资料。</summary>
        public PlayerEnterQueueData(string playerName, string avatarAddress)
        {
            PlayerName = playerName ?? string.Empty;
            AvatarAddress = avatarAddress ?? string.Empty;
        }
    }

    /// <summary>销毁面板时释放当前对局的队列。</summary>
    private void OnDestroy()
    {
        ClearBattle();
    }

    /// <summary>用完整玩家编号去重，本局已排队和已展示的玩家只入队一次。</summary>
    public void EnqueuePlayerEnter(ECampType campType, BattlePlayer player)
    {
        if (!enteredPlayerIds.Add(player.UId))
        {
            return;
        }

        PlayerEnterQueueData data = new PlayerEnterQueueData(player.Name, player.AvatarAddress);
        Queue<PlayerEnterQueueData> queue = campType == ECampType.Red ? redQueue : blueQueue;
        queue.Enqueue(data);

        if (campType == ECampType.Red)
        {
            if (redDisplayCoroutine == null)
            {
                redDisplayCoroutine = StartCoroutine(DisplayQueue(ECampType.Red));
            }
            return;
        }

        if (blueDisplayCoroutine == null)
        {
            blueDisplayCoroutine = StartCoroutine(DisplayQueue(ECampType.Blue));
        }
    }

    /// <summary>依次展示指定阵营的入场信息。</summary>
    private IEnumerator DisplayQueue(ECampType campType)
    {
        Queue<PlayerEnterQueueData> queue = campType == ECampType.Red ? redQueue : blueQueue;
        BattlePlayerEnterItem displayItem = campType == ECampType.Red ? redEnterItem : blueEnterItem;

        while (queue.Count > 0)
        {
            PlayerEnterQueueData data = queue.Dequeue();
            if (displayItem == null)
            {
                continue;
            }

            displayItem.ClearData();
            displayItem.SetData(data.PlayerName, data.AvatarAddress);
            displayItem.transform.SetAsLastSibling();
            displayItem.gameObject.SetActive(false);
            displayItem.gameObject.SetActive(true);
            yield return new WaitForSecondsRealtime(Mathf.Max(0f, displayDuration));
            displayItem.ClearData();
            displayItem.gameObject.SetActive(false);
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

    /// <summary>新一局允许同一玩家再次展示入场信息。</summary>
    public void ClearBattle()
    {
        StopDisplayCoroutine(ref redDisplayCoroutine);
        StopDisplayCoroutine(ref blueDisplayCoroutine);
        redQueue.Clear();
        blueQueue.Clear();
        enteredPlayerIds.Clear();
        HideItem(redEnterItem);
        HideItem(blueEnterItem);
    }

    /// <summary>清空并隐藏入场条目。</summary>
    private void HideItem(BattlePlayerEnterItem item)
    {
        if (item == null)
        {
            return;
        }

        item.ClearData();
        item.gameObject.SetActive(false);
    }

    /// <summary>停止当前阵营的入场展示。</summary>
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
