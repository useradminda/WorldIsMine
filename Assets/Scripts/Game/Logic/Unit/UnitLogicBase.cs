using UnityEngine;
using System.Collections.Generic;

public class UnitLogicBase
{
    private Nebukam.ORCA.Agent agenter;
    public Nebukam.ORCA.Agent Agenter => agenter;

    private UnitProp prop;
    public UnitProp Prop => prop;

    private BattlePlayer ownerPlayer;

    public BattlePlayer OwnerPlayer => ownerPlayer;

    public BattlePlayer Player => ownerPlayer;

    public BattlePlayer PlayerInfo => ownerPlayer;

    /// <summary>切换所属玩家，保留当前出场的战斗属性。</summary>
    public void SetOwnerPlayer(BattlePlayer player)
    {
        ownerPlayer = player ?? BattlePlayerManager.Instance.GetCampPlayer(CampType);
    }

    /// <summary>清场时释放上一局的状态机和运行数据，保留单位供下一局复用。</summary>
    public void ClearBattleRuntime()
    {
        stateMachine?.ExitState();
        stateMachine = null;
        buffLogicMachine?.Die();
        prop?.SetMaxHp(0, false);
        heroKillCount = 0;
        heroUnitKillCount = 0;
        for (int i = 0; i < skillList.Count; i++)
        {
            skillList[i]?.ClearBattleRuntime();
        }
        searchTarget = null;
        searchTargetUId = -1;
        ownerPlayer = null;
        knockbackRemaining = 0f;
        soldierHudGroupId = 0;
        UnitView = null;
        recycleIdQueued = false;
        crossedBattleCenter = false;
        externalPullDirection = Vector3.zero;
        externalPullMultiplier = 0f;
        externalPullRemainTime = 0f;
    }

    private Vector3 moveForward;

    public bool DirtyForward = true;

    private UnitLogicBase searchTarget;
    private int searchTargetUId;
    internal TauntBuffLogic Taunt { get; set; }
    internal UnitLogicBase TauntTarget => Taunt?.Source;

    private Vector3 catchForward;
    public Vector3 TargetForward
    {
        get
        {
            Vector3 finalForward;
            if (searchTarget != null && searchTarget.IsDead == false && searchTarget.UId == searchTargetUId)
            {
                finalForward = Vector3.Normalize(searchTarget.GetClosestPoint(CurPos) - CurPos);
            }
            else
            {
                finalForward = moveForward;
            }
            if (catchForward != finalForward)
            {
                DirtyForward = true;
                catchForward = finalForward;
            }
            return finalForward;
        }
    }

    private ECampType campType;
    public ECampType CampType => campType;

    private int campTypeInt;
    public int CampTypeInt => campTypeInt;

    private int otherCampTypeInt = -1;
    public int OtherCampTypeInt => otherCampTypeInt;

    private SoliderCfg soliderCfg;
    public SoliderCfg SoliderCfg => soliderCfg;

    private SkillLogicBase normalSkill;
    public SkillLogicBase NormalSkill => normalSkill;

    private List<SkillLogicBase> skillList = new List<SkillLogicBase>();

    public List<SkillLogicBase> SkillList => skillList;

    private StateMachine stateMachine;
    public StateMachine StateMachine => stateMachine;

    private BuffLogicMachine buffLogicMachine = new BuffLogicMachine();
    public BuffLogicMachine BuffLogicMachine => buffLogicMachine;

    public UnitView UnitView;

    public Vector3 CurPos
    {
        get
        {
            if(UnitType == EUnitType.Wall)
            {
                return UnitManager.Instance.GetWallCenter(CampType);
            }
            return Agenter.pos;
        }
    }

    public bool IsDead => Prop.Hp <= 0;

    public UnitLogicBase SearchTarget => searchTarget != null && searchTarget.IsDead == false && searchTarget.UId == searchTargetUId ? searchTarget : null;

    public UnitLogicBase RawSearchTarget => searchTarget != null && searchTarget.UId == searchTargetUId ? searchTarget : null;

