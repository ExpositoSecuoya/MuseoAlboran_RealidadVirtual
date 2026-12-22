#ifndef VR360_HEXAGON_DESTROY_STICKS_INCLUDED
#define VR360_HEXAGON_DESTROY_STICKS_INCLUDED

// Función de vértice de S_Hexagon_Destroy_Sticks (los palos).
// Las poses las envía EsferaDestruccion; sin ella todo es 0 y los palos se ven en su sitio.

#define NUM_PALOS 480

float4 _PaloPoseA[NUM_PALOS];       // xyz: centro en el mundo. w: 0 en su sitio, 1 + escala
float4 _PaloPoseB[NUM_PALOS];       // xyz: giro (cuaternión, w positivo). w: peso del latido

float3 GirarPorCuaternion(float3 v, float4 q)
{
    return v + 2.0 * cross(q.xyz, cross(q.xyz, v) + q.w * v);
}

void HexagonDestroyPalos_float(float3 PositionOS, float3 NormalOS, float2 UV1, float2 UV2, float Tiempo,
    out float3 Position, out float3 Normal)
{
    // Mismo latido que S_Hexagon_Sticks.
    float latido = lerp(-1.0, 0.5, saturate(sin(Tiempo) * 0.5 + 0.5)) * 0.0001;
    Position = PositionOS + NormalOS * latido;
    Normal = NormalOS;
#ifndef SHADERGRAPH_PREVIEW
    int palo = clamp((int)(UV1.x + 0.5), 0, NUM_PALOS - 1);
    float4 poseA = _PaloPoseA[palo];
    if (poseA.w <= 0.0)
        return;

    float4 poseB = _PaloPoseB[palo];
    float3 centroOS = float3(UV1.y, UV2.x, UV2.y);
    float4 q = float4(poseB.xyz, sqrt(saturate(1.0 - dot(poseB.xyz, poseB.xyz))));
    float3 relativoWS = mul((float3x3)GetObjectToWorldMatrix(), PositionOS + NormalOS * latido * poseB.w - centroOS);
    Position = TransformWorldToObject(poseA.xyz + GirarPorCuaternion(relativoWS, q) * (poseA.w - 1.0));
    Normal = TransformWorldToObjectNormal(GirarPorCuaternion(TransformObjectToWorldNormal(NormalOS), q));
#endif
}

#endif
