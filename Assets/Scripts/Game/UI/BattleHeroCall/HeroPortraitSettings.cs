using System;
using UnityEngine;

/// <summary>集中配置各武将立绘的运动参数，供红蓝召唤位及英雄信息面板共享。</summary>
public sealed class HeroPortraitSettings : ScriptableObject
{
    /// <summary>以原图上的三个位置描述一片衣摆或发梢，沿长度逐渐增加摆动和相位延迟。</summary>
    [Serializable]
    public struct Flow
    {
        [InspectorName("起点")] public Vector2 start;
        [InspectorName("经过点")] public Vector2 bend;
        [InspectorName("末端")] public Vector2 end;
        [InspectorName("覆盖半径"), Min(1)] public float radius;
        [InspectorName("末端摆幅"), Range(-9, 9)] public float amplitude;
    }

    /// <summary>单个武将的节奏及作用区域，坐标以左上角为零点，右下角为 (252,315)。</summary>
    [Serializable]
    public sealed class Profile
    {
        [InspectorName("武将")] public string heroName;
        [InspectorName("配置编号")] public int id;
        [Header("动作节奏")]
        [InspectorName("呼吸周期（秒）"), Range(2, 7)] public float period;
        [InspectorName("呼吸高度"), Range(0, 4)] public float lift;
        [InspectorName("身体侧移"), Range(-3, 3)] public float sway;
        [InspectorName("点头角度"), Range(0, 3)] public float nod;
        [InspectorName("持物摆角"), Range(-4, 4)] public float swing;
        [InspectorName("风动周期（秒）"), Range(1, 6)] public float windPeriod;
        [InspectorName("召唤力度"), Range(0, 1.5f)] public float entrance;
        [Header("局部范围（左上为原点，画幅 252 × 315）")]
        [InspectorName("腰带中心")] public Vector2 belt;
        [InspectorName("面部中心")] public Vector2 face;
        [InspectorName("面部半径")] public Vector2 faceRadius;
        [InspectorName("握持点")] public Vector2 grip;
        [InspectorName("持物前端")] public Vector2 tip;
        [InspectorName("持物后端")] public Vector2 tail;
        [InspectorName("持物半径"), Min(1)] public float width;
        [InspectorName("副手中心")] public Vector2 hand;
        [InspectorName("副手半径")] public Vector2 handRadius;
        [InspectorName("发梢、冠翎、胡须")] public Flow[] hair;
        [InspectorName("披风或宽袖")] public Flow cape;
    }

    [InspectorName("整体动作强度"), Range(0, 1.5f)] public float intensity = 1f;
    [SerializeField, InspectorName("武将参数")] private Profile[] heroes;

    // 修改参数后由展示中的组件重新计算局部范围，不影响未显示的英雄。
    public int Revision { get; private set; }

    /// <summary>记录检查器里的编辑，避免在每帧逐项比较配置。</summary>
    private void OnValidate()
    {
        Revision++;
    }

    /// <summary>按武将编号选择对应设置，未配置的立绘保持静止。</summary>
    public Profile Find(int id)
    {
        foreach (Profile hero in heroes)
            if (hero.id == id) return hero;
        return null;
    }
}
