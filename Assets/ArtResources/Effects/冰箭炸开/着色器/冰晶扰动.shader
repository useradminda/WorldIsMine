Shader "WorldIsMine/Effects/冰箭炸开/冰晶扰动"
{
    Properties
    {
        [PerRendererData] _BurstStart ("落箭时间", Vector) = (0,0,0,0)
        [NoScaleOffset] _Tracks ("原版轨迹", 2D) = "black" {}
        [NoScaleOffset] _IceNormal ("冰刺法线", 2D) = "bump" {}
        [NoScaleOffset] _MistNormal ("雪雾法线", 2D) = "bump" {}
    }
    SubShader
    {
        Tags { "Queue"="Transparent-250" "RenderType"="Transparent" "IgnoreProjector"="True" "DisableBatching"="True" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex BurstVertex
            #pragma fragment BurstColor
            #pragma multi_compile_instancing
            #include "冰箭轨迹.cginc"
            sampler2D _IceNormal, _MistNormal;
            sampler2D _CameraOpaqueTexture;

            // 保留两层冰刺和爆心的法线扰动，复用原相机背景纹理。
            half4 BurstColor(BurstOutput i) : SV_Target
            {
                bool mist = i.kind > 0.5;
                half4 sampleN = mist ? tex2D(_MistNormal, i.uv.xy) : tex2D(_IceNormal, i.uv.xy * float2(2,1));
                float2 n = UnpackNormal(sampleN).xy;
                half mask = saturate((abs(n.x) + abs(n.y)) * 30 - 0.2);
                float2 uv = i.screen.xy / i.screen.w + n * mask * (mist ? 0.125 : 0.25);
                half fade = mist ? 0.10 * saturate(1 - length(i.uv.xy - 0.5) * 2.0) : 0.72;
                half3 scene = tex2D(_CameraOpaqueTexture, uv).rgb;
                return half4(scene * half3(0.76,0.86,0.92), i.color.a * mask * fade * BurstFade(i.screen, 1));
            }
            ENDCG
        }
    }
    FallBack Off
}
