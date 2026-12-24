using System.Collections.Generic;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;
using ZTools;

public class ProjectileJobManager : Singleton<ProjectileJobManager>, IManager
{

    private const float ArrowApexY = 20f;

    private const float ArrowMinimumArcHeight = 2f;

    private const int MaxProjectileCount = 10000;

    private const byte StateFree = 0;
    private const byte StateFlying = 1;

    private NativeArray<ProjectileData> projectiles;

    private NativeList<int> activeProjectileIds;

    private NativeList<int> arrivedProjectileIds;

    private Dictionary<int, Transform> projectileTransformsDic = new Dictionary<int, Transform>();

    private bool initState;

    public int SpawnProjectile(
        int ownerUnitIndex,
        int targetUnitIndex,
        float3 startPosition,
        float3 targetPosition,
        float speed,
        int tarUid,
        int damage,
        int flyUIndex,
        Transform flyTrans,
        string flyType
        )
    {
        if (!initState)
            return -1;

        for (int i = 0;
             i < MaxProjectileCount;
             i++)
        {
            if (projectiles[i].State != StateFree)
                continue;

            float3 offset = targetPosition - startPosition;

            float3 direction = math.normalizesafe(offset);

            int activeIndex = activeProjectileIds.Length;

            float distance = math.distance(startPosition, targetPosition);

            float totalTime = distance / speed;

            float arcHeight = 1;

            if (flyType == "arrow")
            {

               arcHeight = CalculateArrowArcHeight(startPosition, targetPosition);
            }
            else if(flyType == "stone")
            {
                arcHeight = math.clamp(distance * 0.3f, 4f, 15f);
            }

            activeProjectileIds.Add(i);

            projectiles[i] =
                new ProjectileData
                {
                    Index = i,

                    OwnerUnitIndex = ownerUnitIndex,

                    TargetUnitIndex = targetUnitIndex,

                    StartPosition = startPosition,

                    TargetPosition = targetPosition,

                    Position = startPosition,

                    Direction = math.normalizesafe(offset),

                    Speed = speed,

                    TotalTime = totalTime,

                    ArcHeight = arcHeight,

                    Progress = 0f,

                    Damage = damage,

                    State = StateFlying,

                    ActiveListIndex = activeIndex,

                    TargetUId = tarUid,

                    FlyUIndex = flyUIndex,
                };

            projectileTransformsDic.Add(flyUIndex, flyTrans);
            if (flyType == "stone")
            {
                flyTrans.position = startPosition;
                BoulderArc.Bind(flyTrans, startPosition, targetPosition, arcHeight, totalTime);
            }
            else
            {
                flyTrans.position = targetPosition;
            }
            if (math.lengthsq(direction) > 0.0001f)
            {
                flyTrans.rotation = Quaternion.LookRotation(direction);
            }
            return i;
        }

        return -1;
    }

    private static float CalculateArrowArcHeight(float3 startPosition, float3 targetPosition)
    {
        float middleLinearY = math.lerp(startPosition.y, targetPosition.y, 0.5f);
        return math.max(ArrowMinimumArcHeight, ArrowApexY - middleLinearY);
    }

    public void ManagerUpdate(float dt)
    {
        if (!initState)
            return;

        if (activeProjectileIds.Length <= 0)
            return;

        arrivedProjectileIds.Clear();

        JobHandle handle =
            new ProjectileMoveJob
            {
                projectiles =
            projectiles,

                activeProjectileIds =
            activeProjectileIds.AsArray(),

                arrivedProjectileIds =
            arrivedProjectileIds.AsParallelWriter(),

                deltaTime =
            dt
            }
            .Schedule(
                activeProjectileIds.Length,
                64);

        handle.Complete();

        ProcessArrivedProjectiles();

        ApplyTransforms();
    }

