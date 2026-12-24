using UnityEngine;

/// <summary>为火球术与投石车提供世界空间轨迹，由飞石材质在原网格内绘制弯曲的火尾。</summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(MeshRenderer))]
[DefaultExecutionOrder(1000)]
public sealed class BoulderFlightTrail : MonoBehaviour
{
    private static readonly int LaunchId = Shader.PropertyToID("_BoulderLaunch");
    private static readonly int[] PointIds =
    {
        Shader.PropertyToID("_Trail0"), Shader.PropertyToID("_Trail1"),
        Shader.PropertyToID("_Trail2"), Shader.PropertyToID("_Trail3"),
        Shader.PropertyToID("_Trail4"), Shader.PropertyToID("_Trail5")
    };

    [SerializeField, Tooltip("火尾保留的飞行时间，单位为秒"), Range(0.1f, 0.6f)]
    private float duration = 0.25f;
    [SerializeField, Tooltip("超过此速度视为瞬移，清空拖尾，防止从目标点拉回发射点")]
    private float jumpSpeed = 500f;
    [SerializeField, Tooltip("最大拖尾长度，限制近距离高速抛射时的覆盖范围")]
    private float maxLength = 23f;

    private static MaterialPropertyBlock properties;
    private readonly Vector3[] points = new Vector3[PointIds.Length];
    private MeshRenderer meshRenderer;
    private Transform body;
    private Vector3 previous;
    private float previousTime, sampleTime, launchTime, interval, phase;
    private bool initialized;

    /// <summary>缓存组件并为转弯后的轨迹预留剔除范围。</summary>
    private void Awake()
    {
        body = transform;
        meshRenderer = GetComponent<MeshRenderer>();
        meshRenderer.localBounds = new Bounds(Vector3.zero, Vector3.one * (2f * (maxLength + 6f)));
        phase = (GetInstanceID() & 1023) * 0.006135923f;
        if (properties == null)
            properties = new MaterialPropertyBlock();
    }

    /// <summary>出池或延迟发射时清掉上一发的轨迹，等待战斗逻辑完成本次定位。</summary>
    private void OnEnable()
    {
        initialized = false;
        launchTime = Time.time;
        interval = duration / (points.Length - 1);
        meshRenderer.SetPropertyBlock(null);
    }

    /// <summary>在飞行器移动之后定时采样，跨过多个采样点时用前后两帧的位置插值补齐。</summary>
    private void LateUpdate()
    {
        float now = Time.time;
        Vector3 position = body.position;
        float dt = now - previousTime;
        float jump = 0.5f + jumpSpeed * dt;
        if (!initialized || dt >= duration || (position - previous).sqrMagnitude > jump * jump)
        {
            initialized = true;
            sampleTime = now;
            for (int i = 0; i < points.Length; i++)
                points[i] = position;
            Upload();
        }
        else if (now - sampleTime >= interval && dt > 0f)
        {
            int count = Mathf.Min(points.Length, Mathf.FloorToInt((now - sampleTime) / interval));
            sampleTime += count * interval;
            for (int i = points.Length - 1; i >= count; i--)
                points[i] = points[i - count];
            for (int i = 0; i < count; i++)
                points[i] = Vector3.Lerp(previous, position, (sampleTime - i * interval - previousTime) / dt);
            Upload();
        }
        previousTime = now;
        previous = position;
    }

    /// <summary>仅在采样改变时提交实例参数，石核的实时位置由渲染矩阵提供。</summary>
    private void Upload()
    {
        properties.SetVector(LaunchId, new Vector4(launchTime, phase, 1f / interval, sampleTime));
        for (int i = 0; i < points.Length; i++)
        {
            Vector3 p = points[i];
            properties.SetVector(PointIds[i], new Vector4(p.x, p.y, p.z, maxLength));
        }
        meshRenderer.SetPropertyBlock(properties);
    }
}
