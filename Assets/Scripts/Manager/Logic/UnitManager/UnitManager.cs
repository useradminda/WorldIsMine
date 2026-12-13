using ZTools;
using System;
using System.Collections.Generic;
using UnityEngine;

public class UnitManager : Singleton<UnitManager>, IManager
{
    public WaitListTemplate<UnitLogicBase> UnitList = new WaitListTemplate<UnitLogicBase>(null);
    private readonly List<UnitLogicBase> redUnitList = new List<UnitLogicBase>();
    private readonly List<UnitLogicBase> blueUnitList = new List<UnitLogicBase>();
    public List<UnitLogicBase> RedUnitList => redUnitList;
    public List<UnitLogicBase> BlueUnitList => blueUnitList;
    private readonly Queue<UnitSpawnRequest> redWaitingRequests = new Queue<UnitSpawnRequest>();
    private readonly Queue<UnitSpawnRequest> blueWaitingRequests = new Queue<UnitSpawnRequest>();
    private Func<int, ECampType, int, bool, bool, Vector3, Vector3, List<Vector3>, BattlePlayer, long, int> spawnHandler;

    private UnitLogicBase redWallLogic;
    private UnitLogicBase blueWallLogic;
    private UnitLogicBase redPlayerLogic;
    private UnitLogicBase bluePlayerLogic;
    private BornConfig bornConfig;
    private Vector3 redWallCenter;
    private Vector3 blueWallCenter;
    public event Action<ECampType> WallDestroyed;

    private static readonly Vector3 WallSize = new Vector3(BattleDefine.AreaTotalWith * 2, 1f, 1f);

    private class UnitSpawnRequest
    {
        public int CfgId;
        public int Count;
        public bool IsReinforcement;
        public bool HasSpawnPoint;
        public Vector3 SpawnPoint;
        public Vector3 SpawnForward;
        public List<Vector3> SpawnPoints;
        public BattlePlayer OwnerPlayer;
        public long SoldierHudGroupId;
    }

    public void ManagerInit()
    {
        redWallLogic = UnitFactory.CreateWall(ECampType.Red);
        blueWallLogic = UnitFactory.CreateWall(ECampType.Blue);
        redPlayerLogic = UnitFactory.CreatePlayerLogic(ECampType.Red);
        bluePlayerLogic = UnitFactory.CreatePlayerLogic(ECampType.Blue);
        BattleScoreManager.Instance.InitializeScorePool(redWallLogic.Prop.MaxHp);
        BattlePanel.Instance?.RefreshCityHp();
        BattlePanel.Instance?.RefreshWaitingSoldierCount();
    }

    public void SetBornConfig(BornConfig config)
    {
        bornConfig = config;
        if (bornConfig == null)
        {
            redWallCenter = Vector3.zero;
            blueWallCenter = Vector3.zero;
            return;
        }

        redWallCenter = bornConfig.RedCityLogicPoint.transform.position;
        blueWallCenter = bornConfig.BlueCityLogicPoint.transform.position;

    }

    public void ManagerUpdate(float dt)
    {
        for (int i = 0; i < UnitList.Count; i++)
        {
            UnitList[i].UnitUpdate(dt);
        }

        ProcessWaitingRequests(ECampType.Red);
        ProcessWaitingRequests(ECampType.Blue);
    }

    public void SetSpawnHandler(Func<int, ECampType, int, bool, bool, Vector3, Vector3, List<Vector3>, BattlePlayer, long, int> handler)
    {
        spawnHandler = handler;
    }

    public bool HasWaitingRequest(ECampType campType)
    {
        return GetWaitingQueue(campType).Count > 0;
    }

    public int GetWaitingUnitCount(ECampType campType)
    {
        int count = 0;
        Queue<UnitSpawnRequest> queue = GetWaitingQueue(campType);
        foreach (UnitSpawnRequest request in queue)
        {
            count += request.Count;
        }

        return count;
    }

    public int GetWaitingSoldierCount(ECampType campType)
    {
        int count = 0;
        Queue<UnitSpawnRequest> queue = GetWaitingQueue(campType);
        foreach (UnitSpawnRequest request in queue)
        {
            if (!UnitFactory.IsHero(request.CfgId))
            {
                count += request.Count;
            }
        }

        return count;
    }

