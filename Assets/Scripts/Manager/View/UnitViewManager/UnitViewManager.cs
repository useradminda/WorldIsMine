using ZTools;

public class UnitViewManager : MonoSingleton<UnitViewManager>, IManager
{
    public WaitListTemplate<UnitView> UnitList = new WaitListTemplate<UnitView>(null);

    /// <summary>预加载共享刀光资源，避免首次攻击时加载图集。</summary>
    public void ManagerInit()
    {
        BattleSlashBatch.Initialize();
    }

    /// <summary>更新所有单位的位置和动作，收齐本帧的武将残影后统一绘制。</summary>
    public void ManagerUpdate(float dt)
    {
        for (int i = 0; i < UnitList.Count; i++)
        {
            UnitList[i].ViewUpdate(dt);
        }
        HeroAfterimageBatch.Flush();
    }

    /// <summary>本帧技能和感电传导结算后统一提交电弧和刀光绘制。</summary>
    public void ManagerLateUpdate(float dt)
    {
        ElectricArcBatch.Flush();
        BattleSlashBatch.Flush();
    }

    public void ManagerRefuse()
    {

    }
    /// <summary>销毁管理器时释放各个渲染批次的资源引用。</summary>
    public void ManagerDestroy()
    {
        BattleSlashBatch.Release();
        ElectricArcBatch.Clear();
        HeroAfterimageBatch.Clear();
    }

    /// <summary>清场时丢弃本局的攻击特效和残影并回收单位视图。</summary>
    public void ClearAll()
    {
        BattleSlashBatch.Clear();
        ElectricArcBatch.Clear();
        HeroAfterimageBatch.Clear();
        for (int i = UnitList.Count - 1; i >= 0; i--)
        {
            UnitView unitView = UnitList[i];
            if (unitView != null)
            {
                UnitViewFactory.RemoveUnitView(unitView);
            }
        }
    }

    public void AddUnitViewImmediately(UnitView unitView, bool immediately)
    {
        if ( immediately)
        {
            UnitList.AddImmediately(unitView);
            return;
        }
        UnitList.AddImmediately(unitView);
    }

    public void RemoveSwapBackUnitView(UnitView unitView)
    {
        UnitList.RemoveSwapBack(unitView);
    }
}
