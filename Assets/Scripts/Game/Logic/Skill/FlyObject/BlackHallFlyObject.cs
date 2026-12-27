using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

/// <summary>万象天引的固定牵引场，按配置生成环绕小天体，并将同一目标所受的引力合并。</summary>
public class BlackHallFlyObject : FlyObjectLogicBase
{
    private float liveTime;
    private float searchCooldown;
    private float pullMultiplier;
    private float mainRadius;
    private int satelliteCount;
    private float orbitRadius;
    private float satelliteRadius;
    private float satellitePull;
    private float angularSpeed;
    private Vector3 orbitOffset;
    private GameObject firstSatellite;
    private GameObject secondSatellite;
    private int searchRequest = -1;
    private bool searchPending;
    private bool destroyed;
    private readonly List<int> resultIndices = new List<int>();
    private readonly List<int> resultUids = new List<int>();
    private readonly Dictionary<UnitLogicBase, int> pulledTargets = new Dictionary<UnitLogicBase, int>();
    private int nearestIndex = -1;
    private int randomIndex = -1;

    /// <summary>在目标点创建或复用黑洞，让涡盘与当前技能的吸引范围和时长一致。</summary>
    public override void SetFlyObjectInfo(
        FlyObjectCfg flyObjectCfg, Vector3 oriPos, Vector3 tarPos,
        UnitLogicBase atkUnitLogic, List<UnitLogicBase> targetLogicList,
        UnitLogicBase searchTargetLogic, SkillLogicBase skillLogic,
        int attackDamage, int flyUIndex)
    {
        base.SetFlyObjectInfo(flyObjectCfg, oriPos, tarPos, atkUnitLogic,
            targetLogicList, searchTargetLogic, skillLogic, attackDamage, flyUIndex);
        liveTime = flyObjectCfg.liveTime;
        searchCooldown = 0f;
        searchPending = false;
        destroyed = false;
        resultIndices.Clear();
        resultUids.Clear();
        pulledTargets.Clear();

        mainRadius = skillLogic.SkillCfg.skillArea;
        if (!ReadGravityParameters(flyObjectCfg.flyParam))
        {
            Debug.LogError($"黑洞飞行器 {flyObjectCfg.id} 的牵引参数无效：{flyObjectCfg.flyParam}");
            Die();
            return;
        }

        mFlyObjectGob = CreateVortex(mTarPos, mainRadius, 0f);
        if (satelliteCount == 0) return;

        orbitOffset = Vector3.right * orbitRadius;
        firstSatellite = CreateVortex(mTarPos + orbitOffset, satelliteRadius, mainRadius);
        if (satelliteCount == 2)
            secondSatellite = CreateVortex(mTarPos - orbitOffset, satelliteRadius, mainRadius);
    }

    /// <summary>单值只设置主吸力，扩展参数依次为主吸力、数量、轨道半径、小天体半径、吸力和每秒角度。</summary>
    private bool ReadGravityParameters(string value)
    {
        satelliteCount = 0;
        orbitRadius = satelliteRadius = 0f;
        string[] parts = (value ?? string.Empty).Split(',');
        if (!ReadPositive(parts[0], out pullMultiplier)) return false;
        if (parts.Length == 1) return true;
        if (parts.Length != 6 || !int.TryParse(parts[1], out satelliteCount)
            || satelliteCount < 1 || satelliteCount > 2
            || !ReadPositive(parts[2], out orbitRadius)
            || !ReadPositive(parts[3], out satelliteRadius)
            || !ReadPositive(parts[4], out satellitePull)
            || !ReadPositive(parts[5], out float degreesPerSecond))
            return false;

        angularSpeed = degreesPerSecond * Mathf.Deg2Rad;
        return true;
    }

