using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
public class UI_StartGame_Panel : MonoBehaviour
{
    public Button BeginButton;

    private void Awake()
    {
        BeginButton.onClick.AddListener(beginBattle);
    }

    /// <summary>正式包仅在网络和关键互动能力都就绪后允许开始。</summary>
    void Update()
    {
        if (WorldIsMine.Net.Platform.LivePlatform.Required)
        {
            // 恢复服务端已在运行的对局时战斗会自动启动。
            if (BattleEngine.Instance != null &&
                (BattleEngine.Instance.IsBattleStarted || BattleEngine.Instance.IsBattleFinished))
                gameObject.SetActive(false);
            BeginButton.interactable = WorldIsMine.Net.Platform.LivePlatform.CanStart &&
                BattleEngine.Instance != null && !BattleEngine.Instance.IsLocalStartPending;
        }
    }

    void beginBattle()
    {
        if (BattleEngine.Instance.StartBattle())
            gameObject.SetActive(false);
    }
}
