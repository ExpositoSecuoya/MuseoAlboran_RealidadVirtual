// Partícula del atractor de mirada: una pompita de luz con un anillo fino y un centro suave. Se suma
// a lo que hay detrás (no lo tapa) y toma el color y la opacidad de cada partícula del ParticleSystem.
Shader "VR360/ParticulaPompa"
{
    Properties
    {
        _Color ("Color", Color) = (0.75, 0.9, 1, 1)
        _Brillo ("Brillo", Range(0, 4)) = 2
        _Anillo ("Anillo de pompa (0 = solo luz, 1 = solo anillo)", Range(0, 1)) = 0.6
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent+10"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
            "PreviewType" = "Plane"
        }

        Pass
        {
            Name "Particula"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            ZWrite Off
            Blend One One

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _Brillo;
                half _Anillo;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.color = v.color;
                o.uv = v.uv;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);

                float r = length(i.uv - 0.5) * 2.0;
                float centro = saturate(1.0 - r);
                centro *= centro;
                float anillo = smoothstep(0.55, 0.75, r) * (1.0 - smoothstep(0.8, 1.0, r));
                float forma = lerp(centro, anillo * 1.4 + centro * 0.25, _Anillo);

                half3 color = _Color.rgb * i.color.rgb * (forma * i.color.a * _Brillo);
                return half4(color, 0.0);
            }
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
