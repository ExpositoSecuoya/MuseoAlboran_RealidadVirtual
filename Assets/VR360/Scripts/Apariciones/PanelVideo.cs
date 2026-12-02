using UnityEngine;

namespace VR360
{
    /// <summary>
    /// Panel flotando en 3D con un vídeo con transparencia, por ejemplo una infografía. Al aparecer
    /// crece un poco a la vez que se funde, y mientras está flota levemente.
    /// </summary>
    public class PanelVideo : Aparicion
    {
        [Header("Panel")]
        [Tooltip("Superficie (un quad) que muestra el vídeo. Su tamaño lo pone este script.")]
        [SerializeField] private Transform superficie;

        [Tooltip("Ancho del panel en metros.")]
        [SerializeField, Min(0.05f)] private float ancho = 1.4f;

        [Tooltip("Alto entre ancho de la imagen visible (sin la mitad del alfa). La rellena la herramienta del Editor.")]
        [SerializeField, Min(0.05f)] private float proporcion = 0.695f;

        [Tooltip("Tamaño relativo con el que empieza a aparecer.")]
        [SerializeField, Range(0.5f, 1f)] private float escalaAlAparecer = 0.92f;

        [Tooltip("Metros que sube y baja mientras flota.")]
        [SerializeField, Min(0f)] private float amplitudFlotar = 0.006f;

        [Tooltip("Segundos de cada vaivén.")]
        [SerializeField, Min(0.5f)] private float periodoFlotar = 5f;

        public float Proporcion
        {
            get => proporcion;
            set => proporcion = value;
        }

        protected override void AplicarAparicion(float visible, bool saliendo, bool reproduciendo)
        {
            float suave = Mathf.SmoothStep(0f, 1f, visible);
            float escala = saliendo ? 1f : Mathf.Lerp(escalaAlAparecer, 1f, suave);
            FijarEscala(superficie, new Vector3(ancho, ancho * proporcion, 1f) * escala);

            float altura = Application.isPlaying ? Mathf.Sin(Time.time * 2f * Mathf.PI / periodoFlotar) * amplitudFlotar : 0f;
            FijarPosicion(superficie, new Vector3(0f, altura, 0f));

            if (video != null)
                video.FijarOpacidad(suave);
        }

        protected override void OnValidate()
        {
            base.OnValidate();
            FijarEscala(superficie, new Vector3(ancho, ancho * proporcion, 1f));
        }

        private void OnDrawGizmos()
        {
            if (superficie == null)
                return;

            Gizmos.color = new Color(0.55f, 0.85f, 1f, 0.8f);
            Gizmos.matrix = Matrix4x4.TRS(superficie.position, superficie.rotation, new Vector3(ancho, ancho * proporcion, 0.001f) * transform.lossyScale.x);
            Gizmos.DrawWireCube(Vector3.zero, Vector3.one);
            Gizmos.matrix = Matrix4x4.identity;
        }
    }
}
