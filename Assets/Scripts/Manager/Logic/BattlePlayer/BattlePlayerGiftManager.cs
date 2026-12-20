using System.Collections.Generic;
using UnityEngine;
using ZTools;

/// <summary>
/// 玩家送礼结算。按礼物表累计价值、召唤进度，并在凑够数量后招出对应阵营的士兵或英雄。
/// </summary>
public sealed class BattlePlayerGiftManager : Singleton<BattlePlayerGiftManager>
{
    private const int LuckyCubeGiftId = 1;
    private const int LuckyCubeMinGiftId = 2;
    private const int LuckyCubeMaxGiftId = 6;

    private readonly HashSet<string> recordedEventIds = new HashSet<string>();
    private readonly Dictionary<long, int> soldierProgressByKey = new Dictionary<long, int>();
    private readonly Dictionary<long, int> heroProgressByKey = new Dictionary<long, int>();
    private readonly HashSet<long> summonedHeroKeys = new HashSet<long>();

    /// <summary>清空本局的送礼去重和召唤进度。</summary>
    public void Reset()
    {
        recordedEventIds.Clear();
        soldierProgressByKey.Clear();
        heroProgressByKey.Clear();
        summonedHeroKeys.Clear();
    }

    /// <summary>按礼物表结算一次送礼：计入排行价值，并按蜀国、魏国 ID 召唤士兵和英雄。</summary>
    public void ApplyGift(BattlePlayer player, ECampType campType, int giftCfgId, int giftCount)
    {
        GiftCfg giftCfg = GiftCfgConfig.Ins.SearchById(giftCfgId);
        if (giftCfg == null)
        {
            return;
        }

        int count = giftCount > 0 ? giftCount : 1;
        RecordGift((ulong)player.UId, giftCfg.price, count, string.Empty);
        if (giftCfg.id == LuckyCubeGiftId)
        {
            ApplyLuckyCube(player, campType, count);
            return;
        }

        ApplySummon(player, campType, giftCfg, count);
    }

    /// <summary>幸运魔方每次随机变成 2 到 6 号礼物的召唤效果，价值仍按魔方本身计算。</summary>
    private void ApplyLuckyCube(BattlePlayer player, ECampType campType, int giftCount)
    {
        for (int i = 0; i < giftCount; i++)
        {
            int rolledGiftId = Random.Range(LuckyCubeMinGiftId, LuckyCubeMaxGiftId + 1);
            GiftCfg rolledGift = GiftCfgConfig.Ins.SearchById(rolledGiftId);
            if (rolledGift == null)
            {
                continue;
            }

            ApplySummon(player, campType, rolledGift, 1);
        }
    }

    /// <summary>把本次礼物数量累进士兵和英雄的召唤进度，凑够配置数量后出兵。</summary>
    private void ApplySummon(BattlePlayer player, ECampType campType, GiftCfg giftCfg, int giftCount)
    {
        if (BattleEngine.Instance == null || BattleEngine.Instance.IsBattleFinished)
        {
            return;
        }

        int soldierId = GetCampUnitId(giftCfg.callSoldierId, campType);
        if (soldierId > 0 && giftCfg.callSoldierCount > 0)
        {
            int soldierTimes = CollectSummonTimes(
                soldierProgressByKey,
                player.UId,
                giftCfg.id,
                giftCount,
                giftCfg.callSoldierNeedCount);
            if (soldierTimes > 0)
            {
                SummonUnits(player, campType, soldierId, soldierTimes * giftCfg.callSoldierCount, false);
            }
        }

        int heroId = GetCampUnitId(giftCfg.callHeroId, campType);
        long heroKey = MakeProgressKey(player.UId, giftCfg.id);
        if (heroId > 0)
        {
            int heroTimes = CollectSummonTimes(
                heroProgressByKey,
                player.UId,
                giftCfg.id,
                giftCount,
                giftCfg.callHeroNeedCount);
            // 每局第一份召唤武将，其余完整份数兑换碎片，零头继续由本局进度保存。
            if (heroTimes > 0 && summonedHeroKeys.Add(heroKey))
            {
                SummonUnits(player, campType, heroId, 1, true);
                heroTimes--;
            }
            if (heroTimes > 0)
            {
                player.AddHeroFragments(heroId, heroTimes);
            }
        }
    }

    /// <summary>累加某种礼物的进度，返回这次可以召唤的次数，余数留给下一次。</summary>
    private int CollectSummonTimes(
        Dictionary<long, int> progressByKey,
        int playerId,
        int giftCfgId,
        int giftCount,
        int needCount)
    {
        if (needCount <= 0)
        {
            return 0;
        }

        long key = MakeProgressKey(playerId, giftCfgId);
        progressByKey.TryGetValue(key, out int progress);
        progress += giftCount;
        int times = progress / needCount;
        progressByKey[key] = progress - times * needCount;
        return times;
    }

