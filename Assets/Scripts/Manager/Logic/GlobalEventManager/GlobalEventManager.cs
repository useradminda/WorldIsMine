using System;
using System.Collections.Generic;
using UnityEngine;

public sealed class GlobalEventManager : MonoBehaviour
{

    public static GlobalEventManager Instance { get; private set; }

    private readonly Dictionary<BattlePlayer, HashSet<int>> activeHeroIds = new Dictionary<BattlePlayer, HashSet<int>>();
    private readonly Dictionary<BattlePlayer, HashSet<int>> satisfiedEventIds = new Dictionary<BattlePlayer, HashSet<int>>();
    private bool battleStarted;

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
    }

    private void OnDestroy()
    {
        ClearBattle();
        if (Instance == this) Instance = null;
    }

    public void StartBattle()
    {
        battleStarted = true;
        CheckAllPlayers();
    }

    public void RegisterHero(UnitLogicBase heroLogic)
    {
        if (heroLogic == null || heroLogic.PlayerInfo == null || heroLogic.SoliderCfg == null
            || !UnitFactory.IsHero(heroLogic.SoliderCfg.id)) return;

        BattlePlayer player = heroLogic.PlayerInfo;
        if (!activeHeroIds.TryGetValue(player, out HashSet<int> ids))
        {
            ids = new HashSet<int>();
            activeHeroIds[player] = ids;
        }
        ids.Add(heroLogic.SoliderCfg.id);
        if (battleStarted) CheckPlayer(player);
    }

    public void UnregisterHero(UnitLogicBase heroLogic)
    {
        if (heroLogic == null || heroLogic.PlayerInfo == null || heroLogic.SoliderCfg == null) return;
        if (activeHeroIds.TryGetValue(heroLogic.PlayerInfo, out HashSet<int> ids))
        {
            ids.Remove(heroLogic.SoliderCfg.id);
            if (battleStarted) CheckPlayer(heroLogic.PlayerInfo);
        }
    }

    public void ClearBattle()
    {
        battleStarted = false;
        activeHeroIds.Clear();
        satisfiedEventIds.Clear();
    }

    private void CheckAllPlayers()
    {
        foreach (BattlePlayer player in activeHeroIds.Keys) CheckPlayer(player);
    }

    private void CheckPlayer(BattlePlayer player)
    {
        if (!activeHeroIds.TryGetValue(player, out HashSet<int> activeIds)) return;
        if (!satisfiedEventIds.TryGetValue(player, out HashSet<int> satisfiedIds))
        {
            satisfiedIds = new HashSet<int>();
            satisfiedEventIds[player] = satisfiedIds;
        }

        foreach (GlobalEvent cfg in GlobalEventConfig.Ins.ConfigDataList)
        {
            bool isSatisfied = ContainsAllHeroes(activeIds, cfg.heroIds);
            if (!isSatisfied)
            {
                satisfiedIds.Remove(cfg.eventId);
                continue;
            }

            if (satisfiedIds.Add(cfg.eventId))
            {
                ApplyEventBuff(player, cfg);
                PlayEventMovie(player, cfg);
            }
        }
    }

    private bool ContainsAllHeroes(HashSet<int> activeIds, string heroIds)
    {
        if (string.IsNullOrWhiteSpace(heroIds)) return false;
        string[] values = heroIds.Split(',');
        for (int i = 0; i < values.Length; i++)
        {
            if (!int.TryParse(values[i].Trim(), out int heroId) || !activeIds.Contains(heroId)) return false;
        }
        return true;
    }

    private void PlayEventMovie(BattlePlayer player, GlobalEvent cfg)
    {
        if (string.IsNullOrEmpty(cfg.moviePath) || BattleMoviePanel.Instance == null)
        {
            return;
        }

        BattleMoviePanel.Instance.EnqueueEvent(cfg.moviePath, cfg.movieDes, player);
    }

    private void ApplyEventBuff(BattlePlayer player, GlobalEvent cfg)
    {
        if (cfg.buffId == null || player == null || player.FormationInfo == null) return;
        var units = UnitManager.Instance.UnitList;
        for (int i = 0; i < units.Count; i++)
        {
            UnitLogicBase unit = units[i];
            if (unit == null || unit.SoliderCfg == null || unit.IsDead || unit.UnitType == EUnitType.Wall
                || UnitFactory.IsHero(unit.SoliderCfg.id) || unit.CampType != player.FormationInfo.CampType) continue;

            for (int buffIndex = 0; buffIndex < cfg.buffId.Length; buffIndex++)
            {
                int buffId = cfg.buffId[buffIndex];
                if (buffId > 0)
                {
                    unit.ReplaceBuff(buffId, cfg.buffDuration);
                }
            }
        }
    }
}
