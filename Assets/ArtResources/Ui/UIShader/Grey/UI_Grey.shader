Shader "UI/Grey"
{
    Properties
    {
        [PerRendererData] _MainTex ("主贴图", 2D) = "white" {}
        _Color ("颜色", Color) = (1,1,1,1)
        _GrayAmount ("灰度强度", Range(0,1)) = 1
        _CrackTex ("裂痕贴图", 2D) = "black" {}
        _CrackColor ("裂痕颜色", Color) = (1,1,1,1)
        _CrackAmount ("裂痕显示量", Range(0,1)) = 0
        _CrackIntensity ("裂痕强度", Range(0,3)) = 1

        // UI Mask 和 RectMask2D 所需的模板参数。
        _StencilComp ("模板比较", Float) = 8
        _Stencil ("模板值", Float) = 0
        _StencilOp ("模板操作", Float) = 0
        _StencilWriteMask ("模板写入遮罩", Float) = 255
        _StencilReadMask ("模板读取遮罩", Float) = 255
        _ColorMask ("颜色写入遮罩", Float) = 15
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent"
            "IgnoreProjector" = "True"
            "RenderType" = "Transparent"
            "PreviewType" = "Plane"
            "CanUseSpriteAtlas" = "True"
        }

        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }

        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP

            #include "UnityCG.cginc"
            #include "UnityUI.cginc"

            struct appdata_t
            {
                float4 vertex : POSITION;
                float4 color : COLOR;
                float2 texcoord : TEXCOORD0;
            };

            struct v2f
            {
                float4 vertex : SV_POSITION;
                fixed4 color : COLOR;
                float2 uv : TEXCOORD0;
                float4 worldPosition : TEXCOORD1;
            };

            sampler2D _MainTex;
            float4 _MainTex_ST;
            fixed4 _Color;
            float _GrayAmount;
            sampler2D _CrackTex;
            float4 _CrackTex_ST;
            fixed4 _CrackColor;
            float _CrackAmount;
            float _CrackIntensity;
            float4 _ClipRect;

            // 将 UI 顶点转换到裁剪空间，并传递贴图坐标和 RectMask2D 所需的位置。
            v2f vert(appdata_t v)
            {
                v2f o;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.texcoord, _MainTex);
                o.color = v.color * _Color;
                o.worldPosition = v.vertex;
                return o;
            }

            // 按灰度强度将 UI 颜色从原色插值到亮度灰度，并保留原始透明度。
            fixed4 frag(v2f i) : SV_Target
            {
                fixed4 color = tex2D(_MainTex, i.uv) * i.color;
                float luminance = dot(color.rgb, float3(0.299, 0.587, 0.114));
                color.rgb = lerp(color.rgb, luminance.xxx, saturate(_GrayAmount));

                // 将裂痕贴图叠加到原图上，透明区域仍由原 UI 图片的 Alpha 控制。
                float2 crackUv = TRANSFORM_TEX(i.uv, _CrackTex);
                float crackMask = tex2D(_CrackTex, crackUv).r;
                crackMask *= saturate(_CrackAmount) * max(_CrackIntensity, 0.0);
                color.rgb = lerp(color.rgb, _CrackColor.rgb, saturate(crackMask));

                #ifdef UNITY_UI_CLIP_RECT
                color.a *= UnityGet2DClipping(i.worldPosition.xy, _ClipRect);
                #endif

                #ifdef UNITY_UI_ALPHACLIP
                clip(color.a - 0.001);
                #endif

                return color;
            }
            ENDCG
        }
    }
}
