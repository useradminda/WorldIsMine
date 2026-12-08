using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;

/// <summary>
/// 战场视频播放面板。排行榜入场使用 rankRoot，士兵、技能和全局事件使用 panelRoot。
/// 两条队列互不影响，播放时长可在 Inspector 中分别配置。
/// </summary>
public sealed class BattleMoviePanel : MonoBehaviour
{
    public static BattleMoviePanel Instance { get; private set; }

    [Header("播放时长")]
    [SerializeField] private float rankMovieDuration = 5f;
    [SerializeField] private float eventMovieDuration = 5f;

    [Header("面板组件")]
    [SerializeField] private GameObject panelRoot;
    [SerializeField] private GameObject rankRoot;
    [SerializeField] private VideoPlayer videoPlayer;
    [SerializeField] private VideoPlayer rankPlayerMovie;
    [SerializeField] private RawImage playerAvatarImage;
    [SerializeField] private TextMeshProUGUI playerNameText;
    [SerializeField] private TextMeshProUGUI eventNameText;

    /// <summary>排行榜入场视频队列。</summary>
    private readonly Queue<MovieQueueData> rankQueue = new Queue<MovieQueueData>();
    /// <summary>士兵、技能和全局事件视频队列。</summary>
    private readonly Queue<MovieQueueData> eventQueue = new Queue<MovieQueueData>();
    private Coroutine rankCoroutine;
    private Coroutine eventCoroutine;
    private MovieQueueData currentRank;
    private MovieQueueData currentEvent;

    /// <summary>一条视频队列数据。</summary>
    private sealed class MovieQueueData
    {
        public readonly string MoviePath;
        public readonly string EventName;
        public readonly BattlePlayer Player;

        /// <summary>创建一条视频数据。</summary>
        public MovieQueueData(string moviePath, string eventName, BattlePlayer player)
        {
            MoviePath = moviePath ?? string.Empty;
            EventName = eventName ?? string.Empty;
            Player = player;
        }
    }

    /// <summary>初始化面板单例，并注册两个播放器的结束事件。</summary>
    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        if (videoPlayer != null)
        {
            videoPlayer.loopPointReached += OnEventVideoFinished;
        }

        if (rankPlayerMovie != null)
        {
            rankPlayerMovie.loopPointReached += OnRankVideoFinished;
        }

