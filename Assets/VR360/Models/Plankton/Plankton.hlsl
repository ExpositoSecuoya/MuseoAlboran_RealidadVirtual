#ifndef VR360_PLANKTON_INCLUDED
#define VR360_PLANKTON_INCLUDED

// Vertex animation of S_Plankton. The Animation Mode keyword of the material picks one:
//   Sway:  bends sideways following UV1.x (0-1 along the body), plus a slight twist around BodyAxis.
//          The bend goes along object Z, or along object Y when the body itself lies along Z.
//   Pulse: swells along the normal.
//   VAT:   OpenVAT positions (top half of the texture, one column per vertex in UV1.x), blending two frames.
// Amplitude is in world metres. The normal is left as modelled.

// Only for code editors such as Visual Studio, which do not know Unity's names and mark them as errors.
// Unity always defines UNITY_VERSION, so it never compiles this block.
#ifndef UNITY_VERSION
struct UnityTexture2D { Texture2D tex; SamplerState samplerstate; };
#define SAMPLE_TEXTURE2D_LOD(tex, smp, uv, lod) tex.SampleLevel(smp, uv, lod)
float4x4 GetObjectToWorldMatrix() { return float4x4(1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1); }
#endif

#define PLANKTON_TWO_PI 6.28318530718
#define PLANKTON_VAT_FPS 30.0

// Different start point for each copy, as a fraction of a loop. It comes from the object scale, which
// FloatingItemsManager randomizes and never changes. World position would not work: the plankton moves.
float PlanktonPhase(float objectScale)
{
    return frac(objectScale * 7.31);
}

float3 PlanktonVatOffset(UnityTexture2D vat, float2 uv, float frame, float resolutionY, float3 vatMin, float3 vatMax)
{
    float2 rowUV = float2(uv.x, uv.y - frame / resolutionY);
    float3 packed = SAMPLE_TEXTURE2D_LOD(vat.tex, vat.samplerstate, rowUV, 0).rgb;
    // The texture is in Blender axes (Z up) and the meshes in Unity axes (Y up): Unity = (-X, Z, -Y).
    // The swizzle swaps Y and Z here; the signs and the model scale are in VATMin and VATMax.
    return lerp(vatMin, vatMax, packed.rbg) * 0.01;
}

void PlanktonAnimation_float(float3 PositionOS, float3 NormalOS, float2 UV1, float Time,
    float Speed, float Amplitude, float Frequency, float3 BodyAxis, float Twist,
    UnityTexture2D VATPositions, float3 VATMin, float3 VATMax, float Frames, float ResolutionY,
    float FadeAlpha, out float3 Position)
{
    Position = PositionOS;
#ifndef SHADERGRAPH_PREVIEW
    float4x4 objectToWorld = GetObjectToWorldMatrix();
    float objectScale = max(length(float3(objectToWorld._m00, objectToWorld._m10, objectToWorld._m20)), 0.00001);
    float phase = PlanktonPhase(objectScale);

#if defined(_ANIMATION_MODE_VAT)
    float frames = max(Frames, 1.0);
    float frame = frac(Time * PLANKTON_VAT_FPS * Speed / frames + phase) * frames;
    float frameA = min(floor(frame), frames - 1.0);
    float frameB = frameA + 1.0 < frames ? frameA + 1.0 : 0.0;
    float rows = max(ResolutionY, 1.0);
    Position += lerp(
        PlanktonVatOffset(VATPositions, UV1, frameA, rows, VATMin, VATMax),
        PlanktonVatOffset(VATPositions, UV1, frameB, rows, VATMin, VATMax),
        saturate(frame - frameA));

#elif defined(_ANIMATION_MODE_PULSE)
    float beat = sin(PLANKTON_TWO_PI * frac(Time * Speed * Frequency + phase));
    Position += NormalOS * (Amplitude * beat / objectScale);

#else
    float sine, cosine;
    sincos(PLANKTON_TWO_PI * frac(Time * Speed * Frequency + phase), sine, cosine);
    float along = UV1.x * 2.0 - 1.0; // -1 and 1 at the ends of the body

    // Small twist around the body: the ends turn in opposite directions.
    float3 axis = BodyAxis / max(length(BodyAxis), 0.00001);
    Position += cross(axis, PositionOS) * (Twist * along * cosine);

    // C-shaped bend plus a weaker S-shaped one out of step, so it never stops flat.
    float bend = (along * along - 0.333) * sine + 0.35 * sin(along * 3.14159265) * cosine;
    float3 bendAxis = abs(axis.z) > 0.7072 ? float3(0, 1, 0) : float3(0, 0, 1);
    Position += bendAxis * (Amplitude * bend / objectScale);
#endif

    Position *= saturate(FadeAlpha);
#endif
}

#endif
