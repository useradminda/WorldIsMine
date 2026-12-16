using System.Collections.Generic;

/// <summary>统一调度战斗特效的定时回收。按到期时间维护最小堆，空闲帧只检查堆顶。</summary>
internal static class EffectRecycleManager
{
    private static readonly List<RecycleGobComponent> Heap = new List<RecycleGobComponent>(256);

    /// <summary>登记已取消旧计时的特效，以游戏时间为准，跟随暂停和变速。</summary>
    internal static void Schedule(RecycleGobComponent effect, double deadline)
    {
        effect.RecycleAt = deadline;
        effect.RecycleIndex = Heap.Count;
        Heap.Add(effect);
        SiftUp(effect.RecycleIndex);
    }

    /// <summary>提前禁用或重新播放时按索引撤销旧计时，避免误回收复用后的对象。</summary>
    internal static void Cancel(RecycleGobComponent effect)
    {
        int index = effect.RecycleIndex;
        if (index < 0)
        {
            return;
        }

        effect.RecycleIndex = -1;
        int last = Heap.Count - 1;
        if (index == last)
        {
            Heap.RemoveAt(last);
            return;
        }

        // 用末尾元素补位，按新位置与父节点的关系选择修复方向。
        Heap[index] = Heap[last];
        Heap[index].RecycleIndex = index;
        Heap.RemoveAt(last);
        if (index > 0 && Heap[index].RecycleAt < Heap[(index - 1) / 2].RecycleAt)
        {
            SiftUp(index);
        }
        else
        {
            SiftDown(index);
        }
    }

    /// <summary>处理本帧全部到期项，每次回收后重新取堆顶，以兼容禁用回调引起的队列变化。</summary>
    internal static void Tick(double now)
    {
        while (Heap.Count > 0 && Heap[0].RecycleAt <= now)
        {
            Recycle(Heap[0]);
        }
    }

    /// <summary>清场时从末尾逐个归还仍在计时的特效，保留列表容量供下一局使用。</summary>
    internal static void ClearBattle()
    {
        while (Heap.Count > 0)
        {
            Recycle(Heap[Heap.Count - 1]);
        }
    }

    /// <summary>先移出队列再归还，防止对象失活时重复移除。已销毁的对象只清理计时。</summary>
    private static void Recycle(RecycleGobComponent effect)
    {
        Cancel(effect);
        if (effect != null)
        {
            effect.RecycleNow(true);
        }
    }

    /// <summary>向上移动提前到期的特效，恢复父节点先到期的顺序。</summary>
    private static void SiftUp(int index)
    {
        while (index > 0)
        {
            int parent = (index - 1) / 2;
            if (Heap[parent].RecycleAt <= Heap[index].RecycleAt)
            {
                break;
            }
            Swap(index, parent);
            index = parent;
        }
    }

    /// <summary>向下移动补位的特效，优先与较早到期的子节点交换。</summary>
    private static void SiftDown(int index)
    {
        while (index * 2 + 1 < Heap.Count)
        {
            int child = index * 2 + 1;
            if (child + 1 < Heap.Count && Heap[child + 1].RecycleAt < Heap[child].RecycleAt)
            {
                child++;
            }
            if (Heap[index].RecycleAt <= Heap[child].RecycleAt)
            {
                break;
            }
            Swap(index, child);
            index = child;
        }
    }

    /// <summary>交换两个计时项，并同步组件记录的索引。</summary>
    private static void Swap(int a, int b)
    {
        RecycleGobComponent first = Heap[a];
        Heap[a] = Heap[b];
        Heap[b] = first;
        Heap[a].RecycleIndex = a;
        Heap[b].RecycleIndex = b;
    }
}
