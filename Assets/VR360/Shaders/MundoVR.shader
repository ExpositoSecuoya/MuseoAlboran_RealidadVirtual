// Mundo del vídeo 360 sobre una esfera, con la transición desde la realidad mixta. Con «Revelado»
// a 0 la esfera es transparente y se ve el passthrough (la sala real); al subirlo, el vídeo se abre
// desde la dirección de «Origen» (la pompa elegida) y se extiende alrededor con un borde irregular
// que brilla como una película de jabón; a 1 el vídeo lo cubre todo.
// Usa el mismo mapeo que Skybox/Panoramic, así que se ve igual que el cielo de antes. Se dibuja en el
// infinito desde cada ojo (sin paralaje) y antes que todo lo demás, sin escribir profundidad.
Shader "VR360/MundoVR"
{
    Properties
    {
        [NoScaleOffset] _MainTex ("Vídeo 360", 2D) = "black" {}
        _Rotacion ("Rotación del vídeo (la misma que tenía el skybox)", Range(0, 360)) = 90
        _Exposicion ("Exposición", Range(0, 4)) = 1

        [Header(Transicion)]
        _Revelado ("Revelado (0 = realidad mixta, 1 = vídeo)", Range(0, 1)) = 1
        _Origen ("Dirección desde la que se abre el vídeo", Vector) = (0, 0, 1, 0)
        _Irregularidad ("Irregularidad del borde (grados)", Range(0, 40)) = 10
        _AnchoBorde ("Ancho del borde brillante (grados)", Range(0.5, 30)) = 2.5
        _BrilloBorde ("Brillo del borde", Range(0, 4)) = 0.6
        _OpacidadBorde ("Cuánto tapa el borde la sala real", Range(0, 1)) = 0.6
        _ColorBorde ("Color del borde", Color) = (0.7, 0.86, 1, 1)
        _Iridiscencia ("Iridiscencia del borde", Range(0, 1)) = 0.5
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Background"
            "RenderType" = "Background"
            "RenderPipeline" = "UniversalPipeline"
            "PreviewType" = "Skybox"
        }

        Pass
        {
            Name "MundoVR"
            Tags { "LightMode" = "UniversalForward" }
            Cull Front
            ZWrite Off
            Blend Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float _Rotacion;
                half _Exposicion;
                float _Revelado;
                float4 _Origen;
                float _Irregularidad;
                float _AnchoBorde;
                half _BrilloBorde;
                half _OpacidadBorde;
                half4 _ColorBorde;
                half _Iridiscencia;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 direccion : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

                // La esfera se coloca alrededor de cada ojo: el vídeo queda en el infinito, como un cielo.
                float3 direccion = normalize(TransformObjectToWorldDir(v.positionOS.xyz));
                o.positionCS = TransformWorldToHClip(_WorldSpaceCameraPos + direccion * 50.0);
                o.direccion = direccion;
                return o;
            }

            // Mismo mapeo que Skybox/Panoramic: la rotación gira el vídeo alrededor del eje vertical.
            half3 MuestrearVideo(float3 direccion)
            {
                float angulo = -_Rotacion * PI / 180.0;
                float s, c;
                sincos(angulo, s, c);
                float2 xz = mul(float2x2(c, -s, s, c), direccion.xz);
                float3 d = normalize(float3(xz.x, direccion.y, xz.y));
                float latitud = acos(clamp(d.y, -1.0, 1.0));
                float longitud = atan2(d.z, d.x);
                float2 uv = float2(0.5, 1.0) - float2(longitud, latitud) * float2(0.5 / PI, 1.0 / PI);
                return SAMPLE_TEXTURE2D_LOD(_MainTex, sampler_MainTex, uv, 0).rgb * _Exposicion;
            }

            float Azar(float3 p)
            {
                p = frac(p * 0.3183099 + 0.1);
                p *= 17.0;
                return frac(p.x * p.y * p.z * (p.x + p.y + p.z));
            }

            // Ruido suave en 3D (de 0 a 1) para que el borde no sea un círculo perfecto.
            float Ruido(float3 x)
            {
                float3 i = floor(x);
                float3 f = frac(x);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(lerp(Azar(i), Azar(i + float3(1, 0, 0)), f.x),
                                 lerp(Azar(i + float3(0, 1, 0)), Azar(i + float3(1, 1, 0)), f.x), f.y),
                            lerp(lerp(Azar(i + float3(0, 0, 1)), Azar(i + float3(1, 0, 1)), f.x),
                                 lerp(Azar(i + float3(0, 1, 1)), Azar(i + float3(1, 1, 1)), f.x), f.y), f.z);
            }

            half4 Frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);

                float3 d = normalize(i.direccion);
                half3 video = MuestrearVideo(d);
                if (_Revelado >= 1.0)
                    return half4(video, 1.0);
                if (_Revelado <= 0.0)
                    return half4(0.0, 0.0, 0.0, 0.0);

                // Distancia en grados a la dirección de origen, deformada por el ruido.
                float angulo = degrees(acos(clamp(dot(d, normalize(_Origen.xyz)), -1.0, 1.0)));
                float tiempo = _Time.y;
                float ruido = Ruido(d * 4.0 + tiempo * 0.25) * 0.6 + Ruido(d * 11.0 - tiempo * 0.4) * 0.4;
                angulo += (ruido * 2.0 - 1.0) * _Irregularidad;

                // El frente avanza hasta cubrir toda la esfera, incluido el borde y su irregularidad.
                float frente = _Revelado * (180.0 + _Irregularidad + _AnchoBorde * 2.0);
                float x = angulo - frente;
                float revelado = saturate(-x / 1.5);
                float borde = exp(-(x * x) / (_AnchoBorde * _AnchoBorde));

                // Borde como una película de jabón: azulado con un toque de colores.
                float3 pelicula = 0.5 + 0.5 * cos(6.28318 * (angulo * 0.02 + tiempo * 0.15 + float3(0.0, 0.33, 0.67)));
                float3 colorBorde = lerp(_ColorBorde.rgb, pelicula, _Iridiscencia) * _BrilloBorde * borde;

                // Color premultiplicado: el borde tapa un poco la sala real y pone encima su color,
                // así se ve como una película de jabón y no como un resplandor blanco.
                float alfa = saturate(revelado + borde * _OpacidadBorde);
                return half4(video * revelado + colorBorde, alfa);
            }
            ENDHLSL
        }
    }

    FallBack Off
}
