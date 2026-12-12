using System.Collections.Generic;
using UnityEngine;

public sealed class BattleHeroReviveManager : MonoBehaviour
{

    public static BattleHeroReviveManager Instance { get; private set; }

    private const float HeroReviveSeconds = 60f;

    private static readonly Vector3 DeadHeroSafePosition = new Vector3(0f, -1000f, 0f);

    private sealed class ReviveEntry
    {
        public UnitLogicBase Hero;
        public float RemainSeconds;
    }

    private readonly List<ReviveEntry> entries = new List<ReviveEntry>();

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
    }

    private void OnDestroy()
    {
        entries.Clear();
        if (Instance == this) Instance = null;
    }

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

    public void ClearBattle()
    {
        entries.Clear();
    }

    public void RestartBattle()
    {
        entries.Clear();
    }

    private void ReviveHero(UnitLogicBase heroLogic)
    {
        if (heroLogic == null || heroLogic.SoliderCfg == null || !heroLogic.IsDead) return;
        if (BattleEngine.Instance == null || BattleEngine.Instance.IsBattleFinished) return;

        Vector3 forward = BattleEngine.Instance.BornConfigIns.GetForward(heroLogic.CampType);
        Vector3 position = BattleEngine.Instance.GetHeroCreatePoint(heroLogic.CampType, forward, heroLogic.Prop.Radius);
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

