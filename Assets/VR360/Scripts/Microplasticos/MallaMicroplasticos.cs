using System.Collections.Generic;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Rendering;

namespace VR360
{
    /// <summary>
    /// Malla única con un plano por partícula y una submalla por material. A cada partícula le toca un material
    /// al azar y un color de vértice al azar, el mismo en sus cuatro vértices. UV1.x es su índice.
    /// </summary>
    public static class MallaMicroplasticos
    {
        [StructLayout(LayoutKind.Sequential)]
        private struct Vertice
        {
            public Vector3 posicion;
            public Vector3 normal;
            public uint tangente;
            public Color32 color;
            public Vector2 uv;
            public Vector2 indice;
        }

        // (1, 0, 0, -1) en SNorm8, como el plano de Unity: la cara delantera mira a -Z.
        private const uint Tangente = 0x8100007F;

        private static readonly Vector2[] Esquinas =
        {
            new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0f)
        };

        public static Mesh Crear(int particulas, int materiales, int semilla)
        {
            var azar = new System.Random(semilla);
            var porMaterial = new List<int>[materiales];
            for (int m = 0; m < materiales; m++)
                porMaterial[m] = new List<int>(particulas / materiales + 1);
            for (int i = 0; i < particulas; i++)
                porMaterial[azar.Next(materiales)].Add(i);

            var vertices = new Vertice[particulas * 4];
            var indices = new int[particulas * 6];
            var submallas = new SubMeshDescriptor[materiales];
            int plano = 0;
            for (int m = 0; m < materiales; m++)
            {
                submallas[m] = new SubMeshDescriptor(plano * 6, porMaterial[m].Count * 6);
                foreach (int particula in porMaterial[m])
                {
                    var color = new Color32((byte)azar.Next(256), (byte)azar.Next(256), (byte)azar.Next(256), 255);
                    int v = plano * 4;
                    for (int e = 0; e < 4; e++)
                    {
                        vertices[v + e] = new Vertice
                        {
                            posicion = new Vector3(Esquinas[e].x - 0.5f, Esquinas[e].y - 0.5f, 0f),
                            normal = Vector3.back,
                            tangente = Tangente,
                            color = color,
                            uv = Esquinas[e],
                            indice = new Vector2(particula, 0f)
                        };
                    }

                    int t = plano * 6;
                    indices[t] = v;
                    indices[t + 1] = v + 1;
                    indices[t + 2] = v + 2;
                    indices[t + 3] = v;
                    indices[t + 4] = v + 2;
                    indices[t + 5] = v + 3;
                    plano++;
                }
            }

            const MeshUpdateFlags sinComprobar = MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices;
            var malla = new Mesh { name = "Microplasticos", hideFlags = HideFlags.HideAndDontSave };
            malla.SetVertexBufferParams(vertices.Length,
                new VertexAttributeDescriptor(VertexAttribute.Position),
                new VertexAttributeDescriptor(VertexAttribute.Normal),
                new VertexAttributeDescriptor(VertexAttribute.Tangent, VertexAttributeFormat.SNorm8, 4),
                new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.UNorm8, 4),
                new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 2),
                new VertexAttributeDescriptor(VertexAttribute.TexCoord1, VertexAttributeFormat.Float32, 2));
            malla.SetVertexBufferData(vertices, 0, 0, vertices.Length, 0, sinComprobar);
            malla.SetIndexBufferParams(indices.Length, IndexFormat.UInt32);
            malla.SetIndexBufferData(indices, 0, 0, indices.Length, sinComprobar);
            malla.subMeshCount = materiales;
            for (int m = 0; m < materiales; m++)
                malla.SetSubMesh(m, submallas[m], sinComprobar);
            malla.UploadMeshData(true);
            return malla;
        }
    }
}
