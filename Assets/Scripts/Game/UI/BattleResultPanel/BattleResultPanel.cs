using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 战斗结果面板管理器，负责显示胜利方标识、排行列表以及胜利艺术字的燃烧出现效果。
/// 红蓝两个 WordImg 共用同一个运行时材质实例和同一个燃烧进度参数。
/// </summary>
public sealed class BattleResultPanel : MonoBehaviour
{
    /// <summary>当前场景中的结果面板单例。</summary>
    public static BattleResultPanel Instance { get; private set; }

    [SerializeField] private GameObject redVictoryObject;
    [SerializeField] private GameObject blueVictoryObject;
    [SerializeField] private BattleResultRankItem rankItemPrefab;
    [SerializeField] private Transform rankRoot;
    [SerializeField] private Image redWordImg;
    [SerializeField] private Image blueWordImg;

    /// <summary>胜利艺术字的燃烧进度，可直接在 Unity Animation 中打关键帧。</summary>
    [SerializeField, Range(0f, 0.95f)] private float dissolveProgress;

    private readonly List<BattleResultRankItem> cachedItems = new List<BattleResultRankItem>();
    private readonly List<BattleResultRankItem> activeItems = new List<BattleResultRankItem>();
    private Material sharedWordMaterial;
    private static readonly int DissolveProgressId = Shader.PropertyToID("_DissolveProgress");

    [SerializeField] private GameObject center;

    [SerializeField] private Button CloseBtn;

    /// <summary>当前胜利艺术字的燃烧进度，供动画和代码共同控制。</summary>
    public float DissolveProgress
    {
        get => dissolveProgress;
        set
        {
            dissolveProgress = Mathf.Clamp(value, 0f, 0.95f);
            ApplyDissolveProgress();
        }
    }

    /// <summary>初始化单例、创建共享材质并隐藏结果面板。</summary>
    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        CreateSharedWordMaterial();
        ApplyDissolveProgress();
        Hide();

        CloseBtn.GetComponent<Button>().onClick.RemoveAllListeners();
        CloseBtn.GetComponent<Button>().onClick.AddListener(onClickCloseBtn);
    }

    /// <summary>同步动画系统写入的燃烧字段到共享材质。</summary>
    private void OnDidApplyAnimationProperties()
    {
        ApplyDissolveProgress();
    }

    /// <summary>销毁运行时材质并清理结果面板单例。</summary>
    private void OnDestroy()
    {
        if (sharedWordMaterial != null)
        {
            Destroy(sharedWordMaterial);
            sharedWordMaterial = null;
        }

        if (Instance == this) Instance = null;
    }

    /// <summary>显示胜利方标识并刷新玩家排行。</summary>
    public void ShowResult(ECampType winnerCamp)
    {
        center.gameObject.SetActive(true);
        gameObject.GetComponent<Animator>().enabled = true;
        gameObject.SetActive(true);
        if (redVictoryObject != null) redVictoryObject.SetActive(winnerCamp == ECampType.Red);
        if (blueVictoryObject != null) blueVictoryObject.SetActive(winnerCamp == ECampType.Blue);
        ClearActiveItems();

        List<BattlePlayer> players = BattlePlayerManager.Instance.GetAllPlayers();
        players.Sort(ComparePlayers);
        for (int i = 0; i < players.Count; i++)
        {
            BattleResultRankItem item = GetOrCreateItem();
            if (item == null) continue;
            item.Bind(i + 1, players[i]);
            item.gameObject.SetActive(true);
            activeItems.Add(item);
        }
    }

    /// <summary>隐藏结果面板并回收当前显示的排行项。</summary>
    public void Hide()
    {
        ClearActiveItems();
        if (redVictoryObject != null) redVictoryObject.SetActive(false);
        if (blueVictoryObject != null) blueVictoryObject.SetActive(false);
        gameObject.SetActive(false);
    }

    /// <summary>按照充值数量、瓜分积分和击杀数降序排列玩家。</summary>
    private static int ComparePlayers(BattlePlayer left, BattlePlayer right)
    {
        int result = right.RechargeCount.CompareTo(left.RechargeCount);
        if (result != 0) return result;
        result = right.SharedScore.CompareTo(left.SharedScore);
        return result != 0 ? result : right.KillCount.CompareTo(left.KillCount);
    }

    /// <summary>获取未使用的排行项或创建新的排行项。</summary>
    private BattleResultRankItem GetOrCreateItem()
    {
        for (int i = 0; i < cachedItems.Count; i++)
        {
            if (!cachedItems[i].gameObject.activeSelf) return cachedItems[i];
        }

        if (rankItemPrefab == null || rankRoot == null) return null;
        BattleResultRankItem item = Instantiate(rankItemPrefab, rankRoot);
        cachedItems.Add(item);
        return item;
    }

    /// <summary>隐藏当前已经显示的排行项。</summary>
    private void ClearActiveItems()
    {
        for (int i = 0; i < activeItems.Count; i++)
        {
            if (activeItems[i] != null) activeItems[i].gameObject.SetActive(false);
        }
        activeItems.Clear();
    }

    /// <summary>从红蓝胜利艺术字的原材质创建一个供两张图片共用的运行时材质。</summary>
    private void CreateSharedWordMaterial()
    {
        Material sourceMaterial = redWordImg != null && redWordImg.material != null
            ? redWordImg.material
            : blueWordImg != null ? blueWordImg.material : null;
        if (sourceMaterial == null) return;

        sharedWordMaterial = new Material(sourceMaterial);
        if (redWordImg != null) redWordImg.material = sharedWordMaterial;
        if (blueWordImg != null) blueWordImg.material = sharedWordMaterial;
    }

    /// <summary>将当前燃烧进度写入红蓝艺术字共用材质。</summary>
    private void ApplyDissolveProgress()
    {
        if (sharedWordMaterial != null && sharedWordMaterial.HasProperty(DissolveProgressId))
        {
            sharedWordMaterial.SetFloat(DissolveProgressId, Mathf.Clamp(dissolveProgress, 0f, 0.95f));
        }
    }

    private void onClickCloseBtn()
    {
        BattleEngine.Instance.RestartBattle();
    }
}
