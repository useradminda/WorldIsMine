using Newtonsoft.Json;
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

public class StarUpCfgConfig
{
    private static StarUpCfgConfig ins;
    public static StarUpCfgConfig Ins
    {
        get
        {
            if(ins == null)
            {
                ins = new StarUpCfgConfig();
                ins.init();
            }
            return ins;
        }
    }

    private List<StarUpCfg> dataList = new List<StarUpCfg>();
    public List<StarUpCfg> ConfigDataList => dataList;

    private void init()
    {
        string path = Path.Combine(
            Application.streamingAssetsPath,
            "JsonData",
            "StarUpCfg.json");
        string json = File.ReadAllText(path);
        dataList = JsonConvert.DeserializeObject<List<StarUpCfg>>(json);
    }

    public StarUpCfg SearchById(int id)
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

public class StarUpCfg
{
	public int id;
	public float hpStarUp;
	public float atkStarUp;
	public float speedStarUp;
	public float skillDamageStarUp;
	public int needStar;
	public int totalStar;
	
}
