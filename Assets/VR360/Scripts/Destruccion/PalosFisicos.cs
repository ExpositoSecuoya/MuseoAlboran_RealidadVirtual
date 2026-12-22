using System;
using UnityEngine;
using Object = UnityEngine.Object;

namespace VR360
{
    /// <summary>
    /// Caída de los palos. Los 480 palos se dibujan con una sola malla; aquí se calcula la pose de cada uno
    /// y se le presta un cuerpo físico invisible solo mientras cae. Los cuerpos, el suelo y las manos se crean
    /// una vez y se reutilizan, así que durante la destrucción no se reserva memoria.
    /// </summary>
    public class PalosFisicos
    {
        /// <summary>Ajustes de la caída, editables en el Inspector de la esfera.</summary>
        [Serializable]
        public class Ajustes
        {
            [Tooltip("Palos que pueden caer a la vez. Al llegar al límite, los más antiguos se encogen antes. Se lee al arrancar.")]
            [Range(10, 300)] public int maximo = 150;

            [Tooltip("Velocidad máxima en m/s hacia los lados y hacia arriba, para que ningún palo salga disparado a la cara. La caída no se limita.")]
            [Min(0.1f)] public float velocidadMaxima = 1.5f;

            [Tooltip("Impulso inicial hacia fuera de la esfera, en m/s.")]
            [Min(0f)] public float velocidadSalida = 0.25f;

            [Tooltip("Giro inicial máximo, en grados por segundo.")]
            [Min(0f)] public float giroInicial = 90f;

            [Tooltip("Segundos en el suelo antes de encoger: mínimo y máximo.")]
            public Vector2 reposo = new Vector2(2f, 3f);

            [Tooltip("Segundos que tarda un palo en encoger hasta desaparecer.")]
            [Min(0.05f)] public float duracionEncoger = 0.4f;

            [Tooltip("Largo del colisionador respecto al palo, para que no choquen al nacer.")]
            [Range(0.5f, 1f)] public float largoColisionador = 0.9f;

            [Tooltip("Los palos chocan entre sí. Más realista y más caro.")]
            public bool colisionEntrePalos = false;

            [Tooltip("Capa de física de los palos.")]
            [Range(0, 31)] public int capaPalos = 28;

            [Tooltip("Capa de física del suelo invisible y de las manos.")]
            [Range(0, 31)] public int capaManosYSuelo = 29;
        }

        private enum EstadoPalo : byte { Entero, EnCola, Cayendo, EncogiendoSinCuerpo, Desaparecido }

        private const float MasaPalo = 0.05f;
        private const float VidaMaxima = 10f;
        private const float EsperaMaximaCola = 0.35f;
        private const float RadioMano = 0.025f;
        private const float MargenSuelo = 0.03f;

        /// <summary>xyz: centro en el mundo. w: 0 si el palo está en su sitio; si no, 1 + escala.</summary>
        public readonly Vector4[] PoseA = new Vector4[HexagonDestroyData.NumeroPalos];

        /// <summary>xyz: giro desde la pose original (cuaternión con w positivo). w: peso del latido.</summary>
        public readonly Vector4[] PoseB = new Vector4[HexagonDestroyData.NumeroPalos];

        /// <summary>True si alguna pose ha cambiado y hay que volver a enviarlas al shader.</summary>
        public bool Cambiado;

        /// <summary>Un palo toca el suelo: su posición.</summary>
        public event Action<Vector3> OnPaloEnSuelo;

        public int CuerposActivos { get; private set; }
        public int Desaparecidos { get; private set; }
        public int TotalCuerpos => _cuerpos.Length;

        private readonly HexagonDestroyData _datos;
        private readonly Ajustes _ajustes;
        private readonly Transform _malla;
        private readonly GameObject _raiz;

        private readonly EstadoPalo[] _estado = new EstadoPalo[HexagonDestroyData.NumeroPalos];
        private readonly float[] _momento = new float[HexagonDestroyData.NumeroPalos];
        private readonly int[] _cola = new int[HexagonDestroyData.NumeroPalos];
        private int _colaInicio;
        private int _colaTotal;
        private int _encogiendoSinCuerpo;

        private readonly Rigidbody[] _cuerpos;
        private readonly BoxCollider[] _cajas;
        private readonly int[] _palo;
        private readonly Quaternion[] _rotacionInicialInversa;
        private readonly float[] _nacimiento;
        private readonly float[] _finReposo;
        private readonly float[] _inicioEncoger;
        private readonly float[] _medioLargo;
        private readonly int[] _libres;
        private int _numeroLibres;

        private readonly BoxCollider _suelo;
        private readonly Rigidbody[] _manos;
        private readonly bool[] _manoActiva;
        private readonly PhysicsMaterial _material;
        private bool _colisionAplicada;

