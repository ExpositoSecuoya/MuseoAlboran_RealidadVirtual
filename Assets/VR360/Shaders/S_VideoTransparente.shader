// Vídeo con transparencia sobre una superficie en 3D (paneles de infografía, la presentadora de la pompa).
// Los vídeos de las Quest no llevan canal alfa, así que la transparencia va empaquetada en el mismo
// fotograma: el color arriba y el alfa abajo en gris (o a izquierda y derecha). Así lo decodifica el
// hardware de las gafas a la vez que el vídeo 360.
// El color suele venir premultiplicado (negro donde es transparente), como sale de After Effects; se
// deshace la premultiplicación en espacio gamma para que el borde se mezcle bien en espacio lineal.
// Una superficie puede mostrar solo una zona del vídeo y recortarse con un círculo (o con todo menos un
// círculo), y puede dibujarse en el infinito para quedar pegada al vídeo 360, sin paralaje. Así una
// infografía se parte en capas de un mismo vídeo: la lupa flota en 3D y la mira se queda en el fondo.
Shader "VR360/VideoTransparente"
{
    Properties
    {
        [NoScaleOffset] _MainTex ("Vídeo (lo asigna el script)", 2D) = "black" {}
        [Enum(Sin transparencia, 0, Alfa del propio video, 1, Color arriba y alfa abajo, 2, Color a la izquierda y alfa a la derecha, 3)]
        _Empaquetado ("Transparencia", Float) = 2
        [Toggle] _Premultiplicado ("El color viene premultiplicado (negro donde es transparente)", Float) = 1
        _Exposicion ("Exposición", Range(0, 4)) = 1
        _Opacidad ("Opacidad", Range(0, 1)) = 1
        _RectUV ("Zona de la imagen que se muestra (x, y, ancho, alto en UV)", Vector) = (0, 0, 1, 1)

        [Header(Recorte circular)]
        _RadioMascara ("Radio en fracción del alto de la imagen (0 = sin recorte)", Range(0, 0.75)) = 0
        _SuavidadMascara ("Suavidad", Range(0.001, 0.2)) = 0.01
        _CentroMascara ("Centro (UV de la imagen)", Vector) = (0.5, 0.5, 0, 0)
        _AspectoMascara ("Ancho entre alto de la imagen, para que el recorte sea redondo", Float) = 1
        [Toggle] _InvertirMascara ("Invertir: mostrar todo menos el círculo", Float) = 0

        [Header(Anclado al fondo)]
        [Toggle] _Infinito ("Dibujar en el infinito, pegado al vídeo 360", Float) = 0

        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Caras que se dibujan", Float) = 2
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
            Name "VideoTransparente"
            Tags { "LightMode" = "UniversalForward" }
            Cull [_Cull]
            ZWrite Off
            Blend One OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "VideoComun.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Empaquetado;
                float _Premultiplicado;
                half _Exposicion;
                half _Opacidad;
                float4 _RectUV;
                float _RadioMascara;
                float _SuavidadMascara;
                float4 _CentroMascara;
                float _AspectoMascara;
                float _InvertirMascara;
                float _Infinito;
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

                float3 posicionWS = TransformObjectToWorld(v.positionOS.xyz);
                if (_Infinito > 0.5)
                    posicionWS = PosicionEnElInfinito(posicionWS);

                o.positionCS = TransformWorldToHClip(posicionWS);
                o.uv = _RectUV.xy + v.uv * _RectUV.zw;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);

                float4 video = MuestrearVideo(i.uv, _Empaquetado, _Premultiplicado);

                // Recorte circular opcional, en la imagen entera: cortar los hombros dentro de la pompa, o
                // separar las capas de una infografía con el mismo borde suave, para que no quede costura.
                float mascara = 1.0;
                if (_RadioMascara > 0.0)
                {
                    mascara = MascaraCircular(i.uv, _CentroMascara.xy, _RadioMascara, _SuavidadMascara, _AspectoMascara);
                    if (_InvertirMascara > 0.5)
                        mascara = 1.0 - mascara;
                }

                float factor = _Opacidad * mascara;
                return half4(video.rgb * _Exposicion * factor, video.a * factor);
            }
            ENDHLSL
        }
    }

    FallBack Off
}
