# Video_360

Experiencia de vídeo 360 para **Meta Quest** (Unity 6, OpenXR). El usuario elige idioma en un menú de pompas, ve el vídeo 360 con la locución y los subtítulos de su idioma, y a lo largo del vídeo aparecen en 3D la pompa de la presentadora y varias infografías con transparencia.

## Requisitos

- **Unity 6000.3.16f1** con el módulo de Android.
- **Git LFS**. Los vídeos, audios, imágenes, modelos y fuentes van con LFS. Antes de clonar, ejecuta una vez `git lfs install`. Si no, Unity verá archivos de texto de 1 KB en lugar de los vídeos.
- **ffmpeg** (solo para el Editor). Las herramientas de colocación y la Timeline lo usan para sacar fotogramas de los vídeos. Se instala con `winget install Gyan.FFmpeg`; `Assets/VR360/Editor/Ffmpeg.cs` lo encuentra solo, o lo pide desde el Inspector de una aparición.
- Para probar sin gafas: **Meta XR Simulator**. Necesita la gráfica NVIDIA; con la integrada Play Mode se cierra solo.

## Qué no está en el repositorio

- **`VideosOriginales/`**: los originales del equipo en ProRes 4444 (de 1 a 6,5 GB cada uno) y el render antiguo `ExperienciaVR - Animatica V03.mp4`, que lleva dibujadas la pompa y la infografía como referencia. Son demasiado grandes para GitHub y se comparten aparte. El proyecto funciona sin ellos; solo hacen falta para volver a convertir un vídeo.
- **`Builds/`**: los APK generados.

## Estructura

| Carpeta | Contenido |
|---|---|
| `Assets/VR360/Scenes/Main.unity` | La escena de la experiencia. `Assets/Scenes/SampleScene.unity` es solo de pruebas. |
| `Assets/VR360/Scripts/Core` | `SceneManager`: estados de la experiencia, idioma, recentrado al ponerse las gafas. |
| `Assets/VR360/Scripts/Video` | `VideoController`: el vídeo 360. El reloj es el audio del idioma. |
| `Assets/VR360/Scripts/Subtitles` | Lector de SRT, estilo y controlador de subtítulos (incluye árabe de derecha a izquierda). |
| `Assets/VR360/Scripts/Apariciones` | Todo lo que aparece en 3D sincronizado con el 360. Ver abajo. |
| `Assets/VR360/Scripts/Timeline` y `Editor/TimelineVR360.cs` | La Timeline para ajustar las apariciones sin darle a Play. |
| `Assets/VR360/Data` | `LanguageDatabase` (audio, SRT y fuente por idioma) y `SubtitleStyle`. |
| `Assets/VR360/Audio`, `Subtitles`, `Fuentes` | Locuciones `.wav`, subtítulos `.srt` y fuentes Noto por idioma. |
| `Assets/StreamingAssets/videos` | El vídeo 360 (`Animatica_Reemplazar_Renders_v03_Comp 1.mp4`, 8K) y los vídeos con transparencia de las apariciones. |

## Apariciones e infografías

Las apariciones son hijas del objeto con `DirectorApariciones` en `Main`, que marca dónde están los ojos del usuario. El director las enciende y apaga con el reloj del 360, así que todo funciona igual al saltar, pausar o reiniciar el vídeo.

- **`PanelVideo`**: un panel con un vídeo con transparencia. Es el formato de las infografías de contaminación y pájaros.
- **`PanelLupa`**: una lupa en tres capas que salen de un mismo vídeo. La mira se dibuja en el infinito, pegada al 360, para que señale siempre el mismo punto del fondo. El círculo flota en 3D y la línea los une. Es el formato de las infografías del plancton, la abeja y la Gymnosporia.
- **`PompaPresentadora`**: la pompa con la presentadora. Sale en cada tramo de locución.

Se crean desde el menú `GameObject > VR360`.

### Ajustarlas con la Timeline (sin Play)

Abre `VR360 > Timeline de la experiencia`. Al mover el cursor ves el fotograma del 360 en ese segundo y las apariciones tal como estarán.