        public PalosFisicos(HexagonDestroyData datos, Ajustes ajustes, Transform malla, Transform raiz, int numeroManos)
        {
            _datos = datos;
            _ajustes = ajustes;
            _malla = malla;
            _raiz = raiz.gameObject;

            _material = new PhysicsMaterial("PM_Hexagon_Destroy")
            {
                dynamicFriction = 0.6f, staticFriction = 0.7f, bounciness = 0.15f,
                bounceCombine = PhysicsMaterialCombine.Maximum
            };

            int total = ajustes.maximo;
            _cuerpos = new Rigidbody[total];
            _cajas = new BoxCollider[total];
            _palo = new int[total];
            _rotacionInicialInversa = new Quaternion[total];
            _nacimiento = new float[total];
            _finReposo = new float[total];
            _inicioEncoger = new float[total];
            _medioLargo = new float[total];
            _libres = new int[total];

            for (int i = 0; i < total; i++)
            {
                GameObject objeto = CrearObjeto("Palo_" + i, ajustes.capaPalos);
                BoxCollider caja = objeto.AddComponent<BoxCollider>();
                caja.sharedMaterial = _material;
                caja.contactOffset = 0.003f;
                Rigidbody cuerpo = objeto.AddComponent<Rigidbody>();
                cuerpo.mass = MasaPalo;
                cuerpo.interpolation = RigidbodyInterpolation.Interpolate;
                cuerpo.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
                cuerpo.maxDepenetrationVelocity = 1f;
                cuerpo.maxAngularVelocity = 12f;
                cuerpo.angularDamping = 0.3f;
                objeto.SetActive(false);
                _cuerpos[i] = cuerpo;
                _cajas[i] = caja;
                _palo[i] = -1;
            }

            // Suelo grueso, para que ningún palo lo atraviese al caer.
            _suelo = CrearObjeto("Suelo", ajustes.capaManosYSuelo).AddComponent<BoxCollider>();
            _suelo.size = new Vector3(20f, 1f, 20f);
            _suelo.sharedMaterial = _material;
            ExcluirCapas(_suelo, 1 << ajustes.capaPalos);

            _manos = new Rigidbody[numeroManos];
            _manoActiva = new bool[numeroManos];
            for (int i = 0; i < numeroManos; i++)
            {
                GameObject objeto = CrearObjeto("Mano_" + i, ajustes.capaManosYSuelo);
                SphereCollider esfera = objeto.AddComponent<SphereCollider>();
                esfera.radius = RadioMano;
                esfera.sharedMaterial = _material;
                ExcluirCapas(esfera, 1 << ajustes.capaPalos);
                Rigidbody cuerpo = objeto.AddComponent<Rigidbody>();
                cuerpo.isKinematic = true;
                cuerpo.useGravity = false;
                objeto.SetActive(false);
                _manos[i] = cuerpo;
            }

            AplicarColisionEntrePalos();
            Reiniciar();
        }

        private GameObject CrearObjeto(string nombre, int capa)
        {
            var objeto = new GameObject(nombre) { layer = capa };
            objeto.transform.SetParent(_raiz.transform, false);
            return objeto;
        }

        // Cada colisionador solo choca con las capas indicadas, sin tocar la matriz de colisiones del proyecto.
        private static void ExcluirCapas(Collider colisionador, int capasQueChocan)
        {
            colisionador.layerOverridePriority = 1;
            colisionador.includeLayers = capasQueChocan;
            colisionador.excludeLayers = ~capasQueChocan;
        }

        private void AplicarColisionEntrePalos()
        {
            _colisionAplicada = _ajustes.colisionEntrePalos;
            int capas = 1 << _ajustes.capaManosYSuelo;
            if (_colisionAplicada)
                capas |= 1 << _ajustes.capaPalos;
            foreach (BoxCollider caja in _cajas)
                ExcluirCapas(caja, capas);
        }

        /// <summary>Devuelve todos los palos a su sitio y todos los cuerpos a la reserva.</summary>
        public void Reiniciar()
        {
            // Al cerrar la escena, los cuerpos pueden destruirse antes que la esfera.
            if (_raiz == null)
                return;

            _numeroLibres = 0;
            for (int i = _cuerpos.Length - 1; i >= 0; i--)
            {
                if (_palo[i] >= 0)
                    _cuerpos[i].gameObject.SetActive(false);
                _palo[i] = -1;
                _libres[_numeroLibres++] = i;
            }

            for (int i = 0; i < _manos.Length; i++)
            {
                _manos[i].gameObject.SetActive(false);
                _manoActiva[i] = false;
            }

            Array.Clear(PoseA, 0, PoseA.Length);
            Array.Clear(PoseB, 0, PoseB.Length);
            Array.Clear(_estado, 0, _estado.Length);
            _colaInicio = _colaTotal = _encogiendoSinCuerpo = 0;
            CuerposActivos = Desaparecidos = 0;
            Cambiado = true;
        }

