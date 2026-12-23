#include "UnityCG.cginc"

UNITY_INSTANCING_BUFFER_START(BurstData)
    UNITY_DEFINE_INSTANCED_PROP(float4, _BurstStart)
UNITY_INSTANCING_BUFFER_END(BurstData)

sampler2D _Tracks;
float4 _Tracks_TexelSize;
UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);

struct BurstInput
{
    float4 vertex : POSITION;
    float2 uv : TEXCOORD0;
    float4 slot : TEXCOORD1;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

struct BurstOutput
{
    float4 pos : SV_POSITION;
    float4 uv : TEXCOORD0;
    half4 color : TEXCOORD4;
    float4 screen : TEXCOORD1;
    nointerpolation float kind : TEXCOORD2;
    float4 local : TEXCOORD3;
};

// 以一颗粒子为单位采样中心、三个局部坐标轴及颜色，所有顶点共享同一条轨迹。
float4 SampleBurst(float column, float frame)
{
    return tex2Dlod(_Tracks, float4((float2(column, frame) + 0.5) * _Tracks_TexelSize.xy, 0, 0));
}

// 额外的裂纹、冰晶和高光使用几何顶点直接展开，无需逐帧读取粒子轨迹。
BurstOutput FrostVertex(BurstInput v, float age)
{
    BurstOutput o;
    float3 p = v.vertex.xyz;
    // 负数通道记录延迟，非负通道留给原粒子轨迹纹理。
    float t = age + v.slot.x + 1;
    o.kind = v.slot.y;
    o.color = 1;
    o.uv = float4(v.uv, v.slot.zw);
    o.local = float4(p, age);
    if (o.kind < 6.5)
    {
        // 裂纹从落点向外扩散，比冰刺略早出现。
        o.color.a = smoothstep(0, 0.055, age) * (1 - smoothstep(0.8, 1.94, age));
    }
    else if (o.kind < 7.5)
    {
        // 每根冰柱各自破土、短暂停留，再沉回地面。
        float grow = 1 - pow(1 - saturate(t / 0.29), 3);
        float melt = smoothstep(0.94, 1.82, t);
        p.y *= grow * (1 - melt);
        p.xz *= (0.46 + 0.54 * grow) * (1 - 0.34 * melt);
        float az = v.slot.z;
        float3 n = float3(cos(az), 0, sin(az)) * sqrt(saturate(1 - v.slot.w * v.slot.w));
        n.y = v.slot.w;
        float3 view = normalize(ObjSpaceViewDir(float4(p,1)));
        o.color.rgb = n;
        o.color.a = smoothstep(0.005, 0.10, t) * (1 - smoothstep(1.03, 1.73, t));
        o.uv.zw = float2(dot(view,n), t);
    }
    else
    {
        // 仅瞬间出现的晶面反光朝向相机。
        float pulse = saturate(1 - abs(t - 0.22) * 4.5);
        float2 corner = v.uv * pulse * v.slot.z;
        float angle = v.slot.w;
        float3 view = UnityObjectToViewPos(p);
        view.xy += corner.x * float2(cos(angle), sin(angle)) + corner.y * float2(-sin(angle), cos(angle));
        o.color.a = pulse;
        o.pos = mul(UNITY_MATRIX_P, float4(view, 1));
        o.screen = ComputeScreenPos(o.pos);
        return o;
    }
    o.pos = UnityObjectToClipPos(float4(p,1));
    o.screen = ComputeScreenPos(o.pos);
    return o;
}

// 还原原版网格、面向镜头的烟雾和沿速度拉伸的箭光。
BurstOutput BurstVertex(BurstInput v)
{
    UNITY_SETUP_INSTANCE_ID(v);
    BurstOutput o;
    float2 clock = UNITY_ACCESS_INSTANCED_PROP(BurstData, _BurstStart).xy;
    float frame = clock.y > 0 ? max(0, (_Time.y - clock.x) * 60 - 1) : 33;
    float age = frame / 60 - 0.1;
    if (v.slot.x < 0)
        return FrostVertex(v, age);

    float col = v.slot.x;
    o.local = float4(0,0,0,age);
    o.color = SampleBurst(col + 4, frame);
    o.kind = v.slot.y;
    if (o.color.a <= 0 || frame > 127)
    {
        o.uv = 0;
        o.pos = float4(0, 0, -2, 1);
        o.screen = 1;
        return o;
    }

    float4 origin = SampleBurst(col, frame);
    float4 x = SampleBurst(col + 1, frame);
    float4 y = SampleBurst(col + 2, frame);
    float4 z = SampleBurst(col + 3, frame);
    float3 basePos = UnityObjectToViewPos(origin.xyz);
    float3 offset = v.vertex.x * x.xyz + v.vertex.y * y.xyz + v.vertex.z * z.xyz;
    if (v.slot.z < 0.5)
    {
        // 冰刺、地裂和龙卷均保持三维朝向。
        offset = mul((float3x3)UNITY_MATRIX_MV, offset);
    }
    else if (v.slot.z > 2.5)
    {
        // 初爆闪光和正对相机的气旋以落点为轴心。
        basePos = UnityObjectToViewPos(float3(0, 0.2, 0)) + origin.xyz;
    }
    else if (v.slot.z > 1.5)
    {
        // 拉伸粒子只绕运动方向旋转，俯视时也保持带宽。
        float3 axis = mul((float3x3)UNITY_MATRIX_MV, x.xyz);
        float3 eye = lerp(-basePos, float3(0,0,1), unity_OrthoParams.w);
        float3 side = cross(axis, eye);
        side *= rsqrt(max(dot(side, side), 1e-9));
        offset = axis * v.vertex.x + side * (y.x * v.vertex.y);
    }
    o.local.xyz = origin.xyz + v.vertex.x * x.xyz + v.vertex.y * y.xyz + v.vertex.z * z.xyz;
    o.pos = mul(UNITY_MATRIX_P, float4(basePos + offset, 1));
    o.screen = ComputeScreenPos(o.pos);
    float2 tile = float2(origin.w, x.w);
    // 序列帧的图块编号不能在两格之间插值。
    if (v.slot.w > 1) tile = round(tile * v.slot.w) / v.slot.w;
    o.uv = float4(v.uv + tile, y.w, z.w);
    return o;
}

// 沿用原材质的交界淡化规则，在相机未提供深度时保持可见。
half BurstFade(float4 screen, float width)
{
    float scene = LinearEyeDepth(SAMPLE_DEPTH_TEXTURE_PROJ(_CameraDepthTexture, UNITY_PROJ_COORD(screen)));
    float delta = scene - screen.w;
    return delta > 0 ? saturate(delta / width) : 1;
}
