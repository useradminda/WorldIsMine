
using Nebukam;
using Nebukam.ORCA;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SocialPlatforms;

public static class UnitFactory
{
    /// <summary>单个阵营允许同时存在的最大士兵数量。</summary>
    public const int MaxActiveUnitCountPerCamp = 3000;
    private static int blueUId = 0;
    private static int redUId = 0;

    private static int redFreeCount = 0;
    private static List<int> redFreeIndexList = new List<int>();

    private static int blueFreeCount = 0;
    private static List<int> blueFreeIndexList = new List<int>();

    private static int redActiveCount = 0;
    private static int blueActiveCount = 0;

    /// <summary>
    /// 重置单位循环池、UID和活动数量，为下一场战斗重新建立可复用索引。
    /// </summary>
    public static void ResetRuntimeState(List<UnitLogicBase> unitList)
    {
        redFreeIndexList.Clear();
        blueFreeIndexList.Clear();
        redFreeCount = 0;
        blueFreeCount = 0;
        redActiveCount = 0;
        blueActiveCount = 0;
        redUId = 0;
        blueUId = 0;

        if (unitList == null)
        {
            return;
        }

        for (int i = 0; i < unitList.Count; i++)
        {
            UnitLogicBase unitLogic = unitList[i];
            if (unitLogic == null || unitLogic.UnitType == EUnitType.Wall)
            {
                continue;
            }

            if (unitLogic.CampType == ECampType.Red)
            {
                redFreeIndexList.Add(i);
                redFreeCount++;
            }
            else
            {
                blueFreeIndexList.Add(i);
                blueFreeCount++;
            }
        }
    }

    public static int GetActiveCount(ECampType campType)
    {
        return campType == ECampType.Red ? redActiveCount : blueActiveCount;
    }

    public static bool IsHero(int cfgId)
    {
        SoliderCfg soliderCfg = SoliderCfgConfig.Ins.SearchById(cfgId);
        return soliderCfg != null && soliderCfg.unitType == 101;
    }

    public static bool CanCreateUnit(int cfgId, ECampType campType, bool isReinforcement = false)
    {
        if (IsHero(cfgId) || isReinforcement)
        {
            return true;
        }

        return GetActiveCount(campType) < MaxActiveUnitCountPerCamp;
    }

    public static bool CanCreateUnitGroup(int cfgId, ECampType campType, int count, bool isReinforcement = false)
    {
        if (count <= 0 || IsHero(cfgId) || isReinforcement)
        {
            return count > 0;
        }

        return GetCreatableUnitCount(cfgId, campType, count, isReinforcement) >= count;
    }

    public static int GetCreatableUnitCount(int cfgId, ECampType campType, int requestedCount, bool isReinforcement = false)
    {
        if (requestedCount <= 0)
        {
            return 0;
        }

        if (IsHero(cfgId) || isReinforcement)
        {
            return requestedCount;
        }

        int totalRemaining = Mathf.Max(0, MaxActiveUnitCountPerCamp - GetActiveCount(campType));
        return Mathf.Min(requestedCount, totalRemaining);
    }

    // 创建一个单位
    public static UnitLogicBase CreateUnit(
        int cfgId,
        Vector3 moveForward,
        ECampType campType, int index,
        bool isReinforcement = false,
        BattlePlayer ownerPlayer = null)
    {
        if (!CanCreateUnit(cfgId, campType, isReinforcement))
        {
            return null;
        }

        if (!IsHero(cfgId))
        {
            if (!isReinforcement)
            {
                AddActiveCount(campType);
            }
        }
        UnitLogicBase unit = new UnitLogicBase(cfgId, getUId(campType), campType, moveForward, index, isReinforcement, ownerPlayer);
        return unit;
    }

    // 获取UnitCatch
    public static UnitLogicBase GetUnitCatch(int cfgId,
        Vector3 bornPoint,
        Vector3 moveForward,
        ECampType campType,
        bool isReinforcement = false,
        BattlePlayer ownerPlayer = null)
    {
        if (!CanCreateUnit(cfgId, campType, isReinforcement))
        {
            return null;
        }

        int unitIndex = GetRecycleId(campType);
        if (unitIndex == -1)
        {
            return null;

        }
        UnitLogicBase unit = UnitManager.Instance.UnitList[unitIndex];
        if (!IsHero(cfgId))
        {
            if (!isReinforcement)
            {
                AddActiveCount(campType);
            }
        }
        unit.CycleUse(cfgId, getUId(campType), moveForward, isReinforcement, ownerPlayer);
        // 复用逻辑对象时先停用 Agent，避免 RVO 在出生位置重置过程中继续使用死亡位置。
        unit.Agenter.navigationEnabled = false;
        unit.Agenter.collisionEnabled = false;
        unit.Agenter.pos = bornPoint;
        unit.Agenter.DirtyPos = true;
        unit.Agenter.prefVelocity = moveForward;
        unit.Agenter.velocity = Vector3.zero;
        unit.Agenter.radius = unit.Prop.Radius;
        unit.Agenter.radiusObst = unit.Prop.Radius;
        unit.Agenter.maxNeighbors = 20;
        unit.Agenter.timeHorizon = 0.3f; /// 0.1f;   // 距离其他代理检查
        unit.Agenter.timeHorizonObst = RvoEscapeConfig.ObstacleTimeHorizon;
        unit.Agenter.saveMaxSpeed = unit.Prop.MaxSpeed;
        unit.Agenter.maxSpeed = unit.Prop.MaxSpeed;
        SetAgentLayers(unit.Agenter, unit.SoliderCfg.myLayer, unit.SoliderCfg.ignoreLayer);
        unit.Agenter.DirtyPos = true;
        unit.Agenter.navigationEnabled = true;
        unit.Agenter.collisionEnabled = true;
        return unit;
    }

