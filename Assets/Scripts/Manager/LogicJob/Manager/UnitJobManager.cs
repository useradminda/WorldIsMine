using Nebukam.ORCA;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Jobs;

public class UnitJobManager : MonoBehaviour
{
    public GameObject HeroPrefab;

    private int countX = 50;
    private int countZ = 50;

    NativeArray<float3> positions;

    TransformAccessArray transformsAccessArray;

    private void Start()
    {

    }

    void Update()
    {

    }

    private void LateUpdate()
    {

    }

    void OnDestroy()
    {

    }
}
