using UnityEngine;

/// <summary>鹰袭长空的原版冰凤凰，共用一套起飞时间来重放原骨骼姿势与冰雾。</summary>
[DisallowMultipleComponent]
public sealed class IcePhoenixFlight : MonoBehaviour
{
    [SerializeField] private MeshRenderer phoenixRenderer;
    [SerializeField] private MeshRenderer mistRenderer;
    private static readonly int FlightId = Shader.PropertyToID("_Flight");
    private static MaterialPropertyBlock properties;

    /// <summary>对象池每次激活时重新计时，根节点的移动由直线飞行器控制。</summary>
    private void OnEnable()
    {
        if (properties == null)
            properties = new MaterialPropertyBlock();

        properties.SetVector(FlightId, new Vector4(Time.time, 1f, 0f, 0f));
        phoenixRenderer.SetPropertyBlock(properties);
        mistRenderer.SetPropertyBlock(properties);
    }
}