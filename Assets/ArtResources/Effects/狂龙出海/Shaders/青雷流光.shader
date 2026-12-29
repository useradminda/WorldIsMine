Shader "WorldIsMine/沙场特效/青雷流光"
{
    Properties
    {
        [NoScaleOffset] _FlowTex ("流纹",2D)="gray"{}
        [HDR] _Bolt ("翠绿电弧",Color)=(.025,1.38,.34,1)
        [HDR] _Core ("闪电亮芯",Color)=(.64,1.14,.81,1)
        [HDR] _Glow ("环绕流光",Color)=(.04,.81,.29,1)
        [HideInInspector] _CastTime ("起始秒",Float)=-10
        [HideInInspector] _TwinFlight ("双龙参数",Vector)=(1.2,1,.7,0)
    }
    SubShader
    {
        Tags {"Queue"="Transparent+2" "RenderType"="Transparent" "IgnoreProjector"="True"}
        Pass
        {
            Blend One OneMinusSrcAlpha Cull Off ZWrite Off
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "双龙游动.cginc"
            sampler2D _FlowTex;
            half4 _Bolt,_Core,_Glow;
            struct Varyings
            {
                float4 pos : SV_POSITION;
                half4 band : TEXCOORD0;
                float2 uv : TEXCOORD1;
            };

            // 同一条电弧共享随机周期，分段种子只改变折线节点。
            float3 HashArc(float n)
            {
                float3 p=frac(n*float3(.1031,.11369,.13787));
                p+=dot(p,p.yzx+19.19);
                return frac((p.xxy+p.yzz)*p.zyx);
            }

            // 沿双龙脊线生成辉光、游丝、电弧和飞散的电屑，所有条带共用一个子网格。
            Varyings vert(DragonVertex v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                Varyings o=(Varyings)0;
                Swim s=BeginSwim(v.part.y);
                float u=v.vertex.x, edge=v.vertex.y, kind=v.vertex.z;
                float id=v.shape.x, width=v.shape.w, z=0;
                float2 offset=0;
                float a=1;
                if(kind<.5)
                {
                    z=3-36*u;
                    width*=1-.68*u;
                    a=.31*smoothstep(0,.15,u)*(1-u);
                }
                else if(kind<1.5)
                {
                    z=-.6-31*u;
                    float sn,cs;
                    sincos(1.57*id+u*8-s.time*4+s.seed,sn,cs);
                    offset=float2(cs,sn)*(.85+1.15*(1-u));
                    a=smoothstep(0,.13,u)*(1-u)*.87;
                }
                else if(kind<2.5)
                {
                    // 每组前后错开，短时间保持同一折线。支线从主线第七个节点精确分出。
                    float cycle=s.time*(5.8+.39*id)+id*.37+s.seed*4;
                    float key=floor(cycle)*17.17+id*31.34+s.seed*91.3;
                    float3 r=HashArc(key);
                    float k=frac(cycle);
                    if (r.x>=s.density || k>.72 || s.density<=0)
                    {
                        o.pos=float4(2,2,2,1);
                        return o;
                    }
                    float fork=v.part.x;
                    float node=v.shape.y+fork*7;
                    float along=node*.0625;
                    float3 jitter=HashArc(key+node*2.42+fork*step(.5,u*6)*9.46)-.5;
                    z=1.8-id*3.87-r.y*3.25-along*(7+5*r.z)+jitter.z*.8;
                    float sn,cs;
                    sincos(r.z*6.283+id+along*1.9,sn,cs);
                    offset=float2(sn,cs)*(1.3+sin(along*3.14)*(1.4+r.y*1.6))+jitter.xy*1.55;
                    offset+=fork*u*float2(cs,-sn)*2.8;
                    a=smoothstep(0,.065,k)*(1-smoothstep(.22,.72,k))*(.94+.19*sin(41*k));
                    a*=1-fork*.34;
                    width*=.73+.78*sin(3.14*along);
                    width*=1-fork*u*.78;
                }
                else
                {
                    // 电屑沿飞行方向拉长，离开龙身后渐隐。
                    float k=frac(s.time*2.15+v.part.z+s.seed);
                    float sn,cs;
                    sincos(v.part.w*6.283+s.seed,sn,cs);
                    offset=float2(sn,cs)*(1.2+3*k);
                    z=-v.part.z*19-k*10-u*(.36+.92*v.part.w);
                    a=3.2*k*(1-k);
                    width*=1-.8*u;
                }
                float3 p=Spine(s,z);
                p.xy+=offset;
                float3 eye=ObjSpaceViewDir(float4(p,1));
                float2 side=float2(eye.y,-eye.x);
                side*=rsqrt(max(.0001,dot(side,side)));
                p.xy+=side*edge*width;
                p.y=max(.09,p.y);
                o.pos=UnityObjectToClipPos(float4(p,1));
                o.band=half4(edge,a*Visibility(s,z),kind,u);
                o.uv=float2(z*.115+s.time*1.12,id*.29+edge*.13+s.seed);
                return o;
            }

            // 电弧使用细亮芯和绿色光晕，避免依赖后处理泛光。
            half4 frag(Varyings i):SV_Target
            {
                half d=saturate(1-abs(i.band.x));
                half glow=d*d;
                half core=saturate(1-abs(i.band.x)*4.3);
                half3 flow=tex2D(_FlowTex,i.uv).rgb;
                half3 aura=_Glow.rgb*(glow*(.34h+flow.r)+core*flow.g);
                half3 bolt=_Bolt.rgb*glow+_Core.rgb*core;
                // 压住闪电下方的黄土底色，仍让外围光晕叠亮。
                half electric=step(1.5h,i.band.z);
                half3 col=lerp(aura,bolt,electric);
                half opacity=electric*saturate(d*1.35h)*.86h;
                return half4(col,opacity)*i.band.y;
            }
            ENDCG
        }
    }
}
