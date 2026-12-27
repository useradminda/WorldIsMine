using TMPro;
using UnityEngine;
using UnityEngine.UI;
using WorldIsMine.Net.Platform;

namespace WorldIsMine.Game.PK
{
    /// <summary>直播场景的显示入口。游戏数值继续由原有网络适配器应用，直推不调用模拟送礼。</summary>
    public sealed class LivePlatformBattleBridge : MonoBehaviour
    {
        private Canvas _canvas;
        private TextMeshProUGUI _label;
        private TMP_FontAsset _font;
        private string _displayed;

        /// <summary>房间身份由直播平台提供，关闭测试玩家和本地送礼脚本。</summary>
        private void Start()
        {
            BattleFlowManager.Instance?.SetFlowEnabled(false);
            if (GetComponent<PkBattleNetworkAdapter>() == null)
                gameObject.AddComponent<PkBattleNetworkAdapter>();
            LivePlatform.Present = Present;
            LivePlatform.FinishPresentation = FinishPresentation;
            CreateStatusBar();
        }

        /// <summary>通知条只显示连接状态，不覆盖战斗输入区域。</summary>
        private void CreateStatusBar()
        {
            var root = new GameObject("LiveStatus", typeof(Canvas), typeof(CanvasScaler));
            root.transform.SetParent(transform, false);
            _canvas = root.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 32000;
            var scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(900, 1600);

            var panel = new GameObject("Connection", typeof(Image)).GetComponent<Image>();
            panel.transform.SetParent(root.transform, false);
            panel.color = new Color(0.035f, 0.055f, 0.09f, 0.88f);
            panel.raycastTarget = false;
            panel.rectTransform.anchorMin = new Vector2(0.05f, 0.80f);
            panel.rectTransform.anchorMax = new Vector2(0.95f, 0.855f);
            panel.rectTransform.offsetMin = panel.rectTransform.offsetMax = Vector2.zero;

            _label = new GameObject("StatusText", typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
            _label.transform.SetParent(panel.transform, false);
            _label.rectTransform.anchorMin = Vector2.zero;
            _label.rectTransform.anchorMax = Vector2.one;
            _label.rectTransform.offsetMin = new Vector2(16, 4);
            _label.rectTransform.offsetMax = new Vector2(-16, -4);
            _label.alignment = TextAlignmentOptions.Center;
            _label.fontSize = 30;
            _label.raycastTarget = false;
            _label.richText = false;
            _font = TMP_FontAsset.CreateFontAsset("Microsoft YaHei", "Regular", 48);
            if (_font != null) _label.font = _font;
        }

        /// <summary>仅在连接状态变化时刷新提示，准备完成后自动隐藏。</summary>
        private void Update()
        {
            if (_displayed == LivePlatform.Status) return;
            _displayed = LivePlatform.Status;
            _label.text = _displayed;
            _canvas.enabled = !string.IsNullOrEmpty(_displayed);
        }

        /// <summary>现有聊天面板未就绪时保留待显示状态，禁止提前确认履约。</summary>
        private bool Present(LiveInteraction message)
        {
            var chat = BattleChatSendGiftPanel.Instance;
            return chat != null && chat.isActiveAndEnabled && chat.TryShowLive(message);
        }

        /// <summary>等布局、遮罩和渲染完成再逐条确认，不把临时隐藏的消息当作已经展示。</summary>
        private bool FinishPresentation(InteractionKind kind, string id)
        {
            var chat = BattleChatSendGiftPanel.Instance;
            return chat != null && chat.FinishLive(kind, id);
        }

        /// <summary>只解绑当前实例的委托，旧场景晚销毁时保留新场景已经注册的视图。</summary>
        private void OnDestroy()
        {
            if (LivePlatform.Present == Present) LivePlatform.Present = null;
            if (LivePlatform.FinishPresentation == FinishPresentation) LivePlatform.FinishPresentation = null;
            if (_font != null) Destroy(_font);
        }
    }
}