- **Infografías**: cada una tiene su pista con un clip. Mover el clip cambia cuándo sale y estirarlo, cuánto dura. Si recortas el principio del clip, se salta esa parte de su vídeo. Las infografías nuevas reciben su pista al abrir la Timeline.
  - Ojo con arrastrar un clip a otra pista: la consola avisa si una pista se queda sin clip o tiene varios.
- **Presentadora**: los clips de «Locución» son sus tramos y los marcadores de «Recorrido», sus posiciones.
- La Timeline es la fuente de verdad: lo que pongas a mano en el Inspector (inicio, duración, recorrido) se sobrescribe con lo que diga la Timeline.
- Para colocar una aparición, en su Inspector usa «Mirar desde el usuario» y luego «Colocar en el centro de la vista».

### Añadir un vídeo con transparencia

El equipo entrega los vídeos en ProRes 4444 (`.mov` con alfa). Unity no los reproduce, así que se convierten a un MP4 con el color en la mitad de arriba y el alfa en la de abajo. Eso es lo que lee el shader `VR360/VideoTransparente`.

```bash
ffmpeg -i entrada.mov -filter_complex "[0:v]scale=1280:-2:flags=lanczos:out_color_matrix=bt709,format=yuva444p,split=2[c][a];[c]format=yuv420p[col];[a]alphaextract,scale=out_range=tv,format=yuv420p[alf];[col][alf]vstack=inputs=2,format=yuv420p" -c:v libx264 -profile:v high -preset slow -crf 16 -bf 0 -g 30 -movflags +faststart -an -colorspace bt709 -color_primaries bt709 -color_trc bt709 -color_range tv salida_alfa.mp4
```

- El MP4 va a `Assets/StreamingAssets/videos/`. El `.mov` no debe quedarse en `Assets`: todo lo que hay en StreamingAssets entra en el APK.
- `-bf 0` es necesario. Con fotogramas B, el decodificador de Windows corrige las marcas de tiempo y el vídeo va a saltos.
- `-an` quita el audio. Las apariciones no reproducen el sonido de su vídeo.

## Builds

- Menú `VR360 > Build`: «Con subtítulos», «Sin subtítulos» y «Prueba en gafas (con depuración)». Los APK salen en `Builds/` y ocupan alrededor de 1,1 GB por el 360.
- Para instalarlos usa el adb de Unity: `adb install -r Builds/VR360_ConSubs.apk`.
- Las Quest 3 reproducen bien el 360 en 8K H.264. Las Quest 2 necesitarían el 360 a 5,7K o menos.

## Particularidades al probar en el Editor

- En el simulador, el `VideoPlayer` del 360 a veces se queda parado o avanza a saltos. No sirve para juzgar el rendimiento: hay que probar en las gafas.
- No recompiles scripts con Play Mode activo: se rompe la sesión XR del simulador.
- Tras reiniciar Unity hay que volver a activar el simulador en `Meta > Meta XR Simulator > Activate`.
- El paquete `com.coplaydev.unity-mcp` (MCP for Unity) solo sirve para trabajar con Claude Code y no lo usa la experiencia. Se puede quitar del `manifest.json` si no se usa.

## Pendiente

- **Tiempos y posiciones de las infografías nuevas.** La abeja, la Gymnosporia, la contaminación y los pájaros tienen tiempos y sitios provisionales, elegidos por lo que dicen los subtítulos. Falta colocarlos sobre el 360.
- **Audio del motion de los pájaros.** El original lleva audio, pero no se reproduce. Falta decidir si debe oírse.
- **Panel de aves del 360.** En el 3:07, el 360 ya tiene dibujado un panel de aves en el sitio de la infografía de los pájaros. Falta revisar si debe quitarse del render.
- **Rendimiento con varios vídeos a la vez.** Falta medir en las Quest 3 cuánto aguanta el decodificador con el 360 en 8K y dos lupas a la vez (más la presentadora). Si da tirones, recodificar las lupas a 30 fps.
- **Vídeo de la presentadora.** `Presentadora_prueba_alfa.mp4` es un vídeo de prueba.
