using System.Globalization;
using UnityEngine;

/// <summary>处理麻痹和锁定。感电状态的电弧与状态共用生命周期。</summary>
public class ParalysisBuffLogic : BuffLogicBase
{
    private GameObject electricEffect;
    private Transform batchTarget;
    private readonly bool isElectric;
    // 大量单位同帧命中时复用同一组参数，避免每个状态都拆分字符串。
    private static string cachedParam;
    private static float cachedRadius;
    private static int cachedChance;
    private bool secondary;
    private bool active;
    private int ownerId;
    internal int SearchRequest { get; set; }
    internal float Radius { get; }
    internal int ChancePercent { get; }
    internal UnitLogicBase Target => mUnitLogic;
    internal bool CanConduct => active && !secondary && Radius > 0f && ChancePercent > 0
        && ownerId == mUnitLogic.UId && !mUnitLogic.IsDead;

    /// <summary>绑定本次命中的目标与麻痹配置。</summary>
    public ParalysisBuffLogic(UnitLogicBase unitLogic, BuffLogicMachine buffLogicMachine, int cfgId) : base(unitLogic, buffLogicMachine, cfgId)
    {
        string param = BuffCfg.buffParam;
        isElectric = param == "感电" || (param != null && param.StartsWith("感电|", System.StringComparison.Ordinal));
        if (!isElectric || param == "感电") return;
        if (param != cachedParam)
            ReadConduction(param);
        Radius = cachedRadius;
        ChancePercent = cachedChance;
    }

    /// <summary>读取感电的传播半径和百分比，异常参数只保留原麻痹效果。</summary>
    private static void ReadConduction(string param)
    {
        cachedParam = param;
        cachedRadius = 0f;
        cachedChance = 0;
        string[] values = param.Split('|');
        if (values.Length == 3 && float.TryParse(values[1], NumberStyles.Float, CultureInfo.InvariantCulture, out float radius)
            && radius > 0f && !float.IsInfinity(radius) && int.TryParse(values[2], out int chance) && chance > 0 && chance <= 100)
        {
            cachedRadius = radius;
            cachedChance = chance;
        }
    }

    /// <summary>同一个感电状态一旦成为次级，后续直接命中也只能刷新计时。</summary>
    internal void MarkSecondary()
    {
        secondary = true;
    }

    /// <summary>完全感电时压住加速效果，其他麻痹仍按原有倍率叠加。</summary>
    public override void Enter()
    {
        ownerId = mUnitLogic.UId;
        active = true;
        if (CanConduct)
            MapCellManager.Instance.Conduction.Enqueue(this);
        if (isElectric && BuffCfg.value <= -1f)
            mUnitLogic.SetElectrocuted(true);
        else
            mUnitLogic.ChangeLogicRatio(BuffCfg.value);
        if (mUnitLogic.UnitView != null)
        {
            mUnitLogic.UnitView.ParalysisComp.SetParalysis(mUnitLogic.LogicRatio);
        }
    }

    /// <summary>感电持续到最后一次命中计时结束，避免固定时长特效提前消失。</summary>
    public override void PlayEnterEffect()
    {
        if (!isElectric)
        {
            base.PlayEnterEffect();
            return;
        }
        UnitView view = mUnitLogic.UnitView;
        if (view == null || string.IsNullOrWhiteSpace(BuffCfg.enterBuffEff))
            return;

        float scale = Mathf.Clamp(mUnitLogic.Prop.Radius, 1f, 2.5f);
        if (ElectricArcBatch.Register(view.transform, BuffCfg.enterBuffEff, scale))
        {
            batchTarget = view.transform;
            return;
        }
        electricEffect = UnitViewFactory.CreateGob(BuffCfg.enterBuffEff, view.transform.position, Vector3.forward);
        Transform arc = electricEffect.transform;
        arc.SetParent(view.transform, false);
        arc.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
        arc.localScale = Vector3.one * scale;
    }

    /// <summary>到期、死亡或清场时摘下电弧归还对象池，再恢复当前有效速度。</summary>
    public override void Exit()
    {
        active = false;
        if (!ReferenceEquals(batchTarget, null))
        {
            ElectricArcBatch.Unregister(batchTarget);
            batchTarget = null;
        }
        if (electricEffect != null)
        {
            electricEffect.transform.SetParent(null, false);
            UnitViewFactory.RemoveGob(BuffCfg.enterBuffEff, electricEffect);
            electricEffect = null;
        }
        if (isElectric && BuffCfg.value <= -1f)
            mUnitLogic.SetElectrocuted(false);
        else
            mUnitLogic.ChangeLogicRatio(-BuffCfg.value);
        if (mUnitLogic.UnitView != null)
        {
            mUnitLogic.UnitView.ParalysisComp.ExitParalysis(mUnitLogic.LogicRatio);
        }
    }
}