    /// <summary>把当前放不下的士兵按个数排进队列，并带上这批礼物的血条组编号。</summary>
    public void EnqueueSpawn(int cfgId, ECampType campType, int count, bool isReinforcement = false,
        bool hasSpawnPoint = false, Vector3 spawnPoint = default(Vector3), Vector3 spawnForward = default(Vector3), List<Vector3> spawnPoints = null, BattlePlayer ownerPlayer = null, long soldierHudGroupId = 0)
    {
        if (count <= 0)
        {
            return;
        }

        GetWaitingQueue(campType).Enqueue(new UnitSpawnRequest
        {
            CfgId = cfgId,
            Count = count,
            IsReinforcement = isReinforcement,
            HasSpawnPoint = hasSpawnPoint,
            SpawnPoint = spawnPoint,
            SpawnForward = spawnForward,
            SpawnPoints = spawnPoints,
            OwnerPlayer = ownerPlayer,
            SoldierHudGroupId = soldierHudGroupId
        });
        BattlePanel.Instance?.RefreshWaitingSoldierCount();
    }

    public UnitLogicBase GetOtherWallLogic(ECampType campType)
    {
        if (campType == ECampType.Red)
            return blueWallLogic;
        return redWallLogic;
    }

    public UnitLogicBase GetWallLogic(ECampType campType)
    {
        return campType == ECampType.Red ? redWallLogic : blueWallLogic;
    }

    public UnitLogicBase GetPlayerLogic(ECampType campType)
    {
        if (campType == ECampType.Red)
        {
            return redPlayerLogic;
        }

        return bluePlayerLogic;
    }

    public Vector3 GetWallCenter(ECampType campType)
    {
        if (campType == ECampType.Red)
        {
            return redWallCenter;
        }

        return blueWallCenter;
    }

    public Vector3 GetWallSpawnCenter(ECampType campType)
    {
        return bornConfig != null
            ? bornConfig.GetCityDoorPoint(campType)
            : GetWallCenter(campType);
    }

    public Vector3 GetWallSize()
    {
        return WallSize;
    }

    public void NotifyWallDestroyed(ECampType campType)
    {
        WallDestroyed?.Invoke(campType);
    }

    private void ProcessWaitingRequests(ECampType campType)
    {
        if (spawnHandler == null)
        {
            return;
        }

        Queue<UnitSpawnRequest> queue = GetWaitingQueue(campType);
        if (queue.Count == 0)
        {
            return;
        }

        UnitSpawnRequest request = queue.Peek();
        int creatableCount = UnitFactory.GetCreatableUnitCount(request.CfgId, campType, request.Count, request.IsReinforcement);
        if (creatableCount <= 0)
        {
            UnitSpawnRequest heroRequest = TakeFirstCreatableHeroRequest(queue, campType);
            if (heroRequest != null)
            {
                spawnHandler(heroRequest.CfgId, campType, heroRequest.Count, heroRequest.IsReinforcement,
                    heroRequest.HasSpawnPoint, heroRequest.SpawnPoint, heroRequest.SpawnForward, heroRequest.SpawnPoints, heroRequest.OwnerPlayer, heroRequest.SoldierHudGroupId);
                BattlePanel.Instance?.RefreshWaitingSoldierCount();
            }
            return;
        }

        List<Vector3> spawnPoints = TakeSpawnPoints(request, creatableCount);
        int spawnCount = spawnPoints != null && !ReferenceEquals(spawnPoints, request.SpawnPoints)
            ? spawnPoints.Count
            : creatableCount;
        int createdCount = spawnHandler(request.CfgId, campType, spawnCount, request.IsReinforcement,
            request.HasSpawnPoint, request.SpawnPoint, request.SpawnForward, spawnPoints, request.OwnerPlayer, request.SoldierHudGroupId);
        if (createdCount <= 0)
        {
            ReturnSpawnPoints(request, spawnPoints);
            return;
        }

        if (createdCount < spawnCount)
        {
            ReturnSpawnPoints(request, spawnPoints, createdCount);
        }

        request.Count -= createdCount;
        if (request.Count <= 0)
        {
            queue.Dequeue();
        }

        BattlePanel.Instance?.RefreshWaitingSoldierCount();
    }