    private int uid;
    public int UId => uid;

    private int index;
    public int Index => index;

    private int attackBuffValue;
    private float damageTakenBonus;
    private bool recycleIdQueued;
    private bool crossedBattleCenter;
    private bool isReinforcement;
    private long soldierHudGroupId;
    private Vector3 externalPullDirection;
    private float externalPullMultiplier;
    private float externalPullRemainTime;
    private Vector3 knockbackEnd;
    private float knockbackRemaining;
    public bool IsReinforcement => isReinforcement;
    public bool HasCrossedBattleCenter => crossedBattleCenter;
    public long SoldierHudGroupId => soldierHudGroupId;

    private float logicRatio = 1;
    // 感电单独控制行动，期间加减速仍正常计时，解除后保留剩余的速度修正。
    private bool electrocuted;
    private bool pausedStateThisFrame;

    private int heroKillCount;
    private int heroUnitKillCount;
    private const int KillNoticeInterval = 100;

    public int HeroKillCount => heroKillCount;
    public float PermanentAttack => Prop.PermanentAttack;
    public float Attack => Mathf.Max(0f, PermanentAttack + attackBuffValue);

    public int HeroMaxHp => Prop != null ? Prop.MaxHp : 0;

    public float LogicRatio
    {
        get
        {
            if (electrocuted || logicRatio <= 0f)
                return 0f;
            return logicRatio;
        }
    }

    private EUnitType eUnitType = EUnitType.Solider;
    public EUnitType UnitType => eUnitType;

    public UnitLogicBase(int cfgId, int uid, ECampType campType, Vector3 moveForward, int index, bool isReinforcement = false, BattlePlayer ownerPlayer = null)
    {
        this.index = index;
        this.uid = uid;

        this.campType = campType;
        this.campTypeInt = (int)campType;
        this.otherCampTypeInt = campType == ECampType.Blue ? (int)ECampType.Red : (int)ECampType.Blue;
        this.moveForward = Vector3.Normalize(moveForward);
        this.isReinforcement = isReinforcement;
        soldierHudGroupId = 0;

        this.ownerPlayer = ownerPlayer ?? BattlePlayerManager.Instance.GetCampPlayer(campType);
        soliderCfg = SoliderCfgConfig.Ins.SearchById(cfgId);
        initProp();
        initSkills();
    }

    /// <summary>复用单位时重新绑定本局玩家，清空旧武将的击杀记录与临时状态。</summary>
    public void CycleUse(int cfgId, int uid, Vector3 moveForward, bool isReinforcement = false, BattlePlayer ownerPlayer = null)
    {
        UnitView = null;
        buffLogicMachine.Die();
        soldierHudGroupId = 0;
        recycleIdQueued = false;
        crossedBattleCenter = false;
        this.uid = uid;
        this.moveForward = Vector3.Normalize(moveForward);
        searchTarget = null;
        searchTargetUId = -1;
        catchForward = Vector3.zero;
        DirtyForward = true;
        this.isReinforcement = isReinforcement;
        heroKillCount = heroUnitKillCount = 0;
        this.ownerPlayer = ownerPlayer ?? BattlePlayerManager.Instance.GetCampPlayer(campType);
        soliderCfg = SoliderCfgConfig.Ins.SearchById(cfgId);
        logicRatio = 1f;
        attackBuffValue = 0;
        damageTakenBonus = 0f;
        knockbackRemaining = 0f;
        externalPullDirection = Vector3.zero;
        externalPullMultiplier = 0f;
        externalPullRemainTime = 0f;
        initProp();
        initSkills();
    }

    public void InitStateMachine()
    {
        stateMachine = new StateMachine(this);
    }

    public void BindAgent(Nebukam.ORCA.Agent agenter)
    {
        this.agenter = agenter;
    }

