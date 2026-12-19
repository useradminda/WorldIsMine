#ifndef WORLD_IS_MINE_TIDE_MOTION
#define WORLD_IS_MINE_TIDE_MOTION

// 维持原先的前进起点、终点和加速曲线，龙首与刀弧共用。
float TideLead(float t)
{
    float h = saturate((t - 0.025) / 0.51);
    return 4 + 46 * h * (1.26 - 0.26*h);
}

// 龙首保持刚性，颈部向后逐渐增大摆幅，实体与火焰共用中心线。
float3 TidePose(float3 p, float t, float flex)
{
    float lead = TideLead(t);
    float trail = -p.z * flex;
    float bend = smoothstep(3, 13, trail);
    float phase = (lead - max(0,trail-3))*0.315 - 9*t;
    p.x *= 0.5 + 0.5*saturate(lead*0.083);
    p.z += lead;
    p.x += sin(phase)*(0.32 + 1.58*bend);
    p.y += 0.5*cos(phase) + 0.85*bend*sin(phase*1.5);
    return p;
}
#endif
