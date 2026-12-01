/// <summary>
/// 创建士兵 Buff 的占位逻辑。
/// 实际召唤参数由死亡前技能的 skillParam 读取，Buff 用于标记该死亡前技能的用途。
/// </summary>
public class CallSoldierBuffLogic : BuffLogicBase
{
    /// <summary>
    /// 创建创建士兵 Buff 实例。
    /// </summary>
    public CallSoldierBuffLogic(UnitLogicBase unitLogic, BuffLogicMachine buffLogicMachine, int cfgId)
        : base(unitLogic, buffLogicMachine, cfgId)
    {
    }

    /// <summary>
    /// 进入 Buff 时保留标记，召唤由死亡前技能统一执行。
    /// </summary>
    public override void Enter()
    {
    }

    /// <summary>
    /// 离开 Buff 时清理标记，不修改单位属性。
    /// </summary>
    public override void Exit()
    {
    }
}
