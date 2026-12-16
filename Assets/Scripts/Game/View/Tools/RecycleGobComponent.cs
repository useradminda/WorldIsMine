using UnityEngine;

/// <summary>管理对象池中特效的定时回收，允许在预制体上单独配置播放时长。</summary>
public class RecycleGobComponent : MonoBehaviour
{
    [SerializeField, Min(0f), InspectorName("回收时间（秒）")]
    [Tooltip("大于 0 时覆盖调用方传入的正数时长，设为 0 时沿用调用方设置。")]
    private float recycleTimeOverride;

    private string prefabName = "";
    private bool isRecycling;

    // 仅供回收管理器维护，预制体和脚本热重载都不保存队列状态。
    [System.NonSerialized] internal int RecycleIndex = -1;
    [System.NonSerialized] internal double RecycleAt;

    /// <summary>每次从对象池取出后重新计时，调用方传入非正数时不启动自动回收。</summary>
    public void SetRecycleGobTime(float time, string prefabName)
    {
        EffectRecycleManager.Cancel(this);
        isRecycling = false;
        this.prefabName = prefabName;
        if (time > 0f)
        {
            float delay = recycleTimeOverride > 0f ? recycleTimeOverride : time;
            EffectRecycleManager.Schedule(this, Time.timeAsDouble + delay);
        }
    }

    /// <summary>禁用时停止计时，随父节点一起禁用的特效同时归还对象池。</summary>
    private void OnDisable()
    {
        EffectRecycleManager.Cancel(this);

        if (gameObject.activeSelf)
        {
            RecycleNow(false);
        }
    }

    /// <summary>根据调用场景决定是否解除挂载，并防止禁用回调重复归还。</summary>
    internal void RecycleNow(bool detachParent)
    {
        if (isRecycling || string.IsNullOrWhiteSpace(prefabName))
        {
            return;
        }

        isRecycling = true;
        if (detachParent)
        {
            transform.SetParent(null, true);
        }
        UnitViewFactory.RemoveGob(prefabName, gameObject);
        isRecycling = false;
    }
}
