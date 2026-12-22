#ifndef VR360_HEXAGON_DESTROY_INCLUDED
#define VR360_HEXAGON_DESTROY_INCLUDED

// Función de vértice de S_Hexagon_Destroy (los trozos).
// Los valores los envía EsferaDestruccion; sin ella todo es 0 y la esfera se ve entera.

#define NUM_HEXAGONOS 162

float _HexReloj;                    // segundos desde la primera rotura
float4 _HexRotura[NUM_HEXAGONOS];   // xyz: empujón en el mundo (m/s). w: 0 entero, 1 + segundo de rotura
float4 _HexParametrosA;             // salida (m/s), frenado, gravedad (m/s2), giro (rad/s)
float4 _HexParametrosB;             // altura a la que empieza a encoger, altura a la que ya no se ve

float3 GirarPorEje(float3 v, float3 eje, float angulo)
{
    float s, c;
    sincos(angulo, s, c);
    return v * c + cross(eje, v) * s + eje * dot(eje, v) * (1.0 - c);
}

void HexagonDestroyTrozos_float(float3 PositionOS, float3 NormalOS, float2 UV1, float2 UV2, float2 UV3,
    out float3 Position, out float3 Normal)
{
    Position = PositionOS;
    Normal = NormalOS;
#ifndef SHADERGRAPH_PREVIEW
    // Centro del trozo, horneado en el espacio de Blender.
    float3 centroOS = float3(-UV1.x, UV1.y, UV2.x) * 0.01;
    float azar = UV2.y;
    int hexagono = clamp((int)(UV3.x + 0.5), 0, NUM_HEXAGONOS - 1);
    float4 rotura = _HexRotura[hexagono];

    if (rotura.w <= 0.0)
    {
        // Entero: las caras de corte se pliegan sobre el centro para que no asomen grietas.
        if (UV3.y > 0.5)
            Position = centroOS;
        return;
    }

    float t = max(0.0, _HexReloj - (rotura.w - 1.0));
    float3 azares = frac(azar * float3(17.31, 43.77, 91.13) + 0.137);

    float3 centroWS = TransformObjectToWorld(centroOS);
    float3 centroEsferaWS = TransformObjectToWorld(float3(0.0, 0.0, 0.0));
    float3 fuera = normalize(centroWS - centroEsferaWS);

    float avance = (1.0 - exp(-_HexParametrosA.y * t)) / _HexParametrosA.y;
    float3 desplazamiento = (fuera * _HexParametrosA.x * lerp(0.5, 1.5, azares.x) + rotura.xyz * lerp(0.7, 1.3, azares.y)) * avance;
    desplazamiento.y -= 0.5 * _HexParametrosA.z * t * t;
    float3 nuevoCentroWS = centroWS + desplazamiento;

    // Encoge con la altura. Si el trozo nace ya por debajo, encoge desde donde nace.
    float fin = _HexParametrosB.y;
    float inicio = min(_HexParametrosB.x, centroWS.y);
    float escala = inicio > fin + 0.02
        ? saturate((nuevoCentroWS.y - fin) / (inicio - fin))
        : saturate(1.0 - t * 4.0);

    float3 eje = normalize(azares.yzx - 0.5 + float3(0.001, 0.0, 0.0));
    float angulo = _HexParametrosA.w * lerp(0.5, 1.5, azares.z) * t;

    float3 relativoWS = mul((float3x3)GetObjectToWorldMatrix(), PositionOS - centroOS);
    Position = TransformWorldToObject(nuevoCentroWS + GirarPorEje(relativoWS, eje, angulo) * escala);
    Normal = TransformWorldToObjectNormal(GirarPorEje(TransformObjectToWorldNormal(NormalOS), eje, angulo));
#endif
}

#endif
