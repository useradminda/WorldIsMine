using System.Collections.Generic;
using UnityEngine;

/// <summary>英雄重生管理器，负责保留英雄逻辑对象、隐藏死亡表现并按统一时间重新创建英雄。</summary>
public sealed class BattleHeroReviveManager : MonoBehaviour
{
    /// <summary>当前场景中的英雄重生管理器实例。</summary>
    public static BattleHeroReviveManager Instance { get; private set; }
    /// <summary>全局英雄重生时间，单位为秒。</summary>
    private const float HeroReviveSeconds = 40f;
    // 死亡英雄不再参与战场效果，Agent 坐标移到场景外的安全点，避免黑洞等持续效果牵引重生对象。
    private static readonly Vector3 DeadHeroSafePosition = new Vector3(0f, -1000f, 0f);

    private sealed class ReviveEntry
    {
        public UnitLogicBase Hero;
        public float RemainSeconds;
    }

    private readonly List<ReviveEntry> entries = new List<ReviveEntry>();

    /// <summary>初始化英雄重生管理器单例。</summary>
    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
    }

    /// <summary>销毁时清理单例和重生队列。</summary>
    private void OnDestroy()
    {
        entries.Clear();
        if (Instance == this) Instance = null;
    }

    /// <summary>登记一个死亡英雄，开始计算重生时间。</summary>
    public void ScheduleRevive(UnitLogicBase heroLogic)
    {
        if (heroLogic == null || heroLogic.SoliderCfg == null
            || !UnitFactory.IsHero(heroLogic.SoliderCfg.id) || !heroLogic.IsDead) return;
        for (int i = 0; i < entries.Count; i++)
        {
            if (entries[i].Hero == heroLogic) return;
        }

        DisableHeroAgent(heroLogic);
        entries.Add(new ReviveEntry { Hero = heroLogic, RemainSeconds = HeroReviveSeconds });
        BattlePanel.Instance?.EnqueueHeroLive(heroLogic.CampType, heroLogic.SoliderCfg.id, heroLogic.PlayerInfo, false, HeroReviveSeconds);
    }

    /// <summary>推进所有待重生英雄的倒计时。</summary>
    public void ManagerUpdate(float deltaTime)
    {
        for (int i = entries.Count - 1; i >= 0; i--)
        {
            ReviveEntry entry = entries[i];
            if (entry.Hero == null)
            {
                entries.RemoveAt(i);
                continue;
            }

            if (!entry.Hero.IsDead)
            {
                entries.RemoveAt(i);
                continue;
            }

            entry.RemainSeconds -= Mathf.Max(0f, deltaTime);
            if (entry.RemainSeconds <= 0f)
            {
                ReviveHero(entry.Hero);
                entries.RemoveAt(i);
            }
        }
    }

    /// <summary>清理战斗结束时所有待重生英雄和管理器状态。</summary>
    public void ClearBattle()
    {
        entries.Clear();
    }

    /// <summary>重新开始战斗时清空上一局的重生倒计时。</summary>
    public void RestartBattle()
    {
        entries.Clear();
    }

    /// <summary>恢复英雄血量、技能、Agent、View 和战斗状态。</summary>
    private void ReviveHero(UnitLogicBase heroLogic)
    {
        if (heroLogic == null || heroLogic.SoliderCfg == null || !heroLogic.IsDead) return;
        if (BattleEngine.Instance == null || BattleEngine.Instance.IsBattleFinished) return;

        Vector3 forward = BattleEngine.Instance.BornConfigIns.GetForward(heroLogic.CampType);
        Vector3 position = BattleEngine.Instance.BornConfigIns.GetCityLogicPoint(heroLogic.CampType);
        position = RvoManager.Instance.ClampPositionInsideBorder(position, heroLogic.Prop.Radius);
        heroLogic.PrepareForRevive();

        if (heroLogic.Agenter != null)
        {
            heroLogic.Agenter.radius = heroLogic.Prop.Radius;
            heroLogic.Agenter.radiusObst = heroLogic.Prop.Radius;
            heroLogic.Agenter.maxSpeed = heroLogic.Prop.MaxSpeed;
            heroLogic.Agenter.saveMaxSpeed = heroLogic.Prop.MaxSpeed;
            RvoManager.Instance.AddAgentImmediately(heroLogic.Agenter);
        }

        heroLogic.TeleportTo(position, forward);
        // 重生落点只负责设置位置和朝向，避免沿用 TeleportTo 写入的旧移动速度造成首帧平移。
        heroLogic.Agenter.prefVelocity = Vector3.zero;
        heroLogic.Agenter.velocity = Vector3.zero;

        UnitView unitView = UnitViewFactory.CreateUnitView(
            heroLogic.SoliderCfg.prefab, position, forward, heroLogic);
        UnitViewManager.Instance.AddUnitViewImmediately(unitView, true);
        heroLogic.BindUnitView(unitView);
        BattleHUDPanel.Instance?.CreateHeroHud(heroLogic);
        heroLogic.StateMachine.ChangeState(EStateTyep.Move);
        unitView.SnapToPosition(position);
        BattlePanel.Instance?.EnqueueHeroLive(heroLogic.CampType, heroLogic.SoliderCfg.id, heroLogic.PlayerInfo, true, 0f);
    }

    /// <summary>禁用死亡英雄的导航和碰撞，避免隐藏英雄继续参与 RVO。</summary>
    private void DisableHeroAgent(UnitLogicBase heroLogic)
    {
        if (heroLogic.Agenter == null) return;
        heroLogic.Agenter.navigationEnabled = false;
        heroLogic.Agenter.collisionEnabled = false;
        heroLogic.Agenter.prefVelocity = Vector3.zero;
        heroLogic.Agenter.velocity = Vector3.zero;
        heroLogic.Agenter.maxSpeed = 0f;
        heroLogic.Agenter.radius = 0f;
        heroLogic.Agenter.radiusObst = 0f;
        heroLogic.Agenter.pos = DeadHeroSafePosition;
        heroLogic.Agenter.DirtyPos = true;
    }
}

