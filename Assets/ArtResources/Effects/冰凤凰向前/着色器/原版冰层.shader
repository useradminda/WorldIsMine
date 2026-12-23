Shader "WorldIsMine/Effects/冰凤凰/原版冰层"
{
    Properties
    {
        [PerRendererData] _Flight ("起飞时间",Vector) = (0,0,0,0)
        [NoScaleOffset] _Poses ("原版动作",2D) = "black" {}
        _Color ("冰层颜色",Color) = (1,1,1,1)
        _MainTex ("冰层纹理",2D) = "white" {}
        _Cutoff ("透明裁切",Range(0,1)) = 0
        _Glossiness ("光滑度",Range(0,1)) = 0
        _Metallic ("金属度",Range(0,1)) = 0
        [HDR] _EmissionColor ("自发光",Color) = (0,0,0,0)
        _EmissionMap ("自发光纹理",2D) = "white" {}
    }
    SubShader
    {
        Tags { "Queue"="AlphaTest" "RenderType"="TransparentCutout" "DisableBatching"="True" }
        Pass
        {
            Tags { "LightMode"="ForwardBase" }
            ZWrite On
            Cull Back
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex IceBase
            #pragma fragment fragBase
            #pragma multi_compile_fwdbase nolightmap nodynlightmap
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #define _EMISSION 1
            #define _ALPHATEST_ON 1
            #define UNITY_SETUP_BRDF_INPUT MetallicSetup
            #include "原版飞行.cginc"
            #include "UnityStandardCoreForward.cginc"

            // 仅替换顶点姿势，底层材质仍用内置标准光照和自发光。
            #if UNITY_STANDARD_SIMPLE
            VertexOutputBaseSimple
            #else
            VertexOutputForwardBase
            #endif
            IceBase(PhoenixInput input)
            {
                UNITY_SETUP_INSTANCE_ID(input);
                PhoenixSkin(input);
                VertexInput v;
                UNITY_INITIALIZE_OUTPUT(VertexInput,v);
                UNITY_TRANSFER_INSTANCE_ID(input,v);
                v.vertex = input.vertex;
                v.normal = input.normal;
                v.uv0 = input.uv;
                #ifdef _TANGENT_TO_WORLD
                    v.tangent = input.tangent;
                #endif
                return vertBase(v);
            }
            ENDCG
        }
    }
    FallBack Off
}