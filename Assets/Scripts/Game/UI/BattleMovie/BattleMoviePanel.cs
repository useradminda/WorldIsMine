using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;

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

    private sealed class MovieQueueData
    {
        public readonly string MoviePath;
        public readonly string EventName;
        public readonly BattlePlayer Player;

        public MovieQueueData(string moviePath, string eventName, BattlePlayer player)
        {
            MoviePath = moviePath ?? string.Empty;
            EventName = eventName ?? string.Empty;
            Player = player;
        }
    }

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

        public bool IsPlaying => coroutine != null;

        public void RegisterFinished(VideoPlayer.EventHandler finished)
        {
            if (videoPlayer != null)
            {
                videoPlayer.loopPointReached += finished;
            }
        }

        public void UnregisterFinished(VideoPlayer.EventHandler finished)
        {
            if (videoPlayer != null)
            {
                videoPlayer.loopPointReached -= finished;
            }
        }

        public void HideRoot()
        {
            SetRootVisible(false);
        }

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

        public void Close()
        {
            if (coroutine != null)
            {

                coroutine = null;
            }

            queue.Clear();
            StopPlayer();
            ClearInfo();
            SetRootVisible(false);
        }

        public void ClearCoroutine()
        {
            coroutine = null;
        }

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

        private void StopPlayer()
        {
            if (videoPlayer != null)
            {
                videoPlayer.Stop();
            }
        }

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

        private void SetRootVisible(bool visible)
        {
            if (root != null)
            {
                root.SetActive(visible);
            }
        }
    }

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

    public void EnqueueSoldier(string moviePath, string eventName, BattlePlayer player)
    {
        soldierChannel.Enqueue(this, moviePath, eventName, player);
    }

    public void EnqueueSkill(string moviePath, string eventName, BattlePlayer player)
    {
        skillChannel.Enqueue(this, moviePath, eventName, player);
    }

    public void EnqueueEvent(string moviePath, string eventName, BattlePlayer player)
    {
        eventChannel.Enqueue(this, moviePath, eventName, player);
    }

    public void EnqueueRank(string moviePath, string eventName, BattlePlayer player)
    {
        rankChannel.Enqueue(this, moviePath, eventName, player);
    }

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

    private void OnSoldierVideoFinished(VideoPlayer source)
    {
        soldierChannel.OnVideoFinished();
    }

    private void OnSkillVideoFinished(VideoPlayer source)
    {
        skillChannel.OnVideoFinished();
    }

    private void OnEventVideoFinished(VideoPlayer source)
    {
        eventChannel.OnVideoFinished();
    }

    private void OnRankVideoFinished(VideoPlayer source)
    {
        rankChannel.OnVideoFinished();
    }
}
