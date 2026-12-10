using System;
using System.Collections.Generic;
using UnityEngine;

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

    public void SetLaunchDelay(float delay)
    {
        launchDelay = Mathf.Max(0f, delay);
        launched = launchDelay <= 0f;
        if (mFlyObjectGob != null)
        {
            mFlyObjectGob.SetActive(launched);
        }
    }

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

    private Vector3 GetParabolaPosition(float progress)
    {
        Vector3 position = Vector3.Lerp(mOriPos, mTarPos, progress);
        position.y += Mathf.Sin(progress * Mathf.PI) * ArcHeight;
        return position;
    }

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

        }
    }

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
