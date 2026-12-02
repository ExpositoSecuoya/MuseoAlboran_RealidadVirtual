namespace VR360
{
    /// <summary>Estados de la experiencia. Solo el SceneManager los cambia.</summary>
    public enum Estado
    {
        SeleccionIdioma,
        Reproduciendo,
        Ausente
    }

    /// <summary>Reloj que manda en la sincronización de vídeo y audio.</summary>
    public enum ModoSincronizacion
    {
        /// <summary>El audio es el reloj maestro y el vídeo se ajusta a él (ExternalTime).</summary>
        AudioMaestro,

        /// <summary>El vídeo es el reloj maestro (InternalTime) y se corrige el audio al superar el umbral.</summary>
        VideoMaestro
    }
}
