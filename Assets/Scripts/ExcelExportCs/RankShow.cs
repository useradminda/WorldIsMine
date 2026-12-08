using Newtonsoft.Json;
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

public class RankShowConfig
{
    private static RankShowConfig ins;
    public static RankShowConfig Ins
    {
        get
        {
            if(ins == null)
            {
                ins = new RankShowConfig();
                ins.init();
            }
            return ins;
        }
    }

    private List<RankShow> dataList = new List<RankShow>();
    public List<RankShow> ConfigDataList => dataList;

    private void init()
    {
        string path = Path.Combine(
            Application.streamingAssetsPath,
            "JsonData",
            "RankShow.json");
        string json = File.ReadAllText(path);
        dataList = JsonConvert.DeserializeObject<List<RankShow>>(json);
    }

    public RankShow SearchById(int id)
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

    /// <summary>按排行榜名次查找入场视频配置，供入场视频触发时读取视频地址和描述。</summary>
    public RankShow SearchByRank(int rank)
    {
        for (int i = 0; i < ConfigDataList.Count; i++)
        {
            if (ConfigDataList[i].rank == rank)
            {
                return ConfigDataList[i];
            }
        }
        return null;
    }
}

public class RankShow
{
	public int id;
	public int rank;
	public string moviePath;
	public string des;
	
}
