using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

public class SwordSpecialFlyObject : FlyObjectLogicBase
{

    private const float ConfigRingRadius = 3f;

    private const float ConfigRotationSpeed = 2f;

    private const float ConfigRiseDuration = 1.2f;

    private const float ConfigApexY = 6f;

    private const float ConfigHoldDuration = 1f;

    private const float ConfigLaunchStartInterval = 1f;

    private const float ConfigLaunchAcceleration = 0.25f;

    private const float ConfigLaunchMinInterval = 0.15f;

    private enum SwordPhase
    {
        扩散上升,
        高度悬停,
        俯冲攻击,
        已完成
    }

    private sealed class SwordState
    {
        public GameObject Gob;
        public Vector3 InitialRingPosition;
        public float RingAngle;
        public SwordPhase Phase;
        public bool DamageTriggered;
    }

    private readonly List<SwordState> swords = new List<SwordState>();
    private int swordCount;
    private float ringRadius;
    private float rotationSpeed;
    private float riseDuration;
    private float apexY;
    private float holdDuration;
    private float launchStartInterval;
    private float launchAcceleration;
    private float launchMinInterval;
    private float elapsed;
    private float holdElapsed;
    private float launchElapsed;
    private int launchedSwordCount;
    private bool destroyed;

    public override void SetFlyObjectInfo(
        FlyObjectCfg flyObjectCfg,
        Vector3 oriPos,
        Vector3 tarPos,
        UnitLogicBase atkUnitLogic,
        List<UnitLogicBase> targetLogicList,
        UnitLogicBase searchTargetUnit,
        SkillLogicBase skillLogic,
        int attackDamage,
        int flyUIndex)
    {
        base.SetFlyObjectInfo(
            flyObjectCfg,
            oriPos,
            tarPos,
            atkUnitLogic,
            targetLogicList,
            searchTargetUnit,
            skillLogic,
            attackDamage,
            flyUIndex);

        swords.Clear();
        elapsed = 0f;
        holdElapsed = 0f;
        launchElapsed = 0f;
        launchedSwordCount = 0;
        destroyed = false;

        ReadFlyParameters(flyObjectCfg.flyParam);
        CreateSwords(oriPos);
    }

    public override void FlyObjectUpdate(float dt)
    {
        if (destroyed)
        {
            return;
        }

        if (swords.Count == 0)
        {
            Die();
            return;
        }

        elapsed += dt;
        UpdateRiseAndSpread(dt);
        UpdateHold(dt);
        UpdateLaunch(dt);

        if (AllSwordsCompleted())
        {
            Die();
        }
    }

    private void ReadFlyParameters(string flyParam)
    {
        swordCount = 8;
        ringRadius = ConfigRingRadius;
        rotationSpeed = ConfigRotationSpeed;
        riseDuration = ConfigRiseDuration;
        apexY = ConfigApexY;
        holdDuration = ConfigHoldDuration;
        launchStartInterval = ConfigLaunchStartInterval;
        launchAcceleration = ConfigLaunchAcceleration;
        launchMinInterval = ConfigLaunchMinInterval;

        string[] values = (flyParam ?? string.Empty).Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
        if (values.Length > 0
            && int.TryParse(values[0].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsedSwordCount))
        {
            swordCount = Mathf.Max(1, parsedSwordCount);
        }
    }

    private void CreateSwords(Vector3 origin)
    {
        for (int i = 0; i < swordCount; i++)
        {
            float angle = Mathf.PI * 2f * i / swordCount;
            Vector3 ringOffset = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * ringRadius;
            Vector3 startPosition = origin;
            GameObject swordGob = UnitViewFactory.CreateGob(mFlyObjectCfg.prefab, startPosition, Vector3.up);
            if (swordGob == null)
            {
                continue;
            }

            swordGob.transform.rotation = Quaternion.identity;
            swords.Add(new SwordState
            {
                Gob = swordGob,
                InitialRingPosition = origin + ringOffset,
                RingAngle = angle,
                Phase = SwordPhase.扩散上升,
                DamageTriggered = false
            });
        }
    }

