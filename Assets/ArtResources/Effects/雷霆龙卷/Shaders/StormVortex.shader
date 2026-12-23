Shader "WorldIsMine/Effects/StormVortex"
{
    Properties
    {
        [NoScaleOffset] _Flow ("风纹数据", 2D) = "white" {}
        _Shade ("暗部", Color) = (0.16,0.018,0.049,1)
        _Body ("旋风", Color) = (0.94,0.08,0.035,1)
        _Edge ("风刃", Color) = (1,0.46,0.105,1)
        _Arc ("闪电", Color) = (1,0.94,0.68,1)
        _Speed ("旋转速率", Range(0.2,20)) = 1
        _Phase ("初始相位", Float) = 0
        _Glow ("高光强度",Range(0,1.5))=1
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            ZWrite Off Cull Off Blend One OneMinusSrcAlpha
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"

            sampler2D _Flow;
            half3 _Shade, _Body, _Edge, _Arc;
            float _Speed, _Phase;
            half _Glow;

            // 模型原点对齐地面，纵轴高度为 22，纹理坐标携带各部位的形状和动画参数。
            struct Input
            {
                float4 position : POSITION;
                float4 uv : TEXCOORD0;
                float4 data : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            // 不同部位共用一个材质和一次绘制。
            struct Output
            {
                float4 pos : SV_POSITION;
                float4 uv : TEXCOORD0;
                half4 data : TEXCOORD1;
            };

            // 利用归一化高度控制偏摆，风柱底端始终贴合飞行器中心。
            Output vert(Input v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                Output o;
                float t = _Time.y * _Speed + _Phase;
                float h = v.position.y / 22.0;
                float scale = 1;
                float kind = v.uv.z;
                // 第一组坐标的第三分量划分网格部位，第二组的第一分量控制各层角速度。
                float angle = t * v.data.x;
                float fade = 1;
                // 地面碎屑按各自的起始相位卷起并消隐。
                if(kind > 3.5)
                {
                    float age = frac(t * v.data.y + v.uv.w);
                    fade = saturate(age * (1-age)*7);
                    h += .012 + age * age * v.data.z;
                    scale = 1.0 - .51*age;
                    angle += age*2.5;
                }
                if(kind>2.5 && kind<3.5)
                {
                    // 闪电每个脉冲改变折点角度，避免整条电弧生硬地平移。
                    angle += .17 * sin(42.0*v.uv.y + floor(t*v.data.y+v.uv.w)*2.3);
                }
                float sn, cs;
                sincos(angle,sn,cs);
                float2 radial = float2(cs*v.position.x-sn*v.position.z, sn*v.position.x+cs*v.position.z);
                float2 bend;
                sincos(h * 6.5 - t * 2.1, bend.x, bend.y);
                float2 xz = radial * scale + h * (2.25*bend + float2(1.1,0.4));
                float3 p = float3(xz.x,h*22,xz.y);
                float facing = dot(radial,normalize(ObjSpaceViewDir(float4(p,1))).xz)
                             * rsqrt(max(dot(radial,radial),.0001));
                o.data = half4(facing,fade,v.uv.w,v.data.w);
                o.uv = float4(v.uv.xy,kind,h);
                if(kind < .5)
                {
                    o.uv.xy = float2(v.uv.x*2+t*.37, h*2.54-v.uv.x-t*.145);
                }
                else if(kind < 1.5)
                {
                    o.data.y = frac(v.uv.w + t*.34);
                }
                else if(kind < 2.5)
                {
                    o.uv.xy = float2(v.uv.x-t*.35,v.uv.y*1.8-v.uv.x);
                }
                else if(kind < 3.5)
                {
                    // 每支电弧独立闪烁，向视线横向展开以保持远处的线宽。
                    float pulse = frac(t * v.data.y + v.uv.w);
                    float flash = saturate(1.0-abs(pulse-.24)*3.8)+saturate(1.0-abs(pulse-.61)*8.0)*.73;
                    o.data.y = flash * saturate(.2+v.uv.y*8);
                    float offset = v.uv.x * v.data.z * (.65+.35*flash) * saturate(.04+v.uv.y*10);
                    float3 view = UnityObjectToViewPos(p);
                    float3 slope = mul((float3x3)UNITY_MATRIX_MV, float3(radial.x*.061,1,radial.y*.061));
                    float2 across = float2(slope.y,-slope.x);
                    view.xy += offset * across * rsqrt(max(.025,dot(across,across)));
                    o.pos = mul(UNITY_MATRIX_P, float4(view,1));
                    return o;
                }
                o.pos = UnityObjectToClipPos(float4(p,1));
                return o;
            }

            // 使用预乘透明度同时表现深色风眼、半透风带和发光电弧。
            half4 frag(Output i) : SV_Target
            {
                half kind = i.uv.z;
                // 类型依次为风柱、旋转风带、贴地尘环、闪电和碎屑。
                half h = i.uv.w;
                half face = saturate(.5h+.5h*i.data.x);
                if(kind < .5h)
                {
                    half4 noise = tex2D(_Flow,i.uv.xy);
                    half fog = noise.r;
                    half streak = noise.g;
                    half mask = saturate((h-.005h)*12) * saturate((.76h-h+fog*.40h)*5);
                    half edge = saturate(1-abs(i.data.x));
                    half lit = saturate(streak*.68h+fog*.46h+edge*.28h-.14h);
                    half3 color = lerp(_Shade,_Body,lit*lit);
                    half hot = saturate((streak+fog*.45h-.90h)*3.8h);
                    color += _Edge * (hot*hot+.07h*noise.g) * _Glow;
                    half opacity = mask * saturate(.38h+fog*.55h+streak*.34h);
                    return half4(color*opacity,opacity);
                }
                if(kind < 1.5h)
                {
                    half u = i.uv.x;
                    half v = i.uv.y;
                    half4 noise = tex2D(_Flow,float2(u+i.data.y,v*.065h+i.data.z));
                    half fade = saturate(6*u*(1-u));
                    half razor = saturate(1-abs(v-.53h)*2.4h);
                    half shape = saturate(1-v*v);
                    half strength = shape*fade*(.29h+.71h*face)*i.data.w;
                    half3 color = lerp(_Body,_Edge,saturate(razor+noise.g*.65h));
                    return half4(color * strength * (.37h+.84h*noise.g+razor*.62h)*_Glow,strength*.62h);
                }
                if(kind < 2.5h)
                {
                    half4 noise = tex2D(_Flow,i.uv.xy);
                    half d = i.data.w;
                    half shadow = saturate(1-d*d*1.38h);
                    half ring = saturate(1-abs(d-.52h+noise.r*.26h)*4.2h);
                    half dust = saturate((noise.g-.25h)*1.75h)*ring;
                    return half4(_Shade*.27h*shadow+_Body*dust*.65h,shadow*.43h+dust*.39h);
                }
                if(kind < 3.5h)
                {
                    half a = saturate(1-abs(i.uv.x));
                    half core = saturate(1-abs(i.uv.x)*3.0h);
                    half power = i.data.y*(.32h+.68h*face);
                    return half4((_Arc*core*2.05h+_Edge*a*a*1.18h)*power*_Glow,core*power*.53h);
                }
                half shade = i.data.w;
                half3 chip = lerp(_Shade*.35h,_Edge*1.35h,shade);
                return half4(chip*i.data.y,i.data.y*(1-.68h*shade));
            }
            ENDCG
        }
    }
}