Shader "WorldIsMine/Effects/冰箭炸开/箭光与飞雪"
{
    Properties
    {
        [PerRendererData] _BurstStart ("落箭时间", Vector) = (0,0,0,0)
        [NoScaleOffset] _Tracks ("原版轨迹", 2D) = "black" {}
        [NoScaleOffset] _Arrow ("冰箭", 2D) = "white" {}
        [NoScaleOffset] _Flash ("闪光", 2D) = "white" {}
        [NoScaleOffset] _Spark ("冰屑", 2D) = "white" {}
        [NoScaleOffset] _Ember ("雪团", 2D) = "white" {}
        [NoScaleOffset] _Smoke ("烟雾", 2D) = "white" {}
        [NoScaleOffset] _Noise ("噪声", 2D) = "white" {}
        [NoScaleOffset] _Shard ("碎石", 2D) = "white" {}
        [NoScaleOffset] _Wisp ("烟迹", 2D) = "white" {}
    }
    SubShader
    {
        Tags { "Queue"="Transparent-1" "RenderType"="Transparent" "IgnoreProjector"="True" "DisableBatching"="True" }
        Pass
        {
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex BurstVertex
            #pragma fragment BurstColor
            #pragma multi_compile_instancing
            #include "冰箭轨迹.cginc"
            sampler2D _Arrow, _Flash, _Spark, _Ember, _Smoke, _Noise, _Shard, _Wisp;
            // 将原箭光、火花的叠加混合和雪雾、碎片的透明混合统一到一次绘制。
            half4 BurstColor(BurstOutput i) : SV_Target
            {
                float2 uv = i.uv.xy;
                half4 c;
                if (i.kind > 7.5)
                {
                    // 冰棱顶端的十字反光。
                    float2 d = abs(uv);
                    half glow = saturate(1 - length(d));
                    half shine = saturate(1 - min(d.x, d.y) * 10) * glow;
                    return half4(half3(0.87,0.99,1.13) * (shine + glow*glow*glow) * i.color.a, 0);
                }
                if (i.kind < 0.5)
                {
                    c = tex2D(_Spark, uv) * i.color;
                    return half4(c.rgb * (6.9 * c.a * BurstFade(i.screen, 0.1)), 0);
                }
                if (i.kind < 2.5)
                {
                    if (i.kind < 1.5)
                    {
                        float shift = tex2D(_Noise, 8 * uv + float2(0.31,0.09) * _Time.y).a * 0.01;
                        c = tex2D(_Smoke, uv - shift) * i.color;
                        c.rgb = lerp(c.rgb,c.ggg,0.7) * half3(1.08,1.22,1.29);
                        c.a *= 0.50 * BurstFade(i.screen, 0.5);
                    }
                    else
                    {
                        c = tex2D(_Ember, uv) * i.color;
                        c.rgb = lerp(c.rgb,c.ggg,0.66) * half3(1.29,1.38,1.46);
                        c.a *= 0.58 * BurstFade(i.screen, 0.3);
                    }
                }
                else if (i.kind < 3.5)
                {
                    c = tex2D(_Wisp, uv) * i.color;
                    c.rgb = lerp(c.rgb,c.ggg,0.66) * half3(1.29,1.38,1.46);
                    c.a *= 0.27 * BurstFade(i.screen, 0.3);
                }
                else if (i.kind < 4.5)
                {
                    c = tex2D(_Flash, uv) * i.color;
                    return half4(lerp(c.rgb,c.ggg,0.65) * (0.55 * smoothstep(0, 0.14, min(uv.y,1-uv.y)) * c.a * BurstFade(i.screen, 0.7)), 0);
                }
                else if (i.kind < 5.5)
                {
                    c = tex2D(_Shard, uv) * i.color;
                    c.a *= 0.67;
                    c.rgb = lerp(c.rgb,c.ggg,0.66) * half3(1.29,1.38,1.46);
                }
                else
                {
                    c = tex2D(_Arrow, uv) * i.color;
                    c.rgb *= half3(1.7,2.08,2.26);
                }
                return half4(c.rgb * c.a, c.a);
            }
            ENDCG
        }
    }
    FallBack Off
}
