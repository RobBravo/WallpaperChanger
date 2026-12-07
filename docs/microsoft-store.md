# Ficha de Microsoft Store

Textos para el envío en Partner Center. El paquete se crea con `scripts\build-store-package.ps1` en `artifacts\store\WallpaperChanger.msix`.

## Propiedades

- **Categoría:** Personalización
- **¿Accede a información personal, la recopila o la transmite?** Lee las imágenes que elige el usuario, pero no recopila ni transmite datos. Indica siempre la política de privacidad, porque la Store la exige a las aplicaciones de escritorio.
- **Política de privacidad:** <https://github.com/RobBravo/WallpaperChanger/blob/master/PRIVACY.md>
- **Sitio web:** <https://github.com/RobBravo/WallpaperChanger>
- **Contacto de soporte:** <https://github.com/RobBravo/WallpaperChanger/issues>

## Precio y disponibilidad

Gratis, sin prueba.

## Ficha en español

**Descripción**

> WallpaperChanger cambia automáticamente el fondo de escritorio de cada monitor. Elige una carpeta de imágenes y un intervalo para cada pantalla, y la aplicación se encarga del resto desde el área de notificación.
>
> Cada monitor tiene su propia carpeta y su propio ritmo, así que puedes usar imágenes verticales en una pantalla vertical y paisajes en las demás. Las imágenes no se repiten hasta que se han mostrado todas las de la carpeta.
>
> Puedes ver una propuesta antes de aplicarla, pasar al siguiente fondo cuando quieras o pausar la rotación. WallpaperChanger funciona sin cuenta, sin anuncios y sin conexión a Internet.

**Características**

- Carpeta e intervalo independientes para cada monitor
- Intervalos en minutos, horas o días
- Imágenes JPG, PNG, BMP y WebP, con opción de incluir subcarpetas
- Vista de tus monitores con su posición y orientación reales
- Vista previa de la imagen antes de aplicarla
- Pausa y siguiente fondo desde el área de notificación
- Tema claro y oscuro según Windows
- Inicio con Windows opcional

**Términos de búsqueda** (máximo 7): fondo de pantalla, fondo de escritorio, wallpaper, varios monitores, multimonitor, rotación de fondos, personalización

**Capturas:** `artifacts\store\captura-oscura.png` y `artifacts\store\captura-clara.png`

## Opciones de envío

**Por qué necesita `runFullTrust`**

> WallpaperChanger is a WPF (.NET) desktop application packaged as MSIX, so it must run as a full-trust process. It uses the Win32 IDesktopWallpaper COM interface to set a different wallpaper on each monitor, reads images from folders the user selects, and shows a notification area icon. It does not require administrator rights, does not access the network and does not collect data.

**Notas para la certificación**

> No account is needed. To test: 1) Click "Examinar" and choose a folder that contains JPG, PNG, BMP or WebP images. 2) Click "Aplicar": the wallpaper of the selected monitor changes. 3) "Siguiente fondo" changes every configured monitor. Closing the window keeps the app running in the notification area; to exit, right-click its icon and choose "Salir". Starting with Windows is off until the user selects "Iniciar con Windows".
