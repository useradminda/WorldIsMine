using System.Collections.Generic;

public class SkillLogicBase
{
    public float SkillSearchRange => SkillCfg.searchRange;

    private readonly UnitLogicBase unitLogic;
    public UnitLogicBase UnitLogic => unitLogic;

    private readonly SkillCfg skillCfg;
    public SkillCfg SkillCfg => skillCfg;

    public bool BNormalSkill => skillCfg.normal == 1;

    public bool RequiresTarget => skillCfg != null && skillCfg.needTarget != 0;
    public bool TargetsSelf => skillCfg != null && skillCfg.needTarget == 2;
    public bool RequiresEnemyTarget => skillCfg != null && (skillCfg.needTarget == 1 || skillCfg.needTarget == 3);
    public bool RequiresHeroTarget => skillCfg != null && skillCfg.needTarget == 3;
    public virtual bool IsTriggerBeforeDie => false;

    public virtual bool CanUseWithTarget(UnitLogicBase target)
    {
        return target != null && (BNormalSkill || target.UnitType != EUnitType.Wall);
    }

    public virtual bool RequiresAreaSearch => skillCfg != null && skillCfg.skillArea > 0f;

    public virtual UnityEngine.Vector3 GetAreaSearchPosition()
    {
        return unitLogic.CurPos;
    }

    public virtual float GetAreaSearchRadius()
    {
        return skillCfg != null ? skillCfg.skillArea : 0f;
    }

    private float curCD;
    private bool attackCooldownStarted;
    public float CurCD => curCD;

    private readonly List<UnitLogicBase> targetList = new List<UnitLogicBase>();
    public List<UnitLogicBase> TargetList => targetList;

    private bool delayedEffectPending;
    private float delayedEffectTime;
    private UnitLogicBase delayedTarget;
    private int delayedTargetIndex = -1;
    private int delayedTargetUid = -1;

    private UnityEngine.Vector3 delayedTargetPosition;
    private readonly List<int> delayedResultUnitIndexList = new List<int>();
    private readonly List<int> delayedResultUnitUidList = new List<int>();

    public string skillGUID;

    public SkillLogicBase(UnitLogicBase ulb, SkillCfg skillCfg)
    {
        skillGUID = System.Guid.NewGuid().ToString();
        unitLogic = ulb;
        this.skillCfg = skillCfg;
    }

    public UnityEngine.Vector3 DelayedTargetPosition => delayedTargetPosition;

    public virtual void SkillUpdate(float dt)
    {
        if (unitLogic == null)
        {
            return;
        }

        if (delayedEffectPending)
        {
            if (unitLogic.IsDead)
            {
                ClearDelayedEffect();
                return;
            }

            delayedEffectTime -= dt * unitLogic.LogicRatio;
            if (delayedEffectTime <= 0f)
            {
                ExecuteDelayedEffect();
            }
        }

        if (unitLogic.IsDead)
        {
            return;
        }
        if (curCD > 0f)
        {
            // 普攻冷却跟随动作速度，主动技能冷却按战斗时间推进。
            curCD -= BNormalSkill ? dt * unitLogic.LogicRatio : dt;
        }
    }

    /// <summary>技能配置了视频时播放，TriggerName 使用 movieDes，PlayerName 使用释放者。</summary>
    private void PlaySkillMovie()
    {
        if (skillCfg == null || string.IsNullOrEmpty(skillCfg.moviePath) || unitLogic.PlayerInfo == null
            || BattleMoviePanel.Instance == null)
        {
            return;
        }

        BattleMoviePanel.Instance.EnqueueSkill(skillCfg.moviePath, skillCfg.movieDes, unitLogic.PlayerInfo);
    }

    public void SkillDoEffect(UnitLogicBase target, List<int> resultUnitIndexList)
    {
        PlaySkillMovie();
        PlayStartEffect();
        bool cooldownStartedBeforeEffect = attackCooldownStarted;
        attackCooldownStarted = false;
        if (!cooldownStartedBeforeEffect)
        {
            SkillResetCD();
        }

        float triggerSkillTime = GetTriggerSkillTime();
        if (triggerSkillTime <= 0f)
        {
            OnSkillDoEffect(target, resultUnitIndexList);
            return;
        }

        delayedEffectPending = true;
        delayedEffectTime = triggerSkillTime;
        CaptureDelayedTarget(target);
        CaptureDelayedResult(resultUnitIndexList);
    }

    public virtual void SkillRelease()
    {
        targetList.Clear();
    }

