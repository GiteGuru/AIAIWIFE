Shader "AIAIWIFE/Mint Appearance"
{
    Properties
    {
        [MainTexture] _BaseMap("Base Map", 2D) = "white" {}
        [MainColor] _BaseColor("Base Color", Color) = (1, 1, 1, 1)
        [Enum(Plain, 0, Face, 1, Eyes, 2, Hidden, 3)] _Role("Material Role", Float) = 0
        [PerRendererData] _MintBlush("Blush", Range(0, 1)) = 0
        [PerRendererData] _MintJealous("Jealous", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }
        Cull Off

        Pass
        {
            Name "MintForward"
            Tags { "LightMode" = "UniversalForwardOnly" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half _Role;
                half _MintBlush;
                half _MintJealous;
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
                float2 uv : TEXCOORD0;
                half2 masks : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                output.masks = input.color.rg;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                clip(2.5h - _Role);
                half face = step(0.5h, _Role) * (1.0h - step(1.5h, _Role));
                half eyes = step(1.5h, _Role);

                float2 fromPupil = input.uv - float2(0.75, 0.50);
                float pupilFalloff = 1.0 - smoothstep(0.054, 0.162, length(fromPupil));
                float2 uv = input.uv + fromPupil * (0.27 * pupilFalloff * _MintJealous * eyes);
                half3 color = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, TRANSFORM_TEX(uv, _BaseMap)).rgb
                    * _BaseColor.rgb;

                half blush = saturate(input.masks.r) * _MintBlush * face * 0.52h;
                color = lerp(color, half3(0.89h, 0.057h, 0.132h), blush);
                half shadow = saturate(input.masks.g) * _MintJealous;
                color *= lerp(1.0h, half3(0.28h, 0.32h, 0.50h), shadow * face * 0.78h);
                color *= lerp(1.0h, half3(0.62h, 0.65h, 0.82h), shadow * eyes * 0.29h);
                return half4(color, 1.0h);
            }
            ENDHLSL
        }
    }
}
