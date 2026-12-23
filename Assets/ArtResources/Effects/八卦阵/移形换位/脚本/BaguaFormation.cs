using UnityEngine;

/// <summary>诸葛亮释放移形换位时，将地面八卦阵的范围和播放时间与传送区域同步。</summary>
[DisallowMultipleComponent]
public sealed class BaguaFormation : MonoBehaviour
{
    [SerializeField] private MeshRenderer formationRenderer;
    private static readonly int FormationId = Shader.PropertyToID("_Formation");
    private static MaterialPropertyBlock properties;
    private const float MeshRadius = 15f;

    /// <summary>每次从对象池取出时，按技能搜索半径和飞行器寿命重新展开阵法。</summary>
    public void Play(float radius, float lifetime)
    {
        transform.localScale = Vector3.one * (radius / MeshRadius);
        if (properties == null)
            properties = new MaterialPropertyBlock();

        properties.SetVector(FormationId, new Vector4(Time.time, lifetime, 0f, 0f));
        formationRenderer.SetPropertyBlock(properties);
    }
}