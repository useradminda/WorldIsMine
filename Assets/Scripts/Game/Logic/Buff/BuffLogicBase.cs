public abstract class BuffLogicBase
{
    protected BuffLogicMachine mBuffLogicMachie;
    protected UnitLogicBase mUnitLogic;

    private float remainTime;
    public float RemainTIme =>  remainTime;

    public int CfgId => BuffCfg.id;

    public bool IsType(BuffDefine.EBuffType buffType)
    {
        return BuffCfg != null && BuffCfg.tyep == (int)buffType;
    }

    public bool IsTimeFlow => BuffCfg != null && BuffCfg.time >= 0;

    protected BuffCfg BuffCfg { get; private set; }

    public BuffLogicBase(UnitLogicBase unitLoigc, BuffLogicMachine buffLogicMachie, int cfgId)
    {
        this.mUnitLogic = unitLoigc;
        this.mBuffLogicMachie = buffLogicMachie;
        BuffCfg = BuffCfgConfig.Ins.SearchById(cfgId);
        remainTime = BuffCfg == null ? 0f : BuffCfg.time;
    }

    public abstract void Enter();

    /// <summary>默认按配置时间播放入场特效，持续挂载的状态可自行管理回收。</summary>
    public virtual void PlayEnterEffect()
    {
        if (mUnitLogic == null || mUnitLogic.UnitView == null || BuffCfg == null
            || string.IsNullOrWhiteSpace(BuffCfg.enterBuffEff))
        {
            return;
        }

        float effectTime = BuffCfg.time > 0f ? BuffCfg.time : 2f;
        mUnitLogic.UnitView.PlayAttachEffect(BuffCfg.enterBuffEff, effectTime, UnityEngine.Vector3.zero);
    }

    /// <summary>播放状态触发特效，可按实际反击半径调整刀光大小。</summary>
    public void PlayTriggerEffect(float scale = 1f)
    {
        if (mUnitLogic == null || mUnitLogic.UnitView == null || BuffCfg == null
            || string.IsNullOrWhiteSpace(BuffCfg.triggerBuffEff))
        {
            return;
        }
        mUnitLogic.UnitView.PlayEffect(BuffCfg.triggerBuffEff, mUnitLogic.CurPos, 2, scale);
    }

    public void Update(float dt)
    {
        remainTime -= dt;
    }

    public void Refresh(float duration = -1f)
    {
        remainTime = duration > 0f ? duration : BuffCfg.time;
    }

    /// <summary>仅在自然到期时结算，结算生效后按单位半径播放表中配置的到期特效。</summary>
    public void Expire()
    {
        if (!OnExpire() || string.IsNullOrWhiteSpace(BuffCfg.expireBuffEff) || mUnitLogic.UnitView == null)
            return;

        mUnitLogic.UnitView.PlayEffect(BuffCfg.expireBuffEff, mUnitLogic.CurPos, 2f, mUnitLogic.Prop.Radius);
    }

    /// <summary>在状态移除前结算到期效果，返回是否允许播放到期特效。</summary>
    protected virtual bool OnExpire()
    {
        return true;
    }

    public abstract void Exit();

    public virtual bool TryPreventDeath()
    {
        return false;
    }

    public virtual void ModifyDamage(ref int damage)
    {
    }

    public virtual int RecordDamage(int damage, bool isAttack)
    {
        return 0;
    }
}
