// Bandera recortada en un círculo, con un aro fino alrededor, para dibujar dentro de las pompas.
// La imagen se recorta como "cubrir": el lado largo se ajusta para llenar el círculo sin deformarse.
// La textura y su proporción (_Aspecto) se asignan por pompa desde el script.
Shader "VR360/BanderaCircular"
{
    Properties
    {
        [NoScaleOffset] _MainTex ("Bandera", 2D) = "white" {}
        _Aspecto ("Proporción ancho/alto de la bandera", Float) = 1.5
        _ColorAro ("Color del aro", Color) = (1, 1, 1, 0.85)
        _GrosorAro ("Grosor del aro", Range(0, 0.3)) = 0.08
        _Opacidad ("Opacidad", Range(0, 1)) = 1
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "Bandera"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            ZWrite Off
            Blend One OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float _Aspecto;
                half4 _ColorAro;
                half _GrosorAro;
                half _Opacidad;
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

                float2 centro = i.uv - 0.5;
                float radio = length(centro) * 2.0;
                float suavizado = max(fwidth(radio) * 1.5, 0.001);
                float dentro = 1.0 - smoothstep(1.0 - suavizado, 1.0, radio);

                float2 escala = _Aspecto > 1.0 ? float2(1.0 / _Aspecto, 1.0) : float2(1.0, _Aspecto);
                half3 bandera = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, centro * escala + 0.5).rgb;

                // Un poco más oscura hacia el borde, para que parezca una chapa redonda y no un recorte plano.
                bandera *= 1.0 - 0.18 * radio * radio;

                float aro = smoothstep(1.0 - _GrosorAro - suavizado, 1.0 - _GrosorAro, radio);
                half3 color = lerp(bandera, _ColorAro.rgb, aro * _ColorAro.a);

                half alfa = dentro * _Opacidad;
                return half4(color * alfa, alfa);
            }
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
