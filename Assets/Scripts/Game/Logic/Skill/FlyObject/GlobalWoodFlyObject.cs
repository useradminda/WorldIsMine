using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 全局滚木奇袭的单发飞行器。
/// 负责沿固定抛物线飞向敌方城门前落点，落地结算技能伤害并召唤一名己方士兵。
/// </summary>
public class GlobalWoodFlyObject : FlyObjectLogicBase
{
    private const float ArcHeight = 18f;

    private readonly List<int> resultUnitIndexList = new List<int>();
    private readonly List<int> resultUnitUidList = new List<int>();
    private readonly List<int> summonSoldierIds = new List<int>();

    private int searchReqIndex = -1;
    private int nearestIndex = -1;
    private int randomIndex = -1;
    private float flyTime;
    private float flyDuration;
    private float launchDelay;
    private bool launched;
    private bool arrived;
    private bool damagePending;
    private Transform child;

    /// <summary>
    /// 初始化滚木飞行器、飞行时间和表现对象。
    /// </summary>
    public override void SetFlyObjectInfo(FlyObjectCfg flyObjectCfg, Vector3 oriPos, Vector3 tarPos,
        UnitLogicBase atkUnitLogic, List<UnitLogicBase> targetLogicList, UnitLogicBase searchTargetUnit,
        SkillLogicBase skillLogic, int attackDamage, int flyUIndex)
    {
        base.SetFlyObjectInfo(flyObjectCfg, oriPos, tarPos, atkUnitLogic, targetLogicList,
            searchTargetUnit, skillLogic, attackDamage, flyUIndex);

        Vector3 horizontalOffset = tarPos - oriPos;
        horizontalOffset.y = 0f;
        float distance = horizontalOffset.magnitude;
        float speed = Mathf.Max(0.01f, mFlyObjectCfg.speed);
        flyTime = 0f;
        flyDuration = Mathf.Max(0.2f, distance / speed);
        launchDelay = 0f;
        launched = true;
        arrived = false;
        damagePending = false;
        ParseSummonSoldierIds(mSkillLogic?.SkillCfg?.skillParam);

        mFlyObjectGob = UnitViewFactory.CreateGob(mFlyObjectCfg.prefab, oriPos, tarPos - oriPos);
        child = mFlyObjectGob == null ? null : mFlyObjectGob.transform.GetChild(0);
        UpdateFlyTransform(oriPos, tarPos - oriPos);
    }

    /// <summary>
    /// 设置滚木发射前的延迟时间，用于同一批次的随机错峰发射。
    /// </summary>
    public void SetLaunchDelay(float delay)
    {
        launchDelay = Mathf.Max(0f, delay);
        launched = launchDelay <= 0f;
        if (mFlyObjectGob != null)
        {
            mFlyObjectGob.SetActive(launched);
        }
    }

