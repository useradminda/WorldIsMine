Shader "WorldIsMine/Effects/投石车投石/炽焰飞岩"
{
    Properties
    {
        [NoScaleOffset] _Flow ("火流扰动", 2D) = "gray" {}
        [HDR] _Hot ("炽热边缘", Color) = (1.98,1.17,0.31,1)
        _Flame ("火焰", Color) = (1.0,0.262,0.038,1)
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
            #pragma vertex SiegeVertex
            #pragma fragment SiegeColor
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

            // 复用飞石发射时间，以弹道切线为前方，仅改变石块局部姿态。
            Output SiegeVertex(Input v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                Output o;
                float4 launch=UNITY_ACCESS_INSTANCED_PROP(BoulderData,_BoulderLaunch);
                float age=launch.z>0 ? max(0,_Time.y-launch.x) : _Time.y+1;
                float t=age+launch.y;
                float kind=v.data.x;
                float3 p=UnityObjectToViewPos(float3(0,0,0));
                o.data=float2(kind,t);
                o.uv=v.uv;
                o.detail=0;
                if(kind>3.5)
                {
                    float angle=age*5.4+launch.y;
                    float3 pos=Turn(v.vertex.xyz,angle);
                    float3 normal=Turn(v.data.yzw,angle);
                    float3 n=mul((float3x3)UNITY_MATRIX_MV,normal);
                    float3 surface=mul((float3x3)UNITY_MATRIX_MV,pos);
                    p+=surface;
                    // 按岩面主轴投影细节，避免侧面裂纹拉成长条。
                    float3 axis=abs(v.data.yzw);
                    o.detail.xy=axis.z>=max(axis.x,axis.y) ? v.vertex.xy :
                        (axis.x>axis.y ? v.vertex.zy : v.vertex.xz);
                    o.detail.z=saturate(dot(n,float3(-.46,.79,.4))*.59+.44);
                    o.detail.w=saturate(1.05-.55*surface.z-.24*pos.z);
                }
                else if(kind<.5)
                {
                    o.uv.y=o.uv.y*2-1;
                    p.xy+=o.uv*3.25;
                }
                else
                {
                    // 拖尾在发射后逐步拉长。迎面飞行时缩窄，避免遮住主体。
                    float3 dir=mul((float3x3)UNITY_MATRIX_MV,float3(0,0,1));
                    float3 view=lerp(normalize(-p),float3(0,0,1),unity_OrthoParams.w);
                    float3 side=cross(dir,view);
                    float span=length(side);
                    side*=rsqrt(max(dot(side,side),.0001));
                    float x=v.uv.x,u=v.uv.y;
                    float a=v.data.y,b=v.data.z,c=v.data.w;
                    float end, width;
                    float2 offset=0;
                    float rise=saturate(age*4.5);
                    o.detail.xy=float2(rise*saturate(span*2),b);
                    if(kind>2.5)
                    {
                        float life=frac(t*(1.8+b)+c);
                        end=life*(6.2+3.6*c)+(u-.5)*(.29+.67*b);
                        width=x*(.044+.049*c)*(1-.73*u);
                        offset=float2(cos(a),sin(a))*(1.07+life*(1.06+1.1*b));
                        o.detail.x*=4*life*(1-life);
                    }
                    else if(kind>1.5)
                    {
                        end=u*(6.8+2.9*c)-.84;
                        width=x*(.72+.47*c)*(1-.8*u);
                        float yaw=a+.96*u+.22*sin(8*u-12*t+a);
                        offset=float2(cos(yaw),sin(yaw))*(1.47-.99*u);
                    }
                    else
                    {
                        end=u*10.15;
                        width=x*(2.46-1.26*u)+.34*sin(9*u-13*t)*u;
                    }
                    #if defined(BOULDER_TRAIL)
                    p+=BoulderTrailOffset(end/10.15,launch,view,width,offset,o.detail.x);
                    #else
                    end*=rise;
                    p+=mul((float3x3)UNITY_MATRIX_MV,float3(offset,-end))+side*width;
                    p-=UNITY_MATRIX_V._m01_m11_m21*(end*end*.020);
                    #endif
                }
                o.pos=mul(UNITY_MATRIX_P,float4(p,1));
                return o;
            }

            // 同一通道绘制翻滚的岩壳、受热裂纹、流焰及零散火星。
            half4 SiegeColor(Output i,float face : VFACE) : SV_Target
            {
                float k=i.data.x,t=i.data.y;
                float2 uv=i.uv;
                half3 hot=_Hot.rgb,fire=_Flame.rgb;
                if(k>3.5)
                {
                    clip(face);
                    half3 grain=tex2D(_Flow,i.detail.xy*.44).rgb;
                    half shade=saturate(i.detail.z*.72+uv.y*.29+grain.b*.30-.13);
                    half3 stone=lerp(half3(.069,.041,.033),half3(.53,.42,.35),shade*shade);
                    half dist=uv.x+(grain.r-.48)*.38;
                    half seam=(1-smoothstep(-.02,.155,dist))*saturate(2.25*grain.g-.58);
                    half edge=saturate(i.detail.w+(grain.g-.51)*.31);
                    half ember=seam*(.36+.83*edge);
                    half3 heat=fire*(edge*edge*edge*.92+ember*.59)+hot*(ember*ember+.42*smoothstep(.89,1,edge));
                    return half4(stone+heat*_Strength,1);
                }
                if(k<.5)
                {
                    half g=saturate(1-dot(uv,uv));
                    return half4(fire*(g*g*.82)*_Strength,g*.18);
                }
                if(k>2.5)
                {
                    half spark=i.detail.x*saturate(1-uv.x*uv.x)*saturate(uv.y*7)*(1-uv.y);
                    return half4(hot*spark*_Strength,spark*.57);
                }
                float2 q=float2(.45*uv.x+i.detail.y,uv.y*1.42-t*2.47);
                half3 a=tex2D(_Flow,q).rgb;
                half3 n=tex2D(_Flow,q*1.64+.21*a.rg+float2(0,.45*t)).rgb;
                half d=abs(uv.x+.31*(a.g-.5));
                half fuel=1.05-d*.8-uv.y*.95+.72*(a.r-.5)+.56*(n.g-.5)+.33*(n.b-.5);
                half mask=i.detail.x*saturate((1-uv.y)*5)*saturate((1-abs(uv.x))*4)*saturate(uv.y*7);
                half alpha=saturate((fuel+.08)*3.6)*mask;
                half3 col=lerp(half3(.225,.104,.058),fire*(.67+.43*n.r),smoothstep(.1,.4,fuel));
                col+=hot*smoothstep(.44,1.02,fuel);
                return half4(col*alpha*_Strength,alpha*(.42+.37*saturate(fuel*3.5)));
            }
            ENDCG
        }
    }
    FallBack Off
}