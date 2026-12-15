Shader "CrimsonGeneral/Ink Armor"
{
    Properties
    {
        _MainTex ("Color", 2D) = "white" {}
        _Color ("Tint",Color) = (1,1,1,1)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        Cull Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            half4 _Color;
            // 传递画稿纹理坐标和世界法线，用于双面衣料和铠甲。
            struct Data {
                float4 vertex : SV_POSITION;
                float2 uv : TEXCOORD0;
                half3 normal : TEXCOORD1;
                float3 view : TEXCOORD2;
            };
            // 将蒙皮后顶点转换到裁剪空间。
            Data vert(appdata_base a) {
                Data o;
                o.vertex=UnityObjectToClipPos(a.vertex);
                o.uv=a.texcoord.xy;
                o.normal=UnityObjectToWorldNormal(a.normal);
                o.view=WorldSpaceViewDir(a.vertex);
                return o;
            }
            // 保留手绘配色，并为侧面增加较轻的明暗变化。
            half4 frag(Data i):SV_Target {
                half3 n=normalize(i.normal);
                half3 v=normalize(i.view);
                if(dot(n,v)<0)n=-n;
                half rim=1-saturate(dot(n,v));
                half3 c=tex2D(_MainTex,i.uv).rgb*_Color.rgb;
                c*=0.94+0.14*n.y+0.095*n.x;
                c+=half3(0.115,0.076,0.046)*rim*rim;
                return half4(c,1);
            }
            ENDCG
        }
        UsePass "Legacy Shaders/VertexLit/SHADOWCASTER"
    }
}
