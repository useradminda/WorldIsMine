#ifndef WIM_TWIN_DRAGON
#define WIM_TWIN_DRAGON
#include "UnityCG.cginc"
UNITY_INSTANCING_BUFFER_START(TwinCast)
    UNITY_DEFINE_INSTANCED_PROP(float, _CastTime)
    UNITY_DEFINE_INSTANCED_PROP(float4, _TwinFlight)
UNITY_INSTANCING_BUFFER_END(TwinCast)

struct DragonVertex
{
    UNITY_VERTEX_INPUT_INSTANCE_ID
    float4 vertex : POSITION;
    half4 tint : COLOR;
    float4 shape : TEXCOORD0;
    float4 part : TEXCOORD1;
};

struct Swim
{
    float time, progress, lead, side, phase, spread, seed, density, fade;
};

// 前锋以统一进度沿技能局部正前方前进，预览时循环，实战由对象池重置时间。
Swim BeginSwim(float side)
{
    float start = UNITY_ACCESS_INSTANCED_PROP(TwinCast, _CastTime);
    float4 cfg = UNITY_ACCESS_INSTANCED_PROP(TwinCast, _TwinFlight);
    Swim s;
    s.time = start < 0 ? frac(_Time.y / (cfg.x + .62)) * (cfg.x + .62) : _Time.y - start;
    s.progress = saturate(s.time / max(.5,cfg.x));
    s.side = side;
    s.lead = 3.6 + 43.3*s.progress*(1.14-.14*s.progress) + 1.15*side;
    s.phase = .1 + s.progress*6.28;
    s.spread = cfg.y;
    s.density = cfg.z;
    s.seed = cfg.w + .31*side;
    s.fade = saturate((s.time-cfg.x)/.32);
    return s;
}

// 同一截面的两条龙相位相差半圈，颈部平滑过渡到较硬的龙首，尾部沿前方的路径卷动。
float3 Spine(Swim s, float z)
{
    float lag = max(0,-z-1.4);
    lag *= smoothstep(0,6,lag);
    float sn,cs;
    sincos(s.phase-lag*.252,sn,cs);
    float axis = sin(s.phase*1.65 - lag*.247)*.72;
    return float3(axis + s.side*cs*2.93*s.spread, 4.1+s.side*sn*2.02*s.spread, s.lead+z);
}

// 从施法点逐段显形，抵达终点时从尾巴向龙首消散。
float Visibility(Swim s,float z)
{
    float tail = saturate(-z*.03);
    float gone = smoothstep(.26,1,s.fade+tail*.73+max(0,s.progress-.88)*tail*1.8);
    return smoothstep(0,.085,s.time)*smoothstep(0,3.3,s.lead+z)*(1-gone);
}
#endif
