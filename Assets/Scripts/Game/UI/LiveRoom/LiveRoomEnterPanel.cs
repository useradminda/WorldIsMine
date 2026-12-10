using UnityEngine;
using UnityEngine.UI;

public class LiveRoomEnterPanel : BasePanel
{
    [SerializeField] private Text tipText;

    public void SetTip(string content)
    {
        if (tipText != null)
        {
            tipText.text = content;
        }
    }

    public void EnterLiveRoom()
    {
        Close();
    }
}
