using System.Collections.Generic;
using UnityEngine;

public static class FlyObjectFactory
{
    /// <summary>按配置创建并登记飞行器，传入本次施法的目标和伤害快照。</summary>
    public static FlyObjectLogicBase CreateFlyObjectLogic(
        int flyObjectCfgId,
        Vector3 oriPos,
        Vector3 tarPos,
        UnitLogicBase atkUnitLogic,
        List<UnitLogicBase> targetLogicList,
        UnitLogicBase searchTargetLogic,
        SkillLogicBase skillLogic,
        int attackDamage)
    {
        FlyObjectCfg flyObjectCfg = FlyObjectCfgConfig.Ins.SearchById(flyObjectCfgId);
        if (flyObjectCfg == null)
        {
            Debug.LogError($"Fly object config not found. FlyObjectCfgId={flyObjectCfgId}");
            return null;
        }

        FlyObjectLogicBase flyObjectLogic = CreateFlyObjectLogic(flyObjectCfg.flyType);
        int flyUIndex = FlyObjectManager.Instance.AddFlyUnitImmediately(flyObjectLogic);
        flyObjectLogic.SetFlyObjectInfo(
            flyObjectCfg,
            oriPos,
            tarPos,
            atkUnitLogic,
            targetLogicList,
            searchTargetLogic,
            skillLogic,
            attackDamage,
            flyUIndex);
        return flyObjectLogic;
    }

    /// <summary>根据飞行器表的类型选择轨迹和命中逻辑。</summary>
    private static FlyObjectLogicBase CreateFlyObjectLogic(string flyType)
    {
        switch (flyType)
        {
            case "arrow":
                return new ArrowFlyObject();
            case "area":
                return new AreaFlyObject();
            case "stone":
                return new StoneFlyObject();
            case "line":
                return new LineFlyObject();
            case "boomerang":
                return new BoomerangFlyObject();
            case "lineRender":
                return new LineRenderFlyObject();
            case "jumpArrow":
                return new JumpArrowFlyObject();
            case "globalStone":
                return new GlobalStoneFlyObject();
            case "globalWood":
                return new GlobalWoodFlyObject();
            case "globalArrow":
                return new GlobalArrowFlyObject();
            case "areaRandom":
                return new AreaRandomFlyObject();
            case "aroundArea":
                return new AroundAreaFlyObject();
            case "createWall":
                return new CreateWallFlyObject();
            case "createCircle":
                return new CreateCircleFlyObject();
            case "pointToPoint":
                return new PointToPointFlyObject();
            case "blackHall":
                return new BlackHallFlyObject();
            case "translateArea":
                return new TranslateAreaFlyObject();
            case "swordSpecial":
                return new SwordSpecialFlyObject();
            default:
                Debug.LogWarning($"Unknown fly object type '{flyType}', using base fly object logic.");
                return new FlyObjectLogicBase();
        }
    }
}

