using UnityEngine;

/// <summary>漫天箭雨的落地表现，供区域飞行器出池时启动三轮紫色箭雨。</summary>
[RequireComponent(typeof(MeshRenderer))]
[DisallowMultipleComponent]
public sealed class VioletArrowRain : MonoBehaviour
{
    private static readonly int RainStart = Shader.PropertyToID("_RainStart");
    private static MaterialPropertyBlock properties;
    private MeshRenderer target;
    private float angle;

    /// <summary>首次创建时取得共享网格的渲染器。</summary>
    private void Awake()
    {
        target = GetComponent<MeshRenderer>();
        angle = (GetInstanceID() % 360) * Mathf.Deg2Rad;
    }

    /// <summary>出池时重置时间并错开落点朝向，不消耗战斗逻辑的随机数。</summary>
    private void OnEnable()
    {
        if (properties == null)
            properties = new MaterialPropertyBlock();

        angle = Mathf.Repeat(angle + 2.39996f, Mathf.PI * 2f);
        properties.SetVector(RainStart, new Vector4(Time.time, 1f, Mathf.Cos(angle), Mathf.Sin(angle)));
        target.SetPropertyBlock(properties);
        target.enabled = true;
        // 三轮箭雨结束后只收起画面，飞行器仍按原配置回收。
        Invoke(nameof(HideRain), 2f);
    }

    /// <summary>最后一批余烬消散后停止提交网格。</summary>
    private void HideRain()
    {
        target.enabled = false;
    }

    /// <summary>提前回收时清除延时，避免复用后提前消失。</summary>
    private void OnDisable()
    {
        CancelInvoke(nameof(HideRain));
    }
}
