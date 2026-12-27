Shader "WorldIsMine/沙场/营垒战旗" {
 Properties {
  _MainTex ("阵营书法",2D)="white"{}
  _Wind ("风力",Range(0,1.5))=1
 }
 SubShader {
  Tags {"RenderType"="Opaque"}
  Pass {
   Tags { "LightMode"="ForwardBase" }
   Cull Off
   CGPROGRAM
   #pragma target 3.0
   #pragma vertex vert
   #pragma fragment frag
   #include "UnityCG.cginc"
   #include "沙场主光.cginc"
   sampler2D _MainTex;
   half _Wind;
   struct input {float4 vertex:POSITION;float3 normal:NORMAL;fixed4 color:COLOR;float4 uv:TEXCOORD0;};
   struct v2f {float4 pos:SV_POSITION;half4 color:COLOR;float3 uv:TEXCOORD0;};
   // 旗杆和横梁权重为零，旗尾与飘带在同一阵风中起伏。
   v2f vert(input v){
    v2f o;
    float3 p=mul(unity_ObjectToWorld,v.vertex).xyz;
    half3 normal=UnityObjectToWorldNormal(v.normal);
    half gust=1;
    if(v.uv.z>0){
     float phase=2.98*_Time.y-p.z*.93-p.y*.62+p.x*.25;
     float a=sin(phase)+.3*sin(phase*1.84);
     p.x+=a*v.uv.z*_Wind*.65;
     // 旗布朝镜头一侧鼓起，背风时避免旗杆穿过字形。
     if(v.uv.w>.5) p.x+=max(0.0, .12+.39*(1-abs(v.uv.x*2-1))-a*v.uv.z*_Wind*.65)*saturate(v.uv.y*8);
     p.z+=v.uv.z*_Wind*(1.28+.55*sin(phase*.57));
     p.y+=v.uv.z*_Wind*.29*cos(phase);
     // 用已有的风相位近似旗布弯曲，避免逐帧更新网格。
     half fold=cos(phase);
     normal=normalize(normal+half3(0,.32,.55)*(fold*v.uv.z*_Wind));
     gust=1+.09*fold;
    }
    o.pos=mul(UNITY_MATRIX_VP,float4(p,1));
    // 对岸村寨向山色过渡，降低远处树木与烟尘的对比度。
    half haze=smoothstep(68,77,-p.x);
    half facing=dot(normal,_WorldSpaceLightPos0.xyz);
    half cloth=step(.5,v.uv.w);
    // 旗布保留透光的亮色，木件和金属按各自的棱面受光。
    half3 light=lerp(.655h,.81h,cloth)+CampSunlight(facing)*lerp(.887h,.64h,cloth);
    half3 tint=v.color.rgb*gust*lerp(light,half3(1,1,1),smoothstep(59,66,-p.x));
    o.color=half4(lerp(tint,half3(.77,.635,.493),.54*haze),1);
    o.uv=v.uv.xyw;
    return o;
   }
   // 主旗使用项目书法字，细金边与织物折线共用旗面。
   half4 frag(v2f i):SV_Target {
    half3 c=i.color.rgb;
    if(i.uv.z>.5){
     float2 uv=i.uv.xy;
     float2 q=abs(uv-.5);
     float edge=min(.5-q.x,(.5-q.y)*1.38);
     float stripe=smoothstep(.017,.028,edge)*(1-smoothstep(.05,.062,edge));
     float diamond=abs(q.x+q.y*1.45-.40);
     float2 a=(uv-float2(.5,.46))*float2(1.16,1.56)+.5;
     float glyph=tex2D(_MainTex,float2((saturate(a.x)+i.uv.z-1)*.5,1-saturate(a.y))).r;
     // 旗面仅使用顶点阶段随风变化的明暗，避免固定的深色竖纹。
     c*=.93;
     c=lerp(c,half3(.99,.70,.24),saturate(stripe+.24*(1-smoothstep(.01,.024,diamond))));
     c=lerp(c,half3(1,.893,.544),glyph);
    }
    return half4(c,1);
   }
   ENDCG
  }
 }
}