using Newtonsoft.Json;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

/// <summary>全局事件配置，描述英雄组合、士兵增益和触发参数。</summary>
public sealed class GlobalEventCfg
{
    public int eventId;
    public string eventName;
    public string heroIds;
    public int buffId;
    public float buffDuration;
    public string targetType;
}

/// <summary>全局事件配置读取器，从 StreamingAssets 的 JSON 配置中加载典故组合。</summary>
public sealed class GlobalEventCfgConfig
{
    private static GlobalEventCfgConfig instance;
    private readonly List<GlobalEventCfg> dataList = new List<GlobalEventCfg>();

    /// <summary>获取全局事件配置单例。</summary>
    public static GlobalEventCfgConfig Ins => instance ?? (instance = new GlobalEventCfgConfig());

    /// <summary>获取全部全局事件配置。</summary>
    public IReadOnlyList<GlobalEventCfg> ConfigDataList
    {
        get
        {
            EnsureLoaded();
            return dataList;
        }
    }

    /// <summary>加载全局事件配置文件，文件不存在时保持空配置。</summary>
    private void EnsureLoaded()
    {
        if (dataList.Count > 0) return;
        string path = Path.Combine(Application.streamingAssetsPath, "JsonData", "GlobalEventCfg.json");
        if (!File.Exists(path)) return;
        List<GlobalEventCfg> configs = JsonConvert.DeserializeObject<List<GlobalEventCfg>>(File.ReadAllText(path));
        if (configs != null) dataList.AddRange(configs);
    }
}