    public void ClearBattleRuntime()
    {
        SkillRelease();
        ClearDelayedEffect();
        curCD = 0f;
        attackCooldownStarted = false;
    }

    /// <summary>按起手时记录的目标和范围结果结算，过滤已死亡或被复用的单位。</summary>
    private void ExecuteDelayedEffect()
    {
        UnitLogicBase target = ResolveDelayedTarget();
        List<int> resultUnitIndexList = ResolveDelayedResult();
        ClearDelayedEffect();
        OnSkillDoEffect(target, resultUnitIndexList);
    }

    private void CaptureDelayedTarget(UnitLogicBase target)
    {
        delayedTarget = target;
        delayedTargetIndex = target != null ? target.Index : -1;
        delayedTargetUid = target != null ? target.UId : -1;
        delayedTargetPosition = target != null ? target.CurPos : unitLogic.CurPos;
    }

    private void CaptureDelayedResult(List<int> resultUnitIndexList)
    {
        delayedResultUnitIndexList.Clear();
        delayedResultUnitUidList.Clear();
        if (resultUnitIndexList == null)
        {
            return;
        }

        for (int i = 0; i < resultUnitIndexList.Count; i++)
        {
            int unitIndex = resultUnitIndexList[i];
            delayedResultUnitIndexList.Add(unitIndex);

            UnitLogicBase unit = unitIndex >= 0 && unitIndex < UnitManager.Instance.UnitList.Count
                ? UnitManager.Instance.UnitList[unitIndex]
                : null;
            delayedResultUnitUidList.Add(unit != null ? unit.UId : -1);
        }
    }

    private UnitLogicBase ResolveDelayedTarget()
    {
        if (delayedTarget == null || delayedTarget.IsDead || delayedTarget.UId != delayedTargetUid)
        {
            return null;
        }

        if (delayedTargetIndex >= 0
            && delayedTargetIndex < UnitManager.Instance.UnitList.Count
            && UnitManager.Instance.UnitList[delayedTargetIndex] != delayedTarget)
        {
            return null;
        }

        return delayedTarget;
    }

    private List<int> ResolveDelayedResult()
    {
        List<int> resultUnitIndexList = new List<int>(delayedResultUnitIndexList.Count);
        for (int i = 0; i < delayedResultUnitIndexList.Count; i++)
        {
            int unitIndex = delayedResultUnitIndexList[i];
            if (unitIndex < 0 || unitIndex >= UnitManager.Instance.UnitList.Count)
            {
                continue;
            }

            UnitLogicBase unit = UnitManager.Instance.UnitList[unitIndex];
            if (unit == null || unit.IsDead || unit.UId != delayedResultUnitUidList[i])
            {
                continue;
            }

            resultUnitIndexList.Add(unitIndex);
        }

        return resultUnitIndexList;
    }

    private void ClearDelayedEffect()
    {
        delayedEffectPending = false;
        delayedEffectTime = 0f;
        delayedTarget = null;
        delayedTargetIndex = -1;
        delayedTargetUid = -1;
        delayedResultUnitIndexList.Clear();
        delayedResultUnitUidList.Clear();
    }

    private float GetTriggerSkillTime()
    {
        if (SkillCfg == null)
        {
            return 0f;
        }

        return SkillCfg.trigerSkillTime;
    }

    public virtual bool TryTriggerBeforeDie()
    {
        return false;
    }

    public virtual void OnSkillDoEffect(UnitLogicBase target, List<int> resultUnitIndexList)
    {
        if (unitLogic == null || unitLogic.IsDead || skillCfg == null)
        {
            return;
        }

        if (skillCfg.needTarget == 2)
        {

            ApplyBuffs(unitLogic);
            return;
        }

        if (target == null || target.IsDead || (!BNormalSkill && target.UnitType == EUnitType.Wall))
        {
            return;
        }
        int attackDamage = GetAttackDamageSnapshot();
        BattleLogicDamageTools.DoDamage(unitLogic, target, GetFinalDamage(attackDamage, target), target.UId, skillCfg.dieType, target.GetClosestPoint(unitLogic.CurPos));
        ApplyBuffs(target);
        if (skillCfg.skillArea > 0)
        {
            if (resultUnitIndexList != null)
            {
                for (int i = 0; i < resultUnitIndexList.Count; i++)
                {
                    int unitIndex = resultUnitIndexList[i];
                    if (unitIndex < 0 || unitIndex >= UnitManager.Instance.UnitList.Count || unitIndex == target.Index)
                    {
                        continue;
                    }
                    UnitLogicBase tarUnitLogic = UnitManager.Instance.UnitList[unitIndex];
                    if (tarUnitLogic == null || tarUnitLogic.IsDead || tarUnitLogic.CampTypeInt == unitLogic.CampTypeInt)
                    {
                        continue;
                    }
                    BattleLogicDamageTools.DoDamage(unitLogic, tarUnitLogic, GetFinalDamage(attackDamage, tarUnitLogic), tarUnitLogic.UId, skillCfg.dieType, tarUnitLogic.GetClosestPoint(unitLogic.CurPos));
                    ApplyBuffs(tarUnitLogic);
                }
            }

            TryDamageEnemyWallInArea(GetAreaSearchPosition(), skillCfg.skillArea, attackDamage);
        }
    }

