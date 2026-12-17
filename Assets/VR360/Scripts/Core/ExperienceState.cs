namespace VR360
{
    /// <summary>Estados de la experiencia. Solo el SceneManager los cambia.</summary>
    public enum Estado
    {
        SeleccionIdioma,
        Reproduciendo,
        Ausente
    }

    /// <summary>Reloj que manda en la sincronización del vídeo con la Timeline (y sus voces).</summary>
    public enum ModoSincronizacion
    {
        /// <summary>La Timeline es el reloj maestro y el vídeo se ajusta a ella (ExternalTime).</summary>
        TimelineMaestra,

        /// <summary>El vídeo es el reloj maestro (InternalTime) y se corrige la Timeline al superar el umbral.</summary>
        VideoMaestro
    }
}