    // 创建一个RVO智能体
    public static Agent  CreateAgent(Vector3 bornPoint, Vector3 forward, float radius, float maxSpeed, int myLayer, int[] ignoreLayers)
    {
        Agent agent = Pool.Rent<Agent>();
        agent.pos = bornPoint;
        agent.prefVelocity = forward;
        agent.velocity = forward;
        agent.radius = radius;
        agent.radiusObst = radius;
        agent.maxNeighbors = 20;
        agent.timeHorizon = 0.3f; //0.1f;   // 距离其他代理检查
        agent.timeHorizonObst = RvoEscapeConfig.ObstacleTimeHorizon;
        agent.saveMaxSpeed = maxSpeed;
        agent.maxSpeed = maxSpeed;
        SetAgentLayers(agent, myLayer, ignoreLayers);
        return agent;
    }

    // 根据单位配置设置RVO占用层和忽略层，忽略层为0时不忽略任何层。
    private static void SetAgentLayers(Agent agent, int myLayer, int[] ignoreLayers)
    {
        agent.layerOccupation = ConvertConfigLayer(myLayer);
        agent.layerIgnore = ORCALayer.NONE;
        if (ignoreLayers == null)
        {
            return;
        }
        for (int i = 0; i < ignoreLayers.Length; i++)
        {
            agent.layerIgnore |= ConvertConfigLayer(ignoreLayers[i]);
        }
    }

    // 表格使用从1开始的层编号，转换成ORCA需要的位掩码；0表示不占用或不忽略任何层。
    private static ORCALayer ConvertConfigLayer(int configLayer)
    {
        if (configLayer <= 0 || configLayer > 31)
        {
            return ORCALayer.NONE;
        }

        return (ORCALayer)(1 << (configLayer - 1));
    }

    public static UnitLogicBase CreateWall(ECampType campType)
    {
        int wallCfgId = campType == ECampType.Red ? 10001 : 20001;
        int uid = 999999;
        int index = uid;
        if(campType == ECampType.Blue)
        {
            uid -= 1;
            index = uid;
        }
        UnitLogicBase unit = new UnitLogicBase(wallCfgId, uid, campType, Vector3.zero, index);
        unit.SetUnitType(EUnitType.Wall);
        return unit;
    }

    /// <summary>
    /// 创建阵营玩家逻辑对象。玩家逻辑不计入士兵数量，也不加入Agent和地图搜索。
    /// </summary>
    public static UnitLogicBase CreatePlayerLogic(ECampType campType)
    {
        int cfgId = campType == ECampType.Red ? 30001 : 30002;
        int uid = campType == ECampType.Red ? 30001 : 30002;
        int index = campType == ECampType.Red ? -1 : -2;
        return new UnitLogicBase(cfgId, uid, campType, Vector3.zero, index);
    }

    // 移除
    public static void RemoveFlyObjectLogic(FlyObjectLogicBase flyObjectLogic)
    {
        FlyObjectManager.Instance.RemoveFlyUnitImmediately(flyObjectLogic);
    }

    // 回收UnitIndex
    public static void RecycleId(ECampType campType, int recycleUnitIndex, bool isHero, bool isReinforcement = false)
    {
        if (!isHero && !isReinforcement)
        {
            RemoveActiveCount(campType);
        }
        if (campType == ECampType.Red)
        {
            redFreeCount = redFreeCount + 1;
            redFreeIndexList.Add(recycleUnitIndex);
        }
        else if (campType == ECampType.Blue)
        {
            blueFreeCount = blueFreeCount + 1;
            blueFreeIndexList.Add(recycleUnitIndex);
        }
    }

    // 获取回收的UnitIndex
    public static int GetRecycleId(ECampType campType)
    {
        if (campType == ECampType.Red)
        {
            if (redFreeCount > 0)
            {
                int removeIndex = redFreeCount - 1;
                int unitIndex = redFreeIndexList[removeIndex];
                redFreeIndexList.RemoveAt(removeIndex);
                redFreeCount = redFreeCount - 1;
                return unitIndex;
            }
        }
        else if (campType == ECampType.Blue)
        {
            if (blueFreeCount > 0)
            {
                int removeIndex = blueFreeCount - 1;
                int unitIndex = blueFreeIndexList[removeIndex];
                blueFreeIndexList.RemoveAt(removeIndex);
                blueFreeCount = blueFreeCount - 1;
                return unitIndex;
            }
        }
        return -1;
    }

    private static int getUId(ECampType campType)
    {
        if(campType == ECampType.Red)
        {
            return ++redUId;
        }
        return ++blueUId;
    }

    private static void AddActiveCount(ECampType campType)
    {
        if (campType == ECampType.Red)
        {
            redActiveCount++;
        }
        else
        {
            blueActiveCount++;
        }
    }

    private static void RemoveActiveCount(ECampType campType)
    {
        if (campType == ECampType.Red)
        {
            redActiveCount = Mathf.Max(0, redActiveCount - 1);
        }
        else
        {
            blueActiveCount = Mathf.Max(0, blueActiveCount - 1);
        }
    }

}
