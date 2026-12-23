using UnityEngine;

/// <summary>用于战场红蓝飞箭，出池时给共用材质写入阵营和发射时间，飞行由弹道系统负责。</summary>
[ExecuteAlways]
[DisallowMultipleComponent]
public sealed class ArrowGlow : MonoBehaviour
{
    [SerializeField] private MeshRenderer arrowRenderer;
    [SerializeField] private bool blueTeam;

    private static readonly int ArrowData = Shader.PropertyToID("_ArrowData");
    private static MaterialPropertyBlock properties;

    /// <summary>首次生成或复用时重置亮度时间轴，编辑器预览直接显示完整辉光。</summary>
    private void OnEnable()
    {
        if (properties == null)
            properties = new MaterialPropertyBlock();

        float startTime = Application.IsPlaying(gameObject) ? Time.time : -1000f;
        properties.SetVector(ArrowData, new Vector4(blueTeam ? 1f : 0f, startTime, 0f, 0f));
        arrowRenderer.SetPropertyBlock(properties);
    }
}
