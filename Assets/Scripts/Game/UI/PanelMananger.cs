using System.Collections.Generic;
using UnityEngine;
using ZTools;

public class PanelMananger : MonoSingleton<PanelMananger>
{
    private readonly Dictionary<System.Type, BasePanel> panelCatch = new Dictionary<System.Type, BasePanel>();

    public T CreatePanel<T>(T prefab, Transform parent = null) where T : BasePanel
    {
        T panel = GetPanel<T>();
        if (panel != null)
        {
            return panel as T;
        }

        if (prefab == null)
        {
            return null;
        }

        panel = Instantiate(prefab, parent);
        panel.Init();
        panelCatch[typeof(T)] = panel;
        return panel;
    }

    public T GetPanel<T>() where T : BasePanel
    {
        BasePanel panel;
        if (panelCatch.TryGetValue(typeof(T), out panel))
        {
            return panel as T;
        }

        return null;
    }

    public void RemovePanel<T>() where T : BasePanel
    {
        BasePanel panel = GetPanel<T>();
        if (panel != null)
        {
            panelCatch.Remove(typeof(T));
            Destroy(panel.gameObject);
        }
    }

    public bool OpenPanel<T>() where T : BasePanel
    {
        T panel = GetPanel<T>();
        if (panel == null)
        {
            return false;
        }

        panel.Open();
        return true;
    }

    public bool ClosePanel<T>() where T : BasePanel
    {
        T panel = GetPanel<T>();
        if (panel == null)
        {
            return false;
        }

        panel.Close();
        return true;
    }
}
