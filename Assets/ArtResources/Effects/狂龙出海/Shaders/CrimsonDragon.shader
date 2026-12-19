Shader "WorldIsMine/Effects/CrimsonDragon"
{
    Properties
    {
        [NoScaleOffset] _FlowTex ("流纹与密度", 2D) = "gray" {}
        [HideInInspector] _CastTime ("起始秒", Float) = -10
    }
    SubShader
    {
        Tags { "Queue"="Transparent+1" "RenderType"="Transparent" "DisableBatching"="True" "IgnoreProjector"="True" }
        Pass
        {
            Cull Back
            // 主体写入深度，避免背面的龙角和远侧的火带穿过龙首。
            ZWrite On
            Blend One OneMinusSrcAlpha
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _FlowTex;
            #include "TideMotion.cginc"
            float _CastTime;

            struct Attributes
            {
                float4 vertex : POSITION;
                half4 tint : COLOR;
                float4 shape : TEXCOORD0;
                float4 segment : TEXCOORD1;
            };
            struct Pixel
            {
                float4 pos : SV_POSITION;
                half4 surface : TEXCOORD0;
                float2 uv : TEXCOORD2;
                float2 fade : TEXCOORD1;
            };

            // 在变形前投射流纹，保持角、颌和背脊上的火纹随身体运动。
            Pixel vert(Attributes v)
            {
                Pixel o;
                float t = _Time.y - _CastTime;
                float3 p = v.vertex.xyz;
                float trail = max(0, -p.z);
                float born = smoothstep(0.008, 0.085, t) * smoothstep(0, 4, p.z + TideLead(t));
                // 尾部先收束，龙首在爆闪中沿三个轴同步缩小。
                float end = smoothstep(0.515,0.65,t);
                float gone = max(end, smoothstep(0.39,0.555,t+(trail-10)*0.007) * smoothstep(6,12,trail));
                float size = born * (1 - gone);
                // 释放时张开下颚，抵达终点时合口，齿列和下巴随同摆动。
                if (v.segment.x == 2)
                {
                    float jaw = 0.22 - 0.32 * smoothstep(0.04,0.23,t) + 0.26 * smoothstep(0.39,0.54,t);
                    p.y += jaw * max(0,p.z+1.85);
                }
                p.xy = lerp(float2(0,3),p.xy,size);
                p.z *= 1-end;
                p = TidePose(p,t,1-saturate(v.segment.x));
                float3 n = v.shape.xyz;
                float3 view = normalize(ObjSpaceViewDir(float4(p,1)));
                float rim = 1 - saturate(dot(n,view));
                float light = dot(n,float3(-0.25,0.85,0.46));
                float3 q = v.vertex.xyz;
                o.uv = float2(q.x*0.122 + q.y*0.089, q.z*0.062 + q.y*0.023 + t*0.96);
                half gold = saturate(v.tint.g*1.24 - 0.12);
                half eye = step(0.99,v.shape.w);
                o.surface = half4(saturate(light*0.62+0.36),rim*rim,gold,eye);
                o.fade = float2(p.z, min(size,1 - smoothstep(0.53,0.62,t) * (1 - saturate(v.segment.x))));
                o.pos = UnityObjectToClipPos(float4(p,1));
                return o;
            }

            // 暗红透底，纹理中的细丝和脊线发光，消散时火纹先于主体剥离。
            half4 frag(Pixel i) : SV_Target
            {
                half3 flow = tex2D(_FlowTex,i.uv).rgb;
                half life = saturate(i.fade.y*1.55h + flow.r*0.87h - 0.75h);
                clip(min(i.fade.x,life - 0.03h));
                half light = i.surface.x;
                half rim = i.surface.y;
                half gold = i.surface.z;
                half heat = saturate(0.54h*light + 0.76h*flow.r - 0.24h);
                half3 base = lerp(half3(0.225,0.008,0.021),half3(1.0,0.082,0.015),heat*heat);
                base = lerp(base,half3(1.0,0.68,0.25)*(0.34h+0.68h*light),gold*0.72h);
                half fire = (flow.g*0.40h+flow.b*0.59h)*(0.35h+heat) + rim*0.84h + (1-life)*0.65h;
                half alpha = saturate(0.65h+heat*0.21h+gold*0.16h+rim*0.19h);
                half3 lit = base*alpha + half3(1.0,0.34,0.064)*fire + half3(0.38,0.28,0.15)*fire*fire;
                return lerp(half4(lit,alpha),half4(1.65,1.22,0.68,1),i.surface.w)*life;
            }
            ENDCG
        }
    }
}
