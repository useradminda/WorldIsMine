using UnityEngine;

/// <summary>一套武将残影的主体、亮边和暗边配色，主体透明度控制整套浓度。</summary>
[System.Serializable]
public struct HeroTrailTint
{
    public Color Body;
    public Color Highlight;
    public Color Edge;

    /// <summary>创建一个可独立调色的残影预设。</summary>
    public HeroTrailTint(Color body, Color highlight, Color edge)
    {
        Body = body;
        Highlight = highlight;
        Edge = edge;
    }
}

/// <summary>武将残影的初始参数，已保存的配置可从资源右键菜单重新载入这些默认值。</summary>
[System.Serializable]
public sealed class HeroAfterimageParameters
{
    [Header("普通档（默认三星）")]
    [InspectorName("残影开启星数"), Range(-1, 5)] public int UnlockStar = 3;
    [InspectorName("普通档颜色")] public HeroAfterimageSettings.Tint NormalTint = HeroAfterimageSettings.Tint.Ice;

    [Header("中阶档（默认四星）")]
    [InspectorName("中阶起始星数"), Range(-1, 5)] public int MidStar = 4;
    [InspectorName("中阶颜色")] public HeroAfterimageSettings.Tint MidTint = HeroAfterimageSettings.Tint.Violet;

    [Header("高阶档（默认五星，同一门槛优先取高阶）")]
    [UnityEngine.Serialization.FormerlySerializedAs("GoldStar")]
    [InspectorName("高阶起始星数"), Range(-1, 5)] public int HighStar = 5;
    [InspectorName("高阶颜色")] public HeroAfterimageSettings.Tint HighTint = HeroAfterimageSettings.Tint.Gold;

    [Header("持续留影（秒数表示整组姿势的替换周期）")]
    [InspectorName("残影数量"), Range(1, MaxCount)] public int Count = 3;
    [InspectorName("移动和待机留影秒数"), Range(0.1f, 1.5f)] public float Lifetime = 0.66f;
    [InspectorName("普攻和技能留影秒数"), Range(0.1f, 1.5f)] public float AttackLifetime = 0.48f;
    [Header("移动最小展开距离（普攻、技能、待机固定零偏移）")]
    [UnityEngine.Serialization.FormerlySerializedAs("Offset")]
    [InspectorName("移动偏移"), Range(0f, 10f)] public float MoveOffset = 4.5f;
    [InspectorName("最远一层浓度比例"), Range(0f, 1f)] public float FarOpacity = 0.58f;

    [Header("颜色预设（主体的 A 值控制浓度）")]
    [InspectorName("黑色主体")] public Color DarkColor = new Color(0.005f, 0.003f, 0.012f, 0.98f);
    [InspectorName("赤金主体")] public Color GoldColor = new Color(1f, 0.57f, 0.015f, 1f);
    [InspectorName("金色亮边")] public Color GoldHighlight = new Color(1f, 0.97f, 0.45f, 1f);
    [InspectorName("金色暗边")] public Color GoldEdge = new Color(0.88f, 0.18f, 0.01f, 1f);
    [InspectorName("冰蓝")] public HeroTrailTint Ice = new HeroTrailTint(
        new Color(0.12f, 0.62f, 0.98f, 0.95f), new Color(0.84f, 0.99f, 1f, 1f), new Color(0.12f, 0.33f, 0.88f, 1f));
    [InspectorName("紫电")] public HeroTrailTint Violet = new HeroTrailTint(
        new Color(0.48f, 0.12f, 0.92f, 0.97f), new Color(0.98f, 0.69f, 1f, 1f), new Color(0.2f, 0.025f, 0.46f, 1f));
    [InspectorName("翡翠")] public HeroTrailTint Jade = new HeroTrailTint(
        new Color(0.01f, 0.68f, 0.46f, 0.98f), new Color(0.68f, 1f, 0.84f, 1f), new Color(0.005f, 0.28f, 0.29f, 1f));
    [InspectorName("朱红")] public HeroTrailTint Crimson = new HeroTrailTint(
        new Color(0.95f, 0.085f, 0.035f, 0.98f), new Color(1f, 0.68f, 0.29f, 1f), new Color(0.43f, 0.01f, 0.065f, 1f));

    public const int MaxCount = 5;
}

/// <summary>武将残影共享配置，游戏与预览直接读取资源中的参数。</summary>
public sealed class HeroAfterimageSettings : ScriptableObject
{
    /// <summary>残影调色板索引，同一批次的武将可使用不同颜色。</summary>
    public enum Tint
    {
        [InspectorName("黑色")] Black,
        [InspectorName("赤金")] Gold,
        [InspectorName("冰蓝")] Ice,
        [InspectorName("紫电")] Violet,
        [InspectorName("翡翠")] Jade,
        [InspectorName("朱红")] Crimson
    }

    /// <summary>保留旧版模式编号，强制模式跳过星级门槛，不改变培养数据。</summary>
    public enum DisplayMode
    {
        [InspectorName("按星级")] ByStar = 0,
        [InspectorName("强制黑色")] Black = 1,
        [InspectorName("强制金色")] Gold = 2,
        [InspectorName("关闭")] Off = 3,
        [InspectorName("强制冰蓝")] Ice = 4,
        [InspectorName("强制紫电")] Violet = 5,
        [InspectorName("强制翡翠")] Jade = 6,
        [InspectorName("强制朱红")] Crimson = 7
    }

    [InspectorName("显示模式")] public DisplayMode Mode;
    [Header("以下参数直接生效，强制模式忽略星数门槛和档位")]
    [InspectorName("残影参数")] public HeroAfterimageParameters Custom = new HeroAfterimageParameters();
    public HeroAfterimageParameters Parameters => Custom;

    /// <summary>按整星数和模式选择残影配色，未解锁或关闭时跳过绘制。</summary>
    public bool TryGetTint(int star, out Tint tint)
    {
        switch (Mode)
        {
            case DisplayMode.ByStar:
                tint = star >= Custom.HighStar ? Custom.HighTint
                    : star >= Custom.MidStar ? Custom.MidTint
                    : Custom.NormalTint;
                return star >= Custom.UnlockStar;
            case DisplayMode.Black: tint = Tint.Black; return true;
            case DisplayMode.Gold: tint = Tint.Gold; return true;
            case DisplayMode.Ice: tint = Tint.Ice; return true;
            case DisplayMode.Violet: tint = Tint.Violet; return true;
            case DisplayMode.Jade: tint = Tint.Jade; return true;
            case DisplayMode.Crimson: tint = Tint.Crimson; return true;
            default: tint = Tint.Black; return false;
        }
    }

#if UNITY_EDITOR
    /// <summary>修改代码默认值后可主动载入，避免自动覆盖已调好的配置。</summary>
    [ContextMenu("从代码重新载入默认参数")]
    private void RestoreCodeDefaults()
    {
        UnityEditor.Undo.RecordObject(this, "载入残影默认参数");
        Custom = new HeroAfterimageParameters();
        UnityEditor.EditorUtility.SetDirty(this);
    }
#endif
}
