using UnityEngine;

/// <summary>火球术和投石车共用的落地回放入口，激活时提交一次参数，生命周期仍由飞行器管理。</summary>
[ExecuteAlways, DisallowMultipleComponent, RequireComponent(typeof(MeshRenderer))]
public sealed class StoneImpactReplay : MonoBehaviour
{
    [SerializeField, InspectorName("回放渲染器")] private MeshRenderer target;
    [SerializeField, InspectorName("投石车尺寸")] private bool catapult;
    private static readonly int Replay = Shader.PropertyToID("_ImpactReplay");
    private static MaterialPropertyBlock properties;
    private int sequence;

    /// <summary>每次出池从头播放并轮换四套原始烟尘轨迹，场景编辑时循环预览。</summary>
    private void OnEnable()
    {
        bool playing = Application.IsPlaying(gameObject);
        sequence = (sequence + 1) & 3;
        int variant = playing ? (sequence + GetInstanceID()) & 3 : 0;
        properties ??= new MaterialPropertyBlock();
        properties.SetVector(Replay, new Vector4(playing ? Time.time : 0f, catapult ? 1f : 0f,
            variant, playing ? 1f : 0f));
        target.SetPropertyBlock(properties);
        if (playing)
        {
            target.enabled = true;
            Invoke(nameof(StopDrawing), 1.5f);
        }
    }

    /// <summary>焦痕完全淡出后停止提交网格，不改变原有的两秒对象池回收时间。</summary>
    private void StopDrawing()
    {
        target.enabled = false;
    }

    /// <summary>提前回池时取消本次停绘，防止复用后被上一发的定时任务关闭。</summary>
    private void OnDisable()
    {
        CancelInvoke(nameof(StopDrawing));
    }
}