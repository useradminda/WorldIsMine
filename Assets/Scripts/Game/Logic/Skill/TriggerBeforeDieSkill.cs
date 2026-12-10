using System.Collections.Generic;
using UnityEngine;

public class TriggerBeforeDieSkill : SkillLogicBase
{
    public override bool IsTriggerBeforeDie => true;

    public TriggerBeforeDieSkill(UnitLogicBase unitLogic, SkillCfg skillCfg)
        : base(unitLogic, skillCfg)
    {
    }

    public override bool TryTriggerBeforeDie()
    {
        if (CurCD > 0f || UnitLogic == null || UnitLogic.IsDead)
        {
            return false;
        }
        SkillDoEffect(UnitLogic, null);
        return true;
    }

    public override void OnSkillDoEffect(UnitLogicBase target, System.Collections.Generic.List<int> resultUnitIndexList)
    {
        ApplyBuffs(UnitLogic);
        if (ContainsCallSoldierBuff())
        {
            SpawnSoldiersFromSkillParam();
        }
    }

    private bool ContainsCallSoldierBuff()
    {
        if (SkillCfg == null || SkillCfg.buffId == null)
        {
            return false;
        }

        for (int i = 0; i < SkillCfg.buffId.Length; i++)
        {
            if (SkillCfg.buffId[i] == 108)
            {
                return true;
            }
        }

        return false;
    }

    private void SpawnSoldiersFromSkillParam()
    {
        if (UnitLogic == null || UnitLogic.SoliderCfg == null || BattleEngine.Instance == null
            || string.IsNullOrWhiteSpace(SkillCfg.skillParam))
        {
            return;
        }

        string[] values = SkillCfg.skillParam.Split(new[] { ',', '|', ';', '/', ' ', '_' }, System.StringSplitOptions.RemoveEmptyEntries);
        if (values.Length < 2 || !int.TryParse(values[0], out int soldierId)
            || !int.TryParse(values[1], out int soldierCount) || soldierId <= 0 || soldierCount <= 0)
        {
            return;
        }

        SoliderCfg soldierCfg = SoliderCfgConfig.Ins.SearchById(soldierId);
        if (soldierCfg == null)
        {
            return;
        }

        Vector3 forward = UnitLogic.TargetForward;
        forward.y = 0f;
        if (forward.sqrMagnitude <= 0.0001f)
        {
            forward = BattleEngine.Instance.BornConfigIns.GetForward(UnitLogic.CampType);
        }
        forward.Normalize();
        Vector3 right = Vector3.Cross(Vector3.up, forward).normalized;
        float spacing = Mathf.Max(2f, soldierCfg.radius * 2f + BattleDefine.SpawnUnitPadding);
        List<Vector3> spawnPoints = new List<Vector3>(soldierCount);
        int columns = Mathf.Max(1, Mathf.CeilToInt(Mathf.Sqrt(soldierCount)));
        for (int i = 0; i < soldierCount; i++)
        {
            int row = i / columns;
            int column = i % columns;
            float lateral = (column - (columns - 1) * 0.5f) * spacing;
            float depth = row * spacing;
            spawnPoints.Add(UnitLogic.CurPos + right * lateral - forward * depth);
        }

        BattleEngine.Instance.CreateReinforcementUnits(soldierId, UnitLogic.CampType, spawnPoints, forward);
    }
}
