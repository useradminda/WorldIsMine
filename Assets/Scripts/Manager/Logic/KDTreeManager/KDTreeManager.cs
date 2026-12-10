using AillieoUtils;

using ZTools;

public class KDTreeManager : Singleton<KDTreeManager>, IManager
{
    public WaitListTemplate<KDInfo> KDInfoList;

    private KDTree<KDInfo> kdTree;
    public KDTree<KDInfo> mKDTree
    {
        get
        {
            if (kdTree == null)
            {
                kdTree = new KDTree<KDInfo>();
                kdTree.initPool();
            }
            return kdTree;
        }
    }

    public void ManagerInit()
    {
        KDInfoList = new WaitListTemplate<KDInfo>((KDInfo a) => mKDTree.Add(a));
    }

    public void ManagerUpdate(float dt)
    {
        if (mKDTree != null)
        {
            mKDTree.Rebuild();
        }
    }

    public void ManagerLateUpdate(float dt)
    {

    }

    public void ManagerRefuse()
    {
        mKDTree.recycleAgent();
        mKDTree.Clear();
        kdTree = null;
    }

    public void ManagerDestroy()
    {

    }

    public void AddWaitingKDInfo(UnitLogicBase unit)
    {
        KDInfo kdInfo = mKDTree.applyAgent();
        kdInfo.SetUnit(unit);

    }

    public void AddKDInfoImmediately(UnitLogicBase unit)
    {
        KDInfo kdInfo = mKDTree.applyAgent();
        kdInfo.SetUnit(unit);
        KDInfoList.AddImmediately(kdInfo);
    }
}
