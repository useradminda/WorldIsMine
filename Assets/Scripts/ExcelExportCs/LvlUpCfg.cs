using Newtonsoft.Json;
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

public class LvlUpCfgConfig
{
    private static LvlUpCfgConfig ins;
    public static LvlUpCfgConfig Ins
    {
        get
        {
            if(ins == null)
            {
                ins = new LvlUpCfgConfig();
                ins.init();
            }
            return ins;
        }
    }

    private List<LvlUpCfg> dataList = new List<LvlUpCfg>();
    public List<LvlUpCfg> ConfigDataList => dataList;

    private void init()
    {
        string path = Path.Combine(
            Application.streamingAssetsPath,
            "JsonData",
            "LvlUpCfg.json");
        string json = File.ReadAllText(path);
        dataList = JsonConvert.DeserializeObject<List<LvlUpCfg>>(json);
    }

    public LvlUpCfg SearchById(int id)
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

public class LvlUpCfg
{
	public int id;
	public int hpLvlUp;
	public int atkLvlUpByFiveLvl;
	public int needExp;
	
}