    /// <summary>从排队请求里取出这一次要出生的坐标，剩下的继续留在请求上。</summary>
    private static List<Vector3> TakeSpawnPoints(UnitSpawnRequest request, int count)
    {
        if (request.SpawnPoints == null || request.SpawnPoints.Count == 0 || count <= 0)
        {
            return request.SpawnPoints;
        }

        int takeCount = Mathf.Min(count, request.SpawnPoints.Count);
        List<Vector3> spawnPoints = request.SpawnPoints.GetRange(0, takeCount);
        request.SpawnPoints.RemoveRange(0, takeCount);
        return spawnPoints;
    }

    /// <summary>出生数量少于取出的坐标时，把没用掉的坐标放回队首。</summary>
    private static void ReturnSpawnPoints(UnitSpawnRequest request, List<Vector3> spawnPoints, int usedCount = 0)
    {
        if (request.SpawnPoints == null || spawnPoints == null || usedCount >= spawnPoints.Count)
        {
            return;
        }

        if (ReferenceEquals(request.SpawnPoints, spawnPoints))
        {
            return;
        }

        request.SpawnPoints.InsertRange(0, spawnPoints.GetRange(usedCount, spawnPoints.Count - usedCount));
    }

    private UnitSpawnRequest TakeFirstCreatableHeroRequest(Queue<UnitSpawnRequest> queue, ECampType campType)
    {
        int requestCount = queue.Count;
        UnitSpawnRequest heroRequest = null;
        for (int i = 0; i < requestCount; i++)
        {
            UnitSpawnRequest request = queue.Dequeue();
            if (heroRequest == null && UnitFactory.IsHero(request.CfgId) && UnitFactory.CanCreateUnitGroup(request.CfgId, campType, request.Count, request.IsReinforcement))
            {
                heroRequest = request;
                continue;
            }
            queue.Enqueue(request);
        }
        return heroRequest;
    }

    private Queue<UnitSpawnRequest> GetWaitingQueue(ECampType campType)
    {
        return campType == ECampType.Red ? redWaitingRequests : blueWaitingRequests;
    }

    public void ManagerLateUpdate(float dt)
    {
        for (int i = 0; i < UnitList.Count; i++)
        {
            UnitList[i].UnitLateUpdate(dt);
        }
    }

    public void ManagerRefuse()
    {

    }
    public void ManagerDestroy()
    {
        ClearWaiting();
        redPlayerLogic = null;
        bluePlayerLogic = null;
        BattlePlayerManager.Instance.Reset();
    }

    public void ClearBattleUnits()
    {
        ClearWaiting();
        for (int i = 0; i < UnitList.Count; i++)
        {
            UnitLogicBase unitLogic = UnitList[i];
            if (unitLogic != null)
            {
                unitLogic.ClearBattleRuntime();
            }
        }

        redUnitList.Clear();
        blueUnitList.Clear();
        redPlayerLogic = null;
        bluePlayerLogic = null;
        BattleDefine.ResetSoldierHudGroupId();
        BattlePlayerManager.Instance.Reset();
        UnitFactory.ResetRuntimeState(UnitList.DataList);
    }

    public UnitLogicBase AddUnitImmediately(UnitLogicBase unit)
    {
        UnitList.AddImmediately(unit);
        GetCampUnitList(unit.CampType).Add(unit);
        return unit;
    }

    public void RegisterReusedUnit(UnitLogicBase unit)
    {
        if (unit == null)
        {
            return;
        }

        List<UnitLogicBase> campList = GetCampUnitList(unit.CampType);
        if (!campList.Contains(unit))
        {
            campList.Add(unit);
        }
    }

    public List<UnitLogicBase> GetCampUnitList(ECampType campType)
    {
        return campType == ECampType.Red ? redUnitList : blueUnitList;
    }

    public void ClearWaiting()
    {
        redWaitingRequests.Clear();
        blueWaitingRequests.Clear();
    }
}