    /// <summary>
    /// 每帧推进滚木抛物线，并在落地后进入伤害结算阶段。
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
        if (progress >= 1f)
        {
            ArriveTarPos();
        }
    }

    /// <summary>
    /// 标记滚木落地，并请求落点范围内的敌方单位搜索。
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

    /// <summary>
    /// 在逻辑后处理阶段结算伤害、创建落地特效并召唤士兵。
    /// </summary>
    public override void FlyObjectLateUpdate(float dt)
    {
        if (!damagePending)
        {
            return;
        }

        if (searchReqIndex >= 0 && MapCellManager.Instance != null)
        {
            MapCellManager.Instance.GetResult(searchReqIndex, resultUnitIndexList, ref nearestIndex, ref randomIndex);
            UnitTargetSnapshot.Capture(resultUnitIndexList, resultUnitUidList);
        }

        CreateArriveEffect(mTarPos);
        DamageTargets();
        SpawnSummonSoldier();
        Die();
        damagePending = false;
    }

    /// <summary>
    /// 请求搜索滚木落点范围内的敌方单位。
    /// </summary>
    private void RequestDamageSearch()
    {
        if (mSkillLogic == null || mAtkUnitLogic == null || MapCellManager.Instance == null)
        {
            return;
        }

        searchReqIndex = MapCellManager.Instance.RequestSearch(
            mTarPos,
            mSkillLogic.SkillCfg.skillArea,
            mAtkUnitLogic.OtherCampTypeInt);
    }

    /// <summary>
    /// 对落点范围内的敌人和敌方城门结算技能伤害。
    /// </summary>
    private void DamageTargets()
    {
        if (mSkillLogic == null || mAtkUnitLogic == null || UnitManager.Instance == null)
        {
            return;
        }

        for (int i = 0; i < resultUnitIndexList.Count; i++)
        {
            if (!UnitTargetSnapshot.TryGet(resultUnitIndexList, resultUnitUidList, i, out UnitLogicBase target)
                || target == null || target.IsDead || target.CampTypeInt == mAtkUnitLogic.CampTypeInt)
            {
                continue;
            }

            BattleLogicDamageTools.DoDamage(
                mAtkUnitLogic,
                target,
                GetFinalDamage(target),
                target.UId,
                mSkillLogic.SkillCfg.dieType,
                mTarPos);
            mSkillLogic.ApplyBuffs(target);
        }

        DamageEnemyWallInArea(mTarPos, mSkillLogic.SkillCfg.skillArea);
    }

    /// <summary>
    /// 从技能参数中解析可召唤的士兵配置 ID，并随机选择一个有效配置创建。
    /// 滚木召出的士兵按援军创建，不占用阵营 3000 士兵名额，也不进入等待队列。
    /// </summary>
    private void SpawnSummonSoldier()
    {
        if (mAtkUnitLogic == null || BattleEngine.Instance == null || summonSoldierIds.Count == 0)
        {
            return;
        }

        int soldierId = summonSoldierIds[UnityEngine.Random.Range(0, summonSoldierIds.Count)];
        if (SoliderCfgConfig.Ins.SearchById(soldierId) == null)
        {
            return;
        }

        Vector3 forward = BattleEngine.Instance.BornConfigIns.GetForward(mAtkUnitLogic.CampType).normalized;
        BattleEngine.Instance.CreateReinforcementUnits(
            soldierId,
            mAtkUnitLogic.CampType,
            new List<Vector3> { mTarPos },
            forward);
    }

    /// <summary>
    /// 解析逗号、竖线、分号或空格分隔的士兵配置 ID 列表。
    /// </summary>
    private void ParseSummonSoldierIds(string skillParam)
    {
        summonSoldierIds.Clear();
        if (string.IsNullOrWhiteSpace(skillParam))
        {
            return;
        }

        string[] values = skillParam.Split(new[] { ',', '|', ';', '/', ' ', '_' }, StringSplitOptions.RemoveEmptyEntries);
        for (int i = 0; i < values.Length; i++)
        {
            if (int.TryParse(values[i], out int soldierId) && soldierId > 0
                && SoliderCfgConfig.Ins.SearchById(soldierId) != null)
            {
                summonSoldierIds.Add(soldierId);
            }
        }
    }

    /// <summary>
    /// 计算滚木在指定进度下的完整抛物线位置。
    /// </summary>
    private Vector3 GetParabolaPosition(float progress)
    {
        Vector3 position = Vector3.Lerp(mOriPos, mTarPos, progress);
        position.y += Mathf.Sin(progress * Mathf.PI) * ArcHeight;
        return position;
    }

    /// <summary>
    /// 更新滚木表现对象的位置和飞行朝向。
    /// </summary>
    private void UpdateFlyTransform(Vector3 position, Vector3 direction)
    {
        mFlyObjectGob.transform.position = position;
        if (direction.sqrMagnitude > 0.0001f)
        {
            mFlyObjectGob.transform.rotation = Quaternion.LookRotation(direction);
        }
        if (child != null)
        {
            child.Rotate(child.up, 2, Space.Self);
            //child.transform.localEulerAngles = new Vector3(child.transform.localEulerAngles.x + 0.5f, 0, 0);
        }
    }

    /// <summary>
    /// 回收滚木表现和逻辑对象。
    /// </summary>
    public override void ClearForBattle()
    {
        Die();
    }

    /// <summary>
    /// 清理滚木表现并从飞行器管理器中移除。
    /// </summary>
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
