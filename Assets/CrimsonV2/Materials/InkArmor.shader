Shader "CrimsonV2/Ink Armor"
{
    Properties
    {
        _MainTex ("Painted Atlas", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        Cull Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            half4 _Color;
            // 传递世界空间视线、法线与贴图位置。
            struct Data {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                half3 n : TEXCOORD1;
                float3 eye : TEXCOORD2;
            };
            // 处理蒙皮后顶点。
            Data vert(appdata_base a) {
                Data o;
                o.pos=UnityObjectToClipPos(a.vertex);
                o.uv=a.texcoord.xy;
                o.n=UnityObjectToWorldNormal(a.normal);
                o.eye=WorldSpaceViewDir(a.vertex);
                return o;
            }
            // 绘制双面衣物、手绘明暗和甲片反光。
            half4 frag(Data i):SV_Target {
                float3 n=normalize(i.n);
                float3 v=normalize(i.eye);
                if(dot(n,v)<0)n=-n;
                half3 c=tex2D(_MainTex,i.uv).rgb*_Color.rgb;
                float3 key=normalize(float3(.48,.81,.44));
                float lit=dot(n,key);
                float edge=pow(1-saturate(dot(n,v)),3);
                float glint=pow(saturate(dot(n,normalize(key+v))),16);
                half m=saturate(2*c.g-c.b);
                c*=.735+.36*smoothstep(-.53,.65,lit);
                c+=glint*.18*m*half3(1,.9,.66);
                c+=edge*half3(.31,.19,.125)*saturate(.66+n.y);
                return half4(c,1);
            }
            ENDCG
        }
        UsePass "Legacy Shaders/VertexLit/SHADOWCASTER"
    }
}

