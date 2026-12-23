Shader "WorldIsMine/Effects/冰箭扰动"
{
    Properties
    {
        [PerRendererData] _BurstStart ("落箭时间", Vector) = (0,0,0,0)
        [NoScaleOffset] _Tracks ("粒子轨迹", 2D) = "black" {}
        [NoScaleOffset] _IceNormal ("冰晶法线", 2D) = "bump" {}
        [NoScaleOffset] _MistNormal ("雾气法线", 2D) = "bump" {}
    }
    SubShader
    {
        Tags { "Queue"="Transparent-2" "DisableBatching"="True" "RenderType"="Transparent" "IgnoreProjector"="True" }
        // 多个爆点共用首次捕获的背景。
        GrabPass { "_IceBurstBackground" }
        Pass
        {
            ZWrite Off
            Cull Off
            Blend One OneMinusSrcAlpha
            ColorMask RGB
            CGPROGRAM
            #pragma target 3.5
            #pragma multi_compile_instancing
            #pragma vertex TrackVert
            #pragma fragment frag
            #define ICE_REFRACTION
            #include "../粒子轨迹.cginc"
            sampler2D _IceNormal, _MistNormal, _IceBurstBackground;

            // 在冰刺和雾团内按原法线扰动背景，透明区域不覆盖场景。
            half4 frag(TrackOutput i) : SV_Target
            {
                bool mist = i.layer > 16.5;
                half4 encoded = mist ? tex2D(_MistNormal, i.uv.xy) : tex2D(_IceNormal, i.uv.xy * float2(2, 1));
                float2 normal = UnpackNormal(encoded).xy;
                half mask = saturate((abs(normal.x) + abs(normal.y)) * 30 - 0.2);
                float2 uv = i.screen.xy / i.screen.w + normal * mask * (mist ? 0.125 : 0.25);
                half alpha = i.color.a * mask * TrackFade(i.screen, 1);
                half3 background = tex2D(_IceBurstBackground, uv).rgb;
                // 冰晶沿折射较强的边缘提亮，在暗地面保留透明冰面的质感。
                half rim = saturate(length(normal) * 2.5);
                half3 frost = lerp(background, half3(0.86, 0.94, 1), (mist ? 0.14 : 0.26) * rim);
                return half4(frost * alpha, alpha);
            }
            ENDCG
        }
    }
    FallBack Off
}
