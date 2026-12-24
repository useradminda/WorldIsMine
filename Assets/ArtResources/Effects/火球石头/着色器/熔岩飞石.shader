Shader "WorldIsMine/Effects/火球石头/熔岩飞石"
{
    Properties
    {
        [NoScaleOffset] _Flow ("火流扰动", 2D) = "gray" {}
        [HDR] _Hot ("高温熔岩", Color) = (2.15,1.12,0.32,1)
        _Flame ("火焰", Color) = (1.0,0.205,0.024,1)
        _Strength ("辉光强度", Range(0,2)) = 1
        [PerRendererData] _BoulderLaunch ("发射时间与相位", Vector) = (0,0,0,0)
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent-2" "IgnoreProjector"="True" "DisableBatching"="True" }
        Pass
        {
            Blend One OneMinusSrcAlpha
            Cull Off
            ZWrite Off
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex FireVertex
            #pragma fragment FireColor
            #pragma multi_compile_instancing
            #pragma shader_feature_local _ BOULDER_TRAIL
            #include "UnityCG.cginc"

            #include "../../飞石拖尾/着色器/BoulderTrail.cginc"
            sampler2D _Flow;
            half4 _Hot, _Flame;
            half _Strength;

            struct Input
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
                float4 data : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Output
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float4 detail : TEXCOORD1;
                nointerpolation float2 data : TEXCOORD2;
            };

            // 沿斜轴翻滚石核，局部空间的正前方与程序设置的弹道切线一致。
            float3 Turn(float3 p,float angle)
            {
                float s,c;
                sincos(angle,s,c);
                float3 axis=normalize(float3(0.83,0.56,0.24));
                return p*c+cross(axis,p)*s+axis*dot(axis,p)*(1-c);
            }

            // 在视空间展开火舌，接近正视弹道时缩小尾部，保留核心轮廓。
            Output FireVertex(Input v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                Output o;
                float4 clock=UNITY_ACCESS_INSTANCED_PROP(BoulderData,_BoulderLaunch);
                float age=clock.z>0?max(0,_Time.y-clock.x):_Time.y+1;
                float time=age+clock.y;
                float kind=v.data.x,x=v.uv.x,u=v.uv.y;
                float a=v.data.y,b=v.data.z,c=v.data.w;
                float3 center=UnityObjectToViewPos(float3(0,0,0));
                float3 dir=mul((float3x3)UNITY_MATRIX_MV,float3(0,0,1));
                float3 view=lerp(normalize(-center),float3(0,0,1),unity_OrthoParams.w);
                float3 side=cross(dir,view);
                float span=length(side);
                side*=rsqrt(max(dot(side,side),1e-7));
                float3 down=mul((float3x3)UNITY_MATRIX_V,float3(0,-1,0));
                float3 p=center;
                o.data=float2(kind,time);
                o.uv=v.uv;
                o.detail=0;
                if(kind<0.5 || kind>4.5)
                {
                    o.uv=float2(x,u*2-1);
                    p.xy+=o.uv*(kind<0.5 ? 5.1 : 2.64);
                    o.detail.xy=dir.xy;
                }
                else if(kind>3.5)
                {
                    float3 local=Turn(v.vertex.xyz,age*4.35+clock.y);
                    float3 surface=mul((float3x3)UNITY_MATRIX_MV,local);
                    p+=surface;
                    o.detail=float4(v.vertex.xy+v.vertex.z*float2(.52,.91),a,b);
                    o.uv.x=x;
                    o.uv.y=u*0.7+0.3*local.z;
                }
                else
                {
                    #if defined(BOULDER_TRAIL)
                    float lengthScale=1;
                    #else
                    float lengthScale=0.025+0.975*saturate(age*3.85);
                    #endif
                    float end=0;
                    float2 spread=0;
                    float width=0;
                    float appear=smoothstep(0.0,0.11,age);
                    if(kind<1.5)
                    {
                        end=u*16.7*lengthScale;
                        float sway=sin(u*13-time*18)*0.27+sin(7*u-time*11)*0.36;
                        width=(3.35-1.75*u)*x+sway*u;
                        o.detail.x=appear*(0.35+0.65*span);
                    }
                    else if(kind<2.5)
                    {
                        float angle=a+u*2.4+0.32*sin(13*u-time*15+a);
                        float radius=(1.26+0.67*b)*(1-0.74*u)+0.48*sin(u*9-time*12+a)*u;
                        spread=float2(cos(angle),sin(angle))*radius;
                        end=(u*(9.7+7.3*c)-0.8)*lengthScale;
                        width=x*(0.68+0.69*c)*(1-0.86*u);
                        o.detail.xy=float2(appear*span,b);
                    }
                    else
                    {
                        float life=frac(time*(1.55+1.42*b)+c);
                        float r=(1.34+life*(1.5+3*b));
                        spread=r*float2(cos(a),sin(a));
                        end=(life*(8+9*c)+(u-.5)*(0.29+1.16*b))*lengthScale;
                        width=x*(.048+.085*c)*(1-.75*u);
                        o.detail.xy=float2(appear*sin(life*3.141593),c);
                    }
                    #if defined(BOULDER_TRAIL)
                    p+=BoulderTrailOffset(end/16.7,clock,view,width,spread,o.detail.x);
                    #else
                    p+=mul((float3x3)UNITY_MATRIX_MV,float3(spread,-end));
                    p+=side*width+down*(end*end*.006);
                    #endif
                }
                o.pos=mul(UNITY_MATRIX_P,float4(p,1));
                return o;
            }

            // 预乘颜色同时保留暗部岩壳、橙红火舌与可供辉光提取的金色裂隙。
            half4 FireColor(Output i, float facing : VFACE) : SV_Target
            {
                float k=i.data.x,t=i.data.y;
                float2 uv=i.uv;
                half3 hot=_Hot.rgb,fire=_Flame.rgb;
                if(k<0.5)
                {
                    half r2=dot(uv,uv);
                    half g=saturate(1-r2);
                    return half4(fire*(g*g*g*.78)*_Strength,g*g*.3);
                }
                if(k<2.5)
                {
                    float u=uv.y;
                    float2 coord=float2(uv.x*.47+i.detail.y,1.85*u-3.22*t);
                    half3 n=tex2D(_Flow,coord).rgb;
                    half3 m=tex2D(_Flow,coord*float2(1.8,1.28)+float2(.105*t,-.49*t)+n.rg*.14).rgb;
                    half turbulence=tex2D(_Flow,coord*float2(1.76,2.76)+.28*n.rg+.15*m.bg).b;
                    half x=abs(uv.x+(n.g-.5)*.36+(m.g-.5)*.14);
                    half heat=1.07-x*.86-u*.85+(m.r-.5)*.61+(n.r-.5)*.65+(n.b-.5)*.35+(turbulence-.5)*.42;
                    half mask=i.detail.x*saturate((1-u)*5)*saturate((1-abs(uv.x))*4.8)*smoothstep(0,.14,u);
                    if(k>1.5)
                    {
                        half f=saturate((heat-.05)*3.2)*mask;
                        return half4((fire*(.64+.42*n.r)+hot*saturate((heat-.57)*2))*f*_Strength,.53*f);
                    }
                    half smoke=saturate((heat+.09)*4.5)*mask;
                    half flame=smoothstep(.16,.38,heat);
                    half3 col=lerp(half3(.19,.069,.043),fire*(.71+.46*m.r),flame);
                    col+=hot*smoothstep(.43,.98,heat)*.92;
                    return half4(col*smoke*_Strength,smoke*(.39+.53*flame));
                }
                if(k<3.5)
                {
                    half power=i.detail.x*saturate(1-uv.x*uv.x)*saturate((1-uv.y)*2)*saturate(uv.y*9);
                    return half4(lerp(fire,hot,i.detail.y)*power*_Strength,.62*power);
                }
                if(k<4.5)
                {
                    clip(facing);
                    half3 n=tex2D(_Flow,i.detail.xy*.38).rgb;
                    half face=i.detail.z;
                    half3 grain=tex2D(_Flow,i.detail.xy*.79).rgb;
                    half dist=uv.x*i.detail.w + (n.r-.49)*.44 + (grain.g-.46)*.24;
                    half crack=(1-smoothstep(-.04,.124,dist))*saturate(1.82*n.g-.09);
                    half edge=1-smoothstep(.015,.5,dist);
                    half value=saturate(.09+face*.54+.22*uv.y+n.g*.22);
                    half3 rock=lerp(half3(.09,.038,.045),half3(.54,.225,.137),value*value);
                    rock+=half3(.24,.14,.09)*(grain.b-.4)+half3(.15,.028,.004)*(n.b-.32);
                    half flicker=.91+.12*sin(t*11+6*n.g);
                    half3 lava=fire*edge*edge*.69+hot*crack*crack*flicker;
                    return half4(rock+lava*_Strength,1);
                }
                half r=length(uv);
                half3 n=tex2D(_Flow,uv*.58+float2(.11*t,-.76*t)).rgb;
                half offset=(n.r-.5)*.19+(n.b-.5)*.08;
                half rim=saturate(1-abs(r-.626+offset)*7.8);
                half flare=saturate(1-abs(r-.69+offset)*3.9)*saturate(6*(1-r));
                half front=saturate(.5+dot(uv,i.detail.xy));
                return half4((fire*flare*(.54+.48*n.g)+hot*rim*rim*(.36+.44*front))*_Strength,flare*.42);
            }
            ENDCG
        }
    }
    FallBack Off
}