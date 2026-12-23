Shader "WorldIsMine/Effects/冰凤凰/原版折射"
{
    Properties
    {
        [PerRendererData] _Flight ("起飞时间",Vector) = (0,0,0,0)
        [NoScaleOffset] _Poses ("原版动作",2D) = "black" {}
        [HDR] _TintColor ("原版冰色",Color) = (1,1,1,1)
        _MainTex ("冰晶纹理",2D) = "black" {}
        [Normal] _NormalTex ("折射法线",2D) = "bump" {}
        [HDR] _MainColor ("主色",Color) = (1,1,1,1)
        _Distortion ("扭曲强度",Float) = 100
        _RefractiveStrength ("折射强度",Range(-1,1)) = 0.05
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "DisableBatching"="True" }
        GrabPass { "_GrabTexture" }
        Pass
        {
            ZWrite On
            Cull Off
            Blend SrcAlpha OneMinusSrcAlpha
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex IceSurface
            #pragma fragment frag
            #pragma multi_compile_instancing
            #define USE_MAINTEX 1
            #define USE_REFRACTIVE 1
            #include "原版飞行.cginc"

            // 原折射函数使用屏幕抓取坐标。
            float4 CustomGrabScreenPos(float4 vertex)
            {
                return ComputeGrabScreenPos(vertex);
            }
            #include "Assets/ArtResources/Effects/弓箭特效/Shaders/AE_DistortionPasses.cginc"

            // 带着原网格法线和切线进入原材质的折射流程。
            v2f IceSurface(PhoenixInput input)
            {
                UNITY_SETUP_INSTANCE_ID(input);
                PhoenixSkin(input);
                appdata v;
                v.vertex = input.vertex;
                v.normal = input.normal;
                v.tangent = input.tangent;
                v.uv = input.uv;
                v.color = 1;
                return vert(v);
            }
            ENDCG
        }
    }
    FallBack Off
}