using System.Collections.Generic;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.XR.Hands;

namespace VR360
{
    /// <summary>
    /// Posición y velocidad de los puntos de las manos que pueden tocar la esfera: palma y puntas de los
    /// dedos de cada mano, más los transforms extra que se le den (mandos o pruebas en el Editor).
    /// </summary>
    public class PuntosMano
    {
        private static readonly XRHandJointID[] Articulaciones =
        {
            XRHandJointID.Palm, XRHandJointID.ThumbTip, XRHandJointID.IndexTip,
            XRHandJointID.MiddleTip, XRHandJointID.RingTip, XRHandJointID.LittleTip
        };

        private const float EsperaBusqueda = 1f;
        // Un salto mayor entre dos frames es una pérdida de seguimiento, no un movimiento.
        private const float SaltoMaximo = 0.4f;

        public readonly int Total;
        public readonly Vector3[] Posicion;
        public readonly Vector3[] Anterior;
        public readonly Vector3[] Velocidad;
        public readonly bool[] Activo;

        private readonly Transform[] _extras;
        private readonly List<XRHandSubsystem> _subsistemas = new();
        private XRHandSubsystem _manos;
        private Transform _origen;
        private float _proximaBusqueda;

        public PuntosMano(Transform[] extras)
        {
            _extras = extras;
            Total = Articulaciones.Length * 2 + extras.Length;
            Posicion = new Vector3[Total];
            Anterior = new Vector3[Total];
            Velocidad = new Vector3[Total];
            Activo = new bool[Total];
        }

        public void Actualizar(float delta)
        {
            if ((_manos == null || !_manos.running) && Time.unscaledTime >= _proximaBusqueda)
                BuscarManos();

            int n = Articulaciones.Length;
            bool hayManos = _manos != null && _manos.running && _origen != null;
            LeerMano(hayManos, hayManos ? _manos.leftHand : default, 0, delta);
            LeerMano(hayManos, hayManos ? _manos.rightHand : default, n, delta);

            for (int i = 0; i < _extras.Length; i++)
            {
                Transform extra = _extras[i];
                bool activo = extra != null && extra.gameObject.activeInHierarchy;
                Anotar(n * 2 + i, activo, activo ? extra.position : Vector3.zero, delta);
            }
        }

        /// <summary>True si el punto es la palma de una mano o un punto extra; false si es una yema.</summary>
        public bool EsPalma(int indice)
        {
            return indice == 0 || indice == Articulaciones.Length || indice >= Articulaciones.Length * 2;
        }

        /// <summary>Olvida las posiciones anteriores, para que la siguiente lectura no cuente como movimiento.</summary>
        public void Olvidar()
        {
            for (int i = 0; i < Total; i++)
                Activo[i] = false;
        }

        private void BuscarManos()
        {
            _proximaBusqueda = Time.unscaledTime + EsperaBusqueda;
            SubsystemManager.GetSubsystems(_subsistemas);
            _manos = null;
            foreach (XRHandSubsystem subsistema in _subsistemas)
                if (subsistema.running)
                    _manos = subsistema;

            if (_manos == null || _origen != null)
                return;

            XROrigin rig = SceneManager.Instancia != null ? SceneManager.Instancia.xrOrigin : null;
            if (rig == null)
                rig = Object.FindFirstObjectByType<XROrigin>();
            if (rig != null)
                _origen = rig.CameraFloorOffsetObject != null ? rig.CameraFloorOffsetObject.transform : rig.transform;
        }

        private void LeerMano(bool hayManos, XRHand mano, int inicio, float delta)
        {
            bool rastreada = hayManos && mano.isTracked;
            for (int i = 0; i < Articulaciones.Length; i++)
            {
                Pose pose = default;
                bool activo = rastreada && mano.GetJoint(Articulaciones[i]).TryGetPose(out pose);
                Anotar(inicio + i, activo, activo ? _origen.TransformPoint(pose.position) : Vector3.zero, delta);
            }
        }

        private void Anotar(int indice, bool activo, Vector3 posicion, float delta)
        {
            bool continua = activo && Activo[indice] && delta > 0f &&
                            (posicion - Posicion[indice]).sqrMagnitude < SaltoMaximo * SaltoMaximo;
            Anterior[indice] = continua ? Posicion[indice] : posicion;
            Velocidad[indice] = continua
                ? Vector3.Lerp(Velocidad[indice], (posicion - Posicion[indice]) / delta, 0.5f)
                : Vector3.zero;
            Posicion[indice] = posicion;
            Activo[indice] = activo;
        }
    }
}
