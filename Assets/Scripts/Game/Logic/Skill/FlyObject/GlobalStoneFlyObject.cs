using System.Collections.Generic;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 全局投石的单发飞行器。
/// 适用于战场中线投石或陨石事件；不进入 ProjectileJobManager，自己计算抛物线并在落点结算范围伤害。
/// </summary>
public class GlobalStoneFlyObject : FlyObjectLogicBase
{
    private const float ArcHeight = 20f;

    private readonly List<int> resultUnitIndexList = new List<int>();
    private readonly List<int> resultUnitUidList = new List<int>();

    private int searchReqIndex = -1;
    private int nearestIndex = -1;
    private int randomIndex = -1;
    private float flyTime;
    private float flyDuration;
    private float maxFlyTime;
    private float launchDelay;
    private bool launched;
    private bool arrived;
    private bool damagePending;

    /// <summary>
    /// 初始化全局火球，并创建火球表现对象。
    /// </summary>
    public override void SetFlyObjectInfo(FlyObjectCfg flyObjectCfg, Vector3 oriPos, Vector3 tarPos, UnitLogicBase atkUnitLogic, List<UnitLogicBase> targetLogicList, UnitLogicBase searchTargetUnit, SkillLogicBase skillLogic, int attackDamage, int flyUIndex)
    {
        base.SetFlyObjectInfo(flyObjectCfg, oriPos, tarPos, atkUnitLogic, targetLogicList, searchTargetUnit, skillLogic, attackDamage, flyUIndex);

        Vector3 horizontalOffset = tarPos - oriPos;
        horizontalOffset.y = 0f;
        float distance = horizontalOffset.magnitude;
        float speed = Mathf.Max(0.01f, mFlyObjectCfg.speed);

        flyTime = 0f;
        flyDuration = Mathf.Max(0.2f, distance / speed);
        maxFlyTime = mFlyObjectCfg.liveTime > 0f
            ? mFlyObjectCfg.liveTime
            : flyDuration + 1f;
        launchDelay = 0f;
        launched = true;
        arrived = false;

        mFlyObjectGob = UnitViewFactory.CreateGob(mFlyObjectCfg.prefab, oriPos, tarPos - oriPos);
        UpdateFlyTransform(oriPos, tarPos - oriPos);
    }

    public void SetLaunchDelay(float delay)
    {
        launchDelay = Mathf.Max(0f, delay);
        launched = launchDelay <= 0f;
        if (launched)
        {
            // 目标在创建飞行器时已经确定，延迟发射期间不再重新搜索或改写落点。
        }
        if (mFlyObjectGob != null)
        {
            mFlyObjectGob.SetActive(launched);
        }
    }

    public void SetFlyDuration(float duration)
    {
        flyDuration = Mathf.Max(0.2f, duration);
        if (mFlyObjectCfg.liveTime <= 0f)
        {
            maxFlyTime = flyDuration + 1f;
        }
    }

    /// <summary>
    /// 每帧提交搜索、更新抛物线位置，并在到达落点时结算伤害。
    /// </summary>
    public override void FlyObjectUpdate(float dt)
    {
        if (mFlyObjectGob == null || arrived)
        {
            return;
        }

        if (!launched)
        {
            launchDelay -= dt;
            if (launchDelay > 0f)
            {
                return;
            }

            launched = true;
            mFlyObjectGob.SetActive(true);
        }

        flyTime += dt;
        float progress = Mathf.Clamp01(flyTime / flyDuration);
        Vector3 currentPosition = GetParabolaPosition(progress);
        Vector3 nextPosition = GetParabolaPosition(Mathf.Clamp01((flyTime + 0.02f) / flyDuration));
        UpdateFlyTransform(currentPosition, nextPosition - currentPosition);

        if (progress >= 1f || flyTime >= maxFlyTime)
        {
            ArriveTarPos();
        }
    }

