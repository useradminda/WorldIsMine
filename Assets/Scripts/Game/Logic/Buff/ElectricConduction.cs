using System.Collections.Generic;
using UnityEngine;

/// <summary>收集首次感电的单次传导请求，复用战场空间搜索，在本帧搜索完成后统一派发次级感电。</summary>
public sealed class ElectricConduction
{
    private readonly List<ParalysisBuffLogic> waiting = new List<ParalysisBuffLogic>();
    private readonly List<ParalysisBuffLogic> submitted = new List<ParalysisBuffLogic>();
    private readonly List<int> results = new List<int>(64);
    private readonly Dictionary<UnitLogicBase, int> recipients = new Dictionary<UnitLogicBase, int>();

    /// <summary>仅在新建首次感电时入队，刷新和次级传导不经过此入口。</summary>
    public void Enqueue(ParalysisBuffLogic buff)
    {
        waiting.Add(buff);
    }

    /// <summary>网格更新后提交请求，搜索的是感电目标所属阵营，容量不足的请求留到下一帧。</summary>
    public void Submit(MapCellManager map)
    {
        int deferred = 0;
        for (int i = 0; i < waiting.Count; i++)
        {
            ParalysisBuffLogic buff = waiting[i];
            if (!buff.CanConduct) continue;
            UnitLogicBase origin = buff.Target;
            int request = map.RequestSearch(origin.CurPos, buff.Radius, origin.CampTypeInt);
            if (request < 0)
            {
                waiting[deferred++] = buff;
                continue;
            }
            buff.SearchRequest = request;
            submitted.Add(buff);
        }
        waiting.RemoveRange(deferred, waiting.Count - deferred);
    }

    /// <summary>逐目标独立判定，只读取本批搜索结果。同帧互传先结算来源再合并接收方，防止递归。</summary>
    public void Resolve(MapCellManager map)
    {
        if (submitted.Count == 0) return;
        var units = UnitManager.Instance.UnitList;
        int nearest = -1, random = -1;
        foreach (ParalysisBuffLogic buff in submitted)
        {
            if (!buff.CanConduct) continue;
            UnitLogicBase origin = buff.Target;
            map.GetResult(buff.SearchRequest, results, ref nearest, ref random);
            bool sent = false;
            foreach (int index in results)
            {
                if (index < 0 || index >= units.Count) continue;
                UnitLogicBase target = units[index];
                if (target == null || target == origin || target.IsDead || target.UnitType != EUnitType.Solider
                    || target.CampTypeInt != origin.CampTypeInt || !map.MatchesSearchUnit(index, target.UId))
                    continue;
                if (Random.Range(0, 100) >= buff.ChancePercent) continue;
                recipients[target] = buff.CfgId;
                sent = true;
            }
            if (sent) origin.BuffLogicMachine.ExitBuff(buff);
        }
        submitted.Clear();

        foreach (var entry in recipients)
        {
            UnitLogicBase target = entry.Key;
            if (!target.IsDead)
                target.BuffLogicMachine.AddBuff(target, entry.Value, secondaryElectric: true);
        }
        recipients.Clear();
    }

    /// <summary>重开时释放尚未提交和未结算的状态引用。</summary>
    public void Clear()
    {
        waiting.Clear();
        submitted.Clear();
        results.Clear();
        recipients.Clear();
    }
}
