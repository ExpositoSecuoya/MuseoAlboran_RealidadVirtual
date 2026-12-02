// Pompa realista para URP: basta con ponerlo en una esfera. Toma el vídeo 360 del skybox para
// deformar el fondo a través de la pompa (refracción) y reflejarlo en el borde, con un borde fino
// de luz y una deformación suave. No captura la pantalla ni añade pasadas de render, para que sea
// barato en las Quest, y es compatible con el renderizado estéreo de una sola pasada.
// Lo que vaya dentro de la pompa (bandera, nombre) debe dibujarse después: la pompa usa la cola
// Transparent-5 y el contenido transparente normal (3000) queda por encima, nítido.
Shader "VR360/Pompa"
{
    Properties
    {
        [Header(Entorno)]
        [Toggle(_ENTORNO_360)] _UsarEntorno ("Usar el vídeo 360 (refracción y reflejos)", Float) = 1
        [NoScaleOffset] _Entorno ("Textura del vídeo 360 (la misma del skybox)", 2D) = "black" {}
        _RotacionEntorno ("Rotación del vídeo (la misma del skybox)", Range(0, 360)) = 90
        _ExposicionEntorno ("Exposición del vídeo", Range(0, 4)) = 1

        [Header(Cuerpo)]
        _Refraccion ("Deformación del fondo hacia el borde", Range(0, 1)) = 0.3
        _Cuerpo ("Presencia del cuerpo", Range(0, 1)) = 0.85
        _CuerpoSoloBorde ("Cuerpo solo en el borde (para ver algo dentro, como la presentadora)", Range(0, 1)) = 0
        _ColorCuerpo ("Tinte del cuerpo", Color) = (0.9, 0.96, 1, 1)
        _Reflejo ("Reflejo del entorno", Range(0, 3)) = 0.9
        _Lechoso ("Centro lechoso (aclara el interior para que se lea texto oscuro)", Range(0, 1)) = 0
        _ColorLechoso ("Color del centro lechoso", Color) = (0.92, 0.96, 1, 1)

        [Header(Borde)]
        _ColorBorde ("Color del borde", Color) = (0.7, 0.86, 1, 1)
        _IntensidadBorde ("Intensidad del borde", Range(0, 4)) = 0.6
        _AnchuraBorde ("Finura del borde (más alto, más fino)", Range(0.5, 12)) = 5
        _Resplandor ("Resplandor hacia dentro", Range(0, 2)) = 0.15
        _OpacidadCentro ("Opacidad del centro (sin vídeo 360)", Range(0, 1)) = 0.02

        [Header(Iridiscencia)]
        _Iridiscencia ("Iridiscencia", Range(0, 1)) = 0.08
        _EscalaFranjas ("Cantidad de remolinos de color", Range(0, 4)) = 1.2
        _VelocidadColor ("Velocidad de los colores", Range(0, 2)) = 0.04

        [Header(Brillos)]
        _Brillo ("Brillo de la luz principal", Range(0, 4)) = 0.15
        _BrilloSecundario ("Brillo tipo ventana", Range(0, 4)) = 0
        _TamanoBrillo ("Tamaño de los brillos", Range(0, 1)) = 0.75

        [Header(Deformacion)]
        _Deformacion ("Deformación", Range(0, 0.2)) = 0.05
        _FrecuenciaDeformacion ("Frecuencia de la deformación", Range(0.5, 8)) = 2.5
        _VelocidadDeformacion ("Velocidad de la deformación", Range(0, 4)) = 0.3

        [Header(Relieve)]
        _Rugosidad ("Rugosidad (relieve fino de la superficie)", Range(0, 1)) = 0.1
        _Relieve ("Relieve de la forma (bultos en el contorno)", Range(0, 0.05)) = 0.008
        _EscalaRelieve ("Tamaño del relieve (más alto, más pequeño)", Range(4, 40)) = 12
        _VelocidadRelieve ("Movimiento del relieve", Range(0, 0.5)) = 0.002

        [Header(Dedo cerca)]
        [HideInInspector] _PuntoDedo ("Punta del dedo en el mundo (w = cercanía de 0 a 1)", Vector) = (0, 0, 0, 0)
        _HundimientoDedo ("Hundimiento bajo el dedo", Range(0, 0.3)) = 0.12
        _AnchoDedo ("Tamaño de la zona del dedo (grados)", Range(5, 90)) = 30
        _BrilloDedo ("Brillo donde va a tocar el dedo", Range(0, 4)) = 1.5

        [Header(General)]
        _Fase ("Desfase de la animación en segundos (para que varias pompas no vayan a la vez)", Float) = 0
        _CaraInterior ("Intensidad de la cara interior", Range(0, 1)) = 0.4
        _Opacidad ("Opacidad general", Range(0, 1)) = 1
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent-5"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        TEXTURE2D(_Entorno);
        SAMPLER(sampler_Entorno);

        CBUFFER_START(UnityPerMaterial)
            float _RotacionEntorno;
            half _ExposicionEntorno;
            half _Refraccion;
            half _Cuerpo;
            half _CuerpoSoloBorde;
            half4 _ColorCuerpo;
            half _Reflejo;
            half _Lechoso;
            half4 _ColorLechoso;
            half4 _ColorBorde;
            half _IntensidadBorde;
            half _AnchuraBorde;
            half _Resplandor;
            half _OpacidadCentro;
            half _Iridiscencia;
            half _EscalaFranjas;
            half _VelocidadColor;
            half _Brillo;
            half _BrilloSecundario;
            half _TamanoBrillo;
            float _Deformacion;
            float _FrecuenciaDeformacion;
            float _VelocidadDeformacion;
            half _Rugosidad;
            float _Relieve;
            float _EscalaRelieve;
            float _VelocidadRelieve;
            float4 _PuntoDedo;
            float _HundimientoDedo;
            float _AnchoDedo;
            half _BrilloDedo;
            float _Fase;
            half _CaraInterior;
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
            float3 positionOS : TEXCOORD2;
            float influenciaDedo : TEXCOORD3;
            UNITY_VERTEX_INPUT_INSTANCE_ID
            UNITY_VERTEX_OUTPUT_STEREO
        };

        // Desfase propio de cada pompa, para que no tiemblen a la vez. Es un valor fijo (el script
        // Pompa le da uno distinto a cada una): si dependiera de la posición, al flotar la pompa
        // cambiaría en cada fotograma y la animación saltaría.
        float Fase()
        {
            return _Fase;
        }

        // Suma de senos en espacio de objeto: bultos suaves que cambian con el tiempo.
        float Ondulacion(float3 p, float t)
        {
            float f = _FrecuenciaDeformacion;
            float w = sin(p.x * f + t * 1.3) * sin(p.y * f * 1.17 + t * 0.9)
                    + 0.6 * sin(p.z * f * 1.9 + p.x * f * 0.7 + t * 1.7)
                    + 0.4 * sin(p.y * f * 2.3 - p.z * f * 1.1 + t * 2.3);
            return w * 0.5;
        }

        // Relieve: suma de ondas en seis direcciones con frecuencias que no son múltiplos entre sí, para
        // que no se note un patrón. Devuelve la altura (de -1 a 1, aprox.) y su gradiente exacto, que
        // sirve para inclinar la normal sin muestrear varias veces.
        static const float3 ONDAS_RELIEVE[6] =
        {
            float3( 0.8300,  0.3100,  0.4600),
            float3(-0.5617,  1.1645,  0.4521),
            float3( 0.3762, -0.8208,  1.4535),
            float3(-1.5762, -0.5751,  1.2993),
            float3( 1.4905,  1.6802, -1.5176),
            float3(-0.3972, -3.0783, -1.1585)
        };
        static const float AMPLITUDES_RELIEVE[6] = { 1.0, 0.8, 0.65, 0.5, 0.4, 0.3 };

        float Relieve(float3 p, float t, out float3 gradiente)
        {
            float altura = 0.0;
            gradiente = 0.0;
            [unroll]
            for (int j = 0; j < 6; j++)
            {
                float s, c;
                sincos(dot(ONDAS_RELIEVE[j], p) + t * (0.7 + 0.37 * j) + j * 1.618, s, c);
                altura += AMPLITUDES_RELIEVE[j] * s;
                gradiente += AMPLITUDES_RELIEVE[j] * c * ONDAS_RELIEVE[j];
            }
            gradiente /= 3.65;
            return altura / 3.65;
        }

        Varyings Vert(Attributes v)
        {
            Varyings o = (Varyings)0;
            UNITY_SETUP_INSTANCE_ID(v);
            UNITY_TRANSFER_INSTANCE_ID(v, o);
            UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

            float fase = Fase();
            float t = _Time.y * _VelocidadDeformacion + fase;
            float3 n = normalize(v.normalOS);
            float3 eje = abs(n.y) < 0.99 ? float3(0, 1, 0) : float3(1, 0, 0);
            float3 t1 = normalize(cross(n, eje));
            float3 t2 = cross(n, t1);

            // Desplaza el vértice por la normal y corrige la normal con la pendiente de la ondulación.
            const float e = 0.01;
            float w = Ondulacion(v.positionOS.xyz, t);
            float g1 = (Ondulacion(v.positionOS.xyz + t1 * e, t) - w) / e;
            float g2 = (Ondulacion(v.positionOS.xyz + t2 * e, t) - w) / e;
            float3 posicionOS = v.positionOS.xyz + n * (w * _Deformacion);
            float3 normalOS = normalize(n - _Deformacion * (g1 * t1 + g2 * t2));

            // Bultos del relieve, a una escala que la malla puede representar y que se nota en el contorno.
            float escala = _EscalaRelieve * 0.3;
            float3 gradiente;
            float altura = Relieve(v.positionOS.xyz * escala, _Time.y * _VelocidadRelieve + fase, gradiente);
            posicionOS += n * (altura * _Relieve);
            normalOS = normalize(normalOS - (_Relieve * escala) * (gradiente - dot(gradiente, n) * n));

            // Bajo el dedo: la superficie se hunde un poco justo donde va a tocar, más cuanto más
            // cerca está, y la normal se inclina hacia el hoyo para que se note en reflejos y refracción.
            float influencia = 0.0;
            if (_PuntoDedo.w > 0.0)
            {
                float3 haciaDedo = normalize(mul(GetWorldToObjectMatrix(), float4(_PuntoDedo.xyz, 1.0)).xyz);
                float coseno = clamp(dot(n, haciaDedo), -1.0, 1.0);
                float theta = acos(coseno);
                float anchura = radians(_AnchoDedo);
                influencia = exp(-(theta * theta) / (anchura * anchura)) * _PuntoDedo.w;
                float hundimiento = _HundimientoDedo * 0.5 * influencia;
                posicionOS -= n * hundimiento;

                float3 haciaFueraDelHoyo = coseno * n - haciaDedo;
                float largo = length(haciaFueraDelHoyo);
                if (largo > 0.0001)
                {
                    float pendiente = hundimiento * 2.0 * theta / (anchura * anchura) / 0.5;
                    normalOS = normalize(normalOS - pendiente * (haciaFueraDelHoyo / largo));
                }
            }
            o.influenciaDedo = influencia;

            VertexPositionInputs posicion = GetVertexPositionInputs(posicionOS);
            o.positionCS = posicion.positionCS;
            o.positionWS = posicion.positionWS;
            o.normalWS = TransformObjectToWorldNormal(normalOS);
            o.positionOS = v.positionOS.xyz;
            return o;
        }

        // Lee el vídeo 360 en una dirección del mundo, con el mismo mapeo que Skybox/Panoramic.
        float3 MuestrearEntorno(float3 direccion)
        {
            float angulo = -_RotacionEntorno * PI / 180.0;
            float s, c;
            sincos(angulo, s, c);
            float2 xz = mul(float2x2(c, -s, s, c), direccion.xz);
            float3 d = normalize(float3(xz.x, direccion.y, xz.y));
            float latitud = acos(clamp(d.y, -1.0, 1.0));
            float longitud = atan2(d.z, d.x);
            float2 uv = float2(0.5, 1.0) - float2(longitud, latitud) * float2(0.5 / PI, 1.0 / PI);
            return SAMPLE_TEXTURE2D_LOD(_Entorno, sampler_Entorno, uv, 0).rgb * _ExposicionEntorno;
        }

        // Colores de una película fina de jabón según su grosor (paleta de cosenos).
        float3 ColorPelicula(float grosor)
        {
            return 0.5 + 0.5 * cos(6.28318 * (grosor + float3(0.0, 0.33, 0.67)));
        }

        // Color del borde con un toque de iridiscencia que se mueve despacio.
        float3 ColorDelBorde(Varyings i, float NdotV, float borde)
        {
            float3 p = i.positionOS * 3.0;
            float tiempo = _Time.y * _VelocidadColor;
            float remolino = sin(p.x * 1.7 + p.y * 2.3 + tiempo * 3.1)
                           + sin(p.y * 2.9 - p.z * 1.3 - tiempo * 2.3)
                           + sin(p.z * 2.1 + p.x * 1.1 + tiempo * 1.7);
            float grosor = remolino * 0.25 * _EscalaFranjas + NdotV * 0.6 + tiempo;
            float peso = _Iridiscencia * smoothstep(0.15, 0.85, borde);
            return lerp(_ColorBorde.rgb, ColorPelicula(grosor), peso);
        }

        // Brillos de la luz principal y, opcionalmente, uno fijo tipo ventana.
        float3 Brillos(float3 V, float3 N)
        {
            float3 R = reflect(-V, N);
            float exponente = lerp(256.0, 8.0, _TamanoBrillo);
            Light luz = GetMainLight();
            float3 especular = pow(saturate(dot(R, luz.direction)), exponente) * _Brillo * luz.color;
            float3 direccionVentana = normalize(mul((float3x3)UNITY_MATRIX_I_V, float3(-0.55, 0.6, 1.0)));
            especular += pow(saturate(dot(R, direccionVentana)), exponente * 0.6) * _BrilloSecundario;
            return especular;
        }

        // Rugosidad fina: inclina la normal de cada píxel con un relieve pequeño. Cambia cómo le dan la
        // luz, el reflejo y la refracción sin tocar la geometría. Devuelve la normal hacia fuera.
        float3 NormalConRugosidad(Varyings i)
        {
            float3 N = normalize(i.normalWS);
            float3 gradiente;
            Relieve(i.positionOS * _EscalaRelieve, _Time.y * _VelocidadRelieve + Fase(), gradiente);
            float3 gradienteWS = TransformObjectToWorldNormal(gradiente, false);
            float3 tangencial = gradienteWS - dot(gradienteWS, N) * N;
            return normalize(N - tangencial * (_Rugosidad * 0.5));
        }

        // Todo en float: con half (16 bits en muchas GPU) la normal pierde precisión y los brillos y
        // el borde salen con grano.
        half4 Exterior(Varyings i)
        {
            float3 V = GetWorldSpaceNormalizeViewDir(i.positionWS);
            float3 N = NormalConRugosidad(i);
            float NdotV = saturate(dot(N, V));
            float borde = 1.0 - NdotV;
            float lineaBorde = pow(borde, _AnchuraBorde);
            float3 colorBorde = ColorDelBorde(i, NdotV, borde);
            float3 luzBorde = colorBorde * (lineaBorde * _IntensidadBorde + pow(borde, _AnchuraBorde * 0.4) * _Resplandor);

            // Brillo con colores de jabón justo donde va a tocar el dedo; crece mucho al llegar.
            float dedo = i.influenciaDedo * i.influenciaDedo;
            luzBorde += lerp(_ColorBorde.rgb, ColorPelicula(NdotV * 2.0 + _Time.y * 0.3), 0.6) * (dedo * _BrilloDedo);

        #if defined(_ENTORNO_360)
            // Una pompa es una película fina: casi no desvía la luz, así que el centro se ve limpio y el
            // fondo solo se curva un poco cerca del borde. Una refracción de gota maciza haría de lupa y
            // la pompa parecería rellena de color. El reflejo sigue Fresnel del agua: débil de frente,
            // fuerte de canto.
            float3 haciaFuera = N - NdotV * V;
            float3 direccionRefractada = normalize(-V + haciaFuera * (_Refraccion * 0.5 * borde * borde));
            float3 fondo = MuestrearEntorno(direccionRefractada) * _ColorCuerpo.rgb;

            // Centro lechoso opcional: aclara sobre todo el centro, como un cristal esmerilado, y deja
            // el borde transparente.
            fondo = lerp(fondo, _ColorLechoso.rgb, _Lechoso * (1.0 - borde * borde));
            float fresnelAgua = 0.02 + 0.98 * pow(borde, 5.0);
            float3 reflejo = MuestrearEntorno(reflect(-V, N)) * fresnelAgua * _Reflejo;
            // Con «Cuerpo solo en el borde» el centro deja ver lo que hay dentro de la pompa sin taparlo
            // con el fondo refractado, que solo se nota hacia el borde.
            float alfa = _Cuerpo * lerp(1.0, borde * borde, _CuerpoSoloBorde);
            float3 color = fondo * alfa + reflejo + luzBorde + Brillos(V, N);
        #else
            float alfa = saturate(_OpacidadCentro + lineaBorde * _IntensidadBorde);
            float3 color = colorBorde * alfa + luzBorde + Brillos(V, N)
                         + GlossyEnvironmentReflection((half3)reflect(-V, N), 0.05h, 1.0h) * _Reflejo * 0.2 * borde;
        #endif

            return half4(float4(color, alfa) * _Opacidad);
        }

        // Cara de detrás vista a través de la pompa: solo su borde, sumado encima. Sin brillos, que
        // duplicados parecen puntos de dibujo animado.
        half4 Interior(Varyings i)
        {
            float3 V = GetWorldSpaceNormalizeViewDir(i.positionWS);
            float3 N = -NormalConRugosidad(i);
            float NdotV = saturate(dot(N, V));
            float borde = 1.0 - NdotV;
            float3 luz = ColorDelBorde(i, NdotV, borde) * pow(borde, _AnchuraBorde) * _IntensidadBorde;
            return half4(float4(luz * _CaraInterior, 0.0) * _Opacidad);
        }
        ENDHLSL

        // Cara exterior: cuerpo, reflejo, borde y brillos.
        Pass
        {
            Name "CaraExterior"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Cull Back
            ZWrite Off
            Blend One OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment FragExterior
            #pragma multi_compile_instancing
            #pragma shader_feature_local _ENTORNO_360

            half4 FragExterior(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                return Exterior(i);
            }
            ENDHLSL
        }

        // Cara interior: se suma encima, tenue, para dar volumen.
        Pass
        {
            Name "CaraInterior"
            Tags { "LightMode" = "UniversalForward" }
            Cull Front
            ZWrite Off
            Blend One OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment FragInterior
            #pragma multi_compile_instancing
            #pragma shader_feature_local _ENTORNO_360

            half4 FragInterior(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                return Interior(i);
            }
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
