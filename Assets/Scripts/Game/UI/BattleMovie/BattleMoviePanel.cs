using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;

/// <summary>
/// 战场事件视频播放面板，用于展示事件视频、触发玩家头像、玩家名称和事件名称。
/// 该组件挂载在战场 UI 面板对象上，由战场事件逻辑通过单例触发播放。
/// </summary>
public sealed class BattleMoviePanel : MonoBehaviour
{
    public static BattleMoviePanel Instance { get; private set; }

    [Header("面板组件")]
    [SerializeField] private GameObject panelRoot;
    [SerializeField] private VideoPlayer videoPlayer;
    [SerializeField] private RawImage playerAvatarImage;
    [SerializeField] private TextMeshProUGUI playerNameText;
    [SerializeField] private TextMeshProUGUI eventNameText;

    /// <summary>
    /// 初始化战场事件视频面板单例，并注册视频播放结束事件。
    /// </summary>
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
            videoPlayer.loopPointReached += OnVideoFinished;
        }

        SetPanelVisible(false);
    }

    /// <summary>
    /// 注销视频播放结束事件，避免对象销毁后保留回调引用。
    /// </summary>
    private void OnDestroy()
    {
        if (videoPlayer != null)
        {
            videoPlayer.loopPointReached -= OnVideoFinished;
        }

        if (Instance == this)
        {
            Instance = null;
        }
    }

    /// <summary>
    /// 设置战场事件视频面板显示状态。
    /// </summary>
    private void SetPanelVisible(bool visible)
    {
        if (panelRoot != null)
        {
            panelRoot.SetActive(visible);
        }
        else
        {
            gameObject.SetActive(visible);
        }
    }

    /// <summary>
    /// 触发战场事件视频播放，并更新视频地址、玩家头像、玩家名称和事件名称。
    /// </summary>
    public void PlayEvent(string videoAddress, Sprite playerAvatar, string playerName, string eventName)
    {
        if (videoPlayer == null)
        {
            return;
        }

        if (playerAvatarImage != null)
        {
            playerAvatarImage.texture = playerAvatar != null ? playerAvatar.texture : null;
        }

        if (playerNameText != null)
        {
            playerNameText.text = playerName ?? string.Empty;
        }

        if (eventNameText != null)
        {
            eventNameText.text = eventName ?? string.Empty;
        }

        videoPlayer.Stop();
        videoPlayer.source = VideoSource.Url;
        videoPlayer.url = videoAddress ?? string.Empty;
        SetPanelVisible(true);
        videoPlayer.Play();
    }

    /// <summary>
    /// 触发战场事件视频播放，并使用纹理作为玩家头像。
    /// </summary>
    public void PlayEvent(string videoAddress, Texture playerAvatar, string playerName, string eventName)
    {
        if (videoPlayer == null)
        {
            return;
        }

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

        videoPlayer.Stop();
        videoPlayer.source = VideoSource.Url;
        videoPlayer.url = videoAddress ?? string.Empty;
        SetPanelVisible(true);
        videoPlayer.Play();
    }

    /// <summary>
    /// 关闭当前战场事件视频并隐藏面板。
    /// </summary>
    public void Close()
    {
        if (videoPlayer != null)
        {
            videoPlayer.Stop();
        }

        SetPanelVisible(false);
    }

    /// <summary>
    /// 视频播放完成后隐藏战场事件视频面板。
    /// </summary>
    private void OnVideoFinished(VideoPlayer source)
    {
        SetPanelVisible(false);
    }
}
