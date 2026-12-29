// Mano fantasma: translúcida y azulada, con el contorno más brillante, para la mano guía del menú
// de pompas. Primero escribe solo la profundidad, para que los dedos que se solapan no se vean unos
// a través de otros, y después dibuja el color. Se dibuja después de las pompas y su contenido, y
// antes que el fundido a negro (cola 3050), que así la tapa.
Shader "VR360/ManoFantasma"
{
    Properties
    {
        _Color ("Color del cuerpo (alfa = opacidad)", Color) = (0.55, 0.78, 1, 0.35)
        _ColorBorde ("Color del contorno", Color) = (0.85, 0.95, 1, 1)
        _IntensidadBorde ("Intensidad del contorno", Range(0, 4)) = 1.4
        _FinuraBorde ("Finura del contorno", Range(0.5, 8)) = 2.5
        _Opacidad ("Opacidad general", Range(0, 1)) = 1
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent+40"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _Color;
            half4 _ColorBorde;
            half _IntensidadBorde;
            half _FinuraBorde;
            half _Opacidad;
        CBUFFER_END

        struct Attributes
        {
            float4 positionOS : POSITION;
            float3 normalOS : NORMAL;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float3 positionWS : TEXCOORD0;
            float3 normalWS : TEXCOORD1;
            UNITY_VERTEX_INPUT_INSTANCE_ID
            UNITY_VERTEX_OUTPUT_STEREO
        };

        Varyings Vert(Attributes v)
        {
            Varyings o = (Varyings)0;
            UNITY_SETUP_INSTANCE_ID(v);
            UNITY_TRANSFER_INSTANCE_ID(v, o);
            UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
            VertexPositionInputs posicion = GetVertexPositionInputs(v.positionOS.xyz);
            o.positionCS = posicion.positionCS;
            o.positionWS = posicion.positionWS;
            o.normalWS = TransformObjectToWorldNormal(v.normalOS);
            return o;
        }
        ENDHLSL

        // Solo profundidad.
        Pass
        {
            Name "Profundidad"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            ZWrite On
            ColorMask 0

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment FragProfundidad
            #pragma multi_compile_instancing

            half4 FragProfundidad(Varyings i) : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }

        // Color: cuerpo translúcido con una luz suave desde arriba y el contorno más claro.
        Pass
        {
            Name "Color"
            Tags { "LightMode" = "UniversalForward" }
            ZWrite Off
            ZTest LEqual
            Blend One OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment FragColor
            #pragma multi_compile_instancing

            half4 FragColor(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);

                float3 N = normalize(i.normalWS);
                float3 V = GetWorldSpaceNormalizeViewDir(i.positionWS);
                float borde = pow(1.0 - saturate(dot(N, V)), _FinuraBorde);
                float luz = 0.6 + 0.4 * saturate(dot(N, normalize(float3(0.2, 1.0, -0.3))));

                float alfa = saturate(_Color.a + borde * _IntensidadBorde * 0.5) * _Opacidad;
                float3 color = (_Color.rgb * luz * _Color.a + _ColorBorde.rgb * borde * _IntensidadBorde) * _Opacidad;
                return half4(color, alfa);
            }
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
