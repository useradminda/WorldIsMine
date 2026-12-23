using Newtonsoft.Json;
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

/// <summary>加载整星属性奖励表，供玩家养成数据重算时查询。</summary>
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

    /// <summary>从流式资源目录读取已导出的奖励数据。</summary>
    private void init()
    {
        string path = Path.Combine(
            Application.streamingAssetsPath,
            "JsonData",
            "HeroStarBonusCfg.json");
        string json = File.ReadAllText(path);
        dataList = JsonConvert.DeserializeObject<List<HeroStarBonusCfg>>(json);
    }

    /// <summary>按唯一行编号查询一条奖励配置。</summary>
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

/// <summary>指定整星新增的生命、攻击和移速百分比，供单个武将累计。</summary>
public class HeroStarBonusCfg
{
	public int id;
	public int heroCfgId;
	public int star;
	public float hpPct;
	public float atkPct;
	public float moveSpeedPct;
}