    public void BindUnitView(UnitView unitView)
    {
        this.UnitView = unitView;
        if (SoliderCfg != null && SoliderCfg.atkAnimTime > 0f)
        {
            UnitView.ActionFlowComponent.SetActionAnimationLength(EActionType.attack, SoliderCfg.atkAnimTime);
        }
        UnitView.RefreshRankEffects(this);
        if (UnitFactory.IsHero(SoliderCfg.id))
        {
            GlobalEventManager.Instance?.RegisterHero(this);
        }
    }

    public void RecycleAfterDeathView()
    {
        ClearExternalPull();
        if (recycleIdQueued)
        {
            return;
        }
        if (UnitFactory.IsHero(SoliderCfg.id))
        {
            if (!IsDead)
            {
                return;
            }
            BattleHUDPanel.Instance?.RemoveHeroHud(this);

            UnitView = null;
            GlobalEventManager.Instance?.UnregisterHero(this);
            BattleHeroReviveManager.Instance?.ScheduleRevive(this);
            return;
        }
        else if (soldierHudGroupId > 0)
        {
            BattleHUDPanel.Instance?.RemoveSoldierFromGroup(soldierHudGroupId, this);
            soldierHudGroupId = 0;
        }
        recycleIdQueued = true;
        UnitFactory.RecycleId(CampType, Index, UnitFactory.IsHero(SoliderCfg.id), IsReinforcement);
    }

    /// <summary>士兵和武将各计一次百杀进度，城墙不计入。战场击杀不会改变玩家经验资产。</summary>
    public void RecordHeroKill(bool targetIsWall, bool targetIsHero)
    {
        if (SoliderCfg == null || !UnitFactory.IsHero(SoliderCfg.id) || IsDead)
        {
            return;
        }

        heroKillCount++;
        if (!targetIsWall)
        {
            heroUnitKillCount++;
            if (heroUnitKillCount % KillNoticeInterval == 0)
            {
                BattlePanel.Instance?.EnqueueHeroLevelUp(CampType, SoliderCfg.id, PlayerInfo, heroUnitKillCount);
            }
        }
    }

    /// <summary>按武将当前等级和星阶满血复活并重置临时状态。</summary>
    public void PrepareForRevive()
    {
        BuffLogicMachine.Die();
        int previousStar = prop.Star;
        initProp();
        SetSearchTarget(null);
        logicRatio = 1f;
        DirtyForward = true;
        crossedBattleCenter = false;
        knockbackRemaining = 0f;
        externalPullDirection = Vector3.zero;
        externalPullMultiplier = 0f;
        externalPullRemainTime = 0f;
        for (int i = 0; i < skillList.Count; i++) skillList[i]?.ClearBattleRuntime();
        if (previousStar != prop.Star)
            initSkills();
        InitStateMachine();
    }

    public void SetSoldierHudGroupId(long groupId)
    {
        soldierHudGroupId = groupId;
    }

    /// <summary>只更新已初始化状态机的单位，跳过清场后仍在等待复用的单位。</summary>
    public void UnitUpdate(float dt)
    {
        if (UnitType == EUnitType.Solider && stateMachine != null)
        {
            if (Agenter == null)
            {
                Debug.LogError("UnitLogicBase Agent missing.");
                return;
            }
            Taunt?.PrepareState();
            // 成对暂停状态更新和延迟结算，防止解除当帧使用上次的搜索结果。
            pausedStateThisFrame = electrocuted;
            if (!pausedStateThisFrame)
                stateMachine.UpdateState(dt);
            ApplyExternalPull(dt);
            if (buffLogicMachine != null)
            {
                buffLogicMachine.UpdateBuffMachine(dt);
            }
            if (skillList.Count > 0)
            {
                for(int i = 0; i < skillList.Count; i++)
                {
                    skillList[i].SkillUpdate(dt);
                }
            }

            BattleCenterStoneController.Instance?.CheckUnitCrossing(this);
        }
    }

    public void MarkCrossedBattleCenter()
    {
        crossedBattleCenter = true;
    }

