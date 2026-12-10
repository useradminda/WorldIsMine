using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

public class LineRenderFlyObject : FlyObjectLogicBase
{
    private const float ReleasePointHeightOffset = 1.5f;

    private sealed class TargetPoint
    {
        public UnitLogicBase Target;
        public int TargetUid;
        public Vector3 Position;
        public GameObject ArriveEffect;
        public bool PositionLocked;
    }

    private readonly List<TargetPoint> targetPointList = new List<TargetPoint>();
    private readonly List<GameObject> arriveEffectList = new List<GameObject>();
    private readonly List<int> resultUnitIndexList = new List<int>();
    private readonly List<int> resultUnitUidList = new List<int>();

    private LineRenderer lineRenderer;
    private float liveTime;
    private float damageClipTime;
    private const float TargetPointHeightOffset = 0.5f;
    private int maxTargetCount;
    private int searchRequestIndex = -1;
    private int nearestIndex = -1;
    private int randomIndex = -1;
    private bool damagePending;
    private bool destroyed;

    public override void SetFlyObjectInfo(
        FlyObjectCfg flyObjectCfg,
        Vector3 oriPos,
        Vector3 tarPos,
        UnitLogicBase atkUnitLogic,
        List<UnitLogicBase> targetLogicList,
        UnitLogicBase searchTargetLogic,
        SkillLogicBase skillLogic,
        int attackDamage,
        int flyUIndex)
    {
        base.SetFlyObjectInfo(
            flyObjectCfg,
            oriPos,
            tarPos,
            atkUnitLogic,
            targetLogicList,
            searchTargetLogic,
            skillLogic,
            attackDamage,
            flyUIndex);

        if (!TryParseFlyParam(flyObjectCfg.flyParam, out maxTargetCount))
        {
            Debug.LogError($"LineRender flyParam 无效，FlyObjectId={flyObjectCfg.id}，flyParam={flyObjectCfg.flyParam}");
            Die();
            return;
        }

        liveTime = flyObjectCfg.liveTime;
        damageClipTime = flyObjectCfg.damClipTime;
        damagePending = false;
        destroyed = false;
        searchRequestIndex = -1;
        targetPointList.Clear();
        arriveEffectList.Clear();
        resultUnitIndexList.Clear();
        resultUnitUidList.Clear();

        mFlyObjectGob = UnitViewFactory.CreateGob(flyObjectCfg.prefab, mOriPos, Vector3.forward);
        lineRenderer = mFlyObjectGob.GetOrAddComponentInChild<LineRenderer>();
        lineRenderer.useWorldSpace = true;
        RebuildTargetPoints();
    }

    public override void FlyObjectUpdate(float dt)
    {
        if (destroyed)
        {
            return;
        }

        UpdateTargetPoints();

        damageClipTime -= dt;
        if (damageClipTime <= 0f && !damagePending)
        {
            searchRequestIndex = RequestTargetSearch();
            damagePending = true;
        }

        liveTime -= dt;
        if (liveTime <= 0f)
        {
            Die();
        }
    }

    public override void FlyObjectLateUpdate(float dt)
    {
        if (destroyed || !damagePending)
        {
            return;
        }

        MapCellManager.Instance.GetResult(
            searchRequestIndex,
            resultUnitIndexList,
            ref nearestIndex,
            ref randomIndex);
        UnitTargetSnapshot.Capture(resultUnitIndexList, resultUnitUidList);

        RebuildTargetPoints();
        DamageTargets();

        damageClipTime = mFlyObjectCfg.damClipTime;
        damagePending = false;
        searchRequestIndex = -1;
    }

    private int RequestTargetSearch()
    {
        return MapCellManager.Instance.RequestSearch(
            GetSearchCenter(),
            mSkillLogic.SkillCfg.skillArea,
            mAtkUnitLogic.OtherCampTypeInt);
    }

    private Vector3 GetSearchCenter()
    {
        if (mSearchTargetUnitLogic != null && !mSearchTargetUnitLogic.IsDead)
        {
            mTarPos = mSearchTargetUnitLogic.CurPos;
        }

        return mTarPos;
    }

    private void UpdateTargetPoints()
    {
        for (int i = 0; i < targetPointList.Count; i++)
        {
            TargetPoint targetPoint = targetPointList[i];
            if (!targetPoint.PositionLocked
                && targetPoint.Target != null
                && !targetPoint.Target.IsDead
                && targetPoint.Target.UId == targetPoint.TargetUid)
            {
                targetPoint.Position = GetTargetPointPosition(targetPoint.Target);
            }
            else if (targetPoint.Target != null)
            {
                targetPoint.PositionLocked = true;
            }

            if (targetPoint.ArriveEffect != null && !targetPoint.PositionLocked)
            {
                targetPoint.ArriveEffect.transform.position = targetPoint.Position;
            }
        }

        UpdateLineRendererPositions();
    }

