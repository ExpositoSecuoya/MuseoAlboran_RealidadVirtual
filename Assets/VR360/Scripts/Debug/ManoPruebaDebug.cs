using UnityEngine;
using UnityEngine.XR;

namespace VR360
{
    /// <summary>
    /// Solo para escenas de prueba: mueve este objeto como una mano que barre el agua y descansa, para probar sin
    /// gafas. Con gafas se oculta. Para moverlo a mano desde la vista de escena, desactiva este componente.
    /// </summary>
    public class ManoPruebaDebug : MonoBehaviour
    {
        [Tooltip("Metros que recorre hacia cada lado.")]
        [SerializeField, Min(0f)] private float amplitud = 0.45f;

        [Tooltip("Segundos que dura una ida y vuelta.")]
        [SerializeField, Min(0.2f)] private float periodo = 2.4f;

        [Tooltip("Segundos que barre y segundos que descansa.")]
        [SerializeField] private Vector2 barridoDescanso = new Vector2(4.8f, 5f);

        private Vector3 _reposo;
        private float _tiempo;

        private void Awake()
        {
            _reposo = transform.localPosition;
            if (XRSettings.isDeviceActive)
                gameObject.SetActive(false);
        }

        private void Update()
        {
            _tiempo += Time.deltaTime;
            float enCiclo = Mathf.Repeat(_tiempo, barridoDescanso.x + barridoDescanso.y);
            float fase = Mathf.Min(enCiclo, barridoDescanso.x) / periodo * 2f * Mathf.PI;
            transform.localPosition = _reposo + new Vector3(Mathf.Sin(fase), Mathf.Sin(fase * 2f) * 0.25f, 0f) * amplitud;
        }
    }
}
