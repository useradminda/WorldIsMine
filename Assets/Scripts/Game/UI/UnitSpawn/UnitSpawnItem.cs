using UnityEngine;
using UnityEngine.UI;

public class UnitSpawnItem : MonoBehaviour
{
    [SerializeField] private Image unitIcon;
    [SerializeField] private Text unitNameText;
    [SerializeField] private Text countText;

    public void SetData(string unitName, Sprite icon, int count)
    {
        unitNameText.text = unitName;
        unitIcon.sprite = icon;
        countText.text = count.ToString();
    }
}