    /// <summary>
    /// 在每一发火球真正发射前重新选择仍存活的敌人，并更新本发火球的落点。
    /// </summary>
    private void RefreshTargetForLaunch()
    {
        if (mAtkUnitLogic == null || UnitManager.Instance == null)
        {
            return;
        }

        ECampType enemyCamp = mAtkUnitLogic.CampType == ECampType.Red ? ECampType.Blue : ECampType.Red;
        List<UnitLogicBase> enemyList = UnitManager.Instance.GetCampUnitList(enemyCamp);
        UnitLogicBase selectedTarget = null;
        float nearestDistance = float.MaxValue;
        if (enemyList != null && enemyList.Count > 0)
        {
            for (int i = 0; i < enemyList.Count; i++)
            {
                UnitLogicBase candidate = enemyList[i];
                if (candidate != null && !candidate.IsDead && candidate.UnitType == EUnitType.Solider)
                {
                    float candidateDistance = (candidate.CurPos - mTarPos).sqrMagnitude;
                    if (candidateDistance < nearestDistance)
                    {
                        nearestDistance = candidateDistance;
                        selectedTarget = candidate;
                    }
                }
            }
        }

        if (selectedTarget == null)
        {
            if (mSearchTargetUnitLogic == null || mSearchTargetUnitLogic.IsDead)
            {
                return;
            }

            selectedTarget = mSearchTargetUnitLogic;
        }

        mSearchTargetUnitLogic = selectedTarget;
        mTarPos = selectedTarget.CurPos;
        Vector3 horizontalOffset = mTarPos - mOriPos;
        horizontalOffset.y = 0f;
        float distance = horizontalOffset.magnitude;
        float speed = Mathf.Max(0.01f, mFlyObjectCfg.speed);
        flyTime = 0f;
        flyDuration = Mathf.Max(0.2f, distance / speed);
        if (mFlyObjectCfg.liveTime <= 0f)
        {
            maxFlyTime = flyDuration + 1f;
        }
        UpdateFlyTransform(mOriPos, mTarPos - mOriPos);
    }

    /// <summary>
    /// 在火球落点创建命中特效，并对搜索结果中的敌方单位造成范围伤害。
    /// </summary>
    public override void ArriveTarPos()
    {
        if (arrived)
        {
            return;
        }

        arrived = true;
        RequestDamageSearch();
        damagePending = true;
    }

    public override void FlyObjectLateUpdate(float dt)
    {
        if (!damagePending)
        {
            return;
        }
        MapCellManager.Instance.GetResult(searchReqIndex, resultUnitIndexList, ref nearestIndex, ref randomIndex);
        UnitTargetSnapshot.Capture(resultUnitIndexList, resultUnitUidList);
        CreateArriveEffect(mTarPos);
        DamageTargets();
        Die();
        damagePending = false;
    }

    /// <summary>
    /// 每帧搜索落点范围内的敌方单位。
    /// </summary>
    private void RequestDamageSearch()
    {
        if (mSkillLogic == null || mAtkUnitLogic == null)
        {
            return;
        }

        searchReqIndex = MapCellManager.Instance.RequestSearch(mTarPos, mSkillLogic.SkillCfg.skillArea, mAtkUnitLogic.OtherCampTypeInt);
    }

    /// <summary>
    /// 对落点范围内的敌方单位结算一次伤害。
    /// </summary>
    private void DamageTargets()
    {
        if (mSkillLogic == null)
        {
            return;
        }

        for (int i = 0; i < resultUnitIndexList.Count; i++)
        {
            int unitIndex = resultUnitIndexList[i];
            if (unitIndex < 0 || unitIndex >= UnitManager.Instance.UnitList.Count)
            {
                continue;
            }

            if (!UnitTargetSnapshot.TryGet(resultUnitIndexList, resultUnitUidList, i, out UnitLogicBase target) || target.CampTypeInt == mAtkUnitLogic.CampTypeInt)
            {
                continue;
            }

            BattleLogicDamageTools.DoDamage(mAtkUnitLogic, target, GetFinalDamage(target), target.UId, mSkillLogic.SkillCfg.dieType, mTarPos);
            mSkillLogic.ApplyBuffs(target);
        }

        DamageEnemyWallInArea(mTarPos, mSkillLogic.SkillCfg.skillArea);
    }

    /// <summary>
    /// 计算指定进度下的抛物线位置。
    /// </summary>
    private Vector3 GetParabolaPosition(float progress)
    {
        Vector3 position = Vector3.Lerp(mOriPos, mTarPos, progress);
        position.y += Mathf.Sin(progress * Mathf.PI) * ArcHeight;
        return position;
    }

    /// <summary>
    /// 更新火球位置和朝向。
    /// </summary>
    private void UpdateFlyTransform(Vector3 position, Vector3 direction)
    {
        mFlyObjectGob.transform.position = position;
        if (direction.sqrMagnitude > 0.0001f)
        {
            mFlyObjectGob.transform.rotation = Quaternion.LookRotation(direction);
        }
    }

    /// <summary>
    /// 回收火球表现并从飞行物管理器移除逻辑对象。
    /// </summary>
    public override void ClearForBattle()
    {
        Die();
    }

    private void Die()
    {
        if (mFlyObjectGob != null)
        {
            UnitViewFactory.RemoveGob(mFlyObjectCfg.prefab, mFlyObjectGob);
            mFlyObjectGob = null;
        }

        UnitFactory.RemoveFlyObjectLogic(this);
    }
}