    /// <summary>避让计算完成后执行状态结算、受击位移与战场边界修正。</summary>
    public void UnitLateUpdate(float dt)
    {
        if (UnitType == EUnitType.Solider && stateMachine != null)
        {
            // 其他单位可能在本帧普通更新结束后触发反击。
            Taunt?.PrepareState();
            if (!pausedStateThisFrame)
                stateMachine.LateUpdateState(dt);
            if (knockbackRemaining > 0f && !IsDead)
                AdvanceKnockback(dt);
            ClampAgentInsideRvoBorder();
            ClampAgentOutsideEnemyWall();
        }
    }

    /// <summary>按水平冲击向量确定落点，限制在战场与城墙前；再受击时从当前位置重新计算。</summary>
    public void StartKnockback(Vector3 offset, float duration)
    {
        Vector3 start = CurPos;
        Vector3 end = start + offset;
        if (offset.z != 0f)
        {
            var wall = UnitManager.Instance.GetWallLogic(offset.z > 0f ? ECampType.Blue : ECampType.Red);
            if (wall != null && !wall.IsDead)
            {
                float sign = Mathf.Sign(offset.z);
                float clearance = (wall.GetClosestPoint(start).z - start.z) * sign
                    - Prop.Radius - BattleDefine.SpawnUnitPadding;
                end.z = start.z + sign * Mathf.Clamp(clearance, 0f, Mathf.Abs(offset.z));
            }
        }
        knockbackEnd = RvoManager.Instance.ClampPositionInsideBorder(end, Prop.Radius);
        knockbackRemaining = duration;
    }

    /// <summary>按剩余时间的平方衰减位移，攻击停步或减速时也能击退，不修改寻路开关和攻速。</summary>
    private void AdvanceKnockback(float dt)
    {
        float remaining = Mathf.Max(0f, knockbackRemaining - dt);
        float ratio = remaining / knockbackRemaining;
        Agenter.pos = Vector3.Lerp(knockbackEnd, CurPos, ratio * ratio);
        Agenter.DirtyPos = true;
        knockbackRemaining = remaining;
    }

    private void ClampAgentInsideRvoBorder()
    {
        if (IsDead || Agenter == null || !Agenter.navigationEnabled)
        {
            return;
        }

        Vector3 clampedPosition = RvoManager.Instance.ClampPositionInsideBorder(Agenter.pos, Agenter.radiusObst);
        if ((clampedPosition - (Vector3)Agenter.pos).sqrMagnitude > 0.0001f)
        {
            Agenter.pos = clampedPosition;
            Agenter.velocity = Vector3.zero;
        }
    }

    private void ClampAgentOutsideEnemyWall()
    {
        if (IsDead || Agenter == null || !Agenter.navigationEnabled || UnitType == EUnitType.Wall)
        {
            return;
        }

        UnitLogicBase enemyWall = UnitManager.Instance.GetOtherWallLogic(CampType);
        if (enemyWall == null || enemyWall.IsDead)
        {
            return;
        }

        Vector3 wallCenter = UnitManager.Instance.GetWallCenter(enemyWall.CampType);
        Vector3 wallSize = UnitManager.Instance.GetWallSize();
        Vector3 wallForward = enemyWall.CampType == ECampType.Red ? Vector3.forward : Vector3.back;
        float expand = Mathf.Max(0f, Prop.Radius) + BattleDefine.SpawnUnitPadding;
        float minimumDepth = -(wallSize.z * 0.5f + expand);
        float currentDepth = Vector3.Dot(CurPos - wallCenter, wallForward);
        if (currentDepth >= minimumDepth)
        {
            return;
        }

        Vector3 safePosition = CurPos + wallForward * (minimumDepth - currentDepth);
        Agenter.pos = safePosition;
        Agenter.prefVelocity = Vector3.zero;
        Agenter.velocity = Vector3.zero;
    }

