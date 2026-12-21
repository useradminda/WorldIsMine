using UnityEngine;
using UnityEngine.UI;

/// <summary>战场头顶信息和武将征召立绘共用的五颗星，每颗星由五个独立星角组成。</summary>
public sealed class BattleHeroStarRow : MonoBehaviour
{
    [Tooltip("从左到右五颗星，每颗从顶角开始顺时针排列五个独立星角。")]
    [SerializeField] private Image[] starPoints;
    private int displayedPoints = -1;

    /// <summary>每阶点亮一角，首次同步全部星角，之后只切换发生变化的部分。</summary>
    public void SetStars(int stars)
    {
        int count = Mathf.Clamp(stars, 0, starPoints.Length);
        if (count == displayedPoints) return;

        int first = displayedPoints < 0 ? 0 : Mathf.Min(displayedPoints, count);
        int end = displayedPoints < 0 ? starPoints.Length : Mathf.Max(displayedPoints, count);
        for (int i = first; i < end; i++)
        {
            starPoints[i].gameObject.SetActive(i < count);
        }
        displayedPoints = count;
    }
}