    /// <summary>读取逗号分隔的蜀国、魏国配置 ID。红方取蜀国，蓝方取魏国。</summary>
    private static int GetCampUnitId(string idText, ECampType campType)
    {
        if (string.IsNullOrEmpty(idText))
        {
            return 0;
        }

        string[] idParts = idText.Split(',');
        int index = campType == ECampType.Red ? 0 : 1;
        if (index >= idParts.Length)
        {
            return 0;
        }

        return int.TryParse(idParts[index].Trim(), out int unitId) ? unitId : 0;
    }

    /// <summary>创建召唤单位，并播放对应的召唤界面和视频。</summary>
    private void SummonUnits(BattlePlayer player, ECampType campType, int unitCfgId, int count, bool isHero)
    {
        if (BattleEngine.Instance == null || BattleEngine.Instance.IsBattleFinished || count <= 0)
        {
            return;
        }

        long soldierHudGroupId = isHero ? 0 : BattleDefine.AllocateSoldierHudGroupId();

        List<UnitLogicBase> createdUnits = BattleEngine.Instance.CreateUnit(unitCfgId, campType, count, player, soldierHudGroupId);
        SoliderCfg unitCfg = SoliderCfgConfig.Ins.SearchById(unitCfgId);
        if (isHero)
        {
            BattlePanel.Instance?.EnqueueHeroCall(campType, unitCfgId, player);
            CreateHeroHuds(createdUnits);
        }
        else
        {
            BattlePanel.Instance?.EnqueueSoldierCall(
                campType,
                unitCfgId,
                count,
                player,
                unitCfg != null ? unitCfg.headImg : string.Empty);
            if (soldierHudGroupId <= 0)
            {
                CreateSoldierHud(createdUnits, player);
            }
        }

        PlaySummonMovie(unitCfg, player);
    }

    /// <summary>给本次招出的英雄挂上头像血条。</summary>
    private static void CreateHeroHuds(List<UnitLogicBase> createdUnits)
    {
        if (createdUnits == null || BattleHUDPanel.Instance == null)
        {
            return;
        }

        for (int i = 0; i < createdUnits.Count; i++)
        {
            UnitLogicBase heroLogic = createdUnits[i];
            if (heroLogic == null || heroLogic.IsDead || heroLogic.SoliderCfg == null
                || !UnitFactory.IsHero(heroLogic.SoliderCfg.id))
            {
                continue;
            }

            BattleHUDPanel.Instance.CreateHeroHud(heroLogic);
        }
    }

    /// <summary>给本次招出的士兵挂上一组血条。</summary>
    private static void CreateSoldierHud(List<UnitLogicBase> createdUnits, BattlePlayer player)
    {
        if (createdUnits == null || createdUnits.Count == 0 || BattleHUDPanel.Instance == null)
        {
            return;
        }

        List<UnitLogicBase> soldierLogics = new List<UnitLogicBase>();
        for (int i = 0; i < createdUnits.Count; i++)
        {
            UnitLogicBase soldierLogic = createdUnits[i];
            if (soldierLogic == null || soldierLogic.IsDead || soldierLogic.SoliderCfg == null
                || UnitFactory.IsHero(soldierLogic.SoliderCfg.id))
            {
                continue;
            }

            soldierLogics.Add(soldierLogic);
        }

        if (soldierLogics.Count > 0)
        {
            BattleHUDPanel.Instance.CreateSoldierGroupHud(soldierLogics, player);
        }
    }

    /// <summary>播放单位配置里的召唤视频。</summary>
    private static void PlaySummonMovie(SoliderCfg unitCfg, BattlePlayer player)
    {
        if (unitCfg == null || string.IsNullOrEmpty(unitCfg.moviePath) || BattleMoviePanel.Instance == null)
        {
            return;
        }

        BattleMoviePanel.Instance.EnqueueSoldier(unitCfg.moviePath, unitCfg.movieDes, player);
    }

    /// <summary>把玩家和礼物编号合成召唤进度的键。</summary>
    private static long MakeProgressKey(int playerId, int giftCfgId)
    {
        return ((long)playerId << 32) + giftCfgId;
    }

    public void RecordGift(ulong playerId, long giftValue, int giftCount, string eventId)
    {
        if (!string.IsNullOrEmpty(eventId) && recordedEventIds.Contains(eventId))
        {
            return;
        }

        if (giftValue <= 0 || playerId > int.MaxValue)
        {
            return;
        }

        BattlePlayer player = BattlePlayerManager.Instance.GetPlayer((int)playerId);
        if (player == null)
        {
            return;
        }

        if (!string.IsNullOrEmpty(eventId))
        {
            recordedEventIds.Add(eventId);
        }

        int count = giftCount > 0 ? giftCount : 1;
        long total = giftValue * count;
        if (total > int.MaxValue)
        {
            total = int.MaxValue;
        }

        int amount = (int)total;
        player.AddGiftValue(amount);
        BattlePlayerManager.Instance.RecordRecharge(player, amount);
    }
}