    private void UpdateRiseAndSpread(float dt)
    {
        float riseProgress = Mathf.Clamp01(elapsed / riseDuration);
        float currentAngleOffset = rotationSpeed * elapsed;
        for (int i = 0; i < swords.Count; i++)
        {
            SwordState sword = swords[i];
            if (sword.Phase != SwordPhase.扩散上升 || sword.Gob == null)
            {
                continue;
            }

            Vector3 origin = mOriPos;
            float angle = sword.RingAngle + currentAngleOffset;
            Vector3 ringOffset = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * ringRadius * riseProgress;
            Vector3 position = Vector3.Lerp(origin, new Vector3(origin.x, apexY, origin.z), riseProgress);
            position.x += ringOffset.x;
            position.z += ringOffset.z;
            sword.Gob.transform.position = position;
            sword.Gob.transform.rotation = Quaternion.Euler(0f, angle * Mathf.Rad2Deg, 0f);

            if (riseProgress >= 1f)
            {
                sword.Phase = SwordPhase.高度悬停;
            }
        }
    }

    private void UpdateHold(float dt)
    {
        if (elapsed < riseDuration)
        {
            return;
        }

        holdElapsed += dt;
        if (holdElapsed < holdDuration)
        {
            for (int i = 0; i < swords.Count; i++)
            {
                if (swords[i].Phase == SwordPhase.高度悬停 && swords[i].Gob != null)
                {
                    swords[i].Gob.transform.rotation = Quaternion.identity;
                }
            }
        }
    }

    private void UpdateLaunch(float dt)
    {
        if (elapsed < riseDuration + holdDuration)
        {
            return;
        }

        launchElapsed += dt;
        if (launchedSwordCount < swords.Count)
        {
            float currentInterval = GetLaunchInterval(launchedSwordCount);
            if (launchElapsed >= currentInterval)
            {
                launchElapsed = 0f;
                swords[launchedSwordCount].Phase = SwordPhase.俯冲攻击;
                launchedSwordCount++;
            }
        }

        for (int i = 0; i < swords.Count; i++)
        {
            if (swords[i].Phase == SwordPhase.俯冲攻击)
            {
                UpdateSwordDive(swords[i], dt);
            }
        }
    }

    private float GetLaunchInterval(int swordIndex)
    {
        float interval = launchStartInterval / (1f + launchAcceleration * swordIndex);
        return Mathf.Max(launchMinInterval, interval);
    }

    private void UpdateSwordDive(SwordState sword, float dt)
    {
        if (sword.Gob == null)
        {
            sword.Phase = SwordPhase.已完成;
            return;
        }

        Vector3 targetPosition = new Vector3(
            sword.InitialRingPosition.x,
            0f,
            sword.InitialRingPosition.z);
        Vector3 currentPosition = sword.Gob.transform.position;
        float moveSpeed = Mathf.Max(0.01f, mFlyObjectCfg.speed > 0f ? mFlyObjectCfg.speed : 20f);
        Vector3 nextPosition = Vector3.MoveTowards(currentPosition, targetPosition, moveSpeed * dt);
        Vector3 direction = nextPosition - currentPosition;
        sword.Gob.transform.position = nextPosition;
        if (direction.sqrMagnitude > 0.0001f)
        {
            sword.Gob.transform.rotation = Quaternion.LookRotation(direction.normalized);
        }

        if ((nextPosition - targetPosition).sqrMagnitude <= 0.01f * 0.01f)
        {
            TriggerSwordDamage(sword, targetPosition);
            sword.Phase = SwordPhase.已完成;
        }
    }

    private void TriggerSwordDamage(SwordState sword, Vector3 hitPosition)
    {
        if (sword.DamageTriggered)
        {
            return;
        }

        sword.DamageTriggered = true;
        CreateArriveEffect(hitPosition);
        if (mSearchTargetUnitLogic != null && !mSearchTargetUnitLogic.IsDead)
        {
            BattleLogicDamageTools.DoDamage(
                mAtkUnitLogic,
                mSearchTargetUnitLogic,
                GetFinalDamage(mSearchTargetUnitLogic),
                mSearchTargetUnitLogic.UId,
                mSkillLogic.SkillCfg.dieType,
                hitPosition);
            mSkillLogic.ApplyBuffs(mSearchTargetUnitLogic);
        }
    }

    private bool AllSwordsCompleted()
    {
        for (int i = 0; i < swords.Count; i++)
        {
            if (swords[i].Phase != SwordPhase.已完成)
            {
                return false;
            }
        }

        return true;
    }

    public override void ClearForBattle()
    {
        Die();
    }

    private void Die()
    {
        if (destroyed)
        {
            return;
        }

        destroyed = true;
        for (int i = 0; i < swords.Count; i++)
        {
            if (swords[i].Gob != null)
            {
                UnitViewFactory.RemoveGob(mFlyObjectCfg.prefab, swords[i].Gob);
                swords[i].Gob = null;
            }
        }

        swords.Clear();
        UnitFactory.RemoveFlyObjectLogic(this);
    }
}

