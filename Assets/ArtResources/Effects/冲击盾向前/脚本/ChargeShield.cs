using UnityEngine;

/// <summary>马超和许褚冲锋时共用的弧形冲击波，位置与朝向由随身飞行器控制。</summary>
[DisallowMultipleComponent]
public sealed class ChargeShield : MonoBehaviour
{
    [SerializeField] private MeshRenderer shieldRenderer;
    private static readonly int ChargeId = Shader.PropertyToID("_Charge");
    private static MaterialPropertyBlock properties;

    /// <summary>在每次出池时设置起始时间和持续时长，波峰、气流与飞屑由着色器播放。</summary>
    public void Play(float lifetime)
    {
        if (properties == null)
            properties = new MaterialPropertyBlock();

        properties.SetVector(ChargeId, new Vector4(Time.time, lifetime, 0f, 0f));
        shieldRenderer.SetPropertyBlock(properties);
    }
}
