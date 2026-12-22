Shader "RUSH/Village Sky"
{
    Properties
    {
        _Zenith ("Zenith", Color) = (.075, .115, .17, 1)
        _Moon ("Moon", Color) = (.86, .92, .95, 1)
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" "RenderPipeline"="UniversalPipeline" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Zenith, _Moon;
            CBUFFER_END
            struct Varyings
            {
                float4 position : SV_POSITION;
                float3 direction : TEXCOORD0;
            };

            Varyings Vertex(float3 position : POSITION)
            {
                Varyings output;
                output.position = TransformObjectToHClip(position);
                output.direction = position;
                return output;
            }

            float Hash(float2 p)
            {
                float3 v = frac(p.xyx * .1031);
                v += dot(v, v.yzx + 33.33);
                return frac((v.x + v.y) * v.z);
            }

            float Noise(float2 p)
            {
                float2 cell = floor(p);
                float2 t = smoothstep(0, 1, frac(p));
                return lerp(lerp(Hash(cell), Hash(cell + float2(1,0)), t.x),
                            lerp(Hash(cell + float2(0,1)), Hash(cell + 1), t.x), t.y);
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                float3 ray = normalize(input.direction);
                float2 uv = ray.xz / max(.1, ray.y + .23) * 3;
                half cloud = Noise(uv) * .6 + Noise(uv * 2.5) * .28 + Noise(uv * 6) * .12;
                half3 sky = lerp(unity_FogColor.rgb, _Zenith.rgb, smoothstep(0, .72, ray.y));
                float distanceToMoon = length(ray - normalize(float3(-.37, .39, 1)));
                half halo = exp2(-distanceToMoon * 14);
                half disc = 1 - smoothstep(.035, .038, distanceToMoon);
                sky += _Moon.rgb * (.18 * halo + .7 * disc) * (1 - .78 * cloud);
                sky *= 1 - smoothstep(.32, .72, cloud) * .45;
                return half4(lerp(unity_FogColor.rgb, sky, smoothstep(.01, .28, ray.y)), 1);
            }
            ENDHLSL
        }
    }
}
