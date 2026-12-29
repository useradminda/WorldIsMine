Shader "WorldIsMine/沙场/秋草"{
 Properties {
  _MainTex("草簇图集",2D)="white"{}
  _GrassMix("草丛调色强度 (0 恢复原色)",Range(0,1))=1
  _GrassTint("草丛叠色",Color)=(.86,1,1,1)
  _GrassBrightness("草丛亮度",Range(.5,1.5))=1.03
  _GrassSaturation("草丛饱和度",Range(0,1.8))=1
 }
 SubShader {
  Tags {"Queue"="Transparent" "RenderType"="Transparent"}
  Pass {
   Tags { "LightMode"="ForwardBase" }
   ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
   CGPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "UnityCG.cginc"
   #include "沙场主光.cginc"
   sampler2D _MainTex;
   half4 _GrassTint;
   half _GrassMix,_GrassBrightness,_GrassSaturation;
   struct v2f { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; half3 light:TEXCOORD1; };
   // 交叉草片按双面透光处理，避免侧光时暗成一片。
   v2f vert(appdata_base v){
    v2f o;
    o.pos=UnityObjectToClipPos(v.vertex);
    o.uv=v.texcoord.xy;
    half facing=abs(dot(UnityObjectToWorldNormal(v.normal),_WorldSpaceLightPos0.xyz));
    o.light=.86h+CampSunlight(.45h+.55h*facing)*.68h;
    return o;
   }
   // 保留草丛明暗纹理和镂空边缘，强度为零时使用原来的枯草色。
   half4 frag(v2f i):SV_Target{
    half4 c=tex2D(_MainTex,i.uv);
    half l=dot(c.rgb,half3(.29,.62,.09));
    half3 original=lerp(c.rgb,l*half3(1.22,1.09,.45)+half3(.08,.042,.02),.69);
    half3 tinted=original*_GrassTint.rgb*_GrassBrightness;
    half gray=dot(tinted,half3(.299h,.587h,.114h));
    half3 graded=lerp(gray.xxx,tinted,_GrassSaturation);
    return half4(lerp(original,graded,_GrassMix)*i.light,c.a);
   }
   ENDCG
  }
 }
}
