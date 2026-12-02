// Funciones comunes de los shaders de vídeo con transparencia empaquetada (VideoTransparente y
// VideoLineaElastica): leer el color y el alfa del fotograma, recortes circulares y dibujar en el infinito.
#ifndef VR360_VIDEO_COMUN_INCLUDED
#define VR360_VIDEO_COMUN_INCLUDED

#include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"

TEXTURE2D(_MainTex);
SAMPLER(sampler_MainTex);
float4 _MainTex_TexelSize;

// Ojos del usuario (el DirectorApariciones): desde ahí se mira lo que va en el infinito.
float4 _VR360_CentroUsuario;

// Color premultiplicado en espacio lineal y alfa de un punto de la imagen (UV de la imagen entera).
// empaquetado: 0 sin alfa, 1 alfa del propio vídeo, 2 color arriba y alfa abajo, 3 color a la izquierda.
float4 MuestrearVideo(float2 uv, float empaquetado, float premultiplicado)
{
    float3 color;
    float alfa;

    // Cada mitad se limita a su zona, con un texel de margen, para que el filtrado no mezcle el color
    // con el alfa en la costura.
    if (empaquetado > 2.5)
    {
        float margen = _MainTex_TexelSize.x;
        color = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, float2(clamp(uv.x * 0.5, 0.0, 0.5 - margen), uv.y)).rgb;
        alfa = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, float2(clamp(0.5 + uv.x * 0.5, 0.5 + margen, 1.0), uv.y)).r;
    }
    else if (empaquetado > 1.5)
    {
        float margen = _MainTex_TexelSize.y;
        color = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, float2(uv.x, clamp(0.5 + uv.y * 0.5, 0.5 + margen, 1.0))).rgb;
        alfa = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, float2(uv.x, clamp(uv.y * 0.5, 0.0, 0.5 - margen))).r;
    }
    else
    {
        float4 muestra = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv);
        color = muestra.rgb;
        alfa = empaquetado > 0.5 ? muestra.a : 1.0;
    }

#if !defined(UNITY_COLORSPACE_GAMMA)
    // En espacio lineal la textura del vídeo se lee ya linealizada. El alfa empaquetado es un gris, no
    // un color: se devuelve a su valor original.
    if (empaquetado > 1.5)
        alfa = LinearToSRGB(alfa);
#endif
    alfa = saturate(alfa);

    if (premultiplicado > 0.5)
    {
    #if !defined(UNITY_COLORSPACE_GAMMA)
        // La premultiplicación se hizo en gamma: se deshace allí y se rehace en lineal.
        float3 gamma = LinearToSRGB(color);
        color = alfa > 0.004 ? SRGBToLinear(saturate(gamma / alfa)) * alfa : 0.0;
    #endif
    }
    else
    {
        color *= alfa;
    }

    return float4(color, alfa);
}

// 1 dentro del círculo y 0 fuera, con borde suave. Radio en fracción del alto de la imagen; aspecto es
// ancho entre alto de la imagen, para que el círculo sea redondo. Con radio 0 no recorta.
float MascaraCircular(float2 uv, float2 centro, float radio, float suavidad, float aspecto)
{
    if (radio <= 0.0)
        return 1.0;
    float distancia = length((uv - centro) * float2(aspecto, 1.0));
    return 1.0 - smoothstep(radio - suavidad, radio, distancia);
}

// Lleva un punto al infinito en la dirección en que lo ven los ojos del usuario. La dirección se toma
// desde los ojos del usuario y no desde cada ojo: así los dos lo ven en el mismo sitio, lejísimos, como
// el vídeo 360, y no se mueve respecto a él.
float3 PosicionEnElInfinito(float3 posicionWS)
{
    float3 direccion = normalize(posicionWS - _VR360_CentroUsuario.xyz);
    return _WorldSpaceCameraPos + direccion * 45.0;
}

#endif
