using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace VR360
{
    /// <summary>
    /// Muestra la entrada SRT activa según el tiempo del vídeo, con la caja fijada a la cabeza
    /// con un ligero retraso y debajo del centro de la vista.
    /// </summary>
    public class SubtitleController : MonoBehaviour
    {
        // Retroceso mínimo del reloj, en segundos, que se trata como un salto de tiempo.
        private const double SaltoAtras = 0.25d;

        [Tooltip("Agrupa la caja para los fundidos.")]
        [SerializeField] private CanvasGroup grupo;

        [Tooltip("Caja de fondo que se ajusta al texto.")]
        [SerializeField] private RectTransform caja;

        [Tooltip("Imagen de fondo de la caja.")]
        [SerializeField] private Image fondo;

        [Tooltip("Layout con el margen de la caja.")]
        [SerializeField] private VerticalLayoutGroup layoutCaja;

        [Tooltip("Texto del subtítulo.")]
        [SerializeField] private TMP_Text texto;

        [Tooltip("Limita el ancho del texto para que pase a la línea siguiente.")]
        [SerializeField] private LayoutElement layoutTexto;

        private readonly Dictionary<string, List<EntradaSubtitulo>> _cache = new Dictionary<string, List<EntradaSubtitulo>>();
        private SceneManager _sm;
        private SubtitleStyle _estilo;
        private Transform _rig;
        private List<EntradaSubtitulo> _entradas = new List<EntradaSubtitulo>();
        private int _indice = -1;
        private int _indiceMostrado = -1;
        private double _ultimoTiempo;

        // Bajo la pompa: 0 = siguiendo a la cabeza, 1 = debajo de la pompa.
        private PompaPresentadora _pompa;
        private Vector3 _escalaNormal;
        private float _pesoPompa;
        private bool _mirandoPompa;
        private Vector3 _centroPompa;
        private float _radioPompa;

        public void Inicializar(SceneManager sceneManager)
        {
            _sm = sceneManager;
            _estilo = _sm.estiloSubtitulos;
            _rig = transform.parent;
            _escalaNormal = transform.localScale;
            _pompa = FindFirstObjectByType<PompaPresentadora>();

            _sm.OnIdiomaCambiado += CargarIdioma;
            _sm.OnExperienciaReseteada += ReiniciarIndice;

            AplicarEstilo();
            grupo.alpha = 0f;
            CargarIdioma(_sm.IdiomaActual);
        }

        /// <summary>Vuelve al índice 0. Se llama al completar un bucle o al resetear.</summary>
        public void ReiniciarIndice()
        {
            _indice = -1;
            _indiceMostrado = -1;
            _ultimoTiempo = 0d;
        }

        private void OnDestroy()
        {
            if (_sm == null)
                return;

            _sm.OnIdiomaCambiado -= CargarIdioma;
            _sm.OnExperienciaReseteada -= ReiniciarIndice;
        }

        private void Update()
        {
            if (_sm == null)
                return;

            double tiempo = _sm.videoController.TiempoActual;
            if (tiempo < _ultimoTiempo - SaltoAtras)
                _indice = BuscarIndiceBinario(tiempo);
            _ultimoTiempo = tiempo;

            // Búsqueda desde el último índice, sin recorrer toda la lista.
            while (_indice + 1 < _entradas.Count && tiempo >= _entradas[_indice + 1].inicio)
                _indice++;

            bool hayEntrada = _indice >= 0 && tiempo < _entradas[_indice].fin;
            if (hayEntrada && _indice != _indiceMostrado)
                MostrarEntrada(_indice);

            // Los subtítulos solo se ven reproduciendo; así quedan ocultos con el panel de idioma visible.
            bool visible = hayEntrada && _sm.SubtitulosActivos && _sm.EstadoActual == Estado.Reproduciendo;
            float paso = _estilo.duracionFundido > 0f ? Time.unscaledDeltaTime / _estilo.duracionFundido : 1f;
            grupo.alpha = Mathf.MoveTowards(grupo.alpha, visible ? 1f : 0f, paso);
        }

        private void LateUpdate()
        {
            if (_sm == null)
                return;

            // Lazy follow: la posición va con la cabeza y la rotación la alcanza con un ligero retraso.
            Transform cabeza = _sm.cabeza;
            float interpolacion = 1f - Mathf.Exp(-_estilo.factorSeguimiento * Time.unscaledDeltaTime);
            _rig.SetPositionAndRotation(cabeza.position, Quaternion.Slerp(_rig.rotation, cabeza.rotation, interpolacion));

            Quaternion inclinacion = Quaternion.Euler(_estilo.anguloBajoMirada, 0f, 0f);
            transform.SetLocalPositionAndRotation(inclinacion * Vector3.forward * _estilo.distancia, inclinacion);

            ColocarBajoLaPompa(cabeza);
        }

        /// <summary>
        /// Mientras se mira a la pompa de la presentadora (entera y en su sitio), lleva los subtítulos justo
        /// debajo de ella, mirando al usuario y con el mismo tamaño aparente. Al dejar de mirarla vuelven
        /// a la posición normal; el cambio es un fundido de posición en los dos sentidos.
        /// </summary>
        private void ColocarBajoLaPompa(Transform cabeza)
        {
            bool enSuSitio = _pompa != null && _estilo.debajoDeLaPompa &&
                             _pompa.EstaEnSuSitio(out _centroPompa, out _radioPompa);

            if (enSuSitio)
            {
                float angulo = Vector3.Angle(cabeza.forward, _centroPompa - cabeza.position);
                _mirandoPompa = angulo < (_mirandoPompa ? _estilo.anguloDejarPompa : _estilo.anguloMirarPompa);
            }
            else
            {
                _mirandoPompa = false;
            }

            float paso = _estilo.duracionCambioPompa > 0f ? Time.unscaledDeltaTime / _estilo.duracionCambioPompa : 1f;
            _pesoPompa = Mathf.MoveTowards(_pesoPompa, _mirandoPompa ? 1f : 0f, paso);
            if (_pesoPompa <= 0f)
            {
                if (transform.localScale != _escalaNormal)
                    transform.localScale = _escalaNormal;
                return;
            }

            // Mismo tamaño aparente que a la distancia normal; la caja cuelga del borde inferior de la pompa.
            float distancia = Mathf.Max(0.2f, Vector3.Distance(cabeza.position, _centroPompa));
            Vector3 escalaPompa = _escalaNormal * (distancia / _estilo.distancia);
            float mitadCaja = caja.rect.height * 0.5f * escalaPompa.y;
            Vector3 posicionPompa = _centroPompa - Vector3.up * (_radioPompa + _estilo.separacionPompa + mitadCaja);
            Quaternion rotacionPompa = Quaternion.LookRotation(posicionPompa - cabeza.position, Vector3.up);

            float t = Mathf.SmoothStep(0f, 1f, _pesoPompa);
            transform.SetPositionAndRotation(
                Vector3.Lerp(transform.position, posicionPompa, t),
                Quaternion.Slerp(transform.rotation, rotacionPompa, t));
            transform.localScale = Vector3.Lerp(_escalaNormal, escalaPompa, t);
        }

        private void CargarIdioma(LanguageEntry entrada)
        {
            _entradas = ObtenerEntradas(entrada);

            if (entrada != null)
            {
                TMP_FontAsset fuente = _sm.idiomas.FuentePara(entrada);
                if (fuente != null)
                    texto.font = fuente;
                texto.isRightToLeftText = entrada.derechaAIzquierda;
                texto.alignment = entrada.derechaAIzquierda ? TextAlignmentOptions.Right : TextAlignmentOptions.Center;
            }

            // Salto de tiempo al cambiar de idioma: el índice se recalcula con búsqueda binaria.
            double tiempo = _sm.videoController.TiempoActual;
            _indice = BuscarIndiceBinario(tiempo);
            _indiceMostrado = -1;
            _ultimoTiempo = tiempo;
        }

        private List<EntradaSubtitulo> ObtenerEntradas(LanguageEntry entrada)
        {
            if (entrada == null || entrada.subtitulos == null)
                return new List<EntradaSubtitulo>();

            if (!_cache.TryGetValue(entrada.codigo, out List<EntradaSubtitulo> entradas))
            {
                entradas = SrtParser.Parsear(entrada.subtitulos.text);
                if (entrada.derechaAIzquierda)
                {
                    for (int i = 0; i < entradas.Count; i++)
                    {
                        EntradaSubtitulo subtitulo = entradas[i];
                        subtitulo.texto = ArabicShaper.Preparar(subtitulo.texto);
                        entradas[i] = subtitulo;
                    }
                }

                _cache[entrada.codigo] = entradas;
            }

            return entradas;
        }

        /// <summary>Devuelve la última entrada que ya ha empezado en ese tiempo, o -1 si ninguna.</summary>
        private int BuscarIndiceBinario(double tiempo)
        {
            int bajo = 0;
            int alto = _entradas.Count - 1;
            int resultado = -1;

            while (bajo <= alto)
            {
                int medio = (bajo + alto) / 2;
                if (_entradas[medio].inicio <= tiempo)
                {
                    resultado = medio;
                    bajo = medio + 1;
                }
                else
                {
                    alto = medio - 1;
                }
            }

            return resultado;
        }

        private void MostrarEntrada(int indice)
        {
            _indiceMostrado = indice;

            string contenido = _entradas[indice].texto;
            texto.text = contenido;
            layoutTexto.preferredWidth = Mathf.Min(texto.GetPreferredValues(contenido).x, _estilo.anchoMaximoTexto);
            LayoutRebuilder.ForceRebuildLayoutImmediate(caja);
        }

        private void AplicarEstilo()
        {
            texto.fontSize = _estilo.tamanoFuente;
            texto.color = _estilo.colorTexto;
            texto.outlineColor = _estilo.colorContorno;
            texto.outlineWidth = _estilo.grosorContorno;
            texto.fontMaterial.SetFloat(ShaderUtilities.ID_FaceDilate, _estilo.engrosamiento);

            Color colorFondo = _estilo.colorFondo;
            colorFondo.a = _estilo.opacidadFondo;
            fondo.color = colorFondo;

            layoutCaja.padding = new RectOffset(
                Mathf.RoundToInt(_estilo.margenHorizontal),
                Mathf.RoundToInt(_estilo.margenHorizontal),
                Mathf.RoundToInt(_estilo.margenVertical),
                Mathf.RoundToInt(_estilo.margenVertical));
        }
    }
}
