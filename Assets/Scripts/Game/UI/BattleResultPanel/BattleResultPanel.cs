using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public sealed class BattleResultPanel : MonoBehaviour
{

    public static BattleResultPanel Instance { get; private set; }

    [SerializeField] private GameObject redVictoryObject;
    [SerializeField] private GameObject blueVictoryObject;
    [SerializeField] private BattleResultRankItem rankItemPrefab;
    [SerializeField] private Transform rankRoot;
    [SerializeField] private Image redWordImg;
    [SerializeField] private Image blueWordImg;

    [SerializeField, Range(0f, 0.95f)] private float dissolveProgress;

    private readonly List<BattleResultRankItem> cachedItems = new List<BattleResultRankItem>();
    private readonly List<BattleResultRankItem> activeItems = new List<BattleResultRankItem>();
    private Material sharedWordMaterial;
    private static readonly int DissolveProgressId = Shader.PropertyToID("_DissolveProgress");

    [SerializeField] private GameObject center;

    [SerializeField] private Button CloseBtn;

    public float DissolveProgress
    {
        get => dissolveProgress;
        set
        {
            dissolveProgress = Mathf.Clamp(value, 0f, 0.95f);
            ApplyDissolveProgress();
        }
    }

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

    private void OnDidApplyAnimationProperties()
    {
        ApplyDissolveProgress();
    }

    private void OnDestroy()
    {
        if (sharedWordMaterial != null)
        {
            Destroy(sharedWordMaterial);
            sharedWordMaterial = null;
        }

        if (Instance == this) Instance = null;
    }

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

    public void Hide()
    {
        ClearActiveItems();
        if (redVictoryObject != null) redVictoryObject.SetActive(false);
        if (blueVictoryObject != null) blueVictoryObject.SetActive(false);
        gameObject.SetActive(false);
    }

    private static int ComparePlayers(BattlePlayer left, BattlePlayer right)
    {
        int result = right.RechargeCount.CompareTo(left.RechargeCount);
        if (result != 0) return result;
        result = right.SharedScore.CompareTo(left.SharedScore);
        return result != 0 ? result : right.KillCount.CompareTo(left.KillCount);
    }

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

    private void ClearActiveItems()
    {
        for (int i = 0; i < activeItems.Count; i++)
        {
            if (activeItems[i] != null) activeItems[i].gameObject.SetActive(false);
        }
        activeItems.Clear();
    }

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

    private void ApplyDissolveProgress()
    {
        if (sharedWordMaterial != null && sharedWordMaterial.HasProperty(DissolveProgressId))
        {
            sharedWordMaterial.SetFloat(DissolveProgressId, Mathf.Clamp(dissolveProgress, 0f, 0.95f));
        }
    }

    private void onClickCloseBtn()
    {
        if (!WorldIsMine.Net.Platform.LivePlatform.CanStart) return;
        var engine = BattleEngine.Instance;
        var sameSession = WorldIsMine.Net.Platform.LivePlatform.Required
            ? WorldIsMine.Net.Runtime.NetworkRuntime.Instance.CaptureLiveSession() : null;
        // 重建会隐藏结算面板。若这时断流，恢复后继续本次点击，避免失去开局入口。
        if (!engine.RestartBattle() || sameSession?.Invoke() == false) return;
        if (!engine.StartBattle() && sameSession != null && !engine.IsLocalStartPending)
            engine.LiveBattle.RequestLocalRestart(sameSession);
    }
}
