using System;
using System.Collections.Generic;
using Unity.Collections;

public class WaitListTemplate<T>
{

    public List<T> DataList => dataList;
    private List<T> dataList = new List<T>();

    private List<T> waitingAddList = new List<T>();

    private List<T> waitingRemoveList = new List<T>();

    public Action<T> AddCallBack;

    public int Count
    {
        get { return dataList.Count; }
    }

    public T this[int index]
    {
        get => dataList[index];
    }

    public WaitListTemplate(Action<T> addCallBack)
    {
        AddCallBack = addCallBack;
    }

    public T AddImmediately(T data)
    {
        dataList.Add(data);
        AddCallBack?.Invoke(data);
        return data;
    }

    public void RemoveSwapBack(T data)
    {
        dataList.RemoveSwapBack(data);
    }

    public void AddWaitingList()
    {
        for (int i = 0; i < waitingAddList.Count; i++)
        {
            dataList.Add(waitingAddList[i]);
            AddCallBack?.Invoke(waitingAddList[i]);
        }
        waitingAddList.Clear();
    }

    public void RemoveImmediately(T data)
    {
        dataList.Remove(data);
    }
}
