using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;

/// <summary>
/// 战场视频播放面板。
/// 士兵、技能、全局事件和排行榜入场各自使用一条队列和一套根节点。
/// 四条通道同时播放，互不打断，播放时长可分别配置。
/// </summary>
public sealed class BattleMoviePanel : MonoBehaviour
{
    public static BattleMoviePanel Instance { get; private set; }

    [Header("士兵")]
    [SerializeField] private MovieChannel soldierChannel = new MovieChannel();
    [Header("技能")]
    [SerializeField] private MovieChannel skillChannel = new MovieChannel();
    [Header("事件")]
    [SerializeField] private MovieChannel eventChannel = new MovieChannel();
    [Header("排行")]
    [SerializeField] private MovieChannel rankChannel = new MovieChannel();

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

    /// <summary>
    /// 一种视频的播放通道。
    /// 挂在对应根节点上，独立排队、播放和关闭，不干扰其他三种视频。
    /// </summary>
    [Serializable]
    private sealed class MovieChannel
    {
        [SerializeField] private float duration = 5f;
        [SerializeField] private GameObject root;
        [SerializeField] private VideoPlayer videoPlayer;
        [SerializeField] private RawImage playerAvatarImage;
        [SerializeField] private TextMeshProUGUI playerNameText;
        [SerializeField] private TextMeshProUGUI eventNameText;

        private readonly Queue<MovieQueueData> queue = new Queue<MovieQueueData>();
        private Coroutine coroutine;

        /// <summary>当前通道是否正在播放。</summary>
        public bool IsPlaying => coroutine != null;

        /// <summary>注册视频自然结束回调。</summary>
        public void RegisterFinished(VideoPlayer.EventHandler finished)
        {
            if (videoPlayer != null)
            {
                videoPlayer.loopPointReached += finished;
            }
        }

        /// <summary>注销视频自然结束回调。</summary>
        public void UnregisterFinished(VideoPlayer.EventHandler finished)
        {
            if (videoPlayer != null)
            {
                videoPlayer.loopPointReached -= finished;
            }
        }

        /// <summary>初始时关闭本通道根节点。</summary>
        public void HideRoot()
        {
            SetRootVisible(false);
        }

        /// <summary>把一条视频加入本通道队列，空闲时立即开始播放。</summary>
        public void Enqueue(BattleMoviePanel panel, string moviePath, string eventName, BattlePlayer player)
        {
            if (string.IsNullOrEmpty(moviePath))
            {
                return;
            }

            queue.Enqueue(new MovieQueueData(moviePath, eventName, player));
            if (coroutine == null)
            {
                coroutine = panel.StartCoroutine(Display());
            }
        }

        /// <summary>按本通道配置时长依次播放队列。</summary>
        public IEnumerator Display()
        {
            while (queue.Count > 0)
            {
                MovieQueueData data = queue.Dequeue();
                Show(data);
                yield return new WaitForSecondsRealtime(Mathf.Max(0f, duration));
            }

            coroutine = null;
            StopPlayer();
            SetRootVisible(false);
            ClearInfo();
        }

        /// <summary>视频提前播完时保持到配置时长，队列已结束则关闭本通道。</summary>
        public void OnVideoFinished()
        {
            if (coroutine != null)
            {
                return;
            }

            StopPlayer();
            SetRootVisible(false);
            ClearInfo();
        }

        /// <summary>停止本通道并清空等待视频。</summary>
        public void Close()
        {
            if (coroutine != null)
            {
                // 协程由面板统一停止，这里只清状态。
                coroutine = null;
            }

            queue.Clear();
            StopPlayer();
            ClearInfo();
            SetRootVisible(false);
        }

        /// <summary>标记协程已被外部停止。</summary>
        public void ClearCoroutine()
        {
            coroutine = null;
        }

        /// <summary>打开根节点并播放当前视频。</summary>
        private void Show(MovieQueueData data)
        {
            ApplyPlayerInfo(data);
            SetRootVisible(true);
            if (videoPlayer == null)
            {
                return;
            }

            videoPlayer.Stop();
            videoPlayer.source = VideoSource.Url;
            videoPlayer.url = data.MoviePath;
            videoPlayer.Play();
        }

