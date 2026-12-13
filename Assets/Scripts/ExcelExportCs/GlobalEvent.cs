using Newtonsoft.Json;
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

public class GlobalEventConfig
{
    private static GlobalEventConfig ins;
    public static GlobalEventConfig Ins
    {
        get
        {
            if(ins == null)
            {
                ins = new GlobalEventConfig();
                ins.init();
            }
            return ins;
        }
    }

    private List<GlobalEvent> dataList = new List<GlobalEvent>();
    public List<GlobalEvent> ConfigDataList => dataList;

    private void init()
    {
        string path = Path.Combine(
            Application.streamingAssetsPath,
            "JsonData",
            "GlobalEvent.json");
        string json = File.ReadAllText(path);
        dataList = JsonConvert.DeserializeObject<List<GlobalEvent>>(json);
    }

    public GlobalEvent SearchById(int id)
    {
        for(int i = 0; i < ConfigDataList.Count; i++)
        {
            if (ConfigDataList[i].id == id)
            {
                return ConfigDataList[i];
            }
        }
        return null;
    }
}

public class GlobalEvent
{
	public int id;
	public int eventId;
	public string eventName;
	public string des;
	public string heroIds;
	public int[] buffId;
	public float buffDuration;
	public string heroDes;
	public string moviePath;
	public string movieDes;
	
}
