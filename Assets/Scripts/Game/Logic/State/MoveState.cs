using System.Collections.Generic;
using UnityEngine;
public class MoveState : StateBase
{
    private int searchReqIndex = -1;
    private int nearestIndex = -1;
    private int randomIndex = -1;
    private float stuckCheckTime;
    private float escapeTime;
    private float escapeCooldownTime;
    private Vector3 stuckCheckPosition;
    private Vector3 escapeDirection;
    private float lastEscapeSide = 1f;
    private readonly List<int> searchResultList = new List<int>();

    public override EStateTyep StateType { get { return EStateTyep.Move; } }

    public MoveState(UnitLogicBase ulb) : base(ulb)
    {
        UnitLogic.TriggerMove();
    }

    public override void EnterState(params object[] objects)
    {
        UnitLogic.TriggerMove();
        UnitLogic.SetSearchTarget(null);
        searchReqIndex = -1;
        stuckCheckTime = 0f;
        escapeTime = 0f;
        escapeCooldownTime = 0f;
        stuckCheckPosition = UnitLogic.CurPos;
        escapeDirection = Vector3.zero;
        lastEscapeSide = 1f;
        UnitLogic.UnitView.EnterState(EStateTyep.Move);
        RequestTargetSearch();
    }

    public override void UpdateState(float dt)
    {
        if (HasReadySkillWithoutTarget())
        {
            UnitLogic.StateMachine.ChangeState(EStateTyep.Skill);
            return;
        }

        RequestTargetSearch();
        RedirectBlockedSearchTarget();
        UpdateEscape(dt);
        UnitLogic.AgentMoveForward(escapeDirection);
    }

    /// <summary>优先追击嘲讽来源；未受嘲讽时仍按普通搜索结果和城墙规则选敌。</summary>
    public override void LateUpdateState(float dt)
    {
        if (UnitLogic.IsDead)
        {
            return;
        }

        UnitLogicBase target = UnitLogic.TauntTarget;
        if (target != null)
        {
            searchReqIndex = -1;
            if (UnitLogic.IsTargetBlockedByEnemyWall(target))
                return;
        }
        else
        {
            if (searchReqIndex < 0)
                return;
            MapCellManager.Instance.GetResult(searchReqIndex, searchResultList, ref nearestIndex, ref randomIndex);
            searchReqIndex = -1;
            target = FindReachableUnitTarget();
        }
        if (target == null || target.IsDead || target.CampType == UnitLogic.CampType)
        {
            target = UnitManager.Instance.GetOtherWallLogic(UnitLogic.CampType);
            if (target == null || target.IsDead)
            {
                UnitLogic.SetSearchTarget(null);
                UnitLogic.TriggerMove();
                UnitLogic.UnitView.EnterState(EStateTyep.Move);
                return;
            }
        }

        UnitLogic.SetSearchTarget(target);
        if (UnitLogic.NormalSkill != null)
        {
            if (UnitLogic.IsTargetInAttackRange(target, UnitLogic.NormalSkill.SkillCfg.atkRange))
            {
                if (IsArcherUnit())
                {
                    UnitLogic.StateMachine.ChangeState(EStateTyep.ArcherPosition);
                }
                else
                {
                    UnitLogic.StateMachine.ChangeState(HasReadySkillInRange(target) ? EStateTyep.Skill : EStateTyep.Attack);
                }
                return;
            }
        }

        UnitLogic.TriggerMove();
        UnitLogic.UnitView.EnterState(EStateTyep.Move);
    }

    private UnitLogicBase FindReachableUnitTarget()
    {
        if (IsStoneThrowerUnit())
        {
            return FindStoneThrowerTarget();
        }

        UnitLogicBase nearestTarget = nearestIndex >= 0 && nearestIndex < UnitManager.Instance.UnitList.Count
            ? UnitManager.Instance.UnitList[nearestIndex]
            : null;
        if (nearestTarget != null && !nearestTarget.IsDead
            && nearestTarget.CampType != UnitLogic.CampType)
        {
            return UnitLogic.IsTargetBlockedByEnemyWall(nearestTarget) ? null : nearestTarget;
        }

        return null;
    }

    private bool IsStoneThrowerUnit()
    {
        int configId = UnitLogic.SoliderCfg != null ? UnitLogic.SoliderCfg.id : 0;
        return configId == 107 || configId == 207;
    }

    private UnitLogicBase FindStoneThrowerTarget()
    {
        const float minimumTargetDistance = 3f;
        UnitLogicBase target = null;
        float nearestDistance = float.MaxValue;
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

            float distance = (candidate.CurPos - UnitLogic.CurPos).sqrMagnitude;
            if (distance < minimumTargetDistance * minimumTargetDistance || distance >= nearestDistance)
            {
                continue;
            }

            nearestDistance = distance;
            target = candidate;
        }

