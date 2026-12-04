# Atrapa la palabra · Unity

Versión Unity del juego de Aventura Kids. Se construye solo (UI, sonidos y fondos por código):
no hay que armar escena ni asignar nada.

## Cómo usarlo
1. En Unity Hub crea un proyecto nuevo: **2D (Built-in)** o **Universal 2D**, Unity 2021.3 LTS o superior (incluye Unity 6).
2. **Instala el paquete Unity UI**: `Window > Package Manager` > *Unity Registry* > **Unity UI** (`com.unity.ugui`) > Install.
   (Si no lo instalas, la consola mostrará errores como "The type or namespace name 'UI' does not exist in the namespace 'UnityEngine'".)
3. Cierra Unity y copia la carpeta **Assets** de este zip dentro de la carpeta de tu proyecto (combina/reemplaza).
4. Abre el proyecto, abre cualquier escena (p. ej. `SampleScene`) y pulsa **Play**.
   El script `Assets/Scripts/AtrapaLaPalabra.cs` se ejecuta automáticamente al iniciar la escena.
5. Para probar en pantalla de celular: en la ventana Game elige una resolución vertical (1080x1920).

## Generar el APK / AAB (Android)
- `File > Build Profiles` (o `Build Settings`) → Android → *Switch Platform*.
- `Player Settings`: Company/Product name, Package Name (p. ej. `com.aventurakids.atrapa`),
  Scripting Backend **IL2CPP**, Target Architectures **ARM64**, Default Orientation **Portrait**.
- `Build` (APK para probar) o marca *Build App Bundle (Google App Bundle)* para Google Play.

## Reglas del juego
- 2 niveles: cada nivel requiere 8 palabras correctas (16 en total).
- 3 vidas. Tocar una imagen incorrecta consume una vida; al perder las 3 termina la partida.
- Aparecen monedas doradas coleccionables; se muestra el total durante la partida y en resultados.
- El segundo nivel aumenta la velocidad de aparición de objetos.
- Cada nivel dispone de 30 segundos.
- Los puntos y mejor marca se guardan en `PlayerPrefs` (`ak_points`, `ak_best`, `ak_games`, `ak_wins`).

## Cambios de esta versión
- HUD con vidas, monedas y nivel.
- 16 estrellas de progreso para los dos niveles.
- Monedas coleccionables y bonificación visual.
- Transición automática al nivel 2 y dificultad progresiva.
- La victoria se obtiene al completar ambos niveles.

## Diseño
- Fondo degradado cielo → lila con nubes que se desplazan; tipografía redondeada **Lilita One** (Google Fonts, licencia OFL, en `Assets/Resources/Fonts`).
- Tarjetas con sombra, botones con relieve 3D y animación al presionar, barra de tiempo que cambia de color, 8 estrellas de meta.
- Efectos: chispas y "+1" al acertar, sacudida al fallar, cuenta regresiva con sonido, 1-3 estrellas y confeti al ganar.
- Todo (sprites, degradado, sonidos) se genera por código; para cambiar colores edita la sección *Paleta* al inicio del script.

## Dibujos
`Assets/Resources/Emojis/*.png` se generaron a partir de Noto Color Emoji (Google, licencia Apache 2.0 / SIL OFL).
Para añadir palabras: pon el PNG en esa carpeta y agrega una fila `{"PALABRA","archivo"}` en la tabla `Words`.
