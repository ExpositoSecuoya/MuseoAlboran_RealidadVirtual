using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace VR360.EditorTools
{
    /// <summary>
    /// Prepara al importar las dos mallas de la esfera que se destruye y hornea sus datos en
    /// <see cref="HexagonDestroyData"/>. Los FBX no se modifican.
    /// SM_Hexagon_Destroy: UV3 = (índice de hexágono 0-161, 1 si la cara es un corte interior). El identificador
    /// viene de Blender en el quinto mapa de UV, de 1 a 162, y se descarta porque Shader Graph solo lee cuatro.
    /// SM_Hexagon_Sticks: UV1 = (índice de palo, centro X) y UV2 = (centro Y, centro Z).
    /// </summary>
    public class HexagonDestroyPostprocessor : AssetPostprocessor
    {
        public const string RutaDestroy = "Assets/VR360/Models/SM_Hexagon_Destroy.fbx";
        public const string RutaSticks = "Assets/VR360/Models/SM_Hexagon_Sticks.fbx";
        public const string RutaDatos = "Assets/VR360/Data/HexagonDestroyData.asset";

        private const int CanalIdBlender = 4;
        private const int CanalHexagono = 3;
        private const int VerticesPorPalo = 8;

        // Separación máxima entre las dos caras de un corte, relativa al radio de la esfera.
        private const float ToleranciaCorte = 0.0005f;

        public override uint GetVersion() => 1;

        private void OnPostprocessModel(GameObject modelo)
        {
            bool esDestroy = assetPath == RutaDestroy;
            if (!esDestroy && assetPath != RutaSticks)
                return;

            foreach (MeshFilter filtro in modelo.GetComponentsInChildren<MeshFilter>(true))
            {
                if (esDestroy)
                    PrepararTrozos(filtro.sharedMesh);
                else
                    PrepararPalos(filtro.sharedMesh);
            }
        }

        private static void OnPostprocessAllAssets(string[] importados, string[] borrados, string[] movidos, string[] movidosDesde)
        {
            if (Array.IndexOf(importados, RutaDestroy) >= 0 || Array.IndexOf(importados, RutaSticks) >= 0)
                HornearDatos();
        }

        private void PrepararTrozos(Mesh malla)
        {
            var ids = new List<Vector2>();
            malla.GetUVs(CanalIdBlender, ids);
            if (ids.Count != malla.vertexCount)
            {
                context.LogImportWarning($"[VR360] {assetPath}: falta el quinto mapa de UV (Polygon_Wall) con el identificador de hexágono; la destrucción no funcionará.");
                return;
            }

            var hexagono = new int[ids.Count];
            var distintos = new HashSet<int>();
            bool fueraDeRango = false;
            for (int i = 0; i < ids.Count; i++)
            {
                hexagono[i] = Mathf.RoundToInt(ids[i].x) - 1;
                distintos.Add(hexagono[i]);
                fueraDeRango |= hexagono[i] < 0 || hexagono[i] >= HexagonDestroyData.NumeroHexagonos;
            }

            if (distintos.Count != HexagonDestroyData.NumeroHexagonos || fueraDeRango)
                context.LogImportWarning($"[VR360] {assetPath}: hay {distintos.Count} hexágonos distintos y se esperaban {HexagonDestroyData.NumeroHexagonos}, numerados desde 1.");

            Vector3[] vertices = malla.vertices;
            int[] triangulos = malla.triangles;
            bool[] corte = BuscarCortes(vertices, triangulos, hexagono, NumerarTrozos(malla));
            SepararCortes(malla, triangulos, corte, hexagono);
        }

        // Los vértices de un trozo llevan todos el mismo centro horneado (UV1 y UV2.x).
        private static int[] NumerarTrozos(Mesh malla)
        {
            var uv1 = new List<Vector2>();
            var uv2 = new List<Vector2>();
            malla.GetUVs(1, uv1);
            malla.GetUVs(2, uv2);
            var numeros = new Dictionary<Vector3, int>();
            var trozo = new int[uv1.Count];
            for (int i = 0; i < trozo.Length; i++)
            {
                var clave = new Vector3(uv1[i].x, uv1[i].y, uv2[i].x);
                if (!numeros.TryGetValue(clave, out int numero))
                    numeros.Add(clave, numero = numeros.Count);
                trozo[i] = numero;
            }

            return trozo;
        }

        /// <summary>
        /// Una cara es de corte si otro trozo del mismo hexágono tiene una cara opuesta en el mismo sitio.
        /// No se compara con un plano de la losa porque las losas son algo curvas.
        /// </summary>
        private static bool[] BuscarCortes(Vector3[] vertices, int[] triangulos, int[] hexagono, int[] trozo)
        {
            int total = triangulos.Length / 3;
            var corte = new bool[total];
            var puntos = new Vector3[triangulos.Length];
            var normales = new Vector3[total];
            var porHexagono = new Dictionary<int, List<int>>();

            float radio = 0f;
            foreach (Vector3 vertice in vertices)
                radio = Mathf.Max(radio, vertice.magnitude);

            // Se trabaja con la esfera a radio 1: las unidades de la malla son demasiado pequeñas para normalizar.
            for (int i = 0; i < triangulos.Length; i++)
                puntos[i] = vertices[triangulos[i]] / radio;
            for (int t = 0; t < total; t++)
            {
                normales[t] = Normal(puntos[t * 3], puntos[t * 3 + 1], puntos[t * 3 + 2]);
                int h = hexagono[triangulos[t * 3]];
                if (!porHexagono.TryGetValue(h, out List<int> lista))
                    porHexagono.Add(h, lista = new List<int>());
                lista.Add(t);
            }

            for (int t = 0; t < total; t++)
            {
                Vector3 centro = (puntos[t * 3] + puntos[t * 3 + 1] + puntos[t * 3 + 2]) / 3f;
                foreach (int otro in porHexagono[hexagono[triangulos[t * 3]]])
                {
                    if (trozo[triangulos[otro * 3]] == trozo[triangulos[t * 3]] || Vector3.Dot(normales[t], normales[otro]) > -0.98f)
                        continue;
                    if (!Contiene(puntos[otro * 3], puntos[otro * 3 + 1], puntos[otro * 3 + 2], normales[otro], centro))
                        continue;
                    corte[t] = true;
                    break;
                }
            }

            return corte;
        }

        private static Vector3 Normal(Vector3 a, Vector3 b, Vector3 c)
        {
            // Vector3.normalized da cero con vectores muy cortos.
            Vector3 n = Vector3.Cross((b - a) * 100f, (c - a) * 100f);
            return n.magnitude > 0f ? n / n.magnitude : Vector3.zero;
        }

        private static bool Contiene(Vector3 a, Vector3 b, Vector3 c, Vector3 normal, Vector3 punto)
        {
            return Mathf.Abs(Vector3.Dot(punto - a, normal)) < ToleranciaCorte &&
                   Lado(a, b, normal, punto) && Lado(b, c, normal, punto) && Lado(c, a, normal, punto);
        }

        private static bool Lado(Vector3 a, Vector3 b, Vector3 normal, Vector3 punto)
        {
            Vector3 borde = b - a;
            return Vector3.Dot(Vector3.Cross(borde, punto - a), normal) >= -ToleranciaCorte * borde.magnitude;
        }

        /// <summary>Escribe UV3 y duplica los vértices que comparten una cara de corte y una de la superficie.</summary>
        private static void SepararCortes(Mesh malla, int[] triangulos, bool[] corte, int[] hexagono)
        {
            int original = malla.vertexCount;
            var origen = new List<int>(original);
            var marca = new List<int>(original);
            var copia = new Dictionary<int, int>();
            for (int i = 0; i < original; i++)
            {
                origen.Add(i);
                marca.Add(-1);
            }

            for (int i = 0; i < triangulos.Length; i++)
            {
                int vertice = triangulos[i];
                int valor = corte[i / 3] ? 1 : 0;
                if (marca[vertice] < 0)
                {
                    marca[vertice] = valor;
                }
                else if (marca[vertice] != valor)
                {
                    if (!copia.TryGetValue(vertice, out int nuevo))
                    {
                        nuevo = origen.Count;
                        origen.Add(vertice);
                        marca.Add(valor);
                        copia.Add(vertice, nuevo);
                    }

                    triangulos[i] = nuevo;
                }
            }

            Vector3[] vertices = malla.vertices;
            Vector3[] normales = malla.normals;
            Vector4[] tangentes = malla.tangents;
            var uvs = new List<Vector2>[3];
            for (int canal = 0; canal < uvs.Length; canal++)
                malla.GetUVs(canal, uvs[canal] = new List<Vector2>());

            var uvHexagono = new List<Vector2>(origen.Count);
            for (int i = 0; i < origen.Count; i++)
                uvHexagono.Add(new Vector2(hexagono[origen[i]], Mathf.Max(0, marca[i])));

            AlisarCarasGrandes(vertices, normales, triangulos, origen, marca, hexagono);

            Bounds limites = malla.bounds;
            // Sin Clear(): en una malla sin Read/Write, después ya no dejaría escribir nada.
            if (origen.Count > 65535)
                malla.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            malla.SetVertices(Repartir(vertices, origen));
            if (normales.Length == original)
                malla.SetNormals(Repartir(normales, origen));
            if (tangentes.Length == original)
                malla.SetTangents(Repartir(tangentes, origen));
            for (int canal = 0; canal < uvs.Length; canal++)
                if (uvs[canal].Count == original)
                    malla.SetUVs(canal, Repartir(uvs[canal], origen));
            malla.SetUVs(CanalHexagono, uvHexagono);
            malla.SetUVs(CanalIdBlender, (List<Vector2>)null);
            malla.SetTriangles(triangulos, 0);
            malla.bounds = limites;
        }

        /// <summary>
        /// Al fracturar, las normales de las caras exterior e interior de cada hexágono quedan con manchas. Se
        /// les da a todas la normal media de su cara, como en SM_Hexagon_Build, para que el cambio no se note.
        /// </summary>
        private static void AlisarCarasGrandes(Vector3[] vertices, Vector3[] normales, int[] triangulos, List<int> origen, List<int> marca, int[] hexagono)
        {
            if (normales.Length != vertices.Length)
                return;

            var suma = new Dictionary<(int, bool), Vector3>();
            var cara = new Dictionary<int, (int, bool)>();
            var mezclados = new HashSet<int>();
            for (int i = 0; i < triangulos.Length; i += 3)
            {
                if (marca[triangulos[i]] == 1)
                    continue;

                int a = origen[triangulos[i]], b = origen[triangulos[i + 1]], c = origen[triangulos[i + 2]];
                Vector3 centro = (vertices[a] + vertices[b] + vertices[c]) * 100f;
                Vector3 normal = Vector3.Cross((vertices[b] - vertices[a]) * 100f, (vertices[c] - vertices[a]) * 100f);
                float radial = Vector3.Dot(normal, centro) / Mathf.Max(1e-12f, normal.magnitude * centro.magnitude);
                bool esGrande = Mathf.Abs(radial) > 0.8f;
                var clave = (hexagono[a], radial > 0f);
                if (esGrande)
                    suma[clave] = suma.TryGetValue(clave, out Vector3 previa) ? previa + normal : normal;

                for (int k = 0; k < 3; k++)
                {
                    int vertice = origen[triangulos[i + k]];
                    if (!esGrande || (cara.TryGetValue(vertice, out var otra) && otra != clave))
                        mezclados.Add(vertice);
                    else
                        cara[vertice] = clave;
                }
            }

            foreach (KeyValuePair<int, (int, bool)> par in cara)
                if (!mezclados.Contains(par.Key))
                    normales[par.Key] = suma[par.Value] / suma[par.Value].magnitude;
        }

        private static List<T> Repartir<T>(IList<T> valores, List<int> origen)
        {
            var salida = new List<T>(origen.Count);
            foreach (int i in origen)
                salida.Add(valores[i]);
            return salida;
        }

        private void PrepararPalos(Mesh malla)
        {
            Vector3[] vertices = malla.vertices;
            int[] isla = BuscarIslas(vertices, malla.triangles, out int total);
            if (total != HexagonDestroyData.NumeroPalos)
                context.LogImportWarning($"[VR360] {assetPath}: hay {total} palos y se esperaban {HexagonDestroyData.NumeroPalos}.");

            var esquinas = new HashSet<Vector3>[total];
            for (int i = 0; i < vertices.Length; i++)
                (esquinas[isla[i]] ??= new HashSet<Vector3>()).Add(vertices[i]);

            var centros = new Vector3[total];
            for (int i = 0; i < total; i++)
            {
                if (esquinas[i].Count != VerticesPorPalo)
                    context.LogImportWarning($"[VR360] {assetPath}: el palo {i} tiene {esquinas[i].Count} vértices y se esperaban {VerticesPorPalo}.");
                foreach (Vector3 esquina in esquinas[i])
                    centros[i] += esquina / esquinas[i].Count;
            }

            var uv1 = new List<Vector2>(vertices.Length);
            var uv2 = new List<Vector2>(vertices.Length);
            for (int i = 0; i < vertices.Length; i++)
            {
                Vector3 centro = centros[isla[i]];
                uv1.Add(new Vector2(isla[i], centro.x));
                uv2.Add(new Vector2(centro.y, centro.z));
            }

            malla.SetUVs(1, uv1);
            malla.SetUVs(2, uv2);
        }

        /// <summary>Número de isla de cada vértice, uniendo los que comparten posición o triángulo.</summary>
        private static int[] BuscarIslas(Vector3[] vertices, int[] triangulos, out int total)
        {
            var padre = new int[vertices.Length];
            for (int i = 0; i < padre.Length; i++)
                padre[i] = i;

            int Raiz(int i)
            {
                while (padre[i] != i)
                    i = padre[i] = padre[padre[i]];
                return i;
            }

            var primero = new Dictionary<Vector3, int>();
            for (int i = 0; i < vertices.Length; i++)
                if (!primero.TryAdd(vertices[i], i))
                    padre[Raiz(i)] = Raiz(primero[vertices[i]]);
            for (int i = 0; i < triangulos.Length; i += 3)
            {
                padre[Raiz(triangulos[i + 1])] = Raiz(triangulos[i]);
                padre[Raiz(triangulos[i + 2])] = Raiz(triangulos[i]);
            }

            var numeros = new Dictionary<int, int>();
            var isla = new int[vertices.Length];
            for (int i = 0; i < isla.Length; i++)
            {
                int raiz = Raiz(i);
                if (!numeros.TryGetValue(raiz, out int numero))
                    numeros.Add(raiz, numero = numeros.Count);
                isla[i] = numero;
            }

            total = numeros.Count;
            return isla;
        }

        [MenuItem("VR360/Hexágonos/Regenerar datos de destrucción")]
        public static void HornearDatos()
        {
            Mesh trozos = CargarMalla(RutaDestroy);
            Mesh palos = CargarMalla(RutaSticks);
            if (trozos == null || palos == null)
                return;

            var uvHexagono = new List<Vector2>();
            trozos.GetUVs(CanalHexagono, uvHexagono);
            var uvPalo = new List<Vector2>();
            palos.GetUVs(1, uvPalo);
            if (uvHexagono.Count != trozos.vertexCount || uvPalo.Count != palos.vertexCount)
            {
                Debug.LogWarning("[VR360] Las mallas de destrucción no tienen los UV preparados; vuelve a importarlas.");
                return;
            }

            HexagonDestroyData datos = AssetDatabase.LoadAssetAtPath<HexagonDestroyData>(RutaDatos);
            bool nuevo = datos == null;
            if (nuevo)
                datos = ScriptableObject.CreateInstance<HexagonDestroyData>();

            string antes = EditorJsonUtility.ToJson(datos);
            HornearCentros(datos, trozos, uvHexagono);
            HornearPalos(datos, palos, uvPalo);
            HornearVecinos(datos);

            if (nuevo)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(RutaDatos));
                AssetDatabase.CreateAsset(datos, RutaDatos);
            }
            else if (EditorJsonUtility.ToJson(datos) != antes)
            {
                EditorUtility.SetDirty(datos);
                AssetDatabase.SaveAssetIfDirty(datos);
            }
        }

        private static Mesh CargarMalla(string ruta)
        {
            foreach (UnityEngine.Object objeto in AssetDatabase.LoadAllAssetsAtPath(ruta))
                if (objeto is Mesh malla)
                    return malla;
            return null;
        }

        // Centro de cada hexágono: media de sus caras de superficie, ponderada por área.
        private static void HornearCentros(HexagonDestroyData datos, Mesh malla, List<Vector2> uvHexagono)
        {
            Vector3[] vertices = malla.vertices;
            int[] triangulos = malla.triangles;
            var suma = new Vector3[HexagonDestroyData.NumeroHexagonos];
            var area = new float[HexagonDestroyData.NumeroHexagonos];
            for (int i = 0; i < triangulos.Length; i += 3)
            {
                Vector2 uv = uvHexagono[triangulos[i]];
                int hexagono = Mathf.RoundToInt(uv.x);
                if (uv.y > 0.5f || hexagono < 0 || hexagono >= suma.Length)
                    continue;

                Vector3 a = vertices[triangulos[i]] * 100f;
                Vector3 b = vertices[triangulos[i + 1]] * 100f;
                Vector3 c = vertices[triangulos[i + 2]] * 100f;
                float peso = Vector3.Cross(b - a, c - a).magnitude;
                suma[hexagono] += (a + b + c) / 3f * peso;
                area[hexagono] += peso;
            }

            datos.centros = new Vector3[suma.Length];
            for (int i = 0; i < suma.Length; i++)
                datos.centros[i] = area[i] > 0f ? suma[i] / area[i] / 100f : Vector3.zero;

            float menor = float.MaxValue;
            float mayor = 0f;
            foreach (Vector3 vertice in vertices)
            {
                menor = Mathf.Min(menor, vertice.magnitude);
                mayor = Mathf.Max(mayor, vertice.magnitude);
            }

            datos.radioEsfera = (menor + mayor) * 0.5f;
            datos.semigrosor = (mayor - menor) * 0.5f;
        }

        private static void HornearPalos(HexagonDestroyData datos, Mesh malla, List<Vector2> uvPalo)
        {
            Vector3[] vertices = malla.vertices;
            int total = 0;
            foreach (Vector2 uv in uvPalo)
                total = Mathf.Max(total, Mathf.RoundToInt(uv.x) + 1);

            var esquinas = new HashSet<Vector3>[total];
            for (int i = 0; i < vertices.Length; i++)
                (esquinas[Mathf.RoundToInt(uvPalo[i].x)] ??= new HashSet<Vector3>()).Add(vertices[i] * 100f);

            datos.palos = new HexagonDestroyData.Palo[total];
            for (int i = 0; i < total; i++)
            {
                HexagonDestroyData.Palo palo = MedirPalo(new List<Vector3>(esquinas[i]));
                BuscarDosMasCercanos(datos.centros, palo.centro, out palo.hexagonoA, out palo.hexagonoB);
                datos.palos[i] = palo;
            }
        }

        // Los puntos llegan multiplicados por 100 para trabajar con tamaños cómodos.
        private static HexagonDestroyData.Palo MedirPalo(List<Vector3> puntos)
        {
            Vector3 centro = Vector3.zero;
            foreach (Vector3 punto in puntos)
                centro += punto / puntos.Count;

            // Eje largo: dirección de máxima varianza, por iteración de potencias.
            Vector3 eje = puntos[0] - centro;
            for (int k = 0; k < 40; k++)
            {
                Vector3 siguiente = Vector3.zero;
                foreach (Vector3 punto in puntos)
                    siguiente += (punto - centro) * Vector3.Dot(punto - centro, eje);
                eje = siguiente.normalized;
            }

            Quaternion rotacion = Quaternion.LookRotation(eje, centro.normalized);
            Quaternion inversa = Quaternion.Inverse(rotacion);
            Vector3 medio = Vector3.zero;
            foreach (Vector3 punto in puntos)
            {
                Vector3 local = inversa * (punto - centro);
                medio = Vector3.Max(medio, new Vector3(Mathf.Abs(local.x), Mathf.Abs(local.y), Mathf.Abs(local.z)));
            }

            return new HexagonDestroyData.Palo { centro = centro / 100f, rotacion = rotacion, tamano = medio * 2f / 100f };
        }

        private static void BuscarDosMasCercanos(Vector3[] centros, Vector3 punto, out int primero, out int segundo)
        {
            primero = segundo = 0;
            float d1 = float.MaxValue, d2 = float.MaxValue;
            for (int i = 0; i < centros.Length; i++)
            {
                float d = ((centros[i] - punto) * 100f).sqrMagnitude;
                if (d < d1)
                {
                    (d2, segundo) = (d1, primero);
                    (d1, primero) = (d, i);
                }
                else if (d < d2)
                {
                    (d2, segundo) = (d, i);
                }
            }
        }

        // Dos hexágonos son vecinos si comparten un palo.
        private static void HornearVecinos(HexagonDestroyData datos)
        {
            int total = datos.centros.Length;
            var listas = new SortedSet<int>[total];
            for (int i = 0; i < total; i++)
                listas[i] = new SortedSet<int>();

            float suma = 0f;
            foreach (HexagonDestroyData.Palo palo in datos.palos)
            {
                listas[palo.hexagonoA].Add(palo.hexagonoB);
                listas[palo.hexagonoB].Add(palo.hexagonoA);
                suma += Vector3.Distance(datos.centros[palo.hexagonoA], datos.centros[palo.hexagonoB]);
            }

            datos.radioHexagono = datos.palos.Length > 0 ? suma / datos.palos.Length * 0.5f : 0f;
            datos.inicioVecinos = new int[total + 1];
            var vecinos = new List<int>();
            for (int i = 0; i < total; i++)
            {
                if (listas[i].Count < 5 || listas[i].Count > 6)
                    Debug.LogWarning($"[VR360] El hexágono {i} tiene {listas[i].Count} vecinos y se esperaban 5 o 6; revisa los palos.");
                vecinos.AddRange(listas[i]);
                datos.inicioVecinos[i + 1] = vecinos.Count;
            }

            datos.vecinos = vecinos.ToArray();
        }
    }
}
