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
    private readonly HashSet<int> enteredPlayerIds = new HashSet<int>();
    private Coroutine redDisplayCoroutine;
    private Coroutine blueDisplayCoroutine;

    private sealed class PlayerEnterQueueData
    {
        public readonly int PlayerId;
        public readonly string PlayerName;
        public readonly string AvatarAddress;

        public PlayerEnterQueueData(int playerId, string playerName, string avatarAddress)
        {
            PlayerId = playerId;
            PlayerName = playerName ?? string.Empty;
            AvatarAddress = avatarAddress ?? string.Empty;
        }
    }

    private void OnDestroy()
    {
        ClearBattle();
    }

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

    private void HideItem(BattlePlayerEnterItem item)
    {
        if (item == null)
        {
            return;
        }

        item.ClearData();
        item.gameObject.SetActive(false);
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
