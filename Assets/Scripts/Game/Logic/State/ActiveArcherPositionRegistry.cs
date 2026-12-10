using System.Collections.Generic;
using UnityEngine;

public static class ActiveArcherPositionRegistry
{
    private sealed class ArcherRecord
    {
        public int ArcherUid;
        public Vector3 Position;
        public float Radius;
    }

    private static readonly Dictionary<int, List<ArcherRecord>> RecordsByTarget = new Dictionary<int, List<ArcherRecord>>();

    public static bool TryRegisterCurrentPosition(UnitLogicBase archer, UnitLogicBase target)
    {
        if (archer == null || target == null)
        {
            return false;
        }

        if (!RecordsByTarget.TryGetValue(target.UId, out List<ArcherRecord> records))
        {
            records = new List<ArcherRecord>();
            RecordsByTarget.Add(target.UId, records);
        }

        float radius = Mathf.Max(0.1f, archer.Prop.Radius);
        for (int i = 0; i < records.Count; i++)
        {
            float minDistance = radius + records[i].Radius;
            if ((archer.CurPos - records[i].Position).sqrMagnitude < minDistance * minDistance)
            {
                return false;
            }
        }

        records.Add(new ArcherRecord { ArcherUid = archer.UId, Position = archer.CurPos, Radius = radius });
        return true;
    }

    public static void Release(UnitLogicBase archer, UnitLogicBase target)
    {
        if (archer == null || target == null || !RecordsByTarget.TryGetValue(target.UId, out List<ArcherRecord> records))
        {
            return;
        }

        for (int i = records.Count - 1; i >= 0; i--)
        {
            if (records[i].ArcherUid == archer.UId)
            {
                records.RemoveAt(i);
                break;
            }
        }

        if (records.Count == 0)
        {
            RecordsByTarget.Remove(target.UId);
        }
    }
}
