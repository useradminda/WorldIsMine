using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

/// <summary>结算正前方矩形伤害，可按配置击退受击后存活的敌军。</summary>
public class RectSkill : SkillLogicBase
{
    private readonly HashSet<int> damagedUnitIndices = new HashSet<int>();
    private Vector3 castForward = Vector3.forward;
    private Vector3 castRight;
    private readonly float rectWidth;
    private readonly float rectLength;
    private readonly float knockbackDistance;
    private readonly float knockbackDuration;
    private readonly bool validRect;

    /// <summary>创建技能时读取一次矩形尺寸和可选的击退参数。</summary>
    public RectSkill(UnitLogicBase unitLogic, SkillCfg skillCfg) : base(unitLogic, skillCfg)
    {
        string[] values = (skillCfg.skillParam ?? string.Empty)
            .Split(new[] { ',', '|', ';', '/', ' ', '_' }, StringSplitOptions.RemoveEmptyEntries);
        validRect = (values.Length == 2 || values.Length == 4)
            && TryReadPositive(values[0], out rectLength)
            && TryReadPositive(values[1], out rectWidth)
            && (values.Length == 2 || (TryReadPositive(values[2], out knockbackDistance)
                && TryReadPositive(values[3], out knockbackDuration)));
        if (!validRect)
            Debug.LogError($"矩形技能参数应为：长度,宽度 或 长度,宽度,击退距离,击退秒数，技能编号={skillCfg.id}");
    }

    public override bool RequiresAreaSearch => false;

    /// <summary>只调整龙形刀气的长宽和方向，脚下的释放特效沿用原尺寸。</summary>
    protected override void ConfigureStartEffect(GameObject effect)
    {
        if (validRect && effect.TryGetComponent<CrimsonTideCast>(out var tide))
            tide.FitRectangle(rectLength, rectWidth, GetCastForward());
    }

    /// <summary>延迟攻击沿用起手目标，目标已失效时仍朝起手落点结算。</summary>
    public override void OnSkillDoEffect(UnitLogicBase target, List<int> resultUnitIndexList)
    {
        if (!validRect)
        {
            return;
        }

        castForward = SkillCfg.trigerSkillTime > 0f
            ? GetCastForward(target != null ? target.GetClosestPoint(UnitLogic.CurPos) : DelayedTargetPosition)
            : GetCastForward();
        castRight = Vector3.Cross(Vector3.up, castForward);
        damagedUnitIndices.Clear();

        int attackDamage = GetAttackDamageSnapshot();

        List<UnitLogicBase> enemyUnits = UnitManager.Instance.GetCampUnitList(
            UnitLogic.CampType == ECampType.Red ? ECampType.Blue : ECampType.Red);
        for (int i = 0; i < enemyUnits.Count; i++)
        {
            TryDamageTarget(enemyUnits[i], attackDamage);
        }
        TryDamageTarget(UnitManager.Instance.GetOtherWallLogic(UnitLogic.CampType), attackDamage);
    }

    /// <summary>每个命中目标只结算一次，保命效果生效后再判断是否击退。</summary>
    private void TryDamageTarget(UnitLogicBase target, int attackDamage)
    {
        if (target == null || target.IsDead || target.CampTypeInt == UnitLogic.CampTypeInt
            || damagedUnitIndices.Contains(target.Index))
        {
            return;
        }

        Vector3 offset = target.GetClosestPoint(UnitLogic.CurPos) - UnitLogic.CurPos;
        offset.y = 0f;
        float forwardDistance = Vector3.Dot(offset, castForward);
        float sideDistance = Vector3.Dot(offset, castRight);
        if (forwardDistance < 0f || forwardDistance > rectLength
            || Mathf.Abs(sideDistance) > rectWidth * 0.5f)
        {
            return;
        }

        damagedUnitIndices.Add(target.Index);
        BattleLogicDamageTools.DoDamage(
            UnitLogic,
            target,
            GetFinalDamage(attackDamage, target),
            target.UId,
            SkillCfg.dieType,
            target.CurPos);
        if (knockbackDistance > 0f && !target.IsDead && target.UnitType == EUnitType.Solider)
        {
            // 按命中时攻击者指向受击者的水平方向击退，位置重合时沿用出招方向。
            Vector3 direction = offset.normalized;
            if (direction == Vector3.zero)
                direction = castForward;
            target.StartKnockback(direction * knockbackDistance, knockbackDuration);
        }
        ApplyBuffs(target);
    }

    /// <summary>优先使用本次技能的落点，即时攻击沿用当前索敌方向。</summary>
    private Vector3 GetCastForward(Vector3? aimPosition = null)
    {
        Vector3 direction = aimPosition.HasValue
            ? aimPosition.Value - UnitLogic.CurPos
            : UnitLogic.TargetForward;

        direction.y = 0f;
        if (direction.sqrMagnitude <= 0.0001f && UnitLogic.UnitView != null)
        {
            direction = UnitLogic.UnitView.transform.forward;
            direction.y = 0f;
        }
        if (direction.sqrMagnitude <= 0.0001f)
        {
            direction = Vector3.forward;
        }

        return direction.normalized;
    }

    /// <summary>按配置表使用的小数点格式读取有限正数。</summary>
    private static bool TryReadPositive(string text, out float value)
    {
        return float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value)
            && value > 0f && !float.IsInfinity(value);
    }
}
