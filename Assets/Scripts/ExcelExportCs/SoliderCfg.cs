using Newtonsoft.Json;
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

public class SoliderCfgConfig
{
    private static SoliderCfgConfig ins;
    public static SoliderCfgConfig Ins
    {
        get
        {
            if(ins == null)
            {
                ins = new SoliderCfgConfig();
                ins.init();
            }
            return ins;
        }
    }

    private List<SoliderCfg> dataList = new List<SoliderCfg>();
    public List<SoliderCfg> ConfigDataList => dataList;

    private void init()
    {
        string path = Path.Combine(
            Application.streamingAssetsPath,
            "JsonData",
            "SoliderCfg.json");
        string json = File.ReadAllText(path);
        dataList = JsonConvert.DeserializeObject<List<SoliderCfg>>(json);
    }

    public SoliderCfg SearchById(int id)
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

public class SoliderCfg
{
	public int id;
	public string name;
	public string des;
	public int[] skill;
	public int exSKillId;
	public int hp;
	public int hpByLvl;
	public int atk;
	public float moveSpeed;
	public float radius;
	public int unitType;
	public float restrainValue;
	public string prefab;
	public int myLayer;
	public int[] ignoreLayer;
	public string aroundEffect;
	public float atkAnimTime;
	public string bigImg;
	public string headImg;
	public string lvUpEffect;
	public string weekSpecialEffect;
	public string monthSpecialEffect;
	public string moviePath;
	public string movieDes;
	public int[] starSkillIds;
	
}
