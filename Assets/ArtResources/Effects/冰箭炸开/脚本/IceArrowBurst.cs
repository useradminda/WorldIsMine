using UnityEngine;

/// <summary>黄忠天降霜花的落地冰箭。出池时重置共享动画的起点，冰雾消失后提前停止绘制。</summary>
[RequireComponent(typeof(MeshRenderer))]
[DisallowMultipleComponent]
public sealed class IceArrowBurst : MonoBehaviour
{
    private static readonly int BurstStart = Shader.PropertyToID("_BurstStart");
    private static MaterialPropertyBlock properties;
    private MeshRenderer target;

    /// <summary>缓存本体渲染器，复用时无需再次查询。</summary>
    private void Awake()
    {
        target = GetComponent<MeshRenderer>();
    }

    /// <summary>每次激活从落箭开始计时，保留原飞行器的伤害和回收时机。</summary>
    private void OnEnable()
    {
        if (properties == null)
            properties = new MaterialPropertyBlock();

        properties.SetVector(BurstStart, new Vector4(Time.time, 1f, 0f, 0f));
        target.SetPropertyBlock(properties);
        target.enabled = true;
        // 原版最后一批冰刺在第 127 帧消失，飞行器本身仍需存活五秒。
        Invoke(nameof(EndBurst), 128f / 60f);
    }

    /// <summary>终止时只关闭绘制，避免空网格继续提交。</summary>
    private void EndBurst()
    {
        target.enabled = false;
    }

    /// <summary>提前退场时取消上次计时，防止下次出池被中途隐藏。</summary>
    private void OnDisable()
    {
        CancelInvoke(nameof(EndBurst));
    }
}
