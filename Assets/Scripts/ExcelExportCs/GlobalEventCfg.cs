using Newtonsoft.Json;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

public sealed class GlobalEventCfg
{
    public int eventId;
    public string eventName;
    public string heroIds;
    public int buffId;
    public float buffDuration;
    public string targetType;
}

public sealed class GlobalEventCfgConfig
{
    private static GlobalEventCfgConfig instance;
    private readonly List<GlobalEventCfg> dataList = new List<GlobalEventCfg>();

    public static GlobalEventCfgConfig Ins => instance ?? (instance = new GlobalEventCfgConfig());

    public IReadOnlyList<GlobalEventCfg> ConfigDataList
    {
        get
        {
            EnsureLoaded();
            return dataList;
        }
    }

    private void EnsureLoaded()
    {
        if (dataList.Count > 0) return;
        string path = Path.Combine(Application.streamingAssetsPath, "JsonData", "GlobalEventCfg.json");
        if (!File.Exists(path)) return;
        List<GlobalEventCfg> configs = JsonConvert.DeserializeObject<List<GlobalEventCfg>>(File.ReadAllText(path));
        if (configs != null) dataList.AddRange(configs);
    }
}
