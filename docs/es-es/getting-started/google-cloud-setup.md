# Configuración de Google Cloud

`ytup` sube y actualiza vídeos en tu canal de YouTube a través de tu propio cliente OAuth de Google. Se trata de una configuración única que solo lleva unos minutos.

*Pasos de la consola de Google Cloud comprobados por última vez: 14 de diciembre de 2026.*

## Crear un cliente OAuth

1. En la [consola de Google Cloud](https://console.cloud.google.com/), crea un proyecto o selecciona uno existente. No es necesario habilitar la facturación.
2. Abre la página de [YouTube Data API v3](https://console.cloud.google.com/apis/library/youtube.googleapis.com), comprueba en la parte superior que tu proyecto está seleccionado y haz clic en **Habilitar** (**Enable**).
3. Abre [Google Auth Platform](https://console.cloud.google.com/auth/overview) (la pantalla de consentimiento de OAuth), selecciona **Empezar** (**Get started**) y crea la aplicación:
   - **Información de la aplicación** (**App information**): un nombre como `ytup` y tu dirección de correo electrónico como correo de asistencia al usuario.
   - **Audiencia** (**Audience**): **Externa** (**External**).
   - **Información de contacto** (**Contact information**): tu correo electrónico.

   Acepta la Política de Datos de Usuario de los Servicios de API de Google y selecciona **Crear** (**Create**). No necesitas añadir ámbitos en la página **Acceso a datos** (**Data access**): `ytup` solicita únicamente los permisos necesarios cuando inicias sesión.
4. En la página [Audiencia](https://console.cloud.google.com/auth/audience), mantén el estado de publicación en **Pruebas** (**Testing**) y no selecciones **Publicar aplicación** (**Publish app**). En **Usuarios de prueba** (**Test users**), selecciona **Añadir usuarios** (**Add users**) y añade la cuenta de Google propietaria de tu canal (además de cualquier otra cuenta de Google que quieras usar como perfil).
5. En la página [Clientes](https://console.cloud.google.com/auth/clients), selecciona **Crear cliente** (**Create client**), elige **Aplicación de escritorio** (**Desktop app**) como tipo de aplicación, introduce un nombre y selecciona **Crear** (**Create**).

   **Selecciona Descargar JSON (Download JSON) en el cuadro de diálogo que se abre.** Google muestra el secreto del cliente únicamente en el momento de crearlo, por lo que no podrás descargar el archivo más tarde. Si cierras antes el diálogo, elimina el cliente y crea uno nuevo.

> **Nota:** Permanecer en **Pruebas** restringe el inicio de sesión a los usuarios de prueba incluidos en la lista y evita el proceso de verificación OAuth de Google para ámbitos sensibles de YouTube (`youtube.upload`, `youtube.readonly`, `youtube.force-ssl`). En una aplicación externa en pruebas, Google hace caducar los tokens de actualización a los **7 días** (ejecuta `ytup auth login` de nuevo cuando se solicite). Para evitar la caducidad de 7 días, utiliza una audiencia **Interna** (solo cuentas de Google Workspace) o selecciona **Publicar aplicación** sin verificación (menos de 100 usuarios): los tokens de actualización dejarán de caducar cada 7 días, aunque cualquier cuenta de Google que disponga del archivo del cliente podrá intentar iniciar sesión y seguirá apareciendo el aviso de aplicación no verificada.

## Instalar el secreto de cliente

Instala el archivo JSON descargado con `ytup auth init`:

```bash
ytup auth init
```

`ytup` busca el archivo `client_secret*.json` más reciente en la carpeta Descargas y te pide confirmación. Comprueba que el archivo corresponde a un cliente de tipo **Aplicación de escritorio**, lo guarda en `~/.ytup/client_secret.json` (`%USERPROFILE%/.ytup/client_secret.json` en Windows) y elimina el archivo descargado. En macOS y Linux, solo tu usuario puede leer el archivo y la carpeta (`0600` y `0700`).

- **Instalar un archivo específico**: ejecuta `ytup auth init path/to/client_secret.json`. Añade `--keep` para conservar el archivo descargado o `--dry-run` para previsualizar los cambios.
- **Corregir permisos de un archivo copiado manualmente**: ejecuta `ytup auth init` sin argumento de archivo. `ytup auth status` avisa cuando otros usuarios pueden leerlo.
- **Rutas personalizadas**: pasa `--client-secret <path>` o define `YTUP_CLIENT_SECRET` para guardar el archivo del cliente en otra ubicación, o establece `YTUP_HOME` con una ruta absoluta para trasladar toda la carpeta de configuración.
- **Sustituir un cliente existente**: instalar un ID de cliente distinto solicita confirmación (o requiere `--force`) y elimina los inicios de sesión locales afectados, ya que el nuevo cliente no puede actualizarlos. Rotar el secreto manteniendo el mismo ID de cliente conserva los inicios de sesión existentes.

## Iniciar sesión

Inicia sesión y comprueba la cuenta de Google y el canal de YouTube conectados:

```bash
ytup auth login
ytup auth status
```

- En el primer inicio de sesión sin `--profile`, `ytup` solicita un nombre de perfil (valor predeterminado: `default`) y lo establece como perfil activo.
- El navegador abre el inicio de sesión de Google (si no se abre automáticamente, `ytup` muestra la URL para que la abras de forma manual). Google advierte que no ha verificado la aplicación: es el comportamiento esperado para tu propia aplicación en pruebas, así que selecciona **Continuar** (**Continue**).
- Si tu cuenta de Google gestiona varios canales (por ejemplo, una Cuenta de marca), Google te pregunta qué canal autorizar; selecciona el canal correspondiente a este perfil.
- De forma predeterminada, `ytup` solicita `youtube.force-ssl` (*Ver, editar y eliminar de forma permanente tus vídeos, valoraciones, comentarios y subtítulos de YouTube*) junto con `openid` y `email`. Con eso quedan cubiertas las subidas, `ytup update`, las miniaturas, la visualización del canal, los subtítulos, las listas de reproducción y la publicación o programación.
- Para limitar los permisos a subidas privadas y miniaturas (además de `update --dry-run` de solo lectura sin subtítulos), ejecuta `ytup auth login --upload-only`, que solicita `youtube.upload`, `youtube.readonly`, `openid` y `email`. Deja marcadas las casillas de consentimiento.
- Comprueba la configuración con `ytup auth status`: **OAuth client** muestra `Desktop app client`, **Signed in** muestra `yes`, y **Account** y **Channel** muestran tu cuenta y tu canal con sesión iniciada.

## Varias cuentas y canales

Por defecto, un único proyecto de Google Cloud y el archivo compartido `~/.ytup/client_secret.json` sirven para todos tus perfiles:

1. En la página [Audiencia](https://console.cloud.google.com/auth/audience), añade cada cuenta de Google adicional en **Usuarios de prueba** (omite este paso si el canal adicional es una Cuenta de marca asociada a una cuenta de Google ya añadida).
2. Inicia sesión con un nombre de perfil (en kebab-case) y elige el canal de ese perfil en la pantalla de consentimiento de Google:

   ```bash
   ytup auth login --profile work --switch
   ytup auth list
   ```

Consulta [Perfiles y valores predeterminados de subida](../guides/profiles-and-defaults.md) para conocer las reglas de nomenclatura, el cambio de perfiles y los valores predeterminados de subida por perfil.

### Cliente OAuth opcional por perfil

La cuota de la YouTube Data API se contabiliza por proyecto de Google Cloud (de forma predeterminada, 10.000 unidades diarias más 100 llamadas diarias a `videos.insert`). Si un perfil necesita su propio proyecto de Google Cloud o su propia cuota, descarga su archivo JSON OAuth de aplicación de escritorio e instálalo solo para ese perfil:

```bash
ytup auth init path/to/work_client_secret.json --profile work
ytup auth login --profile work
```

`ytup` lo almacena en `~/.ytup/profiles/work/client_secret.json` (`0600` en macOS y Linux) y lo utiliza únicamente para `work`; los demás perfiles siguen utilizando el archivo compartido `~/.ytup/client_secret.json`. Sustituir el cliente compartido elimina los inicios de sesión locales únicamente de los perfiles que utilizan dicho cliente compartido, mientras que sustituir el cliente propio de un perfil elimina solo el inicio de sesión local de ese perfil.

## Usar ytup en otro equipo

Copia únicamente `client_secret.json` (y los archivos `profiles/<name>/client_secret.json` de cada perfil, si existen) al otro equipo, instálalos con `ytup auth init <file>` (o `--profile <name>`) y ejecuta `ytup auth login`. No copies la carpeta `tokens`: cada equipo debe tener su propio inicio de sesión y, en Windows, los tokens solo puede descifrarlos tu cuenta en el equipo que los creó.

## Solución de problemas

<details>
<summary>Acceso bloqueado durante el inicio de sesión (la cuenta no es usuario de prueba)</summary>

Mientras una aplicación externa permanece en **Pruebas**, solo pueden iniciar sesión los usuarios de prueba registrados. Abre la página [Audiencia](https://console.cloud.google.com/auth/audience), añade la cuenta de Google propietaria del canal en **Usuarios de prueba** y ejecuta `ytup auth login` de nuevo.

</details>

<details>
<summary>Inicio de sesión caducado tras 7 días (<code>invalid_grant</code>)</summary>

Mientras una aplicación externa permanece en **Pruebas**, Google hace caducar los tokens de actualización a los 7 días. Ejecuta `ytup auth login` (con `--profile <name>` o `--upload-only` si corresponde) para iniciar sesión de nuevo.

</details>

<details>
<summary>Aviso «Google no ha verificado esta aplicación»</summary>

Es el comportamiento esperado para tu propia aplicación OAuth en **Pruebas**. Selecciona **Continuar** para proseguir con el inicio de sesión.

</details>

<details>
<summary>Falta un permiso tras iniciar sesión</summary>

La pantalla de consentimiento de Google permite desmarcar permisos individuales. Si `ytup` indica que no se concedió un permiso, vuelve a iniciar sesión (`ytup auth login`) y deja seleccionadas las casillas solicitadas.

</details>

<details>
<summary>Cliente de aplicación web rechazado</summary>

`ytup` exige un cliente de tipo **Aplicación de escritorio** y rechaza los archivos de **Aplicación web**. En la página [Clientes](https://console.cloud.google.com/auth/clients), crea un cliente de **Aplicación de escritorio** e instala su JSON con `ytup auth init <file>`.

</details>

<details>
<summary>Se cerró el diálogo del cliente antes de hacer clic en Descargar JSON</summary>

Google muestra el secreto del cliente una sola vez. Elimina el cliente en la página [Clientes](https://console.cloud.google.com/auth/clients), crea un nuevo cliente de **Aplicación de escritorio** y selecciona **Descargar JSON** en el diálogo que se abre.

</details>

<details>
<summary>Advertencia de que otros usuarios pueden leer <code>client_secret.json</code> (macOS y Linux)</summary>

Ejecuta `ytup auth init` (o `ytup auth init --profile <name>` para un cliente por perfil) sin argumento de archivo para corregir los permisos del archivo y las carpetas instalados, o ejecuta `chmod 600 <path>` si guardas el archivo en otra ubicación mediante `--client-secret` o `YTUP_CLIENT_SECRET`.

</details>

<details>
<summary>Se utiliza un perfil distinto pese a ejecutar <code>ytup auth switch</code></summary>

`YTUP_PROFILE` en tu shell prevalece sobre el perfil activo guardado en `config.json`. Ejecuta `ytup auth list` o `ytup auth status` para comprobar si hay una variable de entorno activa y, en ese caso, elimínala o actualiza `YTUP_PROFILE`.

</details>

<details>
<summary>Se ignora el archivo <code>client_secret.json</code> instalado</summary>

`YTUP_CLIENT_SECRET` en tu shell prevalece tanto sobre los archivos de cliente por perfil como sobre el compartido. Ejecuta `ytup auth status` para comprobar el origen resuelto y elimina `YTUP_CLIENT_SECRET` si quieres usar el archivo instalado.

</details>

## Revocar el acceso

Elige el alcance de limpieza que necesites, desde cerrar sesión en un único perfil hasta eliminar todo el estado local de `ytup`:

| Alcance | Acción | Qué se elimina | Qué se conserva |
| --- | --- | --- | --- |
| Perfil activo o con nombre | `ytup auth logout [--profile <name>]` | Concesión OAuth de Google + token del perfil | Valores predeterminados de subida, progreso, cliente OAuth |
| Todos los perfiles con sesión iniciada | `ytup auth logout --all` | Concesiones de Google + todos los tokens de perfiles | Valores predeterminados de subida, progreso, cliente OAuth |
| Eliminar perfil permanentemente | `ytup auth remove --profile <name>` | Concesión, token, valores predeterminados, progreso, cliente por perfil | Otros perfiles, cliente OAuth compartido |
| Revocar desde la cuenta de Google | [myaccount.google.com/connections](https://myaccount.google.com/connections) | Autorización de la aplicación en Google | Archivos locales en `~/.ytup` |
| Restablecimiento local completo | Eliminar `~/.ytup` (`%USERPROFILE%/.ytup` en Windows) | Todos los tokens locales, perfiles, valores predeterminados y archivos de cliente | Vídeos subidos a YouTube |

```bash
# Cierra la sesión del perfil activo (o de un perfil concreto)
ytup auth logout
ytup auth logout --profile work

# Cierra la sesión de todos los perfiles con sesión iniciada a la vez
ytup auth logout --all

# Elimina permanentemente un perfil y su carpeta local
ytup auth remove --profile work
```

Añade `--dry-run` para previsualizar cualquier comando `logout` o `remove` sin modificar nada, o pasa `--no-revoke` con `auth logout` o `auth remove` para borrar los archivos locales sin contactar con Google.

> **Precaución:** Eliminar `~/.ytup` (`%USERPROFILE%/.ytup` en Windows) borra permanentemente todos los tokens locales, perfiles, valores predeterminados de subida, el progreso de reanudación guardado y los archivos `client_secret.json` instalados. Para revocar también la concesión OAuth en Google si borraste primero los tokens locales, retira la aplicación en [myaccount.google.com/connections](https://myaccount.google.com/connections).
