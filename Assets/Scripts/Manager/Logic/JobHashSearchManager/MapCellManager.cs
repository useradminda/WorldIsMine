using System.Collections.Generic;
using System.Diagnostics;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using ZTools;

public class MapCellManager : Singleton<MapCellManager>, IManager
{
    NativeArray<UnitData> units;

    NativeParallelMultiHashMap<int, int> cellMap;
    private NativeList<int> counterCandidates;

    public float cellSize = 10f;
    public float invCellSize;

    public float minX = -150f;
    public float maxX = 150f;

    public float minZ = -150f;
    public float maxZ = 150f;

    public int cellCountX;
    public int cellCountZ;

    public const int CampCount = 2;

    int curRequestCount;

    NativeArray<SearchRequest> requests;

    NativeArray<int> resultIndex;
    NativeArray<int> resultCount;
    NativeArray<int> nearResultIndex;

    NativeArray<int> randomResultIndex;

    const int MaxSearchRequest = 20000;
    const int MaxResult = 64;
    public readonly ElectricConduction Conduction = new ElectricConduction();
    private readonly int[] searchUnitIds = new int[MaxSearchRequest];

    /// <summary>避免将网格快照中的旧单位下标用于已复用该位置的新单位。</summary>
    public bool MatchesSearchUnit(int index, int uid)
    {
        return index >= 0 && index < unitCount && searchUnitIds[index] == uid;
    }

    private int unitCount = 0;

    private bool initState = false;

    private uint randomSeed = 1;
    public void ManagerInit()
    {
        invCellSize = 1f / cellSize;

        cellCountX =
            (int)math.ceil(
                (maxX - minX) * invCellSize);

        cellCountZ =
            (int)math.ceil(
                (maxZ - minZ) * invCellSize);

        units =
            new NativeArray<UnitData>(
                MaxSearchRequest,
                Allocator.Persistent,
                NativeArrayOptions.ClearMemory);

        cellMap =
            new NativeParallelMultiHashMap<int, int>(
                MaxSearchRequest * 2,
                Allocator.Persistent);
        counterCandidates = new NativeList<int>(MaxResult, Allocator.Persistent);

        resultCount =
            new NativeArray<int>(
                MaxSearchRequest,
                Allocator.Persistent,
                NativeArrayOptions.ClearMemory);

        nearResultIndex =
            new NativeArray<int>(
                MaxSearchRequest,
                Allocator.Persistent,
                NativeArrayOptions.ClearMemory);

        randomResultIndex =
        new NativeArray<int>(
            MaxSearchRequest,
            Allocator.Persistent,
            NativeArrayOptions.UninitializedMemory);

        resultIndex =
            new NativeArray<int>(
                MaxSearchRequest * MaxResult,
                Allocator.Persistent,
                NativeArrayOptions.ClearMemory);

        requests =
            new NativeArray<SearchRequest>(
                MaxSearchRequest,
                Allocator.Persistent,
                NativeArrayOptions.ClearMemory);

        initState = true;
    }

    public int AddUnit(
        float3 position,
        int campType)
    {
        if (unitCount >= units.Length)
        {
            UnityEngine.Debug.LogError(
                "units数量不够，需要扩容了");

            return -1;
        }

        int index = unitCount;

        units[index] =
            new UnitData
            {
                UnitIndex = index,
                Position = position,
                CampType = campType,
                DeadState = 0,
            };

        unitCount++;

        return index;
    }

    public int RequestSearch(
        float3 searchPos,
        float radius,
        int searchCampType)
    {
        if (!initState)
            return -1;

        if (curRequestCount >= MaxSearchRequest)
            return -1;

        int searchReqIndex =
            curRequestCount;

        randomSeed++;

        if (randomSeed == 0)
            randomSeed = 1;

        requests[searchReqIndex] =
            new SearchRequest
            {
                SearchPos = searchPos,
                Radius = radius,
                SearchCamp = searchCampType,
                RandomSeed = randomSeed
            };

        curRequestCount++;

        return searchReqIndex;
    }

    /// <summary>受击时同步查询已建好的敌方网格，保留致命一击前的反击和不截断的范围命中。</summary>
    public void GetCounterTargets(float3 center, float radius, int enemyCamp, List<UnitLogicBase> targets)
    {
        targets.Clear();
        if (!initState || unitCount == 0) return;

        counterCandidates.Clear();
        new CounterCellJob
        {
            Cells = cellMap,
            Candidates = counterCandidates,
            Center = center.xz,
            Radius = radius,
            Origin = new float2(minX, minZ),
            InverseSize = invCellSize,
            Dimensions = new int2(cellCountX, cellCountZ),
            EnemyCamp = enemyCamp
        }.Run();

        // 网格只负责粗筛。用当前坐标做水平距离判定，再复制目标，避免连锁反击覆盖此轮结果。
        var unitsNow = UnitManager.Instance.UnitList;
        float radiusSq = radius * radius;
        for (int i = 0; i < counterCandidates.Length; i++)
        {
            int index = counterCandidates[i];
            if (index >= unitsNow.Count) continue;
            UnitLogicBase target = unitsNow[index];
            if (target == null || target.IsDead || target.CampTypeInt != enemyCamp
                || !MatchesSearchUnit(index, target.UId)) continue;
            float3 pos = target.CurPos;
            if (math.lengthsq(pos.xz - center.xz) <= radiusSq)
                targets.Add(target);
        }
    }

