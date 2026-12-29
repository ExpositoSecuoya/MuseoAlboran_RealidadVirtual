// Línea de una infografía que une algo anclado al fondo 360 (la mira, en el infinito) con algo que flota
// en 3D (el círculo de la lupa). Muestra la franja del vídeo que va de un punto de la imagen al otro, con
// el extremo de la mira llevado al infinito y el del círculo en 3D, así que se estira al mover la cabeza
// y sigue tocando los dos sin despegarse, también en cada ojo por separado.
// Toda la geometría sale de las propiedades (las pone PanelLupa); la malla es un quad cualquiera, cuyo
// UV x va de la mira (0) al círculo (1) y el UV y cruza la línea.
Shader "VR360/VideoLineaElastica"
{
    Properties
    {
        [NoScaleOffset] _MainTex ("Vídeo (lo asigna el script)", 2D) = "black" {}
        [Enum(Sin transparencia, 0, Alfa del propio video, 1, Color arriba y alfa abajo, 2, Color a la izquierda y alfa a la derecha, 3)]
        _Empaquetado ("Transparencia", Float) = 2
        [Toggle] _Premultiplicado ("El color viene premultiplicado (negro donde es transparente)", Float) = 1
        _Exposicion ("Exposición", Range(0, 4)) = 1
        _Opacidad ("Opacidad", Range(0, 1)) = 1

        [Header(Los pone el script)]
        _LineaInicio ("Inicio de la franja en la imagen (UV)", Vector) = (0, 0, 0, 0)
        _LineaFin ("Fin de la franja en la imagen (UV)", Vector) = (1, 1, 0, 0)
        _MedioAncho ("Medio ancho de la franja (fracción del alto)", Float) = 0.04
        _Aspecto ("Ancho entre alto de la imagen", Float) = 1
        _PlanoCentro ("Centro de la imagen en el mundo", Vector) = (0, 0, 0, 0)
        _PlanoDerecha ("Ancho de la imagen en el mundo", Vector) = (1, 0, 0, 0)
        _PlanoArriba ("Alto de la imagen en el mundo", Vector) = (0, 1, 0, 0)
        _CirculoBase ("Centro del círculo en la imagen, en el mundo", Vector) = (0, 0, 0, 0)
        _CirculoActual ("Centro del círculo ahora (con su vaivén)", Vector) = (0, 0, 0, 0)
        _CirculoEscala ("Escala del círculo ahora", Float) = 1
        _CentroMira ("Centro de la mira (UV)", Vector) = (0, 0, 0, 0)
        _RadioMira ("Radio de la mira", Float) = 0
        _CentroCirculo ("Centro del círculo (UV)", Vector) = (0, 0, 0, 0)
        _RadioCirculo ("Radio del círculo", Float) = 0
        _Suavidad ("Suavidad de los cortes", Float) = 0.004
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
            Name "VideoLineaElastica"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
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
                float4 _LineaInicio;
                float4 _LineaFin;
                float _MedioAncho;
                float _Aspecto;
                float4 _PlanoCentro;
                float4 _PlanoDerecha;
                float4 _PlanoArriba;
                float4 _CirculoBase;
                float4 _CirculoActual;
                float _CirculoEscala;
                float4 _CentroMira;
                float _RadioMira;
                float4 _CentroCirculo;
                float _RadioCirculo;
                float _Suavidad;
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
                // UV de la imagen multiplicado por w, y w: dividiendo en el fragmento se interpola en
                // pantalla, no en 3D. Si no, al ir un extremo lejísimos, casi toda la línea del vídeo se
                // apretaría contra la mira.
                float3 uvPorW : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

                // Punto de la franja en la imagen: a lo largo (x) de la mira al círculo, y a lo ancho (y).
                float2 eje = _LineaFin.xy - _LineaInicio.xy;
                float2 ejeEnAlto = float2(eje.x * _Aspecto, eje.y);
                float2 normalEnAlto = normalize(float2(-ejeEnAlto.y, ejeEnAlto.x));
                float2 normalUV = float2(normalEnAlto.x / _Aspecto, normalEnAlto.y);
                float2 uvImagen = _LineaInicio.xy + eje * v.uv.x + normalUV * ((v.uv.y - 0.5) * 2.0 * _MedioAncho);

                float3 enPlano = _PlanoCentro.xyz + _PlanoDerecha.xyz * (uvImagen.x - 0.5) + _PlanoArriba.xyz * (uvImagen.y - 0.5);
                float3 posicionWS = v.uv.x < 0.5
                    ? PosicionEnElInfinito(enPlano)
                    : _CirculoActual.xyz + (enPlano - _CirculoBase.xyz) * _CirculoEscala;

                o.positionCS = TransformWorldToHClip(posicionWS);
                o.uvPorW = float3(uvImagen * o.positionCS.w, o.positionCS.w);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);

                float2 uv = i.uvPorW.xy / i.uvPorW.z;
                float4 video = MuestrearVideo(uv, _Empaquetado, _Premultiplicado);

                // Fuera de la mira y del círculo, que van en sus propias capas con el mismo borde suave.
                float mascara = (1.0 - MascaraCircular(uv, _CentroMira.xy, _RadioMira, _Suavidad, _Aspecto))
                              * (1.0 - MascaraCircular(uv, _CentroCirculo.xy, _RadioCirculo, _Suavidad, _Aspecto));

                float factor = _Opacidad * mascara;
                return half4(video.rgb * _Exposicion * factor, video.a * factor);
            }
            ENDHLSL
        }
    }

    FallBack Off
}
