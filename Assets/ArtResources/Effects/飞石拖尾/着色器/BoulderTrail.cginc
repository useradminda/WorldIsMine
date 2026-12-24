#ifndef WORLD_BOULDER_TRAIL_INCLUDED
#define WORLD_BOULDER_TRAIL_INCLUDED

UNITY_INSTANCING_BUFFER_START(BoulderData)
    UNITY_DEFINE_INSTANCED_PROP(float4, _BoulderLaunch)
    #if defined(BOULDER_TRAIL)
        UNITY_DEFINE_INSTANCED_PROP(float4, _Trail0)
        UNITY_DEFINE_INSTANCED_PROP(float4, _Trail1)
        UNITY_DEFINE_INSTANCED_PROP(float4, _Trail2)
        UNITY_DEFINE_INSTANCED_PROP(float4, _Trail3)
        UNITY_DEFINE_INSTANCED_PROP(float4, _Trail4)
        UNITY_DEFINE_INSTANCED_PROP(float4, _Trail5)
    #endif
UNITY_INSTANCING_BUFFER_END(BoulderData)

#if defined(BOULDER_TRAIL)
// 按顶点距头部的时间回溯世界坐标。最新一段连接当前石核与上次采样，避免采样间隔造成跳动。
float3 BoulderTrailOffset(float along, float4 launch, float3 view, float width, float2 spread, inout float opacity)
{
    float3 head = unity_ObjectToWorld._m03_m13_m23;
    float4 newest = UNITY_ACCESS_INSTANCED_PROP(BoulderData, _Trail0);
    float3 b = UNITY_ACCESS_INSTANCED_PROP(BoulderData, _Trail1).xyz;
    float3 c = UNITY_ACCESS_INSTANCED_PROP(BoulderData, _Trail2).xyz;
    float3 d = UNITY_ACCESS_INSTANCED_PROP(BoulderData, _Trail3).xyz;
    float3 e = UNITY_ACCESS_INSTANCED_PROP(BoulderData, _Trail4).xyz;
    float3 f = UNITY_ACCESS_INSTANCED_PROP(BoulderData, _Trail5).xyz;
    float fraction = clamp((_Time.y - launch.w) * launch.z, 0.0001, 1.0);
    float t = saturate(along) * 5.0;
    float u = t - fraction;
    float3 delta = (newest.xyz - head) * saturate(t / fraction)
        + (b - newest.xyz) * saturate(u)
        + (c - b) * saturate(u - 1.0)
        + (d - c) * saturate(u - 2.0)
        + (e - d) * saturate(u - 3.0)
        + (f - e) * saturate(u - 4.0);

    // 用该段的运动方向展开侧边，停住时已收回的火舌和火星同步消失。
    float3 tangent = u < 0 ? head - newest.xyz : (u < 1 ? newest.xyz - b :
        (u < 2 ? b - c : (u < 3 ? c - d : (u < 4 ? d - e : e - f))));
    float3 side = cross(mul((float3x3)UNITY_MATRIX_V, tangent), view);
    side *= rsqrt(max(dot(side, side), 1e-7));
    float distanceSq = dot(delta, delta);
    float limit = newest.w;
    float visible = saturate(distanceSq * 0.55) * saturate((limit * limit - distanceSq) * 0.012);
    opacity *= visible;
    delta *= min(1.0, limit * rsqrt(max(distanceSq, 1e-7)));
    return mul((float3x3)UNITY_MATRIX_V, delta) + (side * width + float3(spread, 0)) * visible;
}
#endif
#endif
