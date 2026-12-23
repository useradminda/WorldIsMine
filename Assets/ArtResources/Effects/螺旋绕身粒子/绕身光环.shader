Shader "WorldIsMine/Effects/绕身光环"
{
    Properties
    {
        [PerRendererData] _AuraStart ("起势时间", Float) = 0
        [NoScaleOffset] _Tracks ("粒子轨迹", 2D) = "black" {}
        [NoScaleOffset] _Wave ("环形渐变", 2D) = "white" {}
        [NoScaleOffset] _Flow ("环形扰动", 2D) = "white" {}
        [NoScaleOffset] _Mask ("环形遮罩", 2D) = "white" {}
        [NoScaleOffset] _Light ("中心辉光", 2D) = "white" {}
        [NoScaleOffset] _Bubble ("气泡", 2D) = "white" {}
        [NoScaleOffset] _Fire ("火焰", 2D) = "white" {}
        [NoScaleOffset] _Noise ("火焰噪声", 2D) = "white" {}
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "DisableBatching"="True" "RenderType"="Transparent" "IgnoreProjector"="True" }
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
            #define SPIRAL_AURA
            #include "../粒子轨迹.cginc"
            sampler2D _Wave, _Flow, _Mask, _Light, _Bubble, _Fire, _Noise;

            // 恢复原有光环的偏移、边缘遮罩和火焰序列帧。
            half4 frag(TrackOutput i) : SV_Target
            {
                float2 uv = i.uv.xy;
                float k = i.layer;
                half4 c;
                UNITY_BRANCH
                if (k < 0.5)
                {
                    float2 moved = uv + i.uv.zw;
                    float2 flow = tex2D(_Flow, uv * float2(3, 1)).xy;
                    half4 ring = tex2D(_Wave, moved - 0.3 * flow);
                    half inside = all(moved > 0) && all(moved <= 1);
                    c = ring * i.color;
                    c.rgb *= 4;
                    c.a *= inside * tex2D(_Mask, uv).a;
                }
                else if (k < 1.5)
                {
                    c = tex2D(_Light, uv) * i.color;
                    return half4(2 * c.rgb * c.a * TrackFade(i.screen, 0.7), 0);
                }
                else if (k < 2.5)
                {
                    c = tex2D(_Bubble, uv) * i.color;
                    return half4(5 * c.rgb * c.a, 0);
                }
                else
                {
                    half offset = tex2D(_Noise, 8 * uv + float2(0.314, 0.0856) * _Time.y).a;
                    c = tex2D(_Fire, uv - offset * 0.005) * i.color;
                    // 原火焰的高亮颜色在线性空间为 5.992，项目使用伽马空间。
                    c.rgb *= 3 * 2.16;
                    c.a *= TrackFade(i.screen, 0.5);
                }
                return half4(c.rgb * c.a, c.a);
            }
            ENDCG
        }
    }
    FallBack Off
}
