#ifndef VR360_MICROPLASTICOS_INCLUDED
#define VR360_MICROPLASTICOS_INCLUDED

// Funciones de S_Microplastico. Un Shader Graph propio también sirve para la lista de materiales si usa el nodo
// «Microplastico» en la posición, la normal y la tangente de los vértices.
// Los datos los calcula Microplasticos.compute y los envía el componente Microplasticos.

#ifndef SHADERGRAPH_PREVIEW
struct MicroplasticoDibujo
{
    float4 posicion;        // xyz: centro en el mundo. w: lado en metros; 0 si no hay partícula.
    float4 giro;            // Cuaternión.
};

StructuredBuffer<MicroplasticoDibujo> _Particulas;

float3 MicroplasticoGirar(float3 v, float4 q)
{
    return v + 2.0 * cross(q.xyz, cross(q.xyz, v) + q.w * v);
}
#endif

// UV1.x: índice de la partícula. La malla se dibuja sin transformar, así que objeto y mundo coinciden.
// Volumen: curva las normales hacia los bordes para que el plano se ilumine como una lenteja; 0 es plano y 1
// las inclina 45 grados en el borde.
void Microplastico_float(float3 PositionOS, float3 NormalOS, float2 UV1, float Volumen,
    out float3 Position, out float3 Normal, out float3 Tangent)
{
    NormalOS = normalize(NormalOS + float3(PositionOS.xy * (2.0 * Volumen), 0.0));
    Tangent = normalize(float3(1.0, 0.0, 0.0) - NormalOS * NormalOS.x);
    Position = PositionOS;
    Normal = NormalOS;
#ifndef SHADERGRAPH_PREVIEW
    MicroplasticoDibujo p = _Particulas[(uint)(UV1.x + 0.5)];
    Position = p.posicion.xyz + MicroplasticoGirar(PositionOS * p.posicion.w, p.giro);
    Normal = MicroplasticoGirar(NormalOS, p.giro);
    Tangent = MicroplasticoGirar(Tangent, p.giro);
#endif
}

// Color sin iluminación real: las caras horizontales reciben más luz, como si llegara desde la superficie, y
// los planos brillan un poco al girar. Es igual por las dos caras.
void MicroplasticoColor_float(float4 Color, float4 ColorVertice, float Mezcla, float Sombra, float3 NormalWS,
    out float3 Out)
{
    float luz = lerp(1.0 - Sombra, 1.0, abs(normalize(NormalWS).y));
    Out = Color.rgb * lerp(float3(1.0, 1.0, 1.0), ColorVertice.rgb, Mezcla) * luz;
}

#endif
