#include "UnityCG.cginc"

UNITY_INSTANCING_BUFFER_START(EffectClocks)
#if defined(SPIRAL_AURA)
    UNITY_DEFINE_INSTANCED_PROP(float, _AuraStart)
#else
    UNITY_DEFINE_INSTANCED_PROP(float4, _BurstStart)
#endif
UNITY_INSTANCING_BUFFER_END(EffectClocks)

sampler2D _Tracks;
float4 _Tracks_TexelSize;
UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);

struct TrackVertex
{
    float4 basis : POSITION;
    // 原始纹理坐标、轨迹列中心、粒子层和朝向模式。
    float4 uv : TEXCOORD0;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};
struct TrackOutput
{
    float4 pos : SV_POSITION;
    float4 uv : TEXCOORD0;
    float4 screen : TEXCOORD1;
    nointerpolation float layer : TEXCOORD2;
    half4 color : COLOR;
};

// 每个粒子占五列，分别记录三个坐标变换向量、颜色与附加纹理参数。
float4 TrackSample(float2 coord, float offset)
{
    return tex2Dlod(_Tracks, float4(coord.x + offset * _Tracks_TexelSize.x, coord.y, 0, 0));
}

// 从出池时间计算帧号。绕身保留一秒起势，其后两秒循环，冰箭仅播放一次。
TrackOutput TrackVert(TrackVertex v)
{
    UNITY_SETUP_INSTANCE_ID(v);
    TrackOutput o = (TrackOutput)0;
    #if defined(SPIRAL_AURA)
        float start = UNITY_ACCESS_INSTANCED_PROP(EffectClocks, _AuraStart);
        float frame = floor(max(0, _Time.y - start) * 60);
        if (frame >= 180) frame = 60 + fmod(frame - 60, 120);
    #else
        float2 clock = UNITY_ACCESS_INSTANCED_PROP(EffectClocks, _BurstStart).xy;
        float frame = clock.y > 0 ? floor(max(0, _Time.y - clock.x) * 60) : 30;
        // 落箭结束到命中之间原有一帧空白，短暂停留在最后一帧落箭姿势。
        if (frame == 5) frame = 4;
    #endif
    float2 coord = float2(v.uv.z, (frame + 0.5) * _Tracks_TexelSize.y);
    o.color = TrackSample(coord, 3);
    UNITY_BRANCH
    if (frame >= _Tracks_TexelSize.w || o.color.a <= 0)
    {
        o.pos = float4(0, 0, 0, 1);
        return o;
    }

    float4 x = TrackSample(coord, 0);
    float4 y = TrackSample(coord, 1);
    float4 z = TrackSample(coord, 2);
    float4 extra = TrackSample(coord, 4);
    o.layer = fmod(v.uv.w, 32);
    o.uv = float4(v.uv.xy + extra.xy, extra.zw);
    #if defined(SPIRAL_AURA)
        // 光环的最后一列保留原材质的两组自定义数据。
        if (o.layer < 0.5) o.uv = float4(v.uv.xy, extra.zw);
    #endif
    float3 local = float3(dot(x, v.basis), dot(y, v.basis), dot(z, v.basis));
    if (v.uv.w < 32)
    {
        o.pos = UnityObjectToClipPos(local);
    }
    else
    {
        float scale = length(unity_ObjectToWorld._m00_m10_m20);
        float3 view;
        if (v.uv.w < 64)
        {
            // 烟尘和气泡保持世界中心，展开方向与相机平面对齐。
            view = UnityObjectToViewPos(x.xyz);
            view.xy += local.yz * scale;
        }
        else
        {
            // 环形网格以原发射器的中心为轴，随镜头转动。
            #if defined(SPIRAL_AURA)
                view = UnityObjectToViewPos(float3(0, 4, 0));
            #else
                view = UnityObjectToViewPos(float3(0, 0.2, 0));
            #endif
            view += local * float3(1, 1, -1) * scale;
        }
        o.pos = mul(UNITY_MATRIX_P, float4(view, 1));
    }
    #if defined(ICE_REFRACTION)
        o.screen = ComputeGrabScreenPos(o.pos);
    #else
        o.screen = ComputeScreenPos(o.pos);
    #endif
    return o;
}

// 沿用粒子材质的软交界，没有相机深度时保留正常亮度。
half TrackFade(float4 screen, float width)
{
    float scene = LinearEyeDepth(SAMPLE_DEPTH_TEXTURE_PROJ(_CameraDepthTexture, UNITY_PROJ_COORD(screen)));
    float delta = scene - screen.w;
    return delta > 0 ? saturate(delta / width) : 1;
}
