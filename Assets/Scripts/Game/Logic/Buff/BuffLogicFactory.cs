using UnityEngine;

public static class BuffLogicFactory
{

    /// <summary>按配置创建状态，仅为嘲讽等需要目标来源的状态绑定来源单位。</summary>
    public static BuffLogicBase Create(
        int buffCfgId,
        UnitLogicBase unitLogic,
        BuffLogicMachine buffLogicMachine,
        UnitLogicBase source = null)
    {
        BuffCfg buffCfg = BuffCfgConfig.Ins.SearchById(buffCfgId);
        if (buffCfg == null)
        {
            Debug.LogError($"Buff配置不存在，BuffId={buffCfgId}");
            return null;
        }

        BuffDefine.EBuffType buffType = (BuffDefine.EBuffType)buffCfg.tyep;
        switch (buffType)
        {
            case BuffDefine.EBuffType.Freeze:
                return new IceBuffLogic(unitLogic, buffLogicMachine, buffCfgId);
            case BuffDefine.EBuffType.AddAtk:
                return new AttackBuffLogic(unitLogic, buffLogicMachine, buffCfgId);
            case BuffDefine.EBuffType.Paralysis:
                return new ParalysisBuffLogic(unitLogic, buffLogicMachine, buffCfgId);
            case BuffDefine.EBuffType.SpeedUp:
                return new SpeedUpBuffLogic(unitLogic, buffLogicMachine, buffCfgId);
            case BuffDefine.EBuffType.DeathSave:
                return new DeathSaveBuffLogic(unitLogic, buffLogicMachine, buffCfgId);
            case BuffDefine.EBuffType.LastStand:
                return new LastStandBuffLogic(unitLogic, buffLogicMachine, buffCfgId);
            case BuffDefine.EBuffType.CounterSpiral:
                return new CounterSpiralBuffLogic(unitLogic, buffLogicMachine, buffCfgId);
            case BuffDefine.EBuffType.Taunt:
                return TauntBuffLogic.CanApply(unitLogic, source)
                    ? new TauntBuffLogic(unitLogic, buffLogicMachine, buffCfgId, source) : null;
            case BuffDefine.EBuffType.Vulnerability:
                return new VulnerabilityBuffLogic(unitLogic, buffLogicMachine, buffCfgId);
            case BuffDefine.EBuffType.CallSoldier:
                return new CallSoldierBuffLogic(unitLogic, buffLogicMachine, buffCfgId);
            default:
                Debug.LogError($"未实现的Buff类型，BuffId={buffCfgId}，Type={buffCfg.tyep}");
                return null;
        }
    }
}
