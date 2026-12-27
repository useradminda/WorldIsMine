using Newtonsoft.Json;
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

/// <summary>读取武将信息界面的技能图标配置，供展示各整星品级使用。</summary>
public class HeroSkillIconCfgConfig
{
    private static HeroSkillIconCfgConfig ins;
    public static HeroSkillIconCfgConfig Ins
    {
        get
        {
            if(ins == null)
            {
                ins = new HeroSkillIconCfgConfig();
                ins.init();
            }
            return ins;
        }
    }

    private List<HeroSkillIconCfg> dataList = new List<HeroSkillIconCfg>();
    public List<HeroSkillIconCfg> ConfigDataList => dataList;

    /// <summary>首次使用时载入导表生成的技能图标记录。</summary>
    private void init()
    {
        string path = Path.Combine(
            Application.streamingAssetsPath,
            "JsonData",
            "HeroSkillIconCfg.json");
        string json = File.ReadAllText(path);
        dataList = JsonConvert.DeserializeObject<List<HeroSkillIconCfg>>(json);
    }

    /// <summary>按武将配置编号查询，允许多位武将拥有相同的基础技能。</summary>
    public HeroSkillIconCfg SearchById(int id)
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

/// <summary>记录一位武将的基础技能和一、三、五星的技能编号及对应图标名。</summary>
public class HeroSkillIconCfg
{
	public int id;
	public string heroName;
	public int skillId;
	public string skillName;
	public int lowSkillId;
	public string lowIcon;
	public int midSkillId;
	public string midIcon;
	public int highSkillId;
	public string highIcon;
}
