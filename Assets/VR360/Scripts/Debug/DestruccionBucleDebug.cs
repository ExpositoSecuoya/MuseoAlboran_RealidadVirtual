using UnityEngine;

namespace VR360
{
    /// <summary>
    /// Solo para la escena de pruebas: repite la destrucción en bucle sin Timeline. Sube la destrucción de 0 a 1,
    /// espera a que caiga todo, reinicia la esfera y vuelve a empezar.
    /// </summary>
    [RequireComponent(typeof(EsferaDestruccion))]
    public class DestruccionBucleDebug : MonoBehaviour
    {
        [Tooltip("Segundos con la esfera entera antes de empezar.")]
        [SerializeField, Min(0f)] private float esperaInicial = 2f;

        [Tooltip("Segundos que tarda la destrucción en ir de 0 a 1.")]
        [SerializeField, Min(0.5f)] private float duracion = 25f;

        [Tooltip("Segundos de espera al final, antes de reiniciar.")]
        [SerializeField, Min(0f)] private float esperaFinal = 6f;

        private EsferaDestruccion _esfera;
        private float _tiempo;

        private void Awake()
        {
            _esfera = GetComponent<EsferaDestruccion>();
        }

        private void Update()
        {
            _tiempo += Time.deltaTime;
            if (_tiempo > esperaInicial + duracion + esperaFinal)
            {
                _tiempo = 0f;
                _esfera.Reiniciar();
                return;
            }

            _esfera.destruccion = Mathf.Clamp01((_tiempo - esperaInicial) / duracion);
        }
    }
}
