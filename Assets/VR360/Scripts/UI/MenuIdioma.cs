using UnityEngine;

namespace VR360
{
    /// <summary>
    /// Base de cualquier menú de selección de idioma. El SceneManager usa el menú activo en la
    /// escena: para probar otro estilo basta con desactivar el prefab de este y activar el del otro.
    /// El menú avisa al SceneManager con SeleccionarIdioma, EstablecerSubtitulos y Reproducir, y
    /// escucha sus eventos para reflejar el idioma y los subtítulos elegidos.
    /// </summary>
    public abstract class MenuIdioma : MonoBehaviour
    {
        /// <summary>Se llama una vez al arrancar la experiencia.</summary>
        public abstract void Inicializar(SceneManager sceneManager);

        /// <summary>Muestra el menú delante del usuario al entrar en la selección de idioma.</summary>
        public abstract void Mostrar();

        /// <summary>Oculta el menú al pulsar Play.</summary>
        public abstract void Ocultar();

        /// <summary>Vuelve a colocar el menú delante del usuario, por ejemplo tras recentrar la vista.</summary>
        public virtual void Recolocar()
        {
            GazeFollowPanel seguimiento = GetComponent<GazeFollowPanel>();
            if (seguimiento != null && gameObject.activeInHierarchy)
                seguimiento.ColocarDelante();
        }
    }
}