        /// <summary>把玩家头像、名称和事件名称写到本通道上。</summary>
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

        /// <summary>停止本通道播放器。</summary>
        private void StopPlayer()
        {
            if (videoPlayer != null)
            {
                videoPlayer.Stop();
            }
        }

        /// <summary>清空本通道的头像、名称和事件名称。</summary>
        private void ClearInfo()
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

        /// <summary>设置本通道根节点显示状态。</summary>
        private void SetRootVisible(bool visible)
        {
            if (root != null)
            {
                root.SetActive(visible);
            }
        }
    }

    /// <summary>初始化面板单例，并注册四个播放器的结束事件。</summary>
    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        soldierChannel.RegisterFinished(OnSoldierVideoFinished);
        skillChannel.RegisterFinished(OnSkillVideoFinished);
        eventChannel.RegisterFinished(OnEventVideoFinished);
        rankChannel.RegisterFinished(OnRankVideoFinished);
        soldierChannel.HideRoot();
        skillChannel.HideRoot();
        eventChannel.HideRoot();
        rankChannel.HideRoot();
    }

    /// <summary>注销播放器回调并停止四条视频队列。</summary>
    private void OnDestroy()
    {
        soldierChannel.UnregisterFinished(OnSoldierVideoFinished);
        skillChannel.UnregisterFinished(OnSkillVideoFinished);
        eventChannel.UnregisterFinished(OnEventVideoFinished);
        rankChannel.UnregisterFinished(OnRankVideoFinished);
        Close();
        if (Instance == this)
        {
            Instance = null;
        }
    }

    /// <summary>将士兵召唤视频加入士兵队列。</summary>
    public void EnqueueSoldier(string moviePath, string eventName, BattlePlayer player)
    {
        soldierChannel.Enqueue(this, moviePath, eventName, player);
    }

    /// <summary>将技能视频加入技能队列。</summary>
    public void EnqueueSkill(string moviePath, string eventName, BattlePlayer player)
    {
        skillChannel.Enqueue(this, moviePath, eventName, player);
    }

    /// <summary>将全局事件视频加入事件队列。</summary>
    public void EnqueueEvent(string moviePath, string eventName, BattlePlayer player)
    {
        eventChannel.Enqueue(this, moviePath, eventName, player);
    }

    /// <summary>将排行榜入场视频加入排行队列。</summary>
    public void EnqueueRank(string moviePath, string eventName, BattlePlayer player)
    {
        rankChannel.Enqueue(this, moviePath, eventName, player);
    }

    /// <summary>停止四条视频队列，并关闭四个根节点。</summary>
    public void Close()
    {
        StopAllCoroutines();
        soldierChannel.ClearCoroutine();
        skillChannel.ClearCoroutine();
        eventChannel.ClearCoroutine();
        rankChannel.ClearCoroutine();
        soldierChannel.Close();
        skillChannel.Close();
        eventChannel.Close();
        rankChannel.Close();
    }

    /// <summary>士兵视频提前播完时，由士兵通道自己决定是否关闭。</summary>
    private void OnSoldierVideoFinished(VideoPlayer source)
    {
        soldierChannel.OnVideoFinished();
    }

    /// <summary>技能视频提前播完时，由技能通道自己决定是否关闭。</summary>
    private void OnSkillVideoFinished(VideoPlayer source)
    {
        skillChannel.OnVideoFinished();
    }

    /// <summary>事件视频提前播完时，由事件通道自己决定是否关闭。</summary>
    private void OnEventVideoFinished(VideoPlayer source)
    {
        eventChannel.OnVideoFinished();
    }

    /// <summary>排行视频提前播完时，由排行通道自己决定是否关闭。</summary>
    private void OnRankVideoFinished(VideoPlayer source)
    {
        rankChannel.OnVideoFinished();
    }
}
