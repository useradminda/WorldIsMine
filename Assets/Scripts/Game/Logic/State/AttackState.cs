using System.Collections.Generic;
using UnityEngine;

public class AttackState : StateBase
{
    private const float AttackExitRangeBuffer = 0.3f;

    public override EStateTyep StateType { get { return EStateTyep.Attack; } }

    private SkillLogicBase normalSkill;
    private float attackTime;
    private float attackAnimationLength;
    private float attackEffectTime;
    private bool attackEffectTriggered;
    private bool attackEffectPending;
    private bool wallTargetRefreshSearch;
    private int effectSearchReqIndex = -1;
    private int targetSearchReqIndex = -1;
    private int targetNearestIndex = -1;
    private int targetRandomIndex = -1;
    private int nearestIndex = -1;
    private int randomIndex = -1;
    private Vector3 attackDirection;
    private Vector3 attackTargetPosition;
    private bool hasAttackTargetPosition;
    private int attackTargetUid;
    private readonly List<int> resultUnitIndexList = new List<int>();
    private readonly List<int> targetSearchResultList = new List<int>();

    public AttackState(UnitLogicBase ulb) : base(ulb)
    {
    }

    /// <summary>进入攻击状态时检查强制目标，防止施法结束后对射程外的来源直接起手。</summary>
    public override void EnterState(params object[] objects)
    {
        UnitLogic.TriggerMoveStop();
        UnitLogic.SetCombatRadius();
        UnitLogic.UnitView.EnterState(EStateTyep.Attack);
        normalSkill = UnitLogic.NormalSkill;
        effectSearchReqIndex = -1;
        targetSearchReqIndex = -1;
        targetSearchResultList.Clear();
        resultUnitIndexList.Clear();
        var forced = UnitLogic.TauntTarget;
        if (forced != null && normalSkill != null
            && !UnitLogic.IsTargetInAttackRange(forced, normalSkill.SkillCfg.atkRange, AttackExitRangeBuffer))
        {
            UnitLogic.StateMachine.ChangeState(EStateTyep.Move);
            return;
        }
        StartNormalAttack();
    }

    public override void UpdateState(float dt)
    {
        if (UnitLogic.IsDead || normalSkill == null)
        {
            return;
        }

        if (attackTime > 0f)
        {
            float deltaTime = dt * UnitLogic.LogicRatio;
            attackTime -= deltaTime;
            attackEffectTime -= deltaTime;
            if (!attackEffectTriggered && attackEffectTime <= 0f)
            {
                RequestNormalAttackEffect();
            }
            if (attackTime <= 0f)
            {
                attackTime = 0f;

                if (!IsHeroNormalAttack())
                {
                    UnitLogic.UnitView.ActionFlowComponent.PlayAction(EActionType.wait);
                }
            }
            return;
        }

        if (IsHeroOrArcher() && UnitLogic.SearchTarget != null
            && UnitLogic.SearchTarget.UnitType == EUnitType.Wall)
        {

            RequestTargetSearch();
            return;
        }

        if (attackEffectPending)
        {
            return;
        }

        if (UnitLogic.SearchTarget == null || !UnitLogic.IsTargetInAttackRange(UnitLogic.SearchTarget, normalSkill.SkillCfg.atkRange, AttackExitRangeBuffer))
        {
            RequestTargetSearch();
            return;
        }

        if (HasReadySkillInRange())
        {
            UnitLogic.StateMachine.ChangeState(EStateTyep.Skill);
            return;
        }

        if (normalSkill.CurCD <= 0f)
        {
            if (IsHeroNormalAttack() && UnitLogic.UnitView.AttackStopComp.IsAttackAnimationPlaying)
            {
                return;
            }
            StartNormalAttack();
        }
    }

    public override void LateUpdateState(float dt)
    {
        if (UnitLogic.IsDead || normalSkill == null)
        {
            return;
        }

        if (targetSearchReqIndex >= 0)
        {
            ResolveTargetSearch();
            return;
        }

        if (!attackEffectPending)
        {
            return;
        }

        if (normalSkill is SkillRemoteSkill remoteSkill
            && remoteSkill.TryFireMissedArrow(attackTargetUid, attackTargetPosition))
        {
            attackEffectPending = false;
            return;
        }

        if (normalSkill.SkillCfg.skillArea > 0)
        {
            if (effectSearchReqIndex < 0)
            {
                return;
            }
            resultUnitIndexList.Clear();
            MapCellManager.Instance.GetResult(effectSearchReqIndex, resultUnitIndexList, ref nearestIndex, ref randomIndex);
            effectSearchReqIndex = -1;
        }

        ExecuteNormalAttackEffect();
    }