    /// <summary>按目标的易伤加成结算伤害，再判断致命伤、免死和反击，治疗不受易伤影响。</summary>
    public int ChangeHp(int damage, string dieType, Vector3 beHitPoint)
    {
        if (IsDead)
        {
            return 0;
        }

        bool isAttack = damage < 0;
        if (isAttack && damageTakenBonus > 0f)
        {
            double adjusted = System.Math.Round(damage * (1d + damageTakenBonus), System.MidpointRounding.AwayFromZero);
            damage = (int)System.Math.Max(-int.MaxValue, adjusted);
        }
        if (damage < 0 && Prop.Hp + damage <= 0)
        {
            TryTriggerBeforeDieSkill();
        }
        BuffLogicMachine.ModifyDamage(ref damage);
        int counterDamage = BuffLogicMachine.RecordDamage(damage, isAttack);
        Prop.ChangeHp(damage);
        if (IsDead && BuffLogicMachine.TryPreventDeath())
        {
            SetSearchTarget(null);
            return counterDamage;
        }
        if (IsDead)
        {
            ClearExternalPull();
        }
        if (UnitType == EUnitType.Wall)
        {

            if (UnitView != null)
            {
                UnitView.BeHitSlash(beHitPoint);
            }
            if (IsDead)
            {
                UnitManager.Instance.NotifyWallDestroyed(CampType);
            }

            return counterDamage;
        }

        if (UnitView != null)
        {
            UnitView.BeHitSlash();
        }
        if (IsDead && StateMachine != null)
            StateMachine.ChangeState(EStateTyep.Die, dieType, beHitPoint);

        return counterDamage;
    }

    public void KillNow(string dieType, Vector3 beHitPoint)
    {
        if (IsDead)
        {
            return;
        }

        Prop.ChangeHp(-Prop.Hp);
        SetSearchTarget(null);
        if (UnitView != null)
        {
            UnitView.BeHitSlash();
        }
        if (StateMachine != null)
        {
            StateMachine.ChangeState(EStateTyep.Die, dieType, beHitPoint);
        }
    }

    private bool TryTriggerBeforeDieSkill()
    {
        if (SkillList.Count == 0)
        {
            return false;
        }

        for (int i = 0; i < SkillList.Count; i++)
        {
            SkillLogicBase skill = SkillList[i];
            if (!skill.IsTriggerBeforeDie)
            {
                continue;
            }

            if (skill.TryTriggerBeforeDie())
            {
                return true;
            }
        }

        return false;
    }

    public void TriggerMoveStop()
    {
        Agenter.navigationEnabled = false;

        Agenter.prefVelocity = Vector3.zero;
        Agenter.velocity = Vector3.zero;
        Agenter.maxSpeed = 0;
    }

    public void TriggerMove()
    {
        RestoreAgentRadius();
        Agenter.navigationEnabled = true;
        Agenter.collisionEnabled = true;
    }

    /// <summary>传送时终止原有牵引和击退，避免单位被拉回旧位置。</summary>
    public void TeleportTo(Vector3 position, Vector3 forward)
    {
        if (Agenter == null)
        {
            return;
        }

        ClearExternalPull();
        knockbackRemaining = 0f;

        Vector3 flatForward = forward;
        flatForward.y = 0f;
        if (flatForward.sqrMagnitude <= 0.0001f)
        {
            flatForward = Vector3.forward;
        }
        flatForward.Normalize();

        Agenter.pos = position;
        Agenter.DirtyPos = true;
        Agenter.prefVelocity = flatForward * Prop.MaxSpeed * LogicRatio;
        Agenter.velocity = Agenter.prefVelocity;
        Agenter.navigationEnabled = true;
        Agenter.collisionEnabled = true;
        if (UnitView != null)
        {
            UnitView.SnapToPosition(position);
            UnitView.SetForwardForce(flatForward);
        }
    }

    public void SetCombatRadius()
    {
        float radius = Prop.Radius * Mathf.Clamp(RvoEscapeConfig.CombatRadiusScale, 0.1f, 1f);
        Agenter.radius = radius;
        Agenter.radiusObst = radius;
    }

    public void RestoreAgentRadius()
    {
        Agenter.radius = Prop.Radius;
        Agenter.radiusObst = Prop.Radius;
    }

