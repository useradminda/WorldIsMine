using System.Collections.Generic;
using UnityEngine;

public class KnightChargeState : StateBase
{

    private const float ChargeSpeed = 15f;

    private const float ChargeAnimationSpeed = 1.8f;

    private const float ChargeDuration = 5f;

    private const string ChargeEffectPrefab = "Effects/V1_Fx_骑士冲锋";

    private readonly List<int> searchResultList = new List<int>();
    private readonly List<UnitLogicBase> chargeTargets = new List<UnitLogicBase>();
    private Vector3 chargeDirection;
    private int searchRequestIndex = -1;
    private int nearestIndex = -1;
    private int randomIndex = -1;
    private GameObject chargeEffect;
    private KnightChargeSkill chargeSkill;
    private bool finishing;
    private float impactWaitRemain = 0.3f;
    private float chargeRemainTime;

    public override EStateTyep StateType => EStateTyep.KnightCharge;

    public KnightChargeState(UnitLogicBase unitLogic) : base(unitLogic)
    {
    }

    public override void EnterState(params object[] objects)
    {
        finishing = false;
        chargeRemainTime = ChargeDuration;
        searchRequestIndex = -1;
        searchResultList.Clear();
        chargeTargets.Clear();
        SkillCfg chargeSkillCfg = UnitLogic.SoliderCfg != null && UnitLogic.SoliderCfg.exSKillId > 0
            ? SkillCfgConfig.Ins.SearchById(UnitLogic.SoliderCfg.exSKillId)
            : null;
        chargeSkill = chargeSkillCfg != null
            ? SkillFactory.CreateSkillLogic(UnitLogic, chargeSkillCfg) as KnightChargeSkill
            : null;
        if (chargeSkill == null)
        {
            UnitLogic.StateMachine.ChangeState(EStateTyep.Move);
            return;
        }

        UnitLogic.SetSearchTarget(null);
        chargeDirection = UnitLogic.TargetForward;
        chargeDirection.y = 0f;
        if (chargeDirection.sqrMagnitude <= 0.0001f)
        {
            chargeDirection = Vector3.forward;
        }
        chargeDirection.Normalize();
        UnitLogic.SetMoveForward(chargeDirection);
        UnitLogic.TriggerMove();
        UnitLogic.Agenter.collisionEnabled = false;
        UnitLogic.UnitView.EnterState(EStateTyep.Move);
        UnitLogic.UnitView.SetForwardForce(chargeDirection);
        ApplyChargeAnimationSpeed();
        CreateChargeEffect();
    }

    public override void UpdateState(float dt)
    {
        if (UnitLogic.IsDead)
        {

            RecycleChargeEffect();
            return;
        }

        if (finishing)
        {
            impactWaitRemain -= dt * UnitLogic.LogicRatio;
            UnitLogic.TriggerMoveStop();
            UnitLogic.Agenter.collisionEnabled = true;
            if (UnitLogic.UnitView != null)
            {
                UnitLogic.UnitView.ActionFlowComponent.SetAnimationSpeed(UnitLogic.LogicRatio);
                UnitLogic.UnitView.ActionFlowComponent.PlayAction(EActionType.wait);
            }
            if (impactWaitRemain <= 0f)
            {
                UnitLogic.StateMachine.ChangeState(EStateTyep.Move);
            }
            return;
        }

        chargeRemainTime -= dt * UnitLogic.LogicRatio;
        if (chargeRemainTime <= 0f)
        {
            UnitLogic.StateMachine.ChangeState(EStateTyep.Move);
            return;
        }

        ApplyChargeAnimationSpeed();

        UnitLogic.Agenter.navigationEnabled = false;
        UnitLogic.Agenter.collisionEnabled = false;
        UnitLogic.Agenter.prefVelocity = Vector3.zero;
        UnitLogic.Agenter.velocity = Vector3.zero;
        Vector3 nextPosition = (Vector3)UnitLogic.Agenter.pos
            + chargeDirection * ChargeSpeed * Mathf.Max(0f, UnitLogic.LogicRatio) * dt;
        UnitLogic.Agenter.pos = nextPosition;
        if (UnitLogic.UnitView != null)
        {

            UnitLogic.UnitView.SnapToPosition(nextPosition);
        }
        UnitLogic.UnitView.SetForwardForce(chargeDirection);

    }

    public override void LateUpdateState(float dt)
    {
        if (UnitLogic.IsDead)
        {
            RecycleChargeEffect();
            return;
        }

        if (finishing)
        {
            return;
        }

        if (searchRequestIndex >= 0)
        {
            searchResultList.Clear();
            MapCellManager.Instance.GetResult(searchRequestIndex, searchResultList, ref nearestIndex, ref randomIndex);
            searchRequestIndex = -1;

            List<UnitLogicBase> enemyTargets = CollectChargeHitTargets();
            if (TryGetReachedEnemyWall(out UnitLogicBase enemyWall) && !enemyTargets.Contains(enemyWall))
            {

                enemyTargets.Add(enemyWall);
            }
            if (enemyTargets.Count > 0)
            {
                chargeSkill.ApplyChargeDamage(enemyTargets);
                BeginImpactWait();
                return;
            }
        }

        RequestChargeTargetSearch();

        if (TryGetReachedEnemyWall(out UnitLogicBase reachedWall))
        {
            chargeTargets.Clear();
            chargeTargets.Add(reachedWall);
            chargeSkill.ApplyChargeDamage(chargeTargets);
            BeginImpactWait();
        }
    }