        return target;
    }

    public override void ExitState()
    {
        searchReqIndex = -1;
        stuckCheckTime = 0f;
        escapeTime = 0f;
        escapeCooldownTime = 0f;
        escapeDirection = Vector3.zero;
        lastEscapeSide = 1f;
    }

    private void UpdateEscape(float dt)
    {
        if (escapeCooldownTime > 0f)
        {
            escapeCooldownTime = Mathf.Max(0f, escapeCooldownTime - dt);
        }
        if (escapeTime > 0f)
        {
            escapeTime = Mathf.Max(0f, escapeTime - dt);
            if (escapeTime <= 0f)
            {
                escapeDirection = Vector3.zero;
                escapeCooldownTime = RvoEscapeConfig.EscapeCooldown;
                stuckCheckTime = 0f;
                stuckCheckPosition = UnitLogic.CurPos;
            }
            return;
        }
        escapeDirection = Vector3.zero;
        stuckCheckTime += dt;
        if (stuckCheckTime < RvoEscapeConfig.CheckWindow)
        {
            return;
        }
        Vector3 displacement = UnitLogic.CurPos - stuckCheckPosition;
        displacement.y = 0f;
        bool isStuck = displacement.sqrMagnitude <= RvoEscapeConfig.MaxDisplacement * RvoEscapeConfig.MaxDisplacement;
        stuckCheckTime = 0f;
        stuckCheckPosition = UnitLogic.CurPos;
        if (!isStuck || escapeCooldownTime > 0f)
        {
            return;
        }
        Vector3 forward = UnitLogic.TargetForward;
        forward.y = 0f;
        if (forward.sqrMagnitude <= 0.0001f)
        {
            return;
        }
        forward.Normalize();
        escapeDirection = SelectEscapeDirection(forward);
        escapeTime = RvoEscapeConfig.EscapeDuration;
    }

    private Vector3 SelectEscapeDirection(Vector3 forward)
    {
        Vector3 right = Vector3.Cross(Vector3.up, forward).normalized;
        Vector3 actualVelocity = UnitLogic.Agenter.velocity;
        actualVelocity.y = 0f;
        float lateralVelocity = Vector3.Dot(actualVelocity, right);
        float sideSign;

        if (actualVelocity.sqrMagnitude > 0.01f && Mathf.Abs(lateralVelocity) > 0.05f
            && Vector3.Dot(actualVelocity.normalized, forward) > -0.1f)
        {
            sideSign = Mathf.Sign(lateralVelocity);
        }
        else
        {
            UnitLogicBase target = UnitLogic.SearchTarget;
            if (target != null && !target.IsDead)
            {
                Vector3 toTarget = target.GetClosestPoint(UnitLogic.CurPos) - UnitLogic.CurPos;
                toTarget.y = 0f;
                float targetSide = Vector3.Dot(toTarget, right);
                sideSign = Mathf.Abs(targetSide) > 0.05f ? Mathf.Sign(targetSide) : lastEscapeSide;
            }
            else
            {
                sideSign = lastEscapeSide;
            }
        }

        lastEscapeSide = -sideSign;
        return right * sideSign;
    }

    /// <summary>锁定嘲讽来源期间不提交额外的最近目标搜索。</summary>
    private void RequestTargetSearch()
    {
        if (UnitLogic.NormalSkill == null || searchReqIndex >= 0 || UnitLogic.TauntTarget != null)
        {
            return;
        }
        searchReqIndex = MapCellManager.Instance.RequestSearch(UnitLogic.CurPos, UnitLogic.NormalSkill.SkillSearchRange, UnitLogic.OtherCampTypeInt);
    }

    private void RedirectBlockedSearchTarget()
    {
        UnitLogicBase target = UnitLogic.SearchTarget;
        if (target != null && UnitLogic.IsTargetBlockedByEnemyWall(target))
        {
            UnitLogic.SetSearchTarget(UnitManager.Instance.GetOtherWallLogic(UnitLogic.CampType));
        }
    }

    /// <summary>进入攻击距离后选择技能，嘲讽期间直接使用普攻。</summary>
    private bool HasReadySkillInRange(UnitLogicBase target)
    {
        if (UnitLogic.TauntTarget != null)
            return false;

        for (int i = 0; i < UnitLogic.SkillList.Count; i++)
        {
            SkillLogicBase skill = UnitLogic.SkillList[i];
            if (!skill.BNormalSkill && !skill.IsTriggerBeforeDie && skill.CurCD <= 0f &&
                (skill.TargetsSelf || !skill.RequiresEnemyTarget ||
                 (skill.CanUseWithTarget(target) && UnitLogic.IsTargetInAttackRange(target, skill.SkillCfg.atkRange))))
            {
                return true;
            }
        }
        return false;
    }

    /// <summary>检查移动中可释放的技能，嘲讽期间禁止主动增益和无目标施法。</summary>
    private bool HasReadySkillWithoutTarget()
    {
        if (UnitLogic.TauntTarget != null)
            return false;

        for (int i = 0; i < UnitLogic.SkillList.Count; i++)
        {
            SkillLogicBase skill = UnitLogic.SkillList[i];
            if (!skill.BNormalSkill && !skill.IsTriggerBeforeDie && !skill.RequiresEnemyTarget && skill.CurCD <= 0f)
            {
                return true;
            }
        }

        return false;
    }

    private bool IsArcherUnit()
    {
        return UnitLogic.SoliderCfg != null
            && (UnitLogic.SoliderCfg.id == 102 || UnitLogic.SoliderCfg.id == 202);
    }
}
