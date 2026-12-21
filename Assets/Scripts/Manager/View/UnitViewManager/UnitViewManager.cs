using ZTools;

public class UnitViewManager : MonoSingleton<UnitViewManager>, IManager
{
    public WaitListTemplate<UnitView> UnitList = new WaitListTemplate<UnitView>(null);

    public void ManagerInit()
    {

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

    public void ManagerLateUpdate(float dt)
    {

    }

    public void ManagerRefuse()
    {

    }
    /// <summary>销毁管理器时释放残影批次持有的网格和贴图引用。</summary>
    public void ManagerDestroy()
    {
        HeroAfterimageBatch.Clear();
    }

    /// <summary>清场时丢弃本局的残影批次并回收单位视图。</summary>
    public void ClearAll()
    {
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
