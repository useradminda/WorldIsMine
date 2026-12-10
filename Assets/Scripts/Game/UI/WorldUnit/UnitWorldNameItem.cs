using UnityEngine;
using UnityEngine.UI;

public class UnitWorldNameItem : BasePanel
{
    [SerializeField] private Text playerNameText;
    [SerializeField] private Text heroNameText;
    [SerializeField] private Text levelText;
    [SerializeField] private Text starText;
    [SerializeField] private Vector3 headOffset = new Vector3(0f, 2f, 0f);
    [SerializeField] private bool faceCamera = true;

    public Transform FollowTarget { get; private set; }

    public void Bind(Transform target)
    {
        FollowTarget = target;
    }

    public void Unbind()
    {
        FollowTarget = null;
    }

    public void SetData(string playerName, string heroName, int level, int stars)
    {
        SetText(playerNameText, playerName);
        SetText(heroNameText, heroName);
        SetText(levelText, level.ToString());
        SetText(starText, stars.ToString());
        Open();
    }

    private void LateUpdate()
    {
        if (FollowTarget == null)
        {
            return;
        }

        transform.position = FollowTarget.position + headOffset;
        Camera targetCamera = Camera.main;
        if (targetCamera != null && faceCamera)
        {
            transform.forward = targetCamera.transform.forward;
        }
    }

    private void SetText(Text target, string value)
    {
        if (target != null)
        {
            target.text = value;
        }
    }
}