    public override void ExitState()
    {
        if (UnitLogic.UnitView != null && IsHeroNormalAttack())
        {
            UnitLogic.UnitView.AttackStopComp.Cancel();
        }
        UnitLogic.RestoreAgentRadius();
        if (normalSkill != null)
        {
            normalSkill.SkillRelease();
        }
        normalSkill = null;
        attackTime = 0f;
        attackAnimationLength = 0f;
        attackEffectTime = 0f;
        attackEffectTriggered = false;
        attackEffectPending = false;
        wallTargetRefreshSearch = false;
        effectSearchReqIndex = -1;
        targetSearchReqIndex = -1;
        targetSearchResultList.Clear();
        resultUnitIndexList.Clear();
    }

    /// <summary>嘲讽目标离开攻击范围时追击来源，其他情况照常搜索。</summary>
    private void RequestTargetSearch()
    {
        if (UnitLogic.TauntTarget != null)
        {
            UnitLogic.StateMachine.ChangeState(EStateTyep.Move);
            return;
        }
        if (normalSkill == null || targetSearchReqIndex >= 0)
        {
            return;
        }
        targetSearchReqIndex = MapCellManager.Instance.RequestSearch(UnitLogic.CurPos, GetTargetSearchRange(), UnitLogic.OtherCampTypeInt);
        wallTargetRefreshSearch = IsHeroOrArcher() && UnitLogic.SearchTarget != null
            && UnitLogic.SearchTarget.UnitType == EUnitType.Wall;
        UnitLogic.TriggerMoveStop();
        UnitLogic.UnitView.ActionFlowComponent.PlayAction(EActionType.wait);
    }

    private bool IsHeroOrArcher()
    {
        if (UnitLogic.SoliderCfg == null)
        {
            return false;
        }

        return UnitFactory.IsHero(UnitLogic.SoliderCfg.id)
            || UnitLogic.SoliderCfg.id == 102
            || UnitLogic.SoliderCfg.id == 202;
    }

    private float GetTargetSearchRange()
    {
        float searchRange = normalSkill.SkillSearchRange;
        for (int i = 0; i < UnitLogic.SkillList.Count; i++)
        {
            SkillLogicBase skill = UnitLogic.SkillList[i];
            if (skill.BNormalSkill == false)
            {
                searchRange = Mathf.Max(searchRange, skill.SkillSearchRange);
            }
        }
        return searchRange;
    }

