using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 战场自动滚木控制器。
/// 按阵营独立计时，周期性调用全局技能管理器发射一批滚木。
/// </summary>
public class BattleAutoGlobalWoodController : MonoBehaviour
{
    [Serializable]
    public class AutoWoodEntry
    {
        [Header("启用自动滚木")]
        public bool enabled = true;
        [Header("阵营")]
        public ECampType campType;
        [Header("飞行器配置 ID")]
        public int flyObjectCfgId;
        [Header("技能配置 ID")]
        public int skillCfgId;
        [Header("释放间隔（秒）"), Min(0.1f)]
        public float interval = 60f;
        [Header("每次滚木数量"), Min(1)]
        public int projectileCount = GlobalSkillManager.GlobalWoodProjectileCount;
        [Header("同批次滚木最大随机出生间隔（秒）"), Range(0f, 1f)]
        public float launchRandomInterval = GlobalSkillManager.GlobalWoodLaunchRandomInterval;
        [Header("敌方城门前移距离 S"), Min(0f)]
        public float gateDistance = GlobalSkillManager.GlobalWoodGateDistance;
        [Header("起始点后移距离"), Min(0f)]
        public float originBackwardDistance = GlobalSkillManager.GlobalWoodOriginBackwardDistance;
        [Header("起始点高度"), Min(0f)]
        public float originHeight = GlobalSkillManager.GlobalWoodOriginHeight;
        [Header("首次释放延迟（秒）"), Min(0f)]
        public float firstCastDelay;
    }

    [Header("自动滚木配置")]
    [SerializeField] private bool enableAutoWood;
    [SerializeField] private List<AutoWoodEntry> entries = new List<AutoWoodEntry>();

    private readonly List<RuntimeEntry> runtimeEntries = new List<RuntimeEntry>();
    private BattleEngine battleEngine;
    private float battleElapsedTime;
    private bool initialized;
    private bool battleFinished;

    private class RuntimeEntry
    {
        public AutoWoodEntry Config;
        public float NextCastTime;
    }

    /// <summary>
    /// 由战斗引擎初始化自动滚木配置和倒计时。
    /// </summary>
    public void Initialize(BattleEngine engine)
    {
        if (battleEngine != null)
        {
            battleEngine.BattleFinishedFunction -= OnBattleFinished;
        }

        battleEngine = engine;
        battleElapsedTime = 0f;
        battleFinished = false;
        runtimeEntries.Clear();
        initialized = false;
        if (battleEngine == null || !enableAutoWood)
        {
            return;
        }

        battleEngine.BattleFinishedFunction += OnBattleFinished;
        for (int i = 0; i < entries.Count; i++)
        {
            AutoWoodEntry config = entries[i];
            if (!IsValidConfig(config))
            {
                continue;
            }

            runtimeEntries.Add(new RuntimeEntry
            {
                Config = config,
                NextCastTime = Mathf.Max(0f, config.firstCastDelay)
            });
        }

        initialized = runtimeEntries.Count > 0;
    }

    /// <summary>
    /// 推进自动滚木计时并在到点时释放一批滚木。
    /// </summary>
    private void Update()
    {
        if (!initialized || battleFinished || battleEngine == null || !battleEngine.IsBattleStarted)
        {
            return;
        }

        battleElapsedTime += Time.deltaTime;
        for (int i = 0; i < runtimeEntries.Count; i++)
        {
            RuntimeEntry runtimeEntry = runtimeEntries[i];
            if (battleElapsedTime < runtimeEntry.NextCastTime)
            {
                continue;
            }

            AutoWoodEntry config = runtimeEntry.Config;
            GlobalSkillManager.Instance.ApplyGlobalWood(
                config.campType,
                config.flyObjectCfgId,
                config.skillCfgId,
                config.projectileCount,
                config.gateDistance,
                config.originBackwardDistance,
                config.originHeight,
                config.launchRandomInterval);
            runtimeEntry.NextCastTime = battleElapsedTime + Mathf.Max(0.1f, config.interval);
        }
    }

    /// <summary>
    /// 检查自动滚木配置是否具备有效的技能和时间参数。
    /// </summary>
    private bool IsValidConfig(AutoWoodEntry config)
    {
        return config != null
            && config.enabled
            && config.flyObjectCfgId > 0
            && config.skillCfgId > 0
            && config.interval > 0f
            && config.projectileCount > 0;
    }

    /// <summary>
    /// 标记战斗结束，停止后续自动滚木。
    /// </summary>
    private void OnBattleFinished(ECampType winnerCamp)
    {
        battleFinished = true;
    }

    /// <summary>
    /// 清理战斗事件订阅。
    /// </summary>
    private void OnDestroy()
    {
        if (battleEngine != null)
        {
            battleEngine.BattleFinishedFunction -= OnBattleFinished;
        }
    }

    /// <summary>
    /// 在 Inspector 修改配置时限制时间、数量和间隔范围。
    /// </summary>
    private void OnValidate()
    {
        for (int i = 0; i < entries.Count; i++)
        {
            AutoWoodEntry config = entries[i];
            if (config == null)
            {
                continue;
            }

            config.interval = Mathf.Max(0.1f, config.interval);
            config.projectileCount = Mathf.Max(1, config.projectileCount);
            config.launchRandomInterval = Mathf.Clamp(config.launchRandomInterval, 0f, 1f);
            config.gateDistance = Mathf.Max(0f, config.gateDistance);
            config.originBackwardDistance = Mathf.Max(0f, config.originBackwardDistance);
            config.originHeight = Mathf.Max(0f, config.originHeight);
            config.firstCastDelay = Mathf.Max(0f, config.firstCastDelay);
        }
    }
}