    /// <summary>执行本帧已提交的普通搜索任务。</summary>
    public void ExecuteSearch()
    {
        if (!initState)
            return;

        if (curRequestCount <= 0)
            return;

        int requestCount =
            curRequestCount;

        JobHandle handle =
            new SearchJob
            {
                requests = requests,

                units = units,

                cellMap = cellMap,

                resultIndex = resultIndex,

                resultCount = resultCount,

                nearResultIndex = nearResultIndex,

                randomResultIndex  = randomResultIndex,

                maxResult = MaxResult,

                invCellSize = invCellSize,

                minX = minX,

                minZ = minZ,

                cellCountX = cellCountX,

                cellCountZ = cellCountZ,

                cellSize = cellSize,

                campCount = CampCount

            }
            .Schedule(
                requestCount,
                64);

        handle.Complete();

        curRequestCount = 0;
    }

    public void GetResult(
        int requestId,
        List<int> list,
        ref int nearestIndex,
        ref int randomIndex)
    {
        list.Clear();
        nearestIndex = -1;
        randomIndex = -1;

        if (requestId == -1)
            return;

        int count = resultCount[requestId];
        int offset = requestId * MaxResult;

        for (int i = 0; i < count; i++)
        {
            list.Add(resultIndex[offset + i]);
        }

        nearestIndex = nearResultIndex[requestId];

        randomIndex = randomResultIndex[requestId];

    }

    /// <summary>刷新空间网格，再提交上次命中产生的首次感电搜索。</summary>
    public void ManagerUpdate(float dt)
    {
        UpdateJob();
        Conduction.Submit(this);
    }

    /// <summary>等待搜索任务完成后结算感电，避免帧末创建的状态提前读取下一帧的搜索结果。</summary>
    public void ManagerLateUpdate(float dt)
    {
        ExecuteSearch();
        Conduction.Resolve(this);
    }

    public void ManagerRefuse()
    {
    }

    public void ManagerDestroy()
    {
        ClearAll();
        Dispose();
    }

    /// <summary>清理本局网格及感电队列。</summary>
    public void ClearAll()
    {
        Conduction.Clear();
        if (!initState)
        {
            return;
        }

        cellMap.Clear();
        counterCandidates.Clear();
        unitCount = 0;
        curRequestCount = 0;
    }

    public void RebuildFromUnitList()
    {
        if (!initState)
        {
            return;
        }

        unitCount = System.Math.Min(UnitManager.Instance.UnitList.Count, units.Length);
        for (int i = 0; i < unitCount; i++)
        {
            UnitLogicBase unitLogic = UnitManager.Instance.UnitList[i];
            units[i] = new UnitData
            {
                UnitIndex = i,
                Position = unitLogic.CurPos,
                CampType = unitLogic.CampTypeInt,
                DeadState = unitLogic.IsDead ? 1 : 0
            };
        }
    }

    /// <summary>同步单位身份和位置并构建本帧搜索网格。</summary>
    private void UpdateJob()
    {
        if (!initState)
            return;

        cellMap.Clear();

        if (unitCount <= 0)
            return;

        for (int i = 0; i < unitCount; i++)
        {
            UnitData unitData =
                units[i];
            searchUnitIds[i] = UnitManager.Instance.UnitList[i].UId;

            unitData.Position =
                UnitManager.Instance
                    .UnitList[i]
                    .CurPos;

            unitData.UnitIndex = i;

            unitData.CampType =
                UnitManager.Instance
                    .UnitList[i]
                    .CampTypeInt;

            unitData.DeadState = UnitManager.Instance
                    .UnitList[i].IsDead == true ? 1 : 0;

            units[i] =
                unitData;
        }

        JobHandle buildHandle =
            new BuildCellJob
            {
                units = units,

                writer =
                    cellMap.AsParallelWriter(),

                invCellSize =
                    invCellSize,

                minX =
                    minX,

                minZ =
                    minZ,

                cellCountX =
                    cellCountX,

                cellCountZ =
                    cellCountZ,

                campCount =
                    CampCount

            }
            .Schedule(
                unitCount,
                64);

        buildHandle.Complete();
    }

    private void Dispose()
    {
        if (!initState)
            return;

        units.Dispose();
        cellMap.Dispose();
        counterCandidates.Dispose();
        requests.Dispose();
        resultIndex.Dispose();
        resultCount.Dispose();
        nearResultIndex.Dispose();
        randomResultIndex.Dispose();

        initState = false;
    }
}

/// <summary>困兽之斗的即时网格查询，只读取与反击区域相交的敌方格子，不占用普通搜索的结果槽。</summary>
[Unity.Burst.BurstCompile]
internal struct CounterCellJob : IJob
{
    [ReadOnly] public NativeParallelMultiHashMap<int, int> Cells;
    public NativeList<int> Candidates;
    public float2 Center;
    public float Radius;
    public float2 Origin;
    public float InverseSize;
    public int2 Dimensions;
    public int EnemyCamp;

    /// <summary>按坐标边界裁剪查询格子，复用可增长的结果列表，密集兵群也保留全部候选。</summary>
    public void Execute()
    {
        int2 first = math.max(int2.zero, (int2)math.floor((Center - Radius - Origin) * InverseSize));
        int2 last = math.min(Dimensions - 1, (int2)math.floor((Center + Radius - Origin) * InverseSize));
        for (int z = first.y; z <= last.y; z++)
        {
            for (int x = first.x; x <= last.x; x++)
            {
                int key = (z * Dimensions.x + x) * MapCellManager.CampCount + EnemyCamp;
                if (!Cells.TryGetFirstValue(key, out int index, out var iterator)) continue;
                do
                {
                    Candidates.Add(index);
                }
                while (Cells.TryGetNextValue(out index, ref iterator));
            }
        }
    }
}

public struct UnitData
{
    public int UnitIndex;

    public float3 Position;

    public float3 CatchPosition;

    public int CampType;

    public int UnitType;

    public int DeadState;
}

public struct SearchRequest
{
    public float3 SearchPos;

    public float Radius;

    public int SearchCamp;

    public uint RandomSeed;
}
