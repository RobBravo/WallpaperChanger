<div align="center">

# WallpaperChanger

### Fondos de pantalla independientes para cada monitor en Windows 11

**.NET 10** · **Windows 11** · **WPF**

</div>

## Una experiencia de escritorio que se adapta a cada pantalla

`WallpaperChanger` rota fondos reales de Windows de forma independiente por monitor. Elige una carpeta y un intervalo para cada pantalla; la aplicación conserva la programación y evita repetir imágenes hasta completar el ciclo. Cada pantalla recibe su propia imagen mediante la API de fondos por monitor de Windows.

## Características

- Configuración independiente de carpeta e intervalo por monitor.
- Rotación aleatoria con bolsa de selección sin repeticiones.
- Aplicación inmediata y programación persistente.
- Ícono de bandeja para abrir la configuración, pasar al siguiente fondo, pausar la rotación o salir.
- Inicio automático opcional para el usuario actual de Windows.
- Tema claro u oscuro según la configuración de Windows.
- Uso de fondos de escritorio nativos de Windows, no ventanas superpuestas.

## Requisitos

- Windows 11.
- .NET SDK 10.0 o superior para compilar desde código fuente.
- Visual Studio 2026 con la carga de trabajo **Desarrollo de escritorio con .NET**.
- Una o más carpetas que contengan archivos `.jpg`, `.jpeg`, `.png`, `.bmp` o `.webp`.

## Instalación

```powershell
git clone https://github.com/RobBravo/WallpaperChanger.git
Set-Location WallpaperChanger
dotnet restore
dotnet build
```

Abre `WallpaperChanger.sln` en Visual Studio 2026 y presiona **F5** para iniciar la aplicación.

## Crear el instalador

El instalador se genera para Windows x64, se instala por usuario y no requiere permisos de administrador.

1. Instala Inno Setup 6 una sola vez:

   ```powershell
   winget install --id JRSoftware.InnoSetup --exact
   ```

2. Genera el ejecutable y el instalador:

   ```powershell
   .\scripts\build-installer.ps1
   ```

El instalador resultante se encuentra en `artifacts\installer\WallpaperChanger-Setup.exe`. Esta primera versión no está firmada digitalmente, por lo que Windows SmartScreen puede mostrar una advertencia al ejecutar un archivo descargado.

## Configuración por monitor

1. Abre la aplicación desde el menú Inicio o desde el ícono de bandeja. Si ya está en ejecución, se muestra la ventana existente.
2. Selecciona un monitor en el panel visual y configura su carpeta. Desactiva **Incluir subcarpetas** si solo quieres las imágenes de esa carpeta. La selección se recuerda en `%LocalAppData%\WallpaperChanger\ui-state.json` mientras el monitor siga conectado.
3. Indica el intervalo y su unidad: minutos, horas o días.
4. Pulsa **Aplicar** para establecer una imagen de inmediato.
5. Cierra la ventana; los cambios se guardan automáticamente y la aplicación sigue funcionando desde la bandeja.

También puedes usar el teclado: presiona **Tab** para llevar el foco al panel de monitores, usa las flechas para cambiar de pantalla y **Entrar** o **Espacio** para seleccionar la pantalla enfocada. La tarjeta seleccionada muestra el texto **Seleccionado**, además de su borde, para no depender solo del color.

La posición y proporción de las tarjetas reproduce la disposición configurada en **Configuración de Windows > Sistema > Pantalla**. Ajusta allí el orden físico de los monitores si el tablero no coincide con tu escritorio.

## Cómo funciona

Cada monitor conserva su propia configuración, próxima ejecución y estado de selección. Cuando llega el momento programado, la aplicación obtiene una imagen de la carpeta asignada y la aplica solo en ese monitor mediante `IDesktopWallpaper`. Si Windows rechaza esa API, la aplicación combina todas las imágenes activas en `%LocalAppData%\WallpaperChanger\composite-wallpaper.bmp` y lo aplica con estilo Span. Al agotar una ronda de imágenes, crea una nueva bolsa aleatoria. Al cambiar la topología de pantallas, la aplicación vuelve a aplicar las imágenes conocidas sin avanzar la bolsa de selección de ningún monitor.

## Persistencia e inicio automático

La configuración de fondos se guarda por usuario en `%LocalAppData%\WallpaperChanger\settings.json`; la selección del tablero, la pausa y la preferencia de inicio se guardan por separado en `%LocalAppData%\WallpaperChanger\ui-state.json`. El inicio automático se registra en la clave `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`, sin requerir privilegios de administrador; en ese caso la aplicación inicia en la bandeja, sin mostrar la ventana. Puedes desactivarlo con **Iniciar con Windows**, en la ventana o en el menú de la bandeja.

## Arquitectura

| Componente | Responsabilidad |
| --- | --- |
| Lógica de la aplicación | Modelos, programación, selección aleatoria y persistencia JSON. |
| Aplicación de escritorio | Interfaz WPF, ícono de bandeja, monitores de Windows e integración con el fondo de escritorio. |
| Pruebas automatizadas | Pruebas unitarias de la lógica y de los flujos del modelo de vista. |

## Pruebas

```powershell
dotnet test
```

## Notas

- La aplicación solo funciona en Windows porque usa las API de fondo de escritorio y monitor de Windows.
- Si una carpeta deja de existir o no contiene imágenes compatibles, la rotación de ese monitor se pausa hasta corregirla.

## Interfaz

![Interfaz de WallpaperChanger mostrando el tablero de monitores y el panel de configuración](docs/images/interfaz.png)
