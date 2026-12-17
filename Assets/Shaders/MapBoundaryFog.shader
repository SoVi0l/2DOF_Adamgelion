Shader "Eva/MapBoundaryFog"
{
    Properties
    {
        _FogColor ("Fog Color", Color) = (0.57, 0.63, 0.66, 1)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent-50" }
        Pass
        {
            Name "BoundaryFog"
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _FogColor;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float2 uv : TEXCOORD1;
                half opacity : TEXCOORD2;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            float Hash(float3 p)
            {
                p = frac(p * 0.1031);
                p += dot(p, p.yzx + 33.33);
                return frac((p.x + p.y) * p.z);
            }
            float Noise(float3 p)
            {
                float3 cell = floor(p);
                float3 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(
                    lerp(lerp(Hash(cell), Hash(cell + float3(1,0,0)), f.x),
                         lerp(Hash(cell + float3(0,1,0)), Hash(cell + float3(1,1,0)), f.x), f.y),
                    lerp(lerp(Hash(cell + float3(0,0,1)), Hash(cell + float3(1,0,1)), f.x),
                         lerp(Hash(cell + float3(0,1,1)), Hash(cell + float3(1,1,1)), f.x), f.y), f.z);
            }
            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.uv = input.uv;
                output.opacity = input.color.a;
                return output;
            }
            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float3 drift = float3(_Time.y * 0.045, _Time.y * 0.018, -_Time.y * 0.03);
                float cloud = Noise(input.positionWS * 0.19 + drift);
                float detail = Noise(input.positionWS * 0.46 - drift * 0.6);
                float bottom = smoothstep(0.0, 0.055, input.uv.y);
                float top = 1.0 - smoothstep(0.74, 1.0, input.uv.y);
                float sides = smoothstep(0.0, 0.045, input.uv.x) *
                              (1.0 - smoothstep(0.955, 1.0, input.uv.x));
                float nearFade = smoothstep(0.25, 1.25, distance(GetCameraPositionWS(), input.positionWS));
                half alpha = saturate(input.opacity * lerp(0.68, 1.08, cloud) *
                    lerp(0.9, 1.0, detail) * bottom * top * sides * nearFade);
                half3 color = _FogColor.rgb * lerp(0.91, 1.07, cloud);
                return half4(color, alpha);
            }
            ENDHLSL
        }
    }
}
