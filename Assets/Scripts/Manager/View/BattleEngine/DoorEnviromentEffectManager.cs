using System.Collections.Generic;
using UnityEngine;

/// <summary>挂在战斗引擎上，管理双方城门的火焰、表面破损、碎屑和重开回收。</summary>
[DisallowMultipleComponent]
public sealed class DoorEnviromentEffectManager : MonoBehaviour
{
    private const string FirePath = "Effects/V1_Fx_城门火焰";
    private static readonly int[] ThresholdDivisors = { 2, 3, 5 };

    [Header("城门受损火焰")]
    [Tooltip("参考点周围的水平偏移半径，火焰始终保持挂点的高度。")]
    [SerializeField, Min(0f)] private float offsetRadius = 0.4f;

    private readonly DoorState red = new DoorState();
    private readonly DoorState blue = new DoorState();

    /// <summary>保存单座城门本局使用的血量、挂点、偏移及已点燃的火焰。</summary>
    private sealed class DoorState
    {
        public UnitProp Health;
        public int PreviousHp;
        public readonly DoorDamageEffect Damage = new DoorDamageEffect();
        public readonly List<Transform> Points = new List<Transform>(4);
        public readonly Dictionary<Transform, Vector2> Offsets = new Dictionary<Transform, Vector2>(4);
        public readonly List<GameObject> Fires = new List<GameObject>(6);
        public int NextStage;
        public int StartIndex;

        /// <summary>清除根节点及子节点上的残留粒子，再归还对象并解除本局引用。</summary>
        public void Clear()
        {
            Damage.Clear();
            PreviousHp = 0;
            foreach (GameObject fire in Fires)
            {
                if (fire == null)
                    continue;
                if (fire.TryGetComponent(out ParticleSystem particles))
                    particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                UnitViewFactory.RemoveGob(FirePath, fire);
            }

            Fires.Clear();
            Points.Clear();
            Offsets.Clear();
            Health = null;
            NextStage = 0;
        }
    }

    /// <summary>创建或复用城门时，只读取该阵营挂点组的直接子节点。</summary>
    public void BindDoor(ECampType camp, Transform door, UnitProp health)
    {
        bool isRed = camp == ECampType.Red;
        DoorState state = isRed ? red : blue;
        state.Clear();
        string groupName = isRed ? "RedFirePointParent" : "BlueFirePointParent";
        Transform group = door.Find(groupName);
        if (group == null || group.childCount == 0)
        {
            Debug.LogWarning($"城门 {door.name} 缺少有效的 {groupName} 挂点，已跳过该阵营火焰。", door);
            return;
        }

        for (int i = 0; i < group.childCount; i++)
            state.Points.Add(group.GetChild(i));

        // 战场相机从世界坐标正 X 侧看向城门，按远近排序后成对取点。
        state.Points.Sort((a, b) => a.position.x.CompareTo(b.position.x));
        state.Health = health;
        state.PreviousHp = health.Hp;
        state.Damage.Bind(door.gameObject.GetOrAddComponentInChild<RenderComponent>());
    }

    /// <summary>帧末读取双方城门结算后的实际血量，覆盖一击跨档及触发胜负的最后一击。</summary>
    private void LateUpdate()
    {
        RefreshHealth(red);
        RefreshHealth(blue);
    }

    /// <summary>严格低于最大血量的二分之一、三分之一、五分之一时各触发一次。</summary>
    private void RefreshHealth(DoorState state)
    {
        UnitProp health = state.Health;
        if (health == null || health.MaxHp <= 0)
            return;

        while (state.NextStage < ThresholdDivisors.Length &&
               (long)health.Hp * ThresholdDivisors[state.NextStage] < health.MaxHp)
        {
            int count = state.Points.Count;
            if (state.NextStage == 0)
                state.StartIndex = Random.Range(0, count);

            // 四个参考点按前后配对，前两档覆盖全部，第三档在最先着火的两处扩散。
            int first = (state.StartIndex + state.NextStage) % count;
            Ignite(state, state.Points[first]);
            Ignite(state, state.Points[(first + count / 2) % count]);
            state.NextStage++;
        }

        bool hit = health.Hp < state.PreviousHp && (long)health.Hp * 2 < health.MaxHp;
        state.Damage.Tick(state.NextStage, hit, health.Hp <= 0, Time.time);
        state.PreviousHp = health.Hp;
    }

    /// <summary>在参考点附近水平错开火焰，重复使用同一挂点时向首次偏移的反方向扩散。</summary>
    private void Ignite(DoorState state, Transform point)
    {
        Vector2 offset;
        if (state.Offsets.TryGetValue(point, out Vector2 previous))
            offset = -previous.normalized * Random.Range(0.85f, 1f) * offsetRadius;
        else
            offset = Random.insideUnitCircle.normalized * Random.Range(0.7f, 1f) * offsetRadius;

        state.Offsets[point] = offset;
        Vector3 position = point.position + new Vector3(offset.x, 0f, offset.y);
        state.Damage.AddFire(position);
        state.Fires.Add(UnitViewFactory.CreateGob(FirePath, position, Vector3.forward));
    }

    /// <summary>战斗重开前同时回收双方火焰，重置血量档位与挂点记录。</summary>
    public void ClearBattle()
    {
        red.Clear();
        blue.Clear();
    }

    /// <summary>战斗引擎停用或场景卸载时兜底清理，重复调用不会重复入池。</summary>
    private void OnDisable()
    {
        ClearBattle();
    }
}
