Shader "WorldIsMine/Effects/冰箭炸开/冰刺与气旋"
{
    Properties
    {
        [PerRendererData] _BurstStart ("落箭时间", Vector) = (0,0,0,0)
        [NoScaleOffset] _Tracks ("原版轨迹", 2D) = "black" {}
        [NoScaleOffset] _Crater ("地裂", 2D) = "white" {}
        [NoScaleOffset] _Ice ("冰晶", 2D) = "white" {}
        [NoScaleOffset] _Gradient ("气旋", 2D) = "white" {}
        [NoScaleOffset] _Ribbon ("气流", 2D) = "white" {}
        [NoScaleOffset] _GradientMask ("渐变遮罩", 2D) = "white" {}
        [NoScaleOffset] _WindMask ("风环", 2D) = "white" {}
        [NoScaleOffset] _Trail ("尾迹", 2D) = "white" {}
        [NoScaleOffset] _Noise ("噪声", 2D) = "white" {}
        [NoScaleOffset] _WindPoint ("风眼", 2D) = "white" {}
    }
    SubShader
    {
        Tags { "Queue"="Transparent-2" "RenderType"="Transparent" "IgnoreProjector"="True" "DisableBatching"="True" }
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
            sampler2D _Crater, _Ice, _Gradient, _Ribbon, _GradientMask, _WindMask, _Trail, _Noise, _WindPoint;
            // 用原来的冰纹和噪声勾勒结霜范围，前沿是一圈快速消散的冰浪。
            half4 FrozenGround(BurstOutput i)
            {
                float2 p = i.local.xz;
                float age = max(0,i.local.w);
                float r = length(p);
                half ice = tex2D(_Ice, p * 0.051).a;
                half noise = tex2D(_Noise, p * 0.042).a;
                float reach = 16.1 * (1 - pow(1 - saturate(age / 0.40), 3));
                float edge = r + noise * 1.25 + ice * 1.25 - 1.1;
                half frost = (1 - smoothstep(reach - 3, reach + 0.4, edge)) * (1 - smoothstep(0.78, 1.98, age));
                half ring = saturate(1 - abs(edge - reach) * 1.32) * (1 - smoothstep(0.16, 0.63, age));
                half core = saturate(1 - r * 0.08);
                half opacity = frost * (0.31 + 0.48 * core);
                half3 tint = lerp(half3(0.13,0.18,0.225), half3(0.66,0.77,0.81), saturate(0.65*noise + 0.6*ice));
                half grain = tex2D(_Crater, i.uv.xy).a;
                return half4(opacity * (tint + grain * half3(0.60,0.69,0.75)) + ring * half3(0.63,0.74,0.79) * (0.4 + 0.32*ice), saturate(opacity+0.46*ring));
            }

            // 沿裂缝长度传播亮点，中心亮线的外侧带有透蓝阴影。
            half4 IceCrack(BurstOutput i)
            {
                float r = i.uv.y;
                float t = i.local.w - 0.014 * r;
                half life = smoothstep(0, 0.06, t) * i.color.a * (1 - smoothstep(12, 19, r));
                float d = abs(i.uv.x);
                // 小于一个像素的分叉逐渐衰减，避免镜头移动时闪出断点。
                life *= 1 - smoothstep(1.1, 3.2, fwidth(i.uv.x));
                half a = saturate(1 - d);
                half shine = smoothstep(0.0, 0.92, 1.0-d*1.42);
                half power = 1.1 - smoothstep(0.1, 0.62, t) * 0.57;
                half3 c = half3(0.046,0.085,0.117) * a + half3(0.66,0.79,0.87) * shine * power;
                return half4(c * life, a * life * 0.8);
            }

            // 以棱面法线划分明暗，用原冰晶纹理补足内部的细碎折射。
            half4 IceFacet(BurstOutput i)
            {
                float3 p = i.local.xyz;
                half3 n = normalize(i.color.xyz);
                float t = i.uv.w;
                half facing = i.uv.z;
                half light = saturate(dot(n, float3(0.49,0.76,-0.42)) * 0.65 + 0.43);
                float2 uv = float2(p.x*0.074+p.z*0.088, p.y*0.09) + n.xz*0.16;
                half4 ice = tex2D(_Ice, uv);
                half facet = saturate(0.15 + 0.81*light - 0.28*facing + 0.31*ice.a);
                half3 c = lerp(half3(0.085,0.155,0.22),half3(0.73,0.84,0.91),facet);
                float h = saturate(p.y*0.072);
                c = lerp(c,half3(0.91,0.97,1.015), saturate(h*h*0.60 + light*light*0.24));
                float ridge = min(min(i.uv.x,i.uv.y),1-i.uv.x-i.uv.y);
                half shine = 1 - smoothstep(0, 0.011 + min(fwidth(ridge),0.04), ridge);
                half facets = tex2D(_Ice, uv*2.38 + p.y*0.053).a;
                half reflection = saturate(1.0 - abs(p.y*0.29 + p.z*0.38 + p.x*0.17 - 2.31) * 2.8);
                c *= 0.84 + 0.15 * ice.a + 0.13 * facets;
                half flash = saturate(1 - abs(h - (t-0.08)*1.77) * 5.3);
                half3 glint = half3(0.83,0.95,1) * (shine * 0.156 + flash * 0.29 + 0.12 * ice.a + reflection * (0.16+0.17*facets));
                half alpha = i.color.a * (facing > 0 ? 0.77 : 0.065);
                return half4((c + glint) * alpha, alpha);
            }

            // 在结霜和碎裂之间保留原气流与小冰刺的运动。
            half4 BurstColor(BurstOutput i) : SV_Target
            {
                if (i.kind > 6.5) return IceFacet(i);
                if (i.kind > 5.5) return IceCrack(i);
                if (i.kind < 0.5) return FrozenGround(i);
                float2 uv = i.uv.xy;
                half4 c;
                if (i.kind < 2.5)
                {
                    float flow = tex2D(_Ribbon, uv + float2(0,_Time.y)).a * tex2D(_GradientMask, uv * float2(1,1.1)).a;
                    c = tex2D(_Gradient, uv + flow) * tex2D(_Ribbon, uv + float2(0,1.5*_Time.y)) * i.color;
                    c.rgb *= half3(0.93, 1.17, 1.37);
                    c.a *= 3;
                    if (i.kind < 1.5) c.a *= saturate(uv.y * 4) * BurstFade(i.screen, 1);
                }
                else if (i.kind < 3.5)
                {
                    c = tex2D(_Ice, uv) * i.color;
                    c.rgb = lerp(c.rgb,c.ggg,0.6) * half3(2.0,2.18,2.26);
                }
                else
                {
                    float flow = tex2D(_Noise, uv * float2(0.4,1) - float2(0,0.3*_Time.y)).a * tex2D(_WindPoint, uv).a;
                    c = tex2D(_WindMask, uv + 0.42 * flow) * tex2D(_Trail, uv - float2(0.6*_Time.y,0)) * i.color;
                    c.rgb *= half3(3.65,4.0,4.26);
                    c.a *= 3 * BurstFade(i.screen, 1);
                }
                return half4(c.rgb * saturate(c.a), 0);
            }
            ENDCG
        }
    }
    FallBack Off
}