        /// <summary>El palo pierde su segundo hexágono: cae en cuanto haya un cuerpo libre.</summary>
        public void Soltar(int palo, float ahora)
        {
            if (_estado[palo] != EstadoPalo.Entero)
                return;

            _estado[palo] = EstadoPalo.EnCola;
            _momento[palo] = ahora;
            _cola[(_colaInicio + _colaTotal++) % _cola.Length] = palo;
        }

        /// <summary>Quita el palo sin animación, como si hubiera caído hace rato.</summary>
        public void Quitar(int palo)
        {
            if (_estado[palo] != EstadoPalo.Entero)
                return;

            _estado[palo] = EstadoPalo.Desaparecido;
            Desaparecidos++;
            PoseA[palo] = new Vector4(0f, 0f, 0f, 1f);
            Cambiado = true;
        }

        /// <summary>Una vez por frame: reparte cuerpos, los retira y copia sus poses.</summary>
        public void Actualizar(float ahora, float alturaSuelo, Vector3 centroEsfera)
        {
            if (_colisionAplicada != _ajustes.colisionEntrePalos)
                AplicarColisionEntrePalos();

            Vector3 centroSuelo = new Vector3(centroEsfera.x, alturaSuelo - 0.5f, centroEsfera.z);
            if (_suelo.transform.position != centroSuelo)
                _suelo.transform.position = centroSuelo;

            if (_colaTotal > 0)
                AtenderCola(ahora, centroEsfera);
            if (CuerposActivos > 0)
                ActualizarCuerpos(ahora, alturaSuelo);
            if (_encogiendoSinCuerpo > 0)
                EncogerSinCuerpo(ahora);
        }

        private void AtenderCola(float ahora, Vector3 centroEsfera)
        {
            while (_colaTotal > 0 && _numeroLibres > 0)
                Lanzar(SacarDeCola(), ahora, centroEsfera);

            // Sin cuerpos libres: se jubila antes de tiempo a tantos antiguos como palos esperan.
            int faltan = _colaTotal;
            for (int i = 0; i < _cuerpos.Length && faltan > 0; i++)
                if (_palo[i] >= 0 && _inicioEncoger[i] >= 0f)
                    faltan--;
            for (; faltan > 0; faltan--)
                if (!EncogerMasAntiguo(ahora))
                    break;

            // El que lleva demasiado esperando encoge en su sitio, para no quedarse flotando.
            while (_colaTotal > 0 && ahora - _momento[_cola[_colaInicio]] > EsperaMaximaCola)
            {
                int palo = SacarDeCola();
                _estado[palo] = EstadoPalo.EncogiendoSinCuerpo;
                _momento[palo] = ahora;
                _encogiendoSinCuerpo++;
            }
        }

        private int SacarDeCola()
        {
            int palo = _cola[_colaInicio];
            _colaInicio = (_colaInicio + 1) % _cola.Length;
            _colaTotal--;
            return palo;
        }

        private bool EncogerMasAntiguo(float ahora)
        {
            int antiguo = -1;
            for (int i = 0; i < _cuerpos.Length; i++)
                if (_palo[i] >= 0 && _inicioEncoger[i] < 0f && (antiguo < 0 || _nacimiento[i] < _nacimiento[antiguo]))
                    antiguo = i;
            if (antiguo < 0)
                return false;

            _inicioEncoger[antiguo] = ahora;
            return true;
        }

        private void Lanzar(int palo, float ahora, Vector3 centroEsfera)
        {
            int i = _libres[--_numeroLibres];
            CuerposActivos++;
            _estado[palo] = EstadoPalo.Cayendo;

            ref readonly HexagonDestroyData.Palo datos = ref _datos.palos[palo];
            Vector3 escala = _malla.lossyScale;
            float factor = (Mathf.Abs(escala.x) + Mathf.Abs(escala.y) + Mathf.Abs(escala.z)) / 3f;
            Vector3 posicion = _malla.TransformPoint(datos.centro);
            Quaternion rotacion = _malla.rotation * datos.rotacion;
            Vector3 tamano = datos.tamano * factor;
            tamano.z *= _ajustes.largoColisionador;

            _palo[i] = palo;
            _nacimiento[i] = ahora;
            _finReposo[i] = -1f;
            _inicioEncoger[i] = -1f;
            _medioLargo[i] = tamano.z * 0.5f;
            _rotacionInicialInversa[i] = Quaternion.Inverse(rotacion);
            _cajas[i].size = tamano;

            Rigidbody cuerpo = _cuerpos[i];
            cuerpo.transform.SetPositionAndRotation(posicion, rotacion);
            cuerpo.gameObject.SetActive(true);
            cuerpo.position = posicion;
            cuerpo.rotation = rotacion;
            cuerpo.linearVelocity = (posicion - centroEsfera).normalized * (_ajustes.velocidadSalida * UnityEngine.Random.Range(0.6f, 1.2f));
            cuerpo.angularVelocity = UnityEngine.Random.insideUnitSphere * (_ajustes.giroInicial * Mathf.Deg2Rad);
        }

