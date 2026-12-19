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
        public readonly ECampType? CampType;

        /// <summary>记录视频触发时的玩家阵营，避免排队期间阵营变化影响背景。</summary>
        public MovieQueueData(string moviePath, string eventName, BattlePlayer player)
        {
            MoviePath = moviePath ?? string.Empty;
            EventName = eventName ?? string.Empty;
            Player = player;
            CampType = player.FormationInfo?.CampType;
        }
    }

    [Serializable]
    private sealed class MovieChannel
    {
        [SerializeField] private float duration = 5f;
        /// <summary>视频开始时从透明淡入的时长，单位为秒。</summary>
        [SerializeField] private float fadeInDuration = 0.5f;
        /// <summary>视频结束前渐隐的时长，单位为秒。</summary>
        [SerializeField] private float fadeOutDuration = 0.5f;
        [SerializeField] private GameObject root;
        [SerializeField] private GameObject redBg;
        [SerializeField] private GameObject blueBg;
        [SerializeField] private VideoPlayer videoPlayer;
        [SerializeField] private RawImage playerAvatarImage;
        [SerializeField] private TextMeshProUGUI playerNameText;
        [SerializeField] private TextMeshProUGUI eventNameText;

        private readonly Queue<MovieQueueData> queue = new Queue<MovieQueueData>();
        private Coroutine coroutine;
        private CanvasGroup canvasGroup;
        private bool retryAudioPrepare;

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
            if (videoPlayer != null)
            {
                videoPlayer.playOnAwake = false;
                videoPlayer.Stop();
            }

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
                yield return FadeOutAndWait();
            }

            coroutine = null;
            StopPlayer();
            SetRootVisible(false);
            ClearInfo();
            SetAlpha(1f);
        }

        /// <summary>先按配置淡入，中间保持显示，再按配置淡出。</summary>
        private IEnumerator FadeOutAndWait()
        {
            float playDuration = Mathf.Max(0f, duration);
            float fadeIn = Mathf.Max(0f, fadeInDuration);
            float fadeOut = Mathf.Max(0f, fadeOutDuration);
            float fadeTotal = fadeIn + fadeOut;
            if (fadeTotal > playDuration && fadeTotal > 0f)
            {
                float scale = playDuration / fadeTotal;
                fadeIn *= scale;
                fadeOut *= scale;
            }

            float solidDuration = playDuration - fadeIn - fadeOut;
            SetAlpha(0f);
            yield return FadeAlpha(0f, 1f, fadeIn);
            if (solidDuration > 0f)
            {
                yield return new WaitForSecondsRealtime(solidDuration);
            }

            yield return FadeAlpha(1f, 0f, fadeOut);
        }

        /// <summary>在指定时间内把根节点透明度从起点变到终点。</summary>
        private IEnumerator FadeAlpha(float fromAlpha, float toAlpha, float fadeDuration)
        {
            if (fadeDuration <= 0f)
            {
                SetAlpha(toAlpha);
                yield break;
            }

            float elapsed = 0f;
            while (elapsed < fadeDuration)
            {
                elapsed += Time.unscaledDeltaTime;
                float progress = Mathf.Clamp01(elapsed / fadeDuration);
                SetAlpha(Mathf.Lerp(fromAlpha, toAlpha, progress));
                yield return null;
            }

            SetAlpha(toAlpha);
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
            SetAlpha(1f);
        }

        public void ClearCoroutine()
        {
            coroutine = null;
        }

        /// <summary>播放队列中的下一段视频前，刷新玩家信息和当前通道的阵营背景。</summary>
        private void Show(MovieQueueData data)
        {
            ApplyPlayerInfo(data);
            SetRootVisible(true, data.CampType);
            if (videoPlayer == null)
            {
                return;
            }

            PlayMovie(data.MoviePath);
        }

        /// <summary>按配置的视频名称加载 Resources/Movie 下的视频并播放。</summary>
        private void PlayMovie(string movieName)
        {
            string resourcePath = ToMovieResourcePath(movieName);
            VideoClip clip = Resources.Load<VideoClip>(resourcePath);
            if (clip == null || videoPlayer == null)
            {
                Debug.LogError($"视频资源不存在：Resources/{resourcePath}");
                SetRootVisible(false);
                return;
            }

            retryAudioPrepare = false;
            videoPlayer.prepareCompleted -= OnMoviePrepared;
            videoPlayer.Stop();
            videoPlayer.playOnAwake = false;
            videoPlayer.source = VideoSource.VideoClip;
            videoPlayer.audioOutputMode = VideoAudioOutputMode.Direct;
            videoPlayer.clip = clip;
            videoPlayer.controlledAudioTrackCount = (ushort)Mathf.Max(clip.audioTrackCount, 1);
            videoPlayer.prepareCompleted += OnMoviePrepared;
            videoPlayer.Prepare();
        }

        /// <summary>视频准备好后打开直出音轨。运行时接上的音轨默认音量是 0。</summary>
        private void OnMoviePrepared(VideoPlayer player)
        {
            player.prepareCompleted -= OnMoviePrepared;
            if (!retryAudioPrepare && player.audioTrackCount > player.controlledAudioTrackCount)
            {
                retryAudioPrepare = true;
                player.Stop();
                player.audioOutputMode = VideoAudioOutputMode.Direct;
                player.controlledAudioTrackCount = (ushort)player.audioTrackCount;
                player.prepareCompleted += OnMoviePrepared;
                player.Prepare();
                return;
            }

            OpenMovieAudio(player);
            player.Play();
        }

        /// <summary>打开视频自带音轨，并把它的直出音量设为 1。</summary>
        private static void OpenMovieAudio(VideoPlayer player)
        {
            ushort trackCount = player.controlledAudioTrackCount;
            for (ushort i = 0; i < trackCount; i++)
            {
                player.EnableAudioTrack(i, true);
                player.SetDirectAudioMute(i, false);
                player.SetDirectAudioVolume(i, 1f);
            }
        }

        /// <summary>把配置表中的视频名称拼成 Resources 加载路径，并去掉扩展名。</summary>
        private static string ToMovieResourcePath(string movieName)
        {
            string path = movieName.Replace('\\', '/').Trim();
            if (path.EndsWith(".mp4", StringComparison.OrdinalIgnoreCase))
            {
                path = path.Substring(0, path.Length - 4);
            }

            const string resourcesPrefix = "Resources/";
            if (path.StartsWith(resourcesPrefix, StringComparison.OrdinalIgnoreCase))
            {
                path = path.Substring(resourcesPrefix.Length);
            }

            const string moviePrefix = "Movie/";
            if (!path.StartsWith(moviePrefix, StringComparison.OrdinalIgnoreCase))
            {
                path = moviePrefix + path;
            }

            return path;
        }

        private void ApplyPlayerInfo(MovieQueueData data)
        {
            Texture avatar = string.IsNullOrEmpty(data.Player.AvatarAddress)
                ? null
                : UITextureFactory.Load(data.Player.AvatarAddress);
            if (playerAvatarImage != null)
            {
               // playerAvatarImage.texture = avatar;
            }

            if (playerNameText != null)
            {
                playerNameText.text = data.Player.Name;
            }

            if (eventNameText != null)
            {
                eventNameText.text = data.EventName.Replace("%s", data.Player.Name);
            }
        }

        private void StopPlayer()
        {
            if (videoPlayer != null)
            {
                videoPlayer.prepareCompleted -= OnMoviePrepared;
                videoPlayer.Stop();
            }
        }

        private void ClearInfo()
        {
            if (playerAvatarImage != null)
            {
               // playerAvatarImage.texture = null;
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

        /// <summary>按阵营互斥显示红蓝背景，关闭通道或阵营未知时隐藏两张背景。</summary>
        private void SetRootVisible(bool visible, ECampType? campType = null)
        {
            if (redBg != null)
            {
                redBg.SetActive(visible && campType == ECampType.Red);
            }
            if (blueBg != null)
            {
                blueBg.SetActive(visible && campType == ECampType.Blue);
            }
            if (root != null)
            {
                root.SetActive(visible);
            }
        }

        /// <summary>设置当前通道根节点的透明度。</summary>
        private void SetAlpha(float alpha)
        {
            CanvasGroup group = GetCanvasGroup();
            if (group != null)
            {
                group.alpha = alpha;
            }
        }

        /// <summary>取得根节点上的透明度组件，没有时补一个，方便整段视频一起淡出。</summary>
        private CanvasGroup GetCanvasGroup()
        {
            if (canvasGroup != null || root == null)
            {
                return canvasGroup;
            }

            canvasGroup = root.GetComponent<CanvasGroup>();
            if (canvasGroup == null)
            {
                canvasGroup = root.AddComponent<CanvasGroup>();
            }

            return canvasGroup;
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