        SetRootVisible(panelRoot, false);
        SetRootVisible(rankRoot, false);
    }

    /// <summary>注销播放器回调并停止两条视频队列。</summary>
    private void OnDestroy()
    {
        if (videoPlayer != null)
        {
            videoPlayer.loopPointReached -= OnEventVideoFinished;
        }

        if (rankPlayerMovie != null)
        {
            rankPlayerMovie.loopPointReached -= OnRankVideoFinished;
        }

        Close();
        if (Instance == this)
        {
            Instance = null;
        }
    }

    /// <summary>将排行榜入场视频加入排行队列，播放时打开 rankRoot。</summary>
    public void EnqueueRank(string moviePath, string eventName, BattlePlayer player)
    {
        EnqueueTo(rankQueue, ref rankCoroutine, true, moviePath, eventName, player);
    }

    /// <summary>将士兵、技能或全局事件视频加入普通队列，播放时打开 panelRoot。</summary>
    public void Enqueue(string moviePath, string eventName, BattlePlayer player)
    {
        EnqueueTo(eventQueue, ref eventCoroutine, false, moviePath, eventName, player);
    }

    /// <summary>向指定队列追加一条视频，并在该队列空闲时开始播放。</summary>
    private void EnqueueTo(Queue<MovieQueueData> queue, ref Coroutine coroutine, bool rankQueue, string moviePath, string eventName, BattlePlayer player)
    {
        if (string.IsNullOrEmpty(moviePath))
        {
            return;
        }

        queue.Enqueue(new MovieQueueData(moviePath, eventName, player));
        if (coroutine == null)
        {
            coroutine = StartCoroutine(DisplayQueue(queue, rankQueue));
        }
    }

    /// <summary>按队列顺序播放视频，每条播放配置的时长后再播放下一条。</summary>
    private IEnumerator DisplayQueue(Queue<MovieQueueData> queue, bool rankQueue)
    {
        while (queue.Count > 0)
        {
            MovieQueueData data = queue.Dequeue();
            if (rankQueue)
            {
                currentRank = data;
            }
            else
            {
                currentEvent = data;
            }

            ShowMovie(data, rankQueue);
            float duration = rankQueue ? rankMovieDuration : eventMovieDuration;
            yield return new WaitForSecondsRealtime(Mathf.Max(0f, duration));
        }

        FinishQueue(rankQueue);
    }

    /// <summary>打开对应根节点并播放一条视频。</summary>
    private void ShowMovie(MovieQueueData data, bool rankQueue)
    {
        ApplyPlayerInfo(data);
        VideoPlayer player = rankQueue ? rankPlayerMovie : videoPlayer;
        GameObject root = rankQueue ? rankRoot : panelRoot;
        SetRootVisible(root, true);
        PlayOn(player, data.MoviePath);
    }

    /// <summary>在指定播放器上重新播放视频。</summary>
    private void PlayOn(VideoPlayer player, string moviePath)
    {
        if (player == null)
        {
            return;
        }

        player.Stop();
        player.source = VideoSource.Url;
        player.url = moviePath ?? string.Empty;
        player.Play();
    }

    /// <summary>结束一条队列并关闭它自己的根节点。</summary>
    private void FinishQueue(bool rankQueue)
    {
        if (rankQueue)
        {
            rankCoroutine = null;
            currentRank = null;
            StopPlayer(rankPlayerMovie);
            SetRootVisible(rankRoot, false);
        }
        else
        {
            eventCoroutine = null;
            currentEvent = null;
            StopPlayer(videoPlayer);
            SetRootVisible(panelRoot, false);
        }

        if (currentRank == null && currentEvent == null)
        {
            ClearSharedInfo();
        }
    }

    /// <summary>把玩家头像、名称和事件名称写到面板上。</summary>
    private void ApplyPlayerInfo(MovieQueueData data)
    {
        Texture avatar = string.IsNullOrEmpty(data.Player.AvatarAddress)
            ? null
            : UITextureFactory.Load(data.Player.AvatarAddress);
        if (playerAvatarImage != null)
        {
            playerAvatarImage.texture = avatar;
        }

        if (playerNameText != null)
        {
            playerNameText.text = data.Player.Name;
        }

        if (eventNameText != null)
        {
            eventNameText.text = data.EventName;
        }
    }

    /// <summary>触发普通事件视频播放，并更新视频地址、玩家头像、玩家名称和事件名称。</summary>
    public void PlayEvent(string videoAddress, Sprite playerAvatar, string playerName, string eventName)
    {
        PlayEvent(videoAddress, playerAvatar != null ? playerAvatar.texture : null, playerName, eventName);
    }

    /// <summary>触发普通事件视频播放，并使用纹理作为玩家头像。</summary>
    public void PlayEvent(string videoAddress, Texture playerAvatar, string playerName, string eventName)
    {
        if (playerAvatarImage != null)
        {
            playerAvatarImage.texture = playerAvatar;
        }

        if (playerNameText != null)
        {
            playerNameText.text = playerName ?? string.Empty;
        }

        if (eventNameText != null)
        {
            eventNameText.text = eventName ?? string.Empty;
        }

        SetRootVisible(panelRoot, true);
        PlayOn(videoPlayer, videoAddress);
    }

    /// <summary>停止两条视频队列，并关闭 rankRoot 与 panelRoot。</summary>
    public void Close()
    {
        StopQueue(ref rankCoroutine, rankQueue);
        StopQueue(ref eventCoroutine, eventQueue);
        currentRank = null;
        currentEvent = null;
        StopPlayer(rankPlayerMovie);
        StopPlayer(videoPlayer);
        ClearSharedInfo();
        SetRootVisible(rankRoot, false);
        SetRootVisible(panelRoot, false);
    }

    /// <summary>停止指定队列的播放协程并清空等待数据。</summary>
    private void StopQueue(ref Coroutine coroutine, Queue<MovieQueueData> queue)
    {
        if (coroutine != null)
        {
            StopCoroutine(coroutine);
            coroutine = null;
        }

        queue.Clear();
    }

    /// <summary>停止指定播放器。</summary>
    private void StopPlayer(VideoPlayer player)
    {
        if (player == null)
        {
            return;
        }

        player.Stop();
    }

    /// <summary>清空头像、玩家名称和事件名称。</summary>
    private void ClearSharedInfo()
    {
        if (playerAvatarImage != null)
        {
            playerAvatarImage.texture = null;
        }

        if (playerNameText != null)
        {
            playerNameText.text = string.Empty;
        }

        if (eventNameText != null)
        {
            eventNameText.text = string.Empty;
        }
    }

    /// <summary>设置指定根节点的显示状态。</summary>
    private void SetRootVisible(GameObject root, bool visible)
    {
        if (root != null)
        {
            root.SetActive(visible);
        }
    }

    /// <summary>排行视频提前播完时保持到配置时长，避免未结束就关闭 rankRoot。</summary>
    private void OnRankVideoFinished(VideoPlayer source)
    {
        if (rankCoroutine != null)
        {
            return;
        }

        StopPlayer(rankPlayerMovie);
        SetRootVisible(rankRoot, false);
        if (eventCoroutine == null)
        {
            ClearSharedInfo();
        }
    }

    /// <summary>普通事件视频提前播完时保持到配置时长，避免未结束就关闭 panelRoot。</summary>
    private void OnEventVideoFinished(VideoPlayer source)
    {
        if (eventCoroutine != null)
        {
            return;
        }

        StopPlayer(videoPlayer);
        SetRootVisible(panelRoot, false);
        if (rankCoroutine == null)
        {
            ClearSharedInfo();
        }
    }
}