    private void ProcessArrivedProjectiles()
    {
        for (int i = 0;
             i < arrivedProjectileIds.Length;
             i++)
        {
            int projectileIndex =
                arrivedProjectileIds[i];

            ProjectileData projectile =
                projectiles[projectileIndex];

            FlyObjectLogicBase flyLogic = FlyObjectManager.Instance.SearchByFlyUIndex(projectile.FlyUIndex);
            if (flyLogic != null)
                flyLogic.ArriveTarPos();

            RemoveActiveProjectile(
                projectileIndex);

            projectile.State =
                StateFree;

            projectiles[projectileIndex] =
                projectile;

            projectileTransformsDic[projectile.FlyUIndex] = null;
            projectileTransformsDic.Remove(projectile.FlyUIndex);
        }
    }

    private void RemoveActiveProjectile(
        int projectileIndex)
    {
        ProjectileData projectile =
        projectiles[projectileIndex];

        int removeIndex =
            projectile.ActiveListIndex;

        int lastIndex =
            activeProjectileIds.Length - 1;

        if (removeIndex != lastIndex)
        {
            int lastProjectileIndex =
                activeProjectileIds[lastIndex];

            activeProjectileIds.RemoveAtSwapBack(
                removeIndex);

            ProjectileData lastProjectile =
                projectiles[lastProjectileIndex];

            lastProjectile.ActiveListIndex =
                removeIndex;

            projectiles[lastProjectileIndex] =
                lastProjectile;
        }
        else
        {
            activeProjectileIds.RemoveAtSwapBack(
                removeIndex);
        }
    }

    private void ApplyTransforms()
    {
        for (int i = 0;
             i < activeProjectileIds.Length;
             i++)
        {
            int projectileIndex =
                activeProjectileIds[i];

            ProjectileData projectile =
                projectiles[projectileIndex];

            Transform t = projectileTransformsDic[projectile.FlyUIndex];

            if (t == null)
                continue;

            t.position =
                projectile.Position;

            if (math.lengthsq(
                    projectile.Direction) >
                0.0001f)
            {
                t.rotation =
                    Quaternion.LookRotation(
                        projectile.Direction);
            }
        }
    }

    public ProjectileData GetProjectile(
        int projectileIndex)
    {
        return projectiles[projectileIndex];
    }

    public void ManagerInit()
    {
        init();
    }

    public void ManagerLateUpdate(
        float dt)
    {
    }

    public void ManagerRefuse()
    {
    }

    public void ManagerDestroy()
    {
        dispose();
    }

    public void ClearAll()
    {
        if (!initState)
        {
            return;
        }

        for (int i = 0; i < activeProjectileIds.Length; i++)
        {
            int projectileIndex = activeProjectileIds[i];
            ProjectileData projectile = projectiles[projectileIndex];
            projectile.State = StateFree;
            projectiles[projectileIndex] = projectile;
        }

        activeProjectileIds.Clear();
        arrivedProjectileIds.Clear();
        projectileTransformsDic.Clear();
    }

    private void init()
    {
        projectiles = new NativeArray<ProjectileData>(
                MaxProjectileCount,
                Allocator.Persistent,
                NativeArrayOptions.ClearMemory);

        activeProjectileIds = new NativeList<int>(
                MaxProjectileCount,
                Allocator.Persistent);

        arrivedProjectileIds = new NativeList<int>(
                MaxProjectileCount,
                Allocator.Persistent);

        for (int i = 0;
             i < MaxProjectileCount;
             i++)
        {
            projectiles[i] =
                new ProjectileData
                {
                    Index = i,
                    State = StateFree
                };
        }

        initState = true;
    }

    private void dispose()
    {
        if (projectiles.IsCreated)
            projectiles.Dispose();

        if (activeProjectileIds.IsCreated)
            activeProjectileIds.Dispose();

        if (arrivedProjectileIds.IsCreated)
            arrivedProjectileIds.Dispose();

        initState = false;
    }
}

public struct ProjectileData
{

    public int Index;

    public int OwnerUnitIndex;

    public int TargetUnitIndex;

    public int TargetUId;

    public float3 Position;

    public float3 StartPosition;

    public float3 TargetPosition;

    public float3 Direction;

    public float Speed;

    public int Damage;

    public byte State;

    public float ArcHeight;

    public float Progress;

    public int ActiveListIndex;

    public float TotalTime;

    public int FlyUIndex;
}
