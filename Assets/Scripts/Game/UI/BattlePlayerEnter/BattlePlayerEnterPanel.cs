using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 玩家加入阵营的提示面板。
/// 由 BattlePanel 持有，红蓝各自维护一条先进先出队列，用于在玩家进入对应阵营时展示头像和名称。
/// </summary>
public class BattlePlayerEnterPanel : MonoBehaviour
{
    [SerializeField] private BattlePlayerEnterItem redEnterItem;
    [SerializeField] private BattlePlayerEnterItem blueEnterItem;
    [SerializeField] private float displayDuration = 1f;

    private readonly Queue<PlayerEnterQueueData> redQueue = new Queue<PlayerEnterQueueData>();
    private readonly Queue<PlayerEnterQueueData> blueQueue = new Queue<PlayerEnterQueueData>();
    private readonly HashSet<int> enteredPlayerIds = new HashSet<int>();
    private Coroutine redDisplayCoroutine;
    private Coroutine blueDisplayCoroutine;

    /// <summary>一条玩家入场提示数据。</summary>
    private sealed class PlayerEnterQueueData
    {
        public readonly int PlayerId;
        public readonly string PlayerName;
        public readonly string AvatarAddress;

        /// <summary>创建一条玩家入场提示数据。</summary>
        public PlayerEnterQueueData(int playerId, string playerName, string avatarAddress)
        {
            PlayerId = playerId;
            PlayerName = playerName ?? string.Empty;
            AvatarAddress = avatarAddress ?? string.Empty;
        }
    }

    /// <summary>销毁面板时停止展示并清空队列。</summary>
    private void OnDestroy()
    {
        ClearBattle();
    }

    /// <summary>将一次玩家加入阵营的提示放入对应阵营队列。同一玩家只触发一次。</summary>
    public void EnqueuePlayerEnter(ECampType campType, BattlePlayer player)
    {
        if (enteredPlayerIds.Contains(player.UId) || ContainsPlayer(redQueue, player.UId) || ContainsPlayer(blueQueue, player.UId))
        {
            return;
        }

        enteredPlayerIds.Add(player.UId);
        PlayerEnterQueueData data = new PlayerEnterQueueData(player.UId, player.Name, player.AvatarAddress);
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

    /// <summary>按阵营依次展示玩家入场提示，每条播放配置的时长。</summary>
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

    /// <summary>清空红蓝入场队列并关闭当前展示。</summary>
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

    /// <summary>判断指定队列里是否已经有该玩家。</summary>
    private bool ContainsPlayer(Queue<PlayerEnterQueueData> queue, int playerId)
    {
        foreach (PlayerEnterQueueData data in queue)
        {
            if (data.PlayerId == playerId)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>关闭指定入场组件并清空内容。</summary>
    private void HideItem(BattlePlayerEnterItem item)
    {
        if (item == null)
        {
            return;
        }

        item.ClearData();
        item.gameObject.SetActive(false);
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
