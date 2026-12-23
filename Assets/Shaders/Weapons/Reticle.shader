Shader "RUSH/Weapons/Collimated Reticle"
{
    Properties
    {
        [HDR] _Color ("Color", Color) = (4, 0.3, 0.15, 1)
        _LineColor ("Line Color", Color) = (0, 0, 0, 1)
        _GlassTint ("Glass Tint", Color) = (0.1, 0.25, 0.35, 0.06)
        _DotRadius ("Dot Radius", Range(0, 0.05)) = 0.003
        _RingRadius ("Ring Radius", Range(0, 0.2)) = 0.022
        _RingWidth ("Ring Width", Range(0, 0.02)) = 0.0012
        _LineWidth ("Line Width", Range(0, 0.02)) = 0
        _LineGap ("Line Gap", Range(0, 0.2)) = 0.01
        _Vignette ("Vignette", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half4 _LineColor;
                half4 _GlassTint;
                float _DotRadius;
                float _RingRadius;
                float _RingWidth;
                float _LineWidth;
                float _LineGap;
                float _Vignette;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float2 uv : TEXCOORD1;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.uv = input.uv;
                return output;
            }

            float Band(float distance, float halfWidth)
            {
                float edge = max(fwidth(distance), 1e-5);
                return saturate((halfWidth - distance) / edge + 0.5);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 view = input.positionWS - GetCameraPositionWS();
                float3 right = normalize(TransformObjectToWorldDir(float3(1, 0, 0)));
                float3 up = normalize(TransformObjectToWorldDir(float3(0, 1, 0)));
                float3 axis = normalize(TransformObjectToWorldDir(float3(0, 0, 1)));
                float depth = max(dot(view, axis), 1e-4);
                float2 angle = float2(dot(view, right), dot(view, up)) / depth;
                float radius = length(angle);

                float lit = Band(radius, _DotRadius);
                if (_RingWidth > 0)
                    lit = max(lit, Band(abs(radius - _RingRadius), _RingWidth));

                float lines = 0;
                if (_LineWidth > 0)
                {
                    lines = max(Band(abs(angle.x), _LineWidth), Band(abs(angle.y), _LineWidth));
                    lines *= step(_LineGap, radius);
                }

                float rim = length(input.uv * 2 - 1);
                float vignette = _Vignette * smoothstep(0.78, 1.0, rim);

                half4 result = half4(_GlassTint.rgb * _GlassTint.a, _GlassTint.a);
                result = lerp(result, half4(_LineColor.rgb, 1), lines * _LineColor.a);
                result = lerp(result, half4(0, 0, 0, 1), vignette);
                result = lerp(result, half4(_Color.rgb, 1), lit * _Color.a);
                return result;
            }
            ENDHLSL
        }
    }
}