    private void RebuildTargetPoints()
    {
        ReleaseArriveEffects();
        targetPointList.Clear();

        TargetPoint releasePoint = new TargetPoint
        {
            Position = GetReleasePointPosition(),
            ArriveEffect = CreateLinePointEffect(GetReleasePointPosition())
        };
        targetPointList.Add(releasePoint);

        int createdTargetCount = 0;
        for (int i = 0; i < resultUnitIndexList.Count && createdTargetCount < maxTargetCount; i++)
        {
            if (!UnitTargetSnapshot.TryGet(
                    resultUnitIndexList,
                    resultUnitUidList,
                    i,
                    out UnitLogicBase target)
                || target.CampTypeInt == mAtkUnitLogic.CampTypeInt)
            {
                continue;
            }

            Vector3 targetPosition = GetTargetPointPosition(target);
            TargetPoint targetPoint = new TargetPoint
            {
                Target = target,
                TargetUid = target.UId,
                Position = targetPosition,
                ArriveEffect = CreateLinePointEffect(targetPosition)
            };
            targetPointList.Add(targetPoint);
            createdTargetCount++;
        }

        UpdateLineRendererPositions();
    }

    private void UpdateLineRendererPositions()
    {
        if (lineRenderer == null)
        {
            return;
        }

        lineRenderer.positionCount = targetPointList.Count;
        if (targetPointList.Count == 0)
        {
            return;
        }

        Vector3[] positions = new Vector3[targetPointList.Count];
        for (int i = 0; i < targetPointList.Count; i++)
        {
            positions[i] = targetPointList[i].Position;
        }

        lineRenderer.SetPositions(positions);
    }

    private void DamageTargets()
    {
        for (int i = 1; i < targetPointList.Count; i++)
        {
            TargetPoint targetPoint = targetPointList[i];
            if (targetPoint.Target == null
                || targetPoint.Target.IsDead
                || targetPoint.Target.UId != targetPoint.TargetUid)
            {
                continue;
            }

            BattleLogicDamageTools.DoDamage(
                mAtkUnitLogic,
                targetPoint.Target,
                GetFinalDamage(targetPoint.Target),
                targetPoint.TargetUid,
                mSkillLogic.SkillCfg.dieType,
                targetPoint.Position);
            mSkillLogic.ApplyBuffs(targetPoint.Target);
        }

        DamageEnemyWallInArea(GetSearchCenter(), mSkillLogic.SkillCfg.skillArea);
    }

    private GameObject CreateLinePointEffect(Vector3 position)
    {
        if (string.IsNullOrWhiteSpace(mFlyObjectCfg.arrivePrefab))
        {
            return null;
        }

        GameObject effect = UnitViewFactory.CreateGob(mFlyObjectCfg.arrivePrefab, position, Vector3.forward);
        if (effect != null)
        {
            arriveEffectList.Add(effect);
        }

        return effect;
    }

    private void ReleaseArriveEffects()
    {
        for (int i = 0; i < arriveEffectList.Count; i++)
        {
            GameObject effect = arriveEffectList[i];
            if (effect != null)
            {
                UnitViewFactory.RemoveGob(mFlyObjectCfg.arrivePrefab, effect);
            }
        }

        arriveEffectList.Clear();
    }

    private Vector3 GetReleasePointPosition()
    {
        return mOriPos + Vector3.up * ReleasePointHeightOffset;
    }

    private Vector3 GetTargetPointPosition(UnitLogicBase target)
    {
        return target.CurPos + Vector3.up * TargetPointHeightOffset;
    }

    public override void ClearForBattle()
    {
        Die();
    }

    private void Die()
    {
        if (destroyed)
        {
            return;
        }

        destroyed = true;
        ReleaseArriveEffects();
        targetPointList.Clear();

        if (lineRenderer != null)
        {
            lineRenderer.positionCount = 0;
        }

        UnitFactory.RemoveFlyObjectLogic(this);
        if (mFlyObjectGob != null)
        {
            UnitViewFactory.RemoveGob(mFlyObjectCfg.prefab, mFlyObjectGob);
            mFlyObjectGob = null;
        }
    }

    private static bool TryParseFlyParam(string value, out int count)
    {
        count = 0;
        return int.TryParse(
                   (value ?? string.Empty).Trim(),
                   NumberStyles.Integer,
                   CultureInfo.InvariantCulture,
                   out count)
            && count > 0;
    }
}
