using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 战斗全局事件管理器。
/// 负责检测玩家拥有的英雄组合，并保证每名玩家每局战斗只触发一次同一典故。
/// </summary>
public sealed class GlobalEventManager : MonoBehaviour
{
    /// <summary>全局事件管理器单例。</summary>
    public static GlobalEventManager Instance { get; private set; }

    private readonly Dictionary<BattlePlayer, HashSet<int>> activeHeroIds = new Dictionary<BattlePlayer, HashSet<int>>();
    private readonly Dictionary<BattlePlayer, HashSet<int>> satisfiedEventIds = new Dictionary<BattlePlayer, HashSet<int>>();
    private bool battleStarted;

    /// <summary>初始化全局事件管理器单例。</summary>
    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
    }

    /// <summary>销毁时清理本局事件数据。</summary>
    private void OnDestroy()
    {
        ClearBattle();
        if (Instance == this) Instance = null;
    }

    /// <summary>标记战斗开始，并检查战斗开始前已创建的英雄组合。</summary>
    public void StartBattle()
    {
        battleStarted = true;
        CheckAllPlayers();
    }

    /// <summary>登记一个已创建或复活的英雄。</summary>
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

    /// <summary>移除一个死亡英雄的在场记录。</summary>
    public void UnregisterHero(UnitLogicBase heroLogic)
    {
        if (heroLogic == null || heroLogic.PlayerInfo == null || heroLogic.SoliderCfg == null) return;
        if (activeHeroIds.TryGetValue(heroLogic.PlayerInfo, out HashSet<int> ids))
        {
            ids.Remove(heroLogic.SoliderCfg.id);
            if (battleStarted) CheckPlayer(heroLogic.PlayerInfo);
        }
    }

    /// <summary>清理本局的英雄在场记录和已触发事件。</summary>
    public void ClearBattle()
    {
        battleStarted = false;
        activeHeroIds.Clear();
        satisfiedEventIds.Clear();
    }

    /// <summary>检查全部玩家当前的英雄组合。</summary>
    private void CheckAllPlayers()
    {
        foreach (BattlePlayer player in activeHeroIds.Keys) CheckPlayer(player);
    }

    /// <summary>检查指定玩家的典故组合状态，只在组合由不满足变为满足时触发。</summary>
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

    /// <summary>判断玩家是否拥有配置中的全部英雄。</summary>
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

    /// <summary>播放典故入场视频，事件名称使用配置中的 des。</summary>
    private void PlayEventMovie(BattlePlayer player, GlobalEvent cfg)
    {
        if (string.IsNullOrEmpty(cfg.moviePath) || BattleMoviePanel.Instance == null)
        {
            return;
        }

        BattleMoviePanel.Instance.EnqueueEvent(cfg.moviePath, cfg.des, player);
    }

    /// <summary>将典故配置的增益 Buff 应用到当前战场所有存活士兵。</summary>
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