    /// <summary>死亡时终止外力并移出避让系统，等待回收或复活。</summary>
    public void TriggerDie()
    {
        buffLogicMachine.Die();
        externalPullRemainTime = 0f;
        knockbackRemaining = 0f;

        RvoManager.Instance?.RemoveAgentImmediately(Agenter);
        Agenter.navigationEnabled = false;
        Agenter.collisionEnabled = false;
        Agenter.prefVelocity = Vector3.zero;
        Agenter.maxSpeed = 0;

        if (SoliderCfg != null && UnitFactory.IsHero(SoliderCfg.id))
        {
            Vector3 resetPosition = new Vector3(0f, -1000f, 0f);
            if (BattleEngine.Instance != null && BattleEngine.Instance.BornConfigIns != null)
            {
                resetPosition = BattleEngine.Instance.BornConfigIns.GetCityLogicPoint(CampType);
                resetPosition = RvoManager.Instance.ClampPositionInsideBorder(resetPosition, 0f);
            }

            Agenter.pos = resetPosition;
            Agenter.DirtyPos = true;
            Agenter.radius = 0f;
            Agenter.radiusObst = 0f;
            Agenter.prefVelocity = Vector3.zero;
            Agenter.velocity = Vector3.zero;
        }
    }

    public void AgentMoveForward()
    {
        AgentMoveForward(Vector3.zero);
    }

    public void AgentMoveForward(Vector3 lateralDirection)
    {
        float agentSpeed = Agenter.saveMaxSpeed * LogicRatio;
        Agenter.maxSpeed = agentSpeed;
        Vector3 forward = TargetForward;
        forward.y = 0f;
        forward.Normalize();
        if (lateralDirection.sqrMagnitude > 0.0001f)
        {
            lateralDirection.y = 0f;
            lateralDirection.Normalize();
            float lateralWeight = Mathf.Max(0f, RvoEscapeConfig.LateralWeight);
            Vector3 escapeForward = forward + lateralDirection * lateralWeight;
            if (Vector3.Dot(escapeForward, forward) <= 0.2f)
            {
                escapeForward = forward + lateralDirection;
            }
            forward = escapeForward.normalized;
        }
        Agenter.prefVelocity = forward * Prop.MaxSpeed * LogicRatio;
    }

    /// <summary>切换完全麻痹，立即停住已有速度，保留当前移动和攻击状态。</summary>
    public void SetElectrocuted(bool active)
    {
        electrocuted = active;
        if (agenter == null || !agenter.navigationEnabled)
            return;
        agenter.maxSpeed = agenter.saveMaxSpeed * LogicRatio;
        if (active)
        {
            agenter.prefVelocity = Vector3.zero;
            agenter.velocity = Vector3.zero;
        }
    }

    /// <summary>只允许存活的战斗单位附加或刷新状态。</summary>
    public bool AddBuff(int buffCfgId, float duration = -1f)
    {
        if (IsDead || UnitType != EUnitType.Solider)
        {
            return false;
        }

        return buffLogicMachine.AddBuff(this, buffCfgId, duration);
    }

    public void RefreshBuffColorBlink()
    {
        if (UnitView == null)
        {
            return;
        }

        bool showBlink = buffLogicMachine.HasBuffId(2) || buffLogicMachine.HasBuffId(4);
        UnitView.SetAttackBuffColor(showBlink);
    }

    public bool ReplaceBuff(int buffCfgId, float duration = -1f)
    {
        if (IsDead || UnitType != EUnitType.Solider)
        {
            return false;
        }

        BuffLogicBase buffLogic = BuffLogicFactory.Create(
            buffCfgId,
            this,
            buffLogicMachine);
        return buffLogicMachine.ReplaceBuff(buffLogic, duration);
    }

    public void ChangeLogicRatio(float addValue)
    {
        logicRatio += addValue;
    }

    public void ChangeAttackBuffValue(int value)
    {
        attackBuffValue += value;
    }

    /// <summary>在易伤状态生效和退出时更新受伤加成，避免每次受击查找状态。</summary>
    public void ChangeDamageTakenBonus(float value)
    {
        damageTakenBonus += value;
    }

