Shader "WorldIsMine/Effects/火球石头爆炸/熔岩爆裂"
{
    Properties
    {
        [NoScaleOffset] _Flow ("地裂与焰流", 2D) = "gray" {}
        [HDR] _Hot ("熔岩亮部", Color) = (2.12,1.14,0.34,1)
        _Fire ("火焰主色", Color) = (1,0.20,0.025,1)
        _Strength ("亮度", Range(0,2)) = 1
        [PerRendererData] _ImpactStart ("命中时间和旋转", Vector) = (0,0,1,0)
    }
    SubShader
    {
        Tags { "Queue"="Transparent-1" "RenderType"="Transparent" "IgnoreProjector"="True" "DisableBatching"="True" }
        Pass
        {
            Cull Off
            ZWrite Off
            Blend One OneMinusSrcAlpha
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex ImpactVertex
            #pragma fragment ImpactColor
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"

            UNITY_INSTANCING_BUFFER_START(ImpactData)
                UNITY_DEFINE_INSTANCED_PROP(float4, _ImpactStart)
            UNITY_INSTANCING_BUFFER_END(ImpactData)
            sampler2D _Flow;
            half4 _Fire, _Hot;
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
                nointerpolation float4 info : TEXCOORD1;
            };

            // 在落点平面旋转整个爆炸，避免多颗投石的裂隙方向相同。
            float2 Rotate(float2 p,float2 axis)
            {
                return p*axis.x+float2(-p.y,p.x)*axis.y;
            }

            // 计算火舌方向、熔岩碎块抛物线及余烬升起的轨迹。
            Output ImpactVertex(Input v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                Output o;
                float4 clock=UNITY_ACCESS_INSTANCED_PROP(ImpactData,_ImpactStart);
                float t=clock.y>0 ? max(0,_Time.y-clock.x)+.018 : .182;
                float kind=v.data.x, a=v.data.y,b=v.data.z,c=v.data.w;
                float2 uv=v.uv;
                float2 dir=Rotate(float2(cos(a),sin(a)),clock.zw);
                o.uv=uv;
                o.info=float4(kind,t,b,c);
                if(kind<.5)
                {
                    if(t>=1.72){o.pos=float4(0,0,-2,1);return o;}
                    float2 r=Rotate(uv,clock.zw)*11.5;
                    o.pos=UnityObjectToClipPos(float4(r.x,.105,r.y,1));
                    return o;
                }
                float delay=kind>5.5 ? 0 : (kind>4.5 ? .07+.38*b : .045*c);
                float duration=kind<1.5 ? .32+.22*b : kind<2.5 ? .74+.49*c :
                    kind<3.5 ? .29+.4*c : kind<4.5 ? .62+.5*b : kind<5.5 ? .7+.76*c : .28;
                float u=(t-delay)/duration;
                if(u<0 || u>=1)
                {
                    o.pos=float4(0,0,-2,1);
                    return o;
                }
                o.info.y=u;
                float3 p=float3(0,.32,0);
                float2 offset=0;
                float2 radial=0;
                float3 spin=0;
                if(kind<1.5 || (kind>2.5 && kind<3.5))
                {
                    // 将长条沿抛射方向展开，宽度轴朝向相机。
                    bool spark=kind>2.5;
                    float d=uv.y*.5+.5;
                    float head=1-(1-u)*(1-u)*(1-u);
                    float travel=spark ? lerp(max(0,head-.19*(1-u)),head,d) : head*lerp(u*u*.65,1,d);
                    float radius=spark ? 5+6*b : 4.8+4.6*c;
                    float height=spark ? 1.3+6*c : 1.8+6.4*b;
                    radial=dir*radius*travel;
                    p.y+=height*travel*(1-u*(spark?.9:.45));
                    float3 axis=float3(dir.x*radius,height,dir.y*radius);
                    float2 viewAxis=mul((float3x3)UNITY_MATRIX_MV,axis).xy;
                    float2 right=float2(viewAxis.y,-viewAxis.x)*rsqrt(max(dot(viewAxis,viewAxis),.0001));
                    float width=spark ? (.036+.085*c)*(.23+.77*d) : (1.6+1.35*b)*(1-.61*d);
                    offset=right*uv.x*width*(1-.54*u);
                    o.uv.y=d;
                }
                else if(kind<2.5)
                {
                    // 火团向外炸开，中心升起，冷却后逐渐转为薄烟。
                    bool center=c>.9999;
                    float burst=1-pow(1-u,7);
                    radial=dir*(center?0:1.75+4.03*c)*burst;
                    p.y+=(center?2.9:1.05+2.15*b)*burst+u*(1+2.6*b);
                    float size=(center?5.0:2.98+1.56*b)*(.25+.75*burst+.33*u);
                    offset=uv*size;
                    offset.y*=.79;
                }
                else if(kind<4.5)
                {
                    radial=dir*(4.1+5.4*c)*u*(1.67-.67*u);
                    p.y+=4*u*(1-u)*(2.25+5*b);
                    float theta=u*10+a;
                    spin=v.vertex.xyz*(.155+.32*c)*(1-smoothstep(.71,1,u));
                    spin.xy=Rotate(spin.xy,float2(cos(theta),sin(theta)));
                    spin.xz=Rotate(spin.xz,dir);
                }
                else if(kind<5.5)
                {
                    radial=dir*(1.4+5*b+u*1.7);
                    p.y+=u*(2+5*c);
                    offset=uv*float2(.049+.063*b,.19+.14*c)*(1-.62*u);
                }
                else
                {
                    p.y+=1.48;
                    offset=uv*float2(4.6+2*u,2.33+.34*u);
                }
                p.xz+=radial;
                // 贴近地面的火团下沿向上收拢，避免穿过地面后形成硬切边。
                if(kind<2.5 || kind>5.5)
                    offset.y=max(offset.y,-p.y*.98);
                float3 view=UnityObjectToViewPos(p+spin);
                view.xy+=offset;
                o.pos=mul(UNITY_MATRIX_P,float4(view,1));
                return o;
            }

            // 贴地的热浪向外传播，焦痕比熔岩亮纹稍晚消退。
            half4 Ground(float2 uv,float t)
            {
                half2 grain=tex2D(_Flow,uv*1.6+.5).rg;
                half4 mask=tex2D(_Flow,uv*.5+.5+(grain-.5)*.011);
                mask.a*=saturate(.06+1.17*grain.g);
                mask.b*=saturate(.28+1.38*grain.r);
                float r=length(uv);
                float p=saturate(t*2.27);
                float radius=.866*(1-(1-p)*(1-p)*(1-p));
                float n=(mask.r-.5)*.086+(mask.g-.5)*.044;
                float dist=r-radius+n*1.41;
                half wave=(1-smoothstep(.145,.525,t))*saturate(1.32*mask.r+.74*grain.r-.51);
                half rim=saturate(1-abs(dist)*51)*wave;
                half dust=saturate(1-abs(dist+.076)*6.9)*wave;
                half reach=saturate((radius-r+.08)*13);
                half life=1-smoothstep(.59,1.72,t);
                half crater=saturate(1.42-r*1.9+n*3.95);
                half soot=saturate(crater*(.68+.27*mask.g)+mask.a*.35)*life*reach;
                // 尘浪只反射环境暖色，地裂的余火从外向内熄灭。
                half spark=mask.b*saturate(.58+grain.g*.92-r*1.39);
                half heat=(1-smoothstep(.13,.91,t+.49*r))*reach;
                half3 ember=_Fire.rgb*(.14*crater+spark*.39+mask.a*.089)*heat;
                half3 earth=lerp(half3(.098,.073,.057),half3(.412,.32,.217),saturate(.31+mask.r*.76-mask.a));
                half ash=saturate(soot*.84+spark*.22*life*reach);
                half dirt=saturate((dust*.68+rim*.15)*(.62+grain.g));
                half3 soil=lerp(half3(.44,.325,.22),half3(.89,.744,.518),grain.r);
                return half4(lerp(earth*ash+ember*_Strength,soil,dirt),lerp(ash,1,dirt));
            }

            // 分别绘制爆心闪光、火舌、冷却烟团、碎石和火星。
            half4 ImpactColor(Output i,float face : VFACE) : SV_Target
            {
                float kind=i.info.x,u=i.info.y,b=i.info.z,c=i.info.w;
                float2 uv=i.uv;
                if(kind<.5)return Ground(uv,u);
                // 仅让中心短暂发亮，外围用低饱和的暖灰色烟尘衬托冲击。
                half3 hot=_Hot.rgb*half3(.66,.77,.92);
                half3 fire=lerp(_Fire.rgb,half3(.63,.49,.32),.43)*.88;
                if(kind<1.5)
                {
                    float2 coord=uv*float2(.27,.58)+float2(c,b-u*.68);
                    half2 n=tex2D(_Flow,coord).rg;
                    half x=abs(uv.x+(n.r-.5)*.52);
                    half h=1.13-x*.88-uv.y*.52+(n.g-.5)*.5+(n.r-.5)*.48-u*.83;
                    half alpha=saturate(h*3.7)*saturate((1-uv.y)*7)*saturate(uv.y*6)*saturate(4*(1-abs(uv.x)))*(1-u);
                    half3 color=lerp(half3(.39,.28,.19),fire*(.58+.42*n.r),saturate(h*1.8-u))+hot*smoothstep(.51,1.05,h)*.52;
                    return half4(color*alpha*_Strength,alpha*.93);
                }
                if(kind<2.5)
                {
                    float2 q=uv*.325+float2(b,c-.65*u);
                    half2 n=tex2D(_Flow,q).rg;
                    half2 m=tex2D(_Flow,q*1.43+n*.17+float2(.13*u,-.06*u)).rg;
                    half cloud=n.r*.43+n.g*.21+m.r*.21+m.g*.15;
                    half r2=dot(uv,uv);
                    half shape=.85-r2*1.05+(cloud-.5)*1.54-u*.29;
                    half alpha=saturate(shape*3.4)*saturate(1.1-r2)*saturate(1-u);
                    half fuel=shape*.52+(c>.9999?.61:.56)-1.53*u+.41*(n.g-.5)-uv.y*.16;
                    half3 smoke=lerp(half3(.143,.095,.069),half3(.62,.49,.348),saturate(cloud+uv.y*.25));
                    half flame=smoothstep(.13,.59,fuel);
                    half3 col=lerp(smoke,(fire*(.62+.39*m.g)+hot*smoothstep(.56,1.06,fuel)*.76)*_Strength,flame);
                    half density=alpha*(.77+.2*flame)*(1-smoothstep(.43,.95,u));
                    return half4(col*density,density);
                }
                if(kind<3.5)
                {
                    half v=saturate(1-uv.x*uv.x)*saturate(uv.y*2)*saturate((1-uv.y)*7)*(1-u);
                    return half4(lerp(fire,hot,uv.y)*v*_Strength,.72*v);
                }
                if(kind<4.5)
                {
                    clip(face);
                    half heat=(1-smoothstep(.01,.95,u))*(uv.x*.55+uv.y*.78);
                    half3 col=half3(.088,.058,.044)+half3(.32,.22,.14)*uv.x+(fire*heat*.69+hot*saturate(heat*2.2-1.45))*_Strength;
                    return half4(col,1);
                }
                half glow=saturate(1-dot(uv,uv));
                if(kind<5.5)
                {
                    half v=glow*glow*(1-u)*saturate(u*14);
                    return half4(lerp(hot,fire,u)*v*_Strength,v*.69);
                }
                half v=glow*glow*glow*(1-u)*(1-u)*.78;
                return half4((hot+fire)*v*_Strength*.78,v*.49);
            }
            ENDCG
        }
    }
    FallBack Off
}