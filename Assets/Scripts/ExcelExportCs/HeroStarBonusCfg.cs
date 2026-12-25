using Newtonsoft.Json;
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

public class HeroStarBonusCfgConfig
{
    private static HeroStarBonusCfgConfig ins;
    public static HeroStarBonusCfgConfig Ins
    {
        get
        {
            if(ins == null)
            {
                ins = new HeroStarBonusCfgConfig();
                ins.init();
            }
            return ins;
        }
    }

    private List<HeroStarBonusCfg> dataList = new List<HeroStarBonusCfg>();
    public List<HeroStarBonusCfg> ConfigDataList => dataList;

    private void init()
    {
        string path = Path.Combine(
            Application.streamingAssetsPath,
            "JsonData",
            "HeroStarBonusCfg.json");
        string json = File.ReadAllText(path);
        dataList = JsonConvert.DeserializeObject<List<HeroStarBonusCfg>>(json);
    }

    public HeroStarBonusCfg SearchById(int id)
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

public class HeroStarBonusCfg
{
	public int id;
	public int heroCfgId;
	public string heroName;
	public int star;
	public float hpPct;
	public float atkPct;
	public float moveSpeedPct;
	
}
