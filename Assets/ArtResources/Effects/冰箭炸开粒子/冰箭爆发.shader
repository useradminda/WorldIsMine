Shader "WorldIsMine/Effects/冰箭爆发"
{
    Properties
    {
        [PerRendererData] _BurstStart ("落箭时间", Vector) = (0,0,0,0)
        [NoScaleOffset] _Tracks ("粒子轨迹", 2D) = "black" {}
        [NoScaleOffset] _Crater ("地面结霜", 2D) = "white" {}
        [NoScaleOffset] _Shard ("冰刺", 2D) = "white" {}
        [NoScaleOffset] _Gradient ("风环", 2D) = "white" {}
        [NoScaleOffset] _Flow ("风环扰动", 2D) = "white" {}
        [NoScaleOffset] _Mask ("风环遮罩", 2D) = "white" {}
        [NoScaleOffset] _Flash ("闪光", 2D) = "white" {}
        [NoScaleOffset] _Trail ("螺旋气流", 2D) = "white" {}
        [NoScaleOffset] _Point ("气流遮罩", 2D) = "white" {}
        [NoScaleOffset] _Noise ("气流扰动", 2D) = "white" {}
        [NoScaleOffset] _Arrow ("落箭", 2D) = "white" {}
        [NoScaleOffset] _Spark ("火花", 2D) = "white" {}
        [NoScaleOffset] _Ember ("爆心烟雾", 2D) = "white" {}
        [NoScaleOffset] _Smoke ("冰雾", 2D) = "white" {}
        [NoScaleOffset] _Wisp ("拖尾", 2D) = "white" {}
        [NoScaleOffset] _Stone ("冰屑", 2D) = "white" {}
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
            #include "../粒子轨迹.cginc"
            sampler2D _Crater, _Shard, _Gradient, _Flow, _Mask, _Flash, _Trail, _Point, _Noise, _Arrow, _Spark, _Ember, _Smoke, _Wisp, _Stone;

            // 各层复用原版的颜色、发光倍率、纹理扰动和软交界，依次叠加到同一目标。
            half4 frag(TrackOutput i) : SV_Target
            {
                float2 uv = i.uv.xy;
                float t = _Time.y;
                float k = i.layer;
                half4 c;
                UNITY_BRANCH
                if (k < 1.5)
                {
                    c = tex2D(_Arrow, uv) * i.color;
                    c.rgb *= 3;
                }
                else if (k < 3.5)
                {
                    half flow = tex2D(_Noise, uv * float2(0.4, 1) - float2(0, 0.3*t)).a * tex2D(_Point, uv).a;
                    c = tex2D(_Flash, uv + 0.42 * flow) * tex2D(_Trail, uv - float2(0.6*t, 0)) * i.color;
                    return half4(8 * c.rgb * saturate(c.a * 3 * TrackFade(i.screen, 1)), 0);
                }
                else if (k < 5.5)
                {
                    half flow = tex2D(_Flow, uv + float2(0, t)).a * tex2D(_Mask, uv * float2(1, 1.1)).a;
                    c = tex2D(_Gradient, uv + flow) * tex2D(_Flow, uv + float2(0, 1.5*t)) * i.color;
                    half fade = k < 4.5 ? 1 : TrackFade(i.screen, 1);
                    return half4(4 * c.rgb * saturate(c.a * 3 * fade), 0);
                }
                else if (k < 6.5)
                {
                    c = tex2D(_Stone, uv) * i.color;
                    c.rgb *= 2;
                }
                else if (k < 7.5)
                {
                    c = tex2D(_Flash, uv) * i.color;
                    return half4(2 * c.rgb * c.a * TrackFade(i.screen, 0.7), 0);
                }
                else if (k < 8.5)
                {
                    c = tex2D(_Spark, uv) * i.color;
                    return half4(10 * c.rgb * c.a * TrackFade(i.screen, 0.1), 0);
                }
                else if (k < 9.5)
                {
                    half mask = smoothstep(i.uv.z, i.uv.z + max(i.uv.w, 0.0001), tex2D(_Crater, uv).a);
                    c = half4(i.color.rgb * 2, i.color.a * mask);
                }
                else if (k < 12.5)
                {
                    if (k > 10.5 && k < 11.5)
                    {
                        half shift = tex2D(_Noise, 8 * uv + float2(0.314, 0.0856) * t).a;
                        c = tex2D(_Smoke, uv - 0.01 * shift) * i.color;
                        c.rgb *= 3;
                        c.a *= TrackFade(i.screen, 0.5);
                    }
                    else
                    {
                        half4 source = k < 10.5 ? tex2D(_Ember, uv) : tex2D(_Wisp, uv);
                        source.rg += pow(abs(source.rg), 4) * max(0, i.uv.z);
                        c = source * i.color;
                        c.rgb *= 2;
                        c.a *= TrackFade(i.screen, 0.3);
                    }
                }
                else
                {
                    c = tex2D(_Shard, uv) * i.color;
                    return half4(3 * c.rgb * c.a, 0);
                }
                return half4(c.rgb * c.a, c.a);
            }
            ENDCG
        }
    }
    FallBack Off
}
