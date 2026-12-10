using System.Collections.Generic;
using UnityEngine;

public class TranslateAreaFlyObject : FlyObjectLogicBase
{

    private const int MaxTranslateCost = 100;
    private const int SoldierTranslateCost = 1;
    private const int HeroTranslateCost = 20;

    private int searchRequest = -1;
    private bool searchPending;
    private bool destroyed;
    private float liveTime;
    private int translatedCost;
    private readonly List<int> resultIndices = new List<int>();
    private readonly List<int> resultUids = new List<int>();
    private int nearestIndex = -1;
    private int randomIndex = -1;

    public override void SetFlyObjectInfo(
        FlyObjectCfg flyObjectCfg, Vector3 oriPos, Vector3 tarPos,
        UnitLogicBase atkUnitLogic, List<UnitLogicBase> targetLogicList,
        UnitLogicBase searchTargetLogic, SkillLogicBase skillLogic,
        int attackDamage, int flyUIndex)
    {
        base.SetFlyObjectInfo(flyObjectCfg, oriPos, tarPos, atkUnitLogic,
            targetLogicList, searchTargetLogic, skillLogic, attackDamage, flyUIndex);
        destroyed = false;
        searchPending = false;
        liveTime = flyObjectCfg.liveTime;
        translatedCost = 0;
        resultIndices.Clear();
        resultUids.Clear();
        mTarPos = tarPos;
        mFlyObjectGob = UnitViewFactory.CreateGob(flyObjectCfg.prefab, mTarPos, Vector3.zero);
    }

    public override void FlyObjectUpdate(float dt)
    {
        if (destroyed) return;
        if (translatedCost >= MaxTranslateCost)
        {
            Die();
            return;
        }
            liveTime -= dt;
        if (liveTime <= 0f)
        {
            Die();
            return;
        }
        if (!searchPending)
        {
            searchRequest = MapCellManager.Instance.RequestSearch(
                mTarPos, mSkillLogic.SkillCfg.skillArea, mAtkUnitLogic.OtherCampTypeInt);
            searchPending = searchRequest >= 0;
        }
    }

    public override void FlyObjectLateUpdate(float dt)
    {
        if (destroyed || !searchPending) return;
        resultIndices.Clear();
        nearestIndex = -1;
        randomIndex = -1;
        MapCellManager.Instance.GetResult(searchRequest, resultIndices, ref nearestIndex, ref randomIndex);
        UnitTargetSnapshot.Capture(resultIndices, resultUids);
        searchPending = false;

        for (int i = 0; i < resultIndices.Count; i++)
        {
            if (!UnitTargetSnapshot.TryGet(resultIndices, resultUids, i, out UnitLogicBase enemy)
                || enemy == null || enemy.IsDead || enemy.CampTypeInt == mAtkUnitLogic.CampTypeInt
                || BattleEngine.Instance == null || enemy.Agenter == null)
            {
                continue;
            }
            int translateCost = UnitFactory.IsHero(enemy.SoliderCfg.id)
                ? HeroTranslateCost
                : SoldierTranslateCost;
            if (translatedCost >= MaxTranslateCost)
            {
                break;
            }
            playTranslateEffect(enemy.CurPos);

            Vector3 doorPoint = BattleEngine.Instance.GetCityDoorPoint(enemy.CampType);
            Vector3 doorForward = BattleEngine.Instance.GetCityDoorForward(enemy.CampType);
            enemy.TeleportTo(doorPoint, doorForward);
            translatedCost += translateCost;
        }

        if (translatedCost >= MaxTranslateCost)
        {
            Die();
        }
    }

    public override void ClearForBattle()
    {
        Die();
    }

    private void Die()
    {
        if (destroyed) return;
            destroyed = true;
        if (mFlyObjectGob != null)
        {
            UnitViewFactory.RemoveGob(mFlyObjectCfg.prefab, mFlyObjectGob);
            mFlyObjectGob = null;
        }
        UnitFactory.RemoveFlyObjectLogic(this);
    }

    private void playTranslateEffect(Vector3 pos)
    {
        string arrivePrefab = mFlyObjectCfg.arrivePrefab;
        if (arrivePrefab == "")
            return;
        GameObject arrivePrefabGO = UnitViewFactory.CreateGob(arrivePrefab, pos, Vector3.zero);
        arrivePrefabGO.GetOrAddComponent<RecycleGobComponent>().SetRecycleGobTime(1, arrivePrefab);
    }
}