    /// <summary>按配置表的小数点格式读取有效正数。</summary>
    private static bool ReadPositive(string value, out float result)
    {
        return float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out result)
            && result > 0f && !float.IsInfinity(result);
    }

    /// <summary>大小天体共用原黑洞预制体，每次出池按各自的吸附范围重置表现。</summary>
    private GameObject CreateVortex(Vector3 position, float radius, float parentRadius)
    {
        GameObject effect = UnitViewFactory.CreateGob(mFlyObjectCfg.prefab, position, Vector3.forward);
        if (effect.TryGetComponent<GravityVortex>(out var vortex))
            vortex.Play(radius, liveTime, parentRadius);
        return effect;
    }

    /// <summary>两颗小天体使用同一轨道偏移的正负值，保证连线始终过大天体圆心。</summary>
    private void UpdateOrbit(float elapsed)
    {
        float angle = elapsed * angularSpeed;
        orbitOffset = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * orbitRadius;
        firstSatellite.transform.position = mTarPos + orbitOffset;
        if (satelliteCount == 2)
            secondSatellite.transform.position = mTarPos - orbitOffset;
    }

    /// <summary>按配置维护黑洞存活时间和目标搜索间隔。</summary>
    public override void FlyObjectUpdate(float dt)
    {
        if (destroyed) return;
        if (mAtkUnitLogic == null || mAtkUnitLogic.IsDead) { Die(); return; }

        liveTime -= dt;
        if (liveTime <= 0f) { Die(); return; }
        if (satelliteCount > 0)
            UpdateOrbit(mFlyObjectCfg.liveTime - liveTime);

        searchCooldown -= dt;
        if (!searchPending && searchCooldown <= 0f)
        {
            searchRequest = MapCellManager.Instance.RequestSearch(
                mTarPos, Mathf.Max(mainRadius, orbitRadius + satelliteRadius), mAtkUnitLogic.OtherCampTypeInt);
            searchPending = searchRequest >= 0;
            searchCooldown = Mathf.Max(0.02f, mFlyObjectCfg.damClipTime);
        }
    }

    /// <summary>取回搜索结果，向有效敌人施加牵引。</summary>
    public override void FlyObjectLateUpdate(float dt)
    {
        if (destroyed || !searchPending) return;
        resultIndices.Clear();
        nearestIndex = -1;
        randomIndex = -1;
        MapCellManager.Instance.GetResult(searchRequest, resultIndices, ref nearestIndex, ref randomIndex);
        UnitTargetSnapshot.Capture(resultIndices, resultUids);
        searchPending = false;

        bool pulledAnyTarget = false;
        for (int i = 0; i < resultIndices.Count; i++)
        {
            if (!UnitTargetSnapshot.TryGet(resultIndices, resultUids, i, out UnitLogicBase target)
                || target == null || target.IsDead
                || target.CampTypeInt == mAtkUnitLogic.CampTypeInt)
            {
                continue;
            }

            pulledAnyTarget |= TryPullTarget(target);
        }

        if (!pulledAnyTarget && mTargetLogicList != null)
        {
            for (int i = 0; i < mTargetLogicList.Count; i++)
            {
                UnitLogicBase target = mTargetLogicList[i];
                if (target == null || target.IsDead
                    || target.CampTypeInt == mAtkUnitLogic.CampTypeInt)
                {
                    continue;
                }

                TryPullTarget(target);
            }
        }
    }

    /// <summary>计算单个天体作用范围内的水平牵引，超出半径或位于中心时不产生方向力。</summary>
    private static Vector3 PullFrom(Vector3 delta, float radius, float multiplier)
    {
        float distanceSquared = delta.sqrMagnitude;
        if (distanceSquared <= 0.0001f || distanceSquared > radius * radius)
            return Vector3.zero;
        return delta * (multiplier / Mathf.Sqrt(distanceSquared));
    }

    /// <summary>先合成所有天体的方向和强度，再向单位提交一次牵引，避免后一次覆盖前一次。</summary>
    private Vector3 CalculatePull(Vector3 position)
    {
        Vector3 delta = mTarPos - position;
        delta.y = 0f;
        Vector3 pull = PullFrom(delta, mainRadius, pullMultiplier);
        if (satelliteCount > 0)
            pull += PullFrom(delta + orbitOffset, satelliteRadius, satellitePull);
        if (satelliteCount == 2)
            pull += PullFrom(delta - orbitOffset, satelliteRadius, satellitePull);
        return pull;
    }

    /// <summary>只对有效的可移动敌军施加合力，记录身份供结束时清理。</summary>
    private bool TryPullTarget(UnitLogicBase target)
    {
        if (target.UnitType == EUnitType.Wall || target.Agenter == null) return false;
        Vector3 pull = CalculatePull(target.CurPos);
        float strength = pull.magnitude;
        if (strength <= 0.0001f) return false;

        target.SetExternalPull(pull, strength, 0.12f);
        pulledTargets[target] = target.UId;
        return true;
    }

    /// <summary>战斗清理时提前结束黑洞。</summary>
    public override void ClearForBattle()
    {
        Die();
    }

    /// <summary>解除仍然有效的牵引，回收特效并移除飞行器逻辑。</summary>
    private void Die()
    {
        if (destroyed) return;
        destroyed = true;
        searchPending = false;
        foreach (KeyValuePair<UnitLogicBase, int> pair in pulledTargets)
        {
            if (pair.Key != null && pair.Key.UId == pair.Value)
            {
                pair.Key.ClearExternalPull();
            }
        }
        pulledTargets.Clear();
        if (firstSatellite != null)
            UnitViewFactory.RemoveGob(mFlyObjectCfg.prefab, firstSatellite);
        if (secondSatellite != null)
            UnitViewFactory.RemoveGob(mFlyObjectCfg.prefab, secondSatellite);
        firstSatellite = secondSatellite = null;
        base.ClearForBattle();
        UnitFactory.RemoveFlyObjectLogic(this);
    }
}