    protected void TryDamageEnemyWallInArea(UnityEngine.Vector3 center, float radius, int attackDamage)
    {
        UnitLogicBase enemyWall = UnitManager.Instance.GetOtherWallLogic(unitLogic.CampType);
        if (enemyWall == null || enemyWall.IsDead)
        {
            return;
        }

        UnityEngine.Vector3 wallPoint = enemyWall.GetClosestPoint(center);
        UnityEngine.Vector3 offset = wallPoint - center;
        offset.y = 0f;
        if (offset.sqrMagnitude > radius * radius)
        {
            return;
        }

        BattleLogicDamageTools.DoDamage(
            unitLogic,
            enemyWall,
            GetFinalDamage(attackDamage, enemyWall),
            enemyWall.UId,
            skillCfg.dieType,
            wallPoint);
    }

    public void ApplyBuffs(UnitLogicBase targetUnit)
    {
        if (targetUnit == null || targetUnit.IsDead || skillCfg.buffId == null)
        {
            return;
        }
        for (int i = 0; i < skillCfg.buffId.Length; i++)
        {
            int buffId = skillCfg.buffId[i];
            if (buffId > 0)
            {
                targetUnit.AddBuff(buffId);
            }
        }
    }

    public void SkillResetCD()
    {
        curCD = skillCfg.cd;
        attackCooldownStarted = false;
    }

    public void StartAttackCooldown()
    {
        curCD = skillCfg.cd;
        attackCooldownStarted = true;
    }

    public void SkillClearCD()
    {
        curCD = 0f;
    }

    /// <summary>在命中或发射前按本次技能的伤害倍率记录伤害。</summary>
    public int GetAttackDamageSnapshot()
    {
        return unitLogic.GetAttackDamage(skillCfg.skillDamageRate);
    }

    /// <summary>计算本段伤害，默认沿用施法时的伤害，有动态倍率的技能可用原始攻击力重新计算。</summary>
    public virtual int GetTriggerDamage(int snapshotDamage, float attackAtCast)
    {
        return snapshotDamage;
    }

    /// <summary>创建随身范围特效，默认沿发射方向播放，具体技能可自定义朝向和播放方式。</summary>
    public virtual UnityEngine.GameObject CreateAroundAreaEffect(
        FlyObjectCfg config, UnityEngine.Vector3 position, UnityEngine.Vector3 forward, UnitLogicBase target)
    {
        return UnitViewFactory.CreateGob(config.prefab, position, forward);
    }

    protected int GetFinalDamage(int attackDamage, UnitLogicBase target)
    {
        return -BattleLogicDamageTools.CalcFinalDamage(unitLogic.SoliderCfg.unitType, target.SoliderCfg.unitType, attackDamage, unitLogic.SoliderCfg.restrainValue);
    }

    /// <summary>按配置播放释放特效，供具体技能在实例出池后调整表现。</summary>
    protected virtual void PlayStartEffect()
    {
        if (skillCfg.startEffect == null)
        {
            return;
        }

        for (int i = 0; i < skillCfg.startEffect.Length; i++)
        {
            string effectPath = skillCfg.startEffect[i];
            if (string.IsNullOrWhiteSpace(effectPath))
            {
                continue;
            }

            var effect = unitLogic.UnitView.PlayNoAttachEffect(effectPath, 3f);
            if (effect != null)
                ConfigureStartEffect(effect);
        }
    }

    /// <summary>默认保留预制体的原始表现，需要适配范围时由子类覆盖。</summary>
    protected virtual void ConfigureStartEffect(UnityEngine.GameObject effect)
    {
    }
}
