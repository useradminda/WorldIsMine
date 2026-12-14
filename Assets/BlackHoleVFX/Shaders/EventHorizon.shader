Shader "BlackHoleVFX/Event Horizon"
{
    Properties
    {
        [NoScaleOffset] _Noise ("Flow Noise", 2D) = "gray" {}
        _Mist ("Outer Plasma", Color) = (0.23, 0.085, 0.64, 1)
        _Plasma ("Inner Plasma", Color) = (0.77, 0.29, 0.12, 1)
        _Light ("Hot Rim", Color) = (1, 0.83, 0.54, 1)
        _Intensity ("Emission", Range(0, 3)) = 1
        _Shadow ("Shadow", Range(0, 1)) = 0.88
    }
    SubShader
    {
        Tags { "Queue"="Transparent+2" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off ZWrite Off Lighting Off
        Blend One OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _Noise;
            half4 _Mist, _Plasma, _Light;
            half _Intensity, _Shadow;

            // 接收粒子系统的颜色、纹理坐标和归一化生命周期。
            struct InputData
            {
                float4 vertex : POSITION;
                half4 color : COLOR;
                float3 uv : TEXCOORD0;
            };

            // 传递公告板的局部平面坐标，保持相机视角变化时视界为正圆。
            struct Interpolators
            {
                float4 pos : SV_POSITION;
                half4 color : COLOR;
                float3 uv : TEXCOORD0;
            };

            // 将粒子面片的中心映射到原点，生命周期用作循环相位。
            Interpolators vert(InputData v)
            {
                Interpolators o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = float3(v.uv.xy * 2 - 1, v.uv.z);
                o.color = v.color;
                return o;
            }

            // 为光环和盘面计算带柔和光晕的亮度衰减。
            float band(float d, float width)
            {
                return exp2(-abs(d) / width);
            }

            // 沿极坐标和盘面采样周期噪声，叠加视界、引力弧和前景吸积盘。
            half4 frag(Interpolators i) : SV_Target
            {
                float2 p = i.uv.xy;
                float t = i.uv.z;
                float r = max(0.0001, length(p));
                float a = atan2(p.y, p.x) * 0.159154943;
                float edge = r - 0.269;
                float aa = max(0.0016, fwidth(r) * 0.54);
                float outside = smoothstep(-aa, aa, edge);
                float fade = 1 - smoothstep(0.72, 0.996, r);

                // 在极角接缝两侧使用整数周期，并用显式梯度避免接缝处的模糊竖线。
                float2 polar = float2(a + r * 0.73, r);
                float2 dx = float2(dot(float2(-p.y,p.x),ddx(p)) * 0.159155 / (r*r) + ddx(r)*0.73, ddx(r));
                float2 dy = float2(dot(float2(-p.y,p.x),ddy(p)) * 0.159155 / (r*r) + ddy(r)*0.73, ddy(r));
                float3 n = tex2Dgrad(_Noise, polar + float2(-t, t), dx, dy).rgb - 0.5;
                float2 scale = float2(2, 4);
                float3 dust = tex2Dgrad(_Noise, polar * scale + float2(-3*t, t) + n.xy * 0.049, dx*scale, dy*scale).rgb;
                float swirl = saturate(0.42 + n.r*1.6 + (dust.g-0.5) * 0.85);
                float veil = band(edge - 0.05, 0.143) * fade;
                float3 col = _Mist.rgb * (0.3 + 1.6*swirl*swirl) * veil;
                col += float3(0.09,0.16,0.4) * pow(dust.r, 4) * 2.8 * veil;

                // 背面的盘被弯折成上下两道不对称的弧，近侧盘沿视界下方穿过。
                float side = smoothstep(-0.04,0.04,p.y);
                float height = lerp(0.31,0.392,side);
                float lens = length(float2(p.x*0.84,p.y*0.36/height)) - 0.36;
                float curvature = smoothstep(0.008,0.26,abs(p.y));
                float warp = lens + n.g * 0.019 + n.r * 0.011;
                float3 filaments = tex2Dgrad(_Noise, float2(a*2-4*t,warp*4+t),
                    float2(dx.x*2,ddx(warp)*4),float2(dy.x*2,ddy(warp)*4)).rgb;
                float strands = saturate(0.46 + (filaments.g-0.5)*2.2 + (filaments.b-0.5)*0.7);
                float hot = (0.38 + 1.15 * strands) * (0.79 + 0.36 * n.r - 0.55*p.x);
                float glow = band(warp,0.038) * (0.35+hot);
                float fibre = band(warp+0.012,0.0038) + band(warp-0.023,0.0026)*0.53;
                col += (glow * _Plasma.rgb + (fibre * hot + glow*strands*0.52) * _Light.rgb)
                    * curvature * lerp(0.56,1.0,side);
                col *= outside;

                // 覆盖深色核心，保留轮廓高光的内侧散射。
                float rim = edge + n.b * 0.004;
                float shine = max(0.18,0.86 - p.x*1.38 + n.r*0.72);
                col += _Plasma.rgb * (band(rim,0.014)*0.84 + band(edge-0.018,0.0019)*0.48)*shine;
                col += _Light.rgb * (band(rim,max(aa,0.0036))*2.14 + band(edge+0.011,0.0014)*0.32)*shine;
                col += float3(0.006,0.002,0.016) * (1-outside);

                // 盘面沿水平方向流动，窄亮线和宽光晕分别保留远近景细节。
                float x = p.x;
                float y = p.y + 0.083/(1+13*x*x) + 0.012;
                float2 uv = float2(x*0.44-t, y*1.84);
                float3 flow = tex2D(_Noise,uv).rgb-0.5;
                float h = y + 0.018*flow.r + 0.006*flow.g;
                float3 streak = tex2D(_Noise,float2(x*0.76-2*t, h*5 + t)).rgb;
                float f = saturate(0.48 + (streak.g-0.5)*2 + flow.r*0.87);
                float disk = (1 - smoothstep(0.24,0.99,abs(x))) * (0.90 - x*0.34);
                float wisps = band(h,0.028) * (0.36+1.35*f);
                float thread = band(h-0.012,0.0032)*0.55 + band(h+0.018,0.002)*0.64;
                float fire = band(h,0.007)*1.12 + thread * (0.18+f);
                col += (wisps*_Plasma.rgb*1.38 + fire*_Light.rgb + band(y,0.073)*_Plasma.rgb*0.32) * disk;
                col += _Light.rgb * band(y,0.002) * disk*0.6;
                float shadow = saturate(_Shadow*(1-smoothstep(0.258,0.73+0.15*n.r,r)));
                float alpha = max(1-outside,shadow);
                return half4(col*_Intensity*i.color.rgb*fade, alpha) * i.color.a;
            }
            ENDCG
        }
    }
}