    /// <summary>使用当前攻击力和技能配置的伤害倍率计算伤害，最后统一取整。</summary>
    public int GetAttackDamage(float skillDamageRate)
    {
        return Mathf.RoundToInt(Mathf.Max(0f, Attack * skillDamageRate));
    }

    /// <summary>嘲讽有效时锁定来源，避免普通索敌和城墙回退覆盖强制目标。</summary>
    public void SetSearchTarget(UnitLogicBase logic)
    {
        logic = TauntTarget ?? logic;
        searchTarget = logic;
        if (logic == null)
            searchTargetUId = -1;
        else
            searchTargetUId = logic.UId;
    }

    public void SetExternalPull(Vector3 direction, float speedMultiplier, float duration)
    {
        direction.y = 0f;
        if (direction.sqrMagnitude <= 0.0001f)
        {
            return;
        }

        externalPullDirection = direction.normalized;
        externalPullMultiplier = Mathf.Max(0f, speedMultiplier);
        externalPullRemainTime = Mathf.Max(externalPullRemainTime, duration);
    }

    public void ClearExternalPull()
    {
        externalPullDirection = Vector3.zero;
        externalPullMultiplier = 0f;
        externalPullRemainTime = 0f;
        if (Agenter == null || IsDead)
        {
            return;
        }

        Agenter.prefVelocity = Vector3.zero;
        Agenter.velocity = Vector3.zero;
        Agenter.maxSpeed = Agenter.saveMaxSpeed * LogicRatio;
    }

    private void ApplyExternalPull(float dt)
    {
        if (externalPullRemainTime <= 0f)
        {
            return;
        }

        externalPullRemainTime -= dt;
        if (externalPullRemainTime <= 0f || IsDead || Agenter == null)
        {
            externalPullRemainTime = 0f;
            externalPullMultiplier = 0f;
            if (Agenter != null && !IsDead)
            {
                Agenter.prefVelocity = Vector3.zero;
                Agenter.velocity = Vector3.zero;
                Agenter.maxSpeed = Agenter.saveMaxSpeed * LogicRatio;
            }
            return;
        }

        float effectiveSpeed = Agenter.saveMaxSpeed * externalPullMultiplier * LogicRatio;
        Agenter.navigationEnabled = true;
        Agenter.collisionEnabled = true;
        Agenter.maxSpeed = effectiveSpeed;
        Agenter.prefVelocity = externalPullDirection * effectiveSpeed;
    }

    public void SetMoveForward(Vector3 forward)
    {
        forward.y = 0f;
        if (forward.sqrMagnitude <= 0.0001f)
        {
            return;
        }

        moveForward = forward.normalized;
        catchForward = Vector3.zero;
        DirtyForward = true;
    }

    public void AgentMoveForward(Vector3 forward, float speedMultiplier)
    {
        if (Agenter == null)
        {
            return;
        }

        forward.y = 0f;
        if (forward.sqrMagnitude <= 0.0001f)
        {
            return;
        }

        forward.Normalize();
        float safeMultiplier = Mathf.Max(0f, speedMultiplier);
        float effectiveSpeed = Agenter.saveMaxSpeed * safeMultiplier * LogicRatio;
        Agenter.navigationEnabled = true;
        Agenter.collisionEnabled = true;
        Agenter.maxSpeed = effectiveSpeed;
        Agenter.prefVelocity = forward * effectiveSpeed;
    }

    public void SetUnitType(EUnitType unitType)
    {
        eUnitType = unitType;
    }

    public Vector3 GetClosestPoint(Vector3 attackerPosition)
    {
        if (UnitType != EUnitType.Wall)
        {
            return CurPos;
        }
        Vector3 wallCenter = UnitManager.Instance.GetWallCenter(CampType);
        Vector3 wallSize = UnitManager.Instance.GetWallSize();
        Vector3 point = new Vector3
        (
            Mathf.Clamp(
                attackerPosition.x,
                wallCenter.x - wallSize.x * 0.5f,
                wallCenter.x + wallSize.x * 0.5f
            ),
            attackerPosition.y,
            Mathf.Clamp(
                attackerPosition.z,
                wallCenter.z - wallSize.z * 0.5f,
                wallCenter.z + wallSize.z * 0.5f
            )
        );
        return point;
    }

