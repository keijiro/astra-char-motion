Shader "Demo/Grid"
{
    Properties
    {
        _BaseColor("Base Color", Color) = (0.42, 0.42, 0.42, 1)
        _LineColor("Line Color", Color) = (0.75, 0.75, 0.75, 1)
        _MajorColor("Major Line Color", Color) = (0.95, 0.95, 0.95, 1)
        _CellSize("Cell Size", Float) = 1
        _MajorInterval("Major Interval", Float) = 5
        _LineWidth("Line Width", Float) = 0.02
        _MajorWidth("Major Line Width", Float) = 0.04
        _Smoothness("Smoothness", Range(0, 1)) = 0.25
    }

HLSLINCLUDE

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

CBUFFER_START(UnityPerMaterial)
float4 _BaseColor;
float4 _LineColor;
float4 _MajorColor;
float _CellSize;
float _MajorInterval;
float _LineWidth;
float _MajorWidth;
float _Smoothness;
CBUFFER_END

// Anti-aliased grid line coverage (lines stay at least one pixel wide and
// fade out with distance instead of aliasing)
float GridLine(float2 p, float interval, float width)
{
    float2 fw = max(fwidth(p), 1e-5);
    float2 w = max(width, fw);
    float2 d = abs(frac(p / interval + 0.5) - 0.5) * interval;
    float2 a = saturate((w * 0.5 - d) / fw + 0.5) * saturate(width / w);
    return max(a.x, a.y);
}

// Planar projection along the dominant axis of the surface normal
float3 GridColor(float3 positionWS, float3 normalWS)
{
    float3 n = abs(normalWS);
    float2 p = n.y > max(n.x, n.z) ? positionWS.xz :
               (n.x > n.z ? positionWS.zy : positionWS.xy);
    float minor = GridLine(p, _CellSize, _LineWidth);
    float major = GridLine(p, _CellSize * _MajorInterval, _MajorWidth);
    float3 c = lerp(_BaseColor.rgb, _LineColor.rgb, minor);
    return lerp(c, _MajorColor.rgb, major);
}

void VertForward(float4 positionOS : POSITION,
                 float3 normalOS : NORMAL,
                 out float4 outPositionCS : SV_Position,
                 out float3 outPositionWS : TEXCOORD0,
                 out float3 outNormalWS : TEXCOORD1)
{
    outPositionWS = TransformObjectToWorld(positionOS.xyz);
    outPositionCS = TransformWorldToHClip(outPositionWS);
    outNormalWS = TransformObjectToWorldNormal(normalOS);
}

float4 FragForward(float4 positionCS : SV_Position,
                   float3 positionWS : TEXCOORD0,
                   float3 normalWS : TEXCOORD1) : SV_Target
{
    normalWS = normalize(normalWS);

    InputData input = (InputData)0;
    input.positionWS = positionWS;
    input.positionCS = positionCS;
    input.normalWS = normalWS;
    input.viewDirectionWS = GetWorldSpaceNormalizeViewDir(positionWS);
    input.shadowCoord = TransformWorldToShadowCoord(positionWS);
    input.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(positionCS);
    input.bakedGI = SampleSH(normalWS);
    input.shadowMask = 1;

    SurfaceData surf = (SurfaceData)0;
    surf.albedo = GridColor(positionWS, normalWS);
    surf.smoothness = _Smoothness;
    surf.occlusion = 1;
    surf.alpha = 1;
    surf.normalTS = float3(0, 0, 1);

    return UniversalFragmentPBR(input, surf);
}

void VertDepth(float4 positionOS : POSITION,
               float3 normalOS : NORMAL,
               out float4 outPositionCS : SV_Position,
               out float3 outNormalWS : TEXCOORD0)
{
    outPositionCS = TransformObjectToHClip(positionOS.xyz);
    outNormalWS = TransformObjectToWorldNormal(normalOS);
}

float4 FragDepth(float4 positionCS : SV_Position) : SV_Target
{
    return 0;
}

float4 FragDepthNormals(float4 positionCS : SV_Position,
                        float3 normalWS : TEXCOORD0) : SV_Target
{
    return float4(NormalizeNormalPerPixel(normalWS), 0);
}

ENDHLSL

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma vertex VertForward
            #pragma fragment FragForward
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma vertex VertDepth
            #pragma fragment FragDepth
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            HLSLPROGRAM
            #pragma vertex VertDepth
            #pragma fragment FragDepthNormals
            ENDHLSL
        }
    }
}
