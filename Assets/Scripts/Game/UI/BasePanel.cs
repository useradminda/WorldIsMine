using UnityEngine;

public class BasePanel : MonoBehaviour
{

    public bool IsOpen { get; private set; }

    public virtual void Init()
    {
    }

    public virtual void Open()
    {
        IsOpen = true;
        gameObject.SetActive(true);
    }

    public virtual void Close()
    {
        IsOpen = false;
        gameObject.SetActive(false);
    }
}