    /// <summary>忽略嘲讽生效前已提交的搜索，避免旧请求切回其他目标。</summary>
    private void ResolveTargetSearch()
    {
        if (UnitLogic.TauntTarget != null)
        {
            targetSearchReqIndex = -1;
            wallTargetRefreshSearch = false;
            return;
        }
        UnitLogicBase previousWallTarget = UnitLogic.SearchTarget != null
            && UnitLogic.SearchTarget.UnitType == EUnitType.Wall
            && !UnitLogic.SearchTarget.IsDead
            ? UnitLogic.SearchTarget
            : null;
        targetSearchResultList.Clear();
        MapCellManager.Instance.GetResult(targetSearchReqIndex, targetSearchResultList, ref targetNearestIndex, ref targetRandomIndex);
        targetSearchReqIndex = -1;
        UnitLogicBase target = targetNearestIndex >= 0 && targetNearestIndex < UnitManager.Instance.UnitList.Count
            ? UnitManager.Instance.UnitList[targetNearestIndex]
            : null;
        if (wallTargetRefreshSearch)
        {
            UnitLogicBase outsideTarget = FindNearestOutsideTargetFromRefreshResults();
            if (outsideTarget != null)
            {
                target = outsideTarget;
            }
            else if (previousWallTarget != null)
            {

                target = previousWallTarget;
                wallTargetRefreshSearch = false;
                UnitLogic.SetSearchTarget(previousWallTarget);
                if (HasReadySkillInRange())
                {
                    UnitLogic.StateMachine.ChangeState(EStateTyep.Skill);
                    return;
                }

                if (normalSkill.CurCD <= 0f)
                {
                    StartNormalAttack();
                }
                else
                {
                    UnitLogic.UnitView.ActionFlowComponent.PlayAction(EActionType.wait);
                }

                return;
            }
        }
        wallTargetRefreshSearch = false;
        if (target != null && UnitLogic.IsTargetBlockedByEnemyWall(target))
        {
            target = UnitManager.Instance.GetOtherWallLogic(UnitLogic.CampType);
        }
        if (target == null || target.IsDead || target.CampType == UnitLogic.CampType)
        {
            UnitLogic.SetSearchTarget(null);
            UnitLogic.StateMachine.ChangeState(EStateTyep.Move);
            return;
        }
        UnitLogic.SetSearchTarget(target);
        if (HasReadySkillInRange())
        {
            UnitLogic.StateMachine.ChangeState(EStateTyep.Skill);
            return;
        }
        if (!UnitLogic.IsTargetInAttackRange(target, normalSkill.SkillCfg.atkRange, AttackExitRangeBuffer))
        {
            UnitLogic.StateMachine.ChangeState(EStateTyep.Move);
            return;
        }
        if (normalSkill.CurCD <= 0f)
        {
            StartNormalAttack();
        }
        else
        {
            UnitLogic.UnitView.ActionFlowComponent.PlayAction(EActionType.wait);
        }
    }

    private UnitLogicBase FindNearestOutsideTargetFromRefreshResults()
    {
        UnitLogicBase bestTarget = null;
        float bestDistance = float.MaxValue;
        for (int i = 0; i < targetSearchResultList.Count; i++)
        {
            int unitIndex = targetSearchResultList[i];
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

            float distance = (candidate.CurPos - UnitLogic.CurPos).sqrMagnitude;
            if (distance < bestDistance)
            {
                bestDistance = distance;
                bestTarget = candidate;
            }
        }

        return bestTarget;
    }

    /// <summary>开始普攻并记录起手时的目标和落点，供前摇结束时使用。</summary>
    private void StartNormalAttack()
    {
        if (normalSkill == null || UnitLogic.SearchTarget == null || UnitLogic.SearchTarget.IsDead)
        {
            attackTime = 0f;
            return;
        }

        if (IsHeroNormalAttack() && UnitLogic.UnitView.AttackStopComp.IsAttackAnimationPlaying)
        {
            return;
        }

        if (normalSkill.CurCD > 0f)
        {
            UnitLogic.UnitView.ActionFlowComponent.PlayAction(EActionType.wait);
            attackTime = 0f;
            return;
        }

        ActionFlow actionFlow = UnitLogic.UnitView.ActionFlowComponent;

        normalSkill.StartAttackCooldown();
        actionFlow.PlayAction(string.IsNullOrWhiteSpace(normalSkill.SkillCfg.skillAnim)
            ? EActionType.attack.ToString()
            : normalSkill.SkillCfg.skillAnim);
        attackTime = actionFlow.CurrentActionData != null
            ? actionFlow.CurrentActionData.AnimLen
            : actionFlow.GetAnimLen(EActionType.attack);
        attackAnimationLength = attackTime;
        if (IsHeroNormalAttack())
        {
            UnitLogic.UnitView.AttackStopComp.BeginAttackAnimation(UnitLogic, attackAnimationLength);
        }
        attackEffectTime = attackTime * (IsStoneNormalSkill() ? 0.3f : 0.5f);
        attackEffectTriggered = false;
        attackEffectPending = false;
        effectSearchReqIndex = -1;
        resultUnitIndexList.Clear();
        attackDirection = UnitLogic.SearchTarget.GetClosestPoint(UnitLogic.CurPos) - UnitLogic.CurPos;
        attackTargetPosition = UnitLogic.SearchTarget.GetClosestPoint(UnitLogic.CurPos);
        hasAttackTargetPosition = IsStoneNormalSkill();
        attackTargetUid = UnitLogic.SearchTarget.UId;
        attackDirection.y = 0f;
        if (attackDirection.sqrMagnitude <= 0.0001f)
        {
            attackDirection = UnitLogic.TargetForward;
            attackDirection.y = 0f;
        }
        attackDirection.Normalize();
        UnitLogic.UnitView.SetForwardForce(attackDirection);
        if (attackTime <= 0f && !attackEffectTriggered)
        {
            RequestNormalAttackEffect();
        }
    }

