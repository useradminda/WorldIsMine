using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

/// <summary>让单独放入场景的飞石在移动时留下世界空间火尾。战斗弹道接管后停止采样。</summary>
[ExecuteAlways, DisallowMultipleComponent, RequireComponent(typeof(MeshRenderer))]
[DefaultExecutionOrder(1000)]
public sealed class StandaloneFlightTrail : MonoBehaviour
{
    // 对应飞行着色器中一秒内的十二段轨迹。
    private const int Segments = 12;
    private const float Step = 1f / Segments;
    private static readonly int Launch = Shader.PropertyToID("_BoulderLaunch");
    private static readonly int Path = Shader.PropertyToID("_StandalonePath");
    private static MaterialPropertyBlock block;
    private MeshRenderer target;
    private MaterialPropertyBlock saved;
    private Vector4[] points;
    private Vector3 previous;
    private double previousTime, sampleTime, lastMove;
    private bool tracking;

    /// <summary>每次启用从当前位置开始，不把上一发的位置带到新一发。</summary>
    private void OnEnable()
    {
        target = GetComponent<MeshRenderer>();
        previous = transform.position;
        previousTime = Time.timeAsDouble;
#if UNITY_EDITOR
        if (!Application.IsPlaying(gameObject))
        {
            previousTime = EditorApplication.timeSinceStartup;
            EditorApplication.update += Preview;
        }
#endif
    }

    /// <summary>撤销独立预览写入的数据，保留战斗管理器后续提交的弹道。</summary>
    private void OnDisable()
    {
#if UNITY_EDITOR
        EditorApplication.update -= Preview;
#endif
        if (!tracking || !target)
            return;

        tracking = false;
        target.GetPropertyBlock(block);
        if (block.GetVector(Launch).z < 0f)
            target.SetPropertyBlock(saved);
    }

#if UNITY_EDITOR
    /// <summary>编辑模式在拖动后继续采样至余焰消散，不改变场景中的物体坐标。</summary>
    private void Preview()
    {
        double now = EditorApplication.timeSinceStartup;
        if (now - previousTime >= 1.0 / 30.0)
            Sample(now);
    }
#endif

    /// <summary>运行时在飞行器更新完成后读取最终位置。</summary>
    private void LateUpdate()
    {
        if (Application.IsPlaying(gameObject))
            Sample(Time.timeAsDouble);
    }

    /// <summary>仅独立移动时构造轨迹，按固定时间间隔插值，以免拖尾长度受帧率影响。</summary>
    private void Sample(double now)
    {
        if (block == null)
            block = new MaterialPropertyBlock();
        bool hasBlock = target.HasPropertyBlock();
        if (hasBlock)
        {
            target.GetPropertyBlock(block);
            if (block.GetVector(Launch).z > 0f)
            {
                // 战斗发射或延迟激活已经绑定弹道，不再进入逐帧回调。
                tracking = false;
                enabled = false;
                return;
            }
        }

        Vector3 position = transform.position;
        float dt = (float)(now - previousTime);
        bool moved = (position - previous).sqrMagnitude > 0.000001f;
        if (moved)
            lastMove = now;
        if (tracking && (now - lastMove > 1.1 || dt >= 1f))
        {
            tracking = false;
            target.SetPropertyBlock(saved);
        }
        if (!tracking && moved && dt < 1f && dt > 0f)
        {
            // 预览结束后恢复调用方已经设置的其他材质属性。
            if (hasBlock)
            {
                if (saved == null)
                    saved = new MaterialPropertyBlock();
                target.GetPropertyBlock(saved);
            }
            else
                saved = null;
            if (points == null)
                points = new Vector4[Segments + 1];
            for (int i = 0; i < points.Length; i++)
                points[i] = previous;
            sampleTime = previousTime;
            tracking = true;
        }

        if (tracking && dt > 0f)
        {
            int count = Mathf.Min(Segments + 1, Mathf.FloorToInt((float)(now - sampleTime) / Step));
            if (count > 0)
            {
                sampleTime = count > Segments ? now : sampleTime + count * Step;
                for (int i = Segments; i >= count; i--)
                    points[i] = points[i - count];
                for (int i = 0; i < count; i++)
                    points[i] = Vector3.Lerp(previous, position, (float)(sampleTime - i * Step - previousTime) / dt);
            }

            if (!hasBlock)
                block.Clear();
            block.SetVectorArray(Path, points);
            block.SetVector(Launch, new Vector4(0f, 0f, -1f, (float)(now - sampleTime) / Step));
            target.SetPropertyBlock(block);
        }
        previous = position;
        previousTime = now;
    }
}

#if UNITY_EDITOR
/// <summary>仅当场景选中了独立回放特效时刷新预览，不修改用户的场景视图设置。</summary>
internal static class BattleReplayScenePreview
{
    private static double nextFrame;

    /// <summary>编辑器加载后按当前选择注册刷新回调。</summary>
    [InitializeOnLoadMethod]
    private static void Register()
    {
        Selection.selectionChanged += UpdateSelection;
        UpdateSelection();
    }

    /// <summary>离开回放特效时立即停止主动刷新。</summary>
    private static void UpdateSelection()
    {
        EditorApplication.update -= Refresh;
        GameObject selected = Selection.activeGameObject;
        if (!selected || !selected.scene.IsValid() || !selected.TryGetComponent(out MeshRenderer renderer))
            return;
        Material material = renderer.sharedMaterial;
        if (material && (material.HasProperty("_HitLaunch") || material.HasProperty("_ArcOrigin") || material.HasProperty("_ImpactReplay")))
            EditorApplication.update += Refresh;
    }

    /// <summary>场景编辑期间按每秒三十帧刷新，让静止的火焰和飞星也能播放。</summary>
    private static void Refresh()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || !Selection.activeGameObject ||
            !Selection.activeGameObject.activeInHierarchy || EditorApplication.timeSinceStartup < nextFrame)
            return;
        nextFrame = EditorApplication.timeSinceStartup + 1.0 / 30.0;
        EditorApplication.QueuePlayerLoopUpdate();
        SceneView.RepaintAll();
    }
}
#endif
