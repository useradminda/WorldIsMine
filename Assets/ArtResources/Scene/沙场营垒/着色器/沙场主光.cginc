#ifndef WORLD_IS_MINE_CAMP_LIGHT
#define WORLD_IS_MINE_CAMP_LIGHT
#include "Lighting.cginc"

// 只在顶点计算主光漫反射，按最亮通道压缩强光并保留光源色相。
inline half3 CampSunlight(half facing)
{
    half3 light = _LightColor0.rgb;
    half peak = max(max(light.r, light.g), light.b);
    return light * (2.0h / (0.8h + peak)) * saturate(facing);
}
#endif
