using UnityEngine;

namespace VR360
{
    /// <summary>
    /// Voces espacializadas para los golpes de la destrucción. Son pocas y se reutilizan: si todas están
    /// ocupadas se corta la que lleva más tiempo sonando. Sin clips no se crea ninguna.
    /// </summary>
    public class VocesDestruccion
    {
        // Separación mínima entre dos golpes, para que un derrumbe no agote las voces en un solo frame.
        private const float EsperaMinima = 0.03f;

        private readonly AudioSource[] _voces;
        private int _siguiente;
        private float _ultimo = float.NegativeInfinity;

        public VocesDestruccion(Transform padre, int numero, bool hayClips)
        {
            _voces = new AudioSource[hayClips ? numero : 0];
            for (int i = 0; i < _voces.Length; i++)
            {
                var objeto = new GameObject("Voz_" + i);
                objeto.transform.SetParent(padre, false);
                AudioSource voz = objeto.AddComponent<AudioSource>();
                voz.playOnAwake = false;
                voz.spatialBlend = 1f;
                voz.spatialize = true;
                voz.dopplerLevel = 0f;
                voz.minDistance = 0.4f;
                voz.maxDistance = 15f;
                _voces[i] = voz;
            }
        }

        public void Sonar(AudioClip[] clips, Vector3 posicion, float volumen)
        {
            if (_voces.Length == 0 || clips == null || clips.Length == 0 || Time.unscaledTime - _ultimo < EsperaMinima)
                return;

            AudioClip clip = clips[Random.Range(0, clips.Length)];
            if (clip == null)
                return;

            _ultimo = Time.unscaledTime;
            AudioSource voz = _voces[_siguiente];
            _siguiente = (_siguiente + 1) % _voces.Length;
            voz.Stop();
            voz.transform.position = posicion;
            voz.clip = clip;
            voz.volume = volumen;
            voz.pitch = Random.Range(0.92f, 1.08f);
            voz.Play();
        }

        public void Callar()
        {
            foreach (AudioSource voz in _voces)
                if (voz != null)
                    voz.Stop();
        }
    }
}
