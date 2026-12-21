using UnityEngine;
using UnityEngine.UI;

/// <summary>战场头顶信息和武将征召立绘共用的五颗星，每颗星由五个独立星角组成。</summary>
public sealed class BattleHeroStarRow : MonoBehaviour
{
    [Tooltip("头顶横排从左到右，召唤竖排从上到下。每颗星从顶角开始顺时针绑定五个星角。")]
    [SerializeField] private Image[] starPoints;
    private int displayedCornerStar = -1;

    /// <summary>每阶点亮一角，首次同步全部星角，之后只切换发生变化的部分。</summary>
    public void SetCornerStar(int cornerStar)
    {
        int count = Mathf.Clamp(cornerStar, 0, starPoints.Length);
        if (count == displayedCornerStar) return;

        int first = displayedCornerStar < 0 ? 0 : Mathf.Min(displayedCornerStar, count);
        int end = displayedCornerStar < 0 ? starPoints.Length : Mathf.Max(displayedCornerStar, count);
        for (int i = first; i < end; i++)
        {
            starPoints[i].gameObject.SetActive(i < count);
        }
        displayedCornerStar = count;
    }
}