    public override void ExitState()
    {
        RestoreAnimationSpeed();
        RestoreAgent();
        RecycleChargeEffect();
        chargeDirection = Vector3.zero;
        searchRequestIndex = -1;
        searchResultList.Clear();
        chargeTargets.Clear();
        chargeSkill = null;
        finishing = false;
        impactWaitRemain = 0f;
        chargeRemainTime = 0f;
    }

    private void RestoreAnimationSpeed()
    {
        if (UnitLogic.UnitView != null)
        {
            UnitLogic.UnitView.ActionFlowComponent.SetAnimationSpeed(UnitLogic.LogicRatio);
        }
    }

    private void RequestChargeTargetSearch()
    {
        float searchRadius = Mathf.Max(0.1f, chargeSkill.GetAreaSearchRadius());
        Vector3 searchCenter = UnitLogic.CurPos + chargeDirection * (searchRadius * 0.5f);
        searchRequestIndex = MapCellManager.Instance.RequestSearch(
            searchCenter,
            searchRadius,
            UnitLogic.OtherCampTypeInt);
    }

    private List<UnitLogicBase> CollectChargeHitTargets()
    {
        chargeTargets.Clear();
        for (int i = 0; i < searchResultList.Count; i++)
        {
            int unitIndex = searchResultList[i];
            if (unitIndex < 0 || unitIndex >= UnitManager.Instance.UnitList.Count)
            {
                continue;
            }

            UnitLogicBase candidate = UnitManager.Instance.UnitList[unitIndex];
            if (candidate == null || candidate.IsDead || candidate.CampType == UnitLogic.CampType
                || UnitLogic.IsTargetBlockedByEnemyWall(candidate))
            {
                continue;
            }

            Vector3 offset = candidate.GetClosestPoint(UnitLogic.CurPos) - UnitLogic.CurPos;
            offset.y = 0f;
            float forwardDistance = Vector3.Dot(offset, chargeDirection);
            if (forwardDistance < -0.1f)
            {
                continue;
            }

            chargeTargets.Add(candidate);
        }

        return chargeTargets;
    }

    private bool TryGetReachedEnemyWall(out UnitLogicBase enemyWall)
    {
        enemyWall = UnitManager.Instance.GetOtherWallLogic(UnitLogic.CampType);
        if (enemyWall == null || enemyWall.IsDead || enemyWall.CampType == UnitLogic.CampType)
        {
            enemyWall = null;
            return false;
        }

        Vector3 toWall = enemyWall.GetClosestPoint(UnitLogic.CurPos) - UnitLogic.CurPos;
        toWall.y = 0f;
        if (toWall.sqrMagnitude > 0.0001f && Vector3.Dot(toWall, chargeDirection) < 0f)
        {
            enemyWall = null;
            return false;
        }

        return UnitLogic.IsTargetInAttackRange(enemyWall, 0f);
    }

    private void BeginImpactWait()
    {
        if (finishing)
        {
            return;
        }

        finishing = true;
        UnitLogic.SetSearchTarget(null);
        UnitLogic.TriggerMoveStop();
        UnitLogic.Agenter.collisionEnabled = true;
        RecycleChargeEffect();
        if (UnitLogic.UnitView != null)
        {
            UnitLogic.UnitView.ActionFlowComponent.PlayAction(EActionType.wait);
            UnitLogic.UnitView.ActionFlowComponent.SetAnimationSpeed(UnitLogic.LogicRatio);
        }
    }

    private void RestoreAgent()
    {
        if (UnitLogic.Agenter == null || UnitLogic.IsDead)
        {
            return;
        }

        UnitLogic.Agenter.navigationEnabled = true;
        UnitLogic.Agenter.collisionEnabled = true;
        UnitLogic.Agenter.maxSpeed = UnitLogic.Agenter.saveMaxSpeed * UnitLogic.LogicRatio;
        UnitLogic.Agenter.prefVelocity = Vector3.zero;
        UnitLogic.Agenter.velocity = Vector3.zero;
    }

    private void ApplyChargeAnimationSpeed()
    {
        if (UnitLogic.UnitView != null)
        {
            UnitLogic.UnitView.ActionFlowComponent.SetAnimationSpeed(ChargeAnimationSpeed * UnitLogic.LogicRatio);
        }
    }

    private void CreateChargeEffect()
    {
        if (UnitLogic.UnitView == null || string.IsNullOrWhiteSpace(ChargeEffectPrefab))
        {
            return;
        }

        chargeEffect = UnitViewFactory.CreateGob(
            ChargeEffectPrefab,
            UnitLogic.UnitView.transform.position,
            chargeDirection);
        if (chargeEffect == null)
        {
            return;
        }

        chargeEffect.transform.SetParent(UnitLogic.UnitView.transform, false);
        chargeEffect.transform.localPosition = Vector3.zero;
        chargeEffect.transform.localRotation = Quaternion.identity;
    }

    private void RecycleChargeEffect()
    {
        if (chargeEffect == null)
        {
            return;
        }

        UnitViewFactory.RemoveGob(ChargeEffectPrefab, chargeEffect);
        chargeEffect = null;
    }
}
