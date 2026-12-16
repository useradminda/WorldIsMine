using Newtonsoft.Json;
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

public class GiftCfgConfig
{
    private static GiftCfgConfig ins;
    public static GiftCfgConfig Ins
    {
        get
        {
            if(ins == null)
            {
                ins = new GiftCfgConfig();
                ins.init();
            }
            return ins;
        }
    }

    private List<GiftCfg> dataList = new List<GiftCfg>();
    public List<GiftCfg> ConfigDataList => dataList;

    private void init()
    {
        string path = Path.Combine(
            Application.streamingAssetsPath,
            "JsonData",
            "GiftCfg.json");
        string json = File.ReadAllText(path);
        dataList = JsonConvert.DeserializeObject<List<GiftCfg>>(json);
    }

    public GiftCfg SearchById(int id)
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

public class GiftCfg
{
	public int id;
	public string name;
	public string des;
	public int price;
	public string priceRMB;
	public int callHeroNeedCount;
	public string callHeroId;
	public string callHeroDes;
	public string heroPrice;
	public string callSoldierId;
	public int callSoldierNeedCount;
	public int callSoldierCount;
	public string callSoldierDes;
	public string soldierPrice;
	public string Img;
	
}
