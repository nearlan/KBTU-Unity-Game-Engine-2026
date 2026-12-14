Shader "RUSH/Pickup Glow"
{
    Properties
    {
        _Color ("Glow Color", Color) = (0.36, 1, 0.55, 0.14)
        [PerRendererData] _Fade ("Fade", Range(0,1)) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Blend SrcAlpha One
            ColorMask RGB
            Cull Off
            ZWrite Off
            ZTest LEqual

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _Fade;
            CBUFFER_END

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half2 offset : TEXCOORD0;
            };

            Varyings Vert(float3 positionOS : POSITION, float2 uv : TEXCOORD0)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(positionOS);
                output.offset = uv * 2 - 1;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half falloff = saturate(1 - dot(input.offset, input.offset));
                float2 uv = GetNormalizedScreenSpaceUV(input.positionCS);
                float sceneDepth = LinearEyeDepth(SampleSceneDepth(uv), _ZBufferParams);
                float glowDepth = LinearEyeDepth(input.positionCS.z, _ZBufferParams);
                half softEdge = smoothstep(0, 0.09, sceneDepth - glowDepth);
                return half4(_Color.rgb, _Color.a * _Fade * softEdge * falloff * falloff * falloff);
            }
            ENDHLSL
        }
    }
}