    public bool IsTargetInAttackRange(
        UnitLogicBase target,
        float attackRange,
        float extraRange = 0f)
    {
        if (target == null || target.IsDead)
        {
            return false;
        }

        Vector3 targetPoint = target.GetClosestPoint(CurPos);
        Vector3 offset = targetPoint - CurPos;
        offset.y = 0f;

        float effectiveRange = Mathf.Max(0f, attackRange)
            + Mathf.Max(0f, Prop.Radius)
            + Mathf.Max(0f, extraRange);

        if (target.UnitType != EUnitType.Wall)
        {
            effectiveRange += Mathf.Max(0f, target.Prop.Radius);
        }

        return offset.sqrMagnitude <= effectiveRange * effectiveRange;
    }

    public bool IsTargetBlockedByEnemyWall(UnitLogicBase target)
    {
        if (target == null || target.IsDead || target.UnitType == EUnitType.Wall || target.CampType == CampType)
        {
            return false;
        }

        UnitLogicBase enemyWall = UnitManager.Instance.GetOtherWallLogic(CampType);
        if (enemyWall == null || enemyWall.IsDead)
        {
            return false;
        }

        Vector3 wallCenter = UnitManager.Instance.GetWallCenter(enemyWall.CampType);
        Vector3 wallSize = UnitManager.Instance.GetWallSize();
        float expand = Mathf.Max(0f, Prop.Radius) + BattleDefine.SpawnUnitPadding;
        float halfDepth = wallSize.z * 0.5f + expand;
        Vector3 wallForward = enemyWall.CampType == ECampType.Red ? Vector3.forward : Vector3.back;
        float targetDepth = Vector3.Dot(target.CurPos - wallCenter, wallForward);
        return targetDepth < -halfDepth;
    }

    /// <summary>仅在首次创建、对象池重新出场或复活时，按当前养成记录建立满血属性。</summary>
    private void initProp()
    {
        HeroProgress growth = BattleDefine.IsHeroConfig(soliderCfg)
            ? BattlePlayerManager.Instance.GetHero(ownerPlayer.UId, soliderCfg.id)
            : null;
        prop = new UnitProp(soliderCfg, growth);
    }

    /// <summary>从当前整星向下查找英雄大招，未配置、填零或找不到可用技能时沿用上一档。</summary>
    private SkillCfg ResolveStarSkill(SkillCfg baseSkill)
    {
        int[] ids = soliderCfg.starSkillIds;
        if (ids == null || baseSkill.normal == 1)
            return baseSkill;

        for (int i = Mathf.Min(prop.Star, ids.Length) - 1; i >= 0; i--)
        {
            if (ids[i] <= 0) continue;
            SkillCfg skill = SkillCfgConfig.Ins.SearchById(ids[i]);
            if (skill != null && skill.normal == 0)
                return skill;
        }
        return baseSkill;
    }

    /// <summary>按本次出场的星级替换英雄的第二个技能，保留普攻和共享配置中的原始技能列表。</summary>
    private void initSkills()
    {
        normalSkill = null;
        skillList.Clear();
        for (int i = 0; i < soliderCfg.skill.Length; i++)
        {
            SkillCfg skillCfg = SkillCfgConfig.Ins.SearchById(soliderCfg.skill[i]);
            if (skillCfg != null)
            {
                if (i == 1 && prop.Star > 0)
                    skillCfg = ResolveStarSkill(skillCfg);

                SkillLogicBase skill = SkillFactory.CreateSkillLogic(this, skillCfg);
                if (skill == null)
                {
                    continue;
                }

                if (skill.BNormalSkill)
                    normalSkill = skill;
                skillList.Add(skill);
            }
        }
    }
}