        private void ActualizarCuerpos(float ahora, float alturaSuelo)
        {
            for (int i = 0; i < _cuerpos.Length; i++)
            {
                int palo = _palo[i];
                if (palo < 0)
                    continue;

                _cuerpos[i].transform.GetPositionAndRotation(out Vector3 posicion, out Quaternion rotacion);

                if (_finReposo[i] < 0f)
                {
                    float alcance = Mathf.Abs((rotacion * Vector3.forward).y) * _medioLargo[i];
                    if (posicion.y - alcance < alturaSuelo + MargenSuelo)
                    {
                        _finReposo[i] = ahora + UnityEngine.Random.Range(_ajustes.reposo.x, _ajustes.reposo.y);
                        OnPaloEnSuelo?.Invoke(posicion);
                    }
                }

                if (_inicioEncoger[i] < 0f && (ahora - _nacimiento[i] > VidaMaxima || (_finReposo[i] >= 0f && ahora > _finReposo[i])))
                    _inicioEncoger[i] = ahora;

                float escala = _inicioEncoger[i] < 0f ? 1f : 1f - (ahora - _inicioEncoger[i]) / _ajustes.duracionEncoger;
                if (escala <= 0f)
                {
                    escala = 0f;
                    _cuerpos[i].gameObject.SetActive(false);
                    _palo[i] = -1;
                    _libres[_numeroLibres++] = i;
                    CuerposActivos--;
                    Desaparecidos++;
                    _estado[palo] = EstadoPalo.Desaparecido;
                }

                Quaternion giro = rotacion * _rotacionInicialInversa[i];
                float signo = giro.w < 0f ? -1f : 1f;
                float latido = Mathf.Clamp01(1f - (ahora - _nacimiento[i]) / 0.3f);
                PoseA[palo] = new Vector4(posicion.x, posicion.y, posicion.z, 1f + escala);
                PoseB[palo] = new Vector4(giro.x * signo, giro.y * signo, giro.z * signo, latido);
                Cambiado = true;
            }
        }

        private void EncogerSinCuerpo(float ahora)
        {
            for (int palo = 0; palo < _estado.Length; palo++)
            {
                if (_estado[palo] != EstadoPalo.EncogiendoSinCuerpo)
                    continue;

                float escala = Mathf.Max(0f, 1f - (ahora - _momento[palo]) / _ajustes.duracionEncoger);
                Vector3 posicion = _malla.TransformPoint(_datos.palos[palo].centro);
                PoseA[palo] = new Vector4(posicion.x, posicion.y, posicion.z, 1f + escala);
                PoseB[palo] = new Vector4(0f, 0f, 0f, 1f);
                Cambiado = true;
                if (escala > 0f)
                    continue;

                _estado[palo] = EstadoPalo.Desaparecido;
                _encogiendoSinCuerpo--;
                Desaparecidos++;
            }
        }

        /// <summary>En cada paso de física: mueve las manos y limita la velocidad de los palos.</summary>
        public void ActualizarFisica(PuntosMano puntos)
        {
            for (int i = 0; i < _manos.Length; i++)
            {
                bool activa = CuerposActivos > 0 && puntos.Activo[i];
                if (activa != _manoActiva[i])
                {
                    // Al aparecer se coloca directamente: con MovePosition barrería todo el camino.
                    _manos[i].transform.position = puntos.Posicion[i];
                    _manos[i].gameObject.SetActive(activa);
                    _manoActiva[i] = activa;
                }
                else if (activa)
                {
                    _manos[i].MovePosition(puntos.Posicion[i]);
                }
            }

            if (CuerposActivos == 0)
                return;

            float limite = _ajustes.velocidadMaxima;
            for (int i = 0; i < _cuerpos.Length; i++)
            {
                if (_palo[i] < 0 || _cuerpos[i].IsSleeping())
                    continue;

                Vector3 velocidad = _cuerpos[i].linearVelocity;
                float lateral = Mathf.Sqrt(velocidad.x * velocidad.x + velocidad.z * velocidad.z);
                if (lateral <= limite && velocidad.y <= limite)
                    continue;

                float factor = lateral > limite ? limite / lateral : 1f;
                _cuerpos[i].linearVelocity = new Vector3(velocidad.x * factor, Mathf.Min(velocidad.y, limite), velocidad.z * factor);
            }
        }

        /// <summary>Destruye los objetos creados.</summary>
        public void Liberar()
        {
            if (_raiz != null)
                Object.Destroy(_raiz);
            Object.Destroy(_material);
        }
    }
}
