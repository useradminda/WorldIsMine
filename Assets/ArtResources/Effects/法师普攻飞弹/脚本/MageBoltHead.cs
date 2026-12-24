using UnityEngine;

/// <summary>法师普攻飞弹出池时同步弹头脉冲起点，轨迹仍由三层原生拖尾记录。</summary>
[DisallowMultipleComponent]
public sealed class MageBoltHead : MonoBehaviour
{
    [SerializeField] private MeshRenderer head;
    [SerializeField] private TrailRenderer[] trails;
    private static readonly int LaunchTime = Shader.PropertyToID("_LaunchTime");
    private static MaterialPropertyBlock properties;

    /// <summary>每次发射只设置一次实例时间，并清除上次飞行的轨迹点。</summary>
    private void OnEnable()
    {
        for (int i = 0; i < trails.Length; i++)
            trails[i].Clear();

        if (properties == null)
            properties = new MaterialPropertyBlock();
        properties.SetFloat(LaunchTime, Time.time);
        head.SetPropertyBlock(properties);
    }
}