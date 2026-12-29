// Etiqueta en forma de pastilla redondeada, oscura y translúcida, para que el nombre del idioma se
// lea dentro de la pompa sobre cualquier fondo. El tamaño real en metros (_Tamano) lo pone el script
// Pompa para que las esquinas sean redondas a cualquier ancho. Se dibuja después de la pompa (2995)
// y antes que el texto (3000).
Shader "VR360/Etiqueta"
{
    Properties
    {
        _Color ("Color (alfa = opacidad)", Color) = (0.03, 0.07, 0.14, 0.62)
        _Redondez ("Redondez de las esquinas (1 = extremos redondos)", Range(0, 1)) = 1
        _Opacidad ("Opacidad general", Range(0, 1)) = 1
        [HideInInspector] _Tamano ("Tamaño en metros", Vector) = (0.07, 0.024, 0, 0)
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent-2"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "Etiqueta"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            ZWrite Off
            Blend One OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _Redondez;
                half _Opacidad;
                float4 _Tamano;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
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
                o.uv = v.uv;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);

                // Rectángulo redondeado medido en metros: las esquinas no se deforman con el ancho.
                float2 tamano = max(_Tamano.xy, 0.0001);
                float2 p = (i.uv - 0.5) * tamano;
                float radio = min(tamano.x, tamano.y) * 0.5 * _Redondez;
                float2 q = abs(p) - (tamano * 0.5 - radio);
                float distancia = length(max(q, 0.0)) + min(max(q.x, q.y), 0.0) - radio;
                float suavizado = max(fwidth(distancia), 0.00001);
                float dentro = 1.0 - smoothstep(-suavizado, suavizado, distancia);

                half alfa = _Color.a * dentro * _Opacidad;
                return half4(_Color.rgb * alfa, alfa);
            }
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
