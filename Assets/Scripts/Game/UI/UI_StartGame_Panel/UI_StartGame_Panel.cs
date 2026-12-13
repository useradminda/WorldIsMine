using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
public class UI_StartGame_Panel : MonoBehaviour
{
    public Button BeginButton;

    private void Awake()
    {
        BeginButton.onClick.AddListener(beginBattle);
    }

    void Start()
    {

    }

    void Update()
    {

    }

    void beginBattle()
    {
        BattleEngine.Instance.StartBattle();
        gameObject.SetActive(false);
    }
}