    /// <summary>到达普攻触发帧时准备结算，弓箭普攻失去目标后仍保留本次射击。</summary>
    private void RequestNormalAttackEffect()
    {
        attackEffectTriggered = true;
        UnitLogicBase effectTarget = UnitLogic.SearchTarget;
        if (effectTarget == null && IsStoneNormalSkill() && hasAttackTargetPosition)
        {
            effectTarget = UnitLogic.RawSearchTarget;
        }

        if (effectTarget == null)
        {
            attackEffectPending = normalSkill is SkillRemoteSkill remoteSkill && remoteSkill.IsArrowNormalAttack;
            return;
        }

        if (effectTarget.IsDead && !IsStoneNormalSkill())
        {
            attackEffectPending = false;
            return;
        }

        attackEffectPending = true;
        if (normalSkill.SkillCfg.skillArea > 0)
        {
            effectSearchReqIndex = MapCellManager.Instance.RequestSearch(
                IsStoneNormalSkill() && hasAttackTargetPosition ? attackTargetPosition : effectTarget.CurPos,
                normalSkill.SkillCfg.skillArea,
                UnitLogic.OtherCampTypeInt);
        }
    }

    private void ExecuteNormalAttackEffect()
    {
        UnitLogicBase effectTarget = UnitLogic.SearchTarget;
        if (effectTarget == null && IsStoneNormalSkill() && hasAttackTargetPosition)
        {
            effectTarget = UnitLogic.RawSearchTarget;
        }

        if (effectTarget != null
            && (!effectTarget.IsDead || IsStoneNormalSkill()))
        {
            normalSkill.SkillDoEffect(effectTarget, resultUnitIndexList);
            if (!UnitLogic.IsDead && UnitLogic.UnitView != null
                && UnitLogic.SoliderCfg != null
                && UnitFactory.IsHero(UnitLogic.SoliderCfg.id))
            {
                UnitLogic.UnitView.AttackStopComp.TryStart(UnitLogic);
            }
        }
        else if (IsStoneNormalSkill() && hasAttackTargetPosition && normalSkill is SkillRemoteSkill stoneSkill)
        {
            stoneSkill.CreateStoneFlyObjectAtPosition(attackTargetPosition);
        }
        attackEffectPending = false;
    }

    private bool IsStoneNormalSkill()
    {
        if (normalSkill == null || normalSkill.SkillCfg == null)
        {
            return false;
        }

        FlyObjectCfg flyObjectCfg = FlyObjectCfgConfig.Ins.SearchById(normalSkill.SkillCfg.flyObjectId);
        return flyObjectCfg != null && flyObjectCfg.flyType == "stone";
    }

    /// <summary>检查普攻间隙能否施法，嘲讽期间只允许普攻。</summary>
    private bool HasReadySkillInRange()
    {
        if (UnitLogic.TauntTarget != null)
            return false;

        for (int i = 0; i < UnitLogic.SkillList.Count; i++)
        {
            SkillLogicBase skill = UnitLogic.SkillList[i];
            if (!skill.BNormalSkill && !skill.IsTriggerBeforeDie && skill.CurCD <= 0f &&
                (skill.TargetsSelf || !skill.RequiresEnemyTarget ||
                 (skill.CanUseWithTarget(UnitLogic.SearchTarget) &&
                  UnitLogic.IsTargetInAttackRange(UnitLogic.SearchTarget, skill.SkillCfg.atkRange))))
            {
                return true;
            }
        }
        return false;
    }

    private bool IsHeroNormalAttack()
    {
        return UnitLogic.SoliderCfg != null
            && UnitFactory.IsHero(UnitLogic.SoliderCfg.id)
            && normalSkill != null
            && normalSkill.SkillCfg != null
            && normalSkill.SkillCfg.skillType != SkillFactory.RemoteSkillType;
    }

}
