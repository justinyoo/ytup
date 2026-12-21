# Diseño de seguridad

Arquitectura de seguridad de `ytup`: OAuth PKCE y verificación de `state`, ámbitos de mínimo privilegio, almacenamiento protegido de tokens y estado, ocultación de secretos e `InputFileGuard`.

Este diseño aborda específicamente los problemas de seguridad identificados en revisiones de herramientas CLI equivalentes para subir vídeos a YouTube, como `porjo/youtubeuploader` y `eat-pray-ai/yutu`.

## OAuth

- **PKCE y actualización sin conexión**: utiliza `PkceGoogleAuthorizationCodeFlow` de `Google.Apis.Auth` con PKCE (`S256`), `access_type=offline`, `prompt=consent` (para asegurar la emisión de un token de actualización) e `include_granted_scopes=true` para autorización incremental.
- **Redirección exclusivamente loopback**: enlaza el URI de redirección literal `http://127.0.0.1:<port>/authorize/` (`LocalServerCodeReceiver` con `CallbackUriChooserStrategy.ForceLoopbackIp`). Se ha comprobado en Windows que `HttpListener` (`http.sys`) escucha únicamente en `127.0.0.1` y rechaza conexiones de red local; en macOS y Linux el receptor gestionado se enlaza a la dirección loopback literal.
- **Verificación explícita de `state`**: el flujo para aplicaciones instaladas de `Google.Apis.Auth` no define ni verifica `state`. `ytup` envuelve el receptor de código, genera un `state` criptográficamente aleatorio de 256 bits con `RandomNumberGenerator` y rechaza devoluciones de llamada cuyo `state` no coincida mediante comparación en tiempo constante.
- **Espera acotada y cancelación**: el inicio de sesión en el navegador espera 5 minutos por defecto (`--timeout` acepta de 10 a 3.600 segundos) y respeta la cancelación con Ctrl+C.
- **Exigencia de cliente de aplicación de escritorio**: requiere un JSON de cliente OAuth de Google de tipo **Aplicación de escritorio** (Desktop app) y rechaza archivos de cliente de **Aplicación web** (Web application).
- **Respaldo manual en navegador**: imprime la URL de autorización (que no contiene ningún secreto) para que puedas abrirla manualmente si el lanzamiento automático del navegador no está disponible.

## Mínimo privilegio

- **Inicio de sesión predeterminado (`ytup auth login`)**: solicita `https://www.googleapis.com/auth/youtube.force-ssl` junto con los ámbitos OIDC de identidad de cuenta (`openid` y `https://www.googleapis.com/auth/userinfo.email`). Ese único ámbito de YouTube cubre subidas, edición con `ytup update`, configuración de miniaturas, lectura de la identidad del canal (`channels.list`, 1 unidad), gestión de subtítulos y listas de reproducción, y publicación o programación, lo que evita una casilla redundante de `youtube.readonly`. El correo electrónico de la cuenta se extrae localmente de `id_token` sin ninguna llamada de red adicional.
- **Ámbito reducido opcional (`ytup auth login --upload-only`)**: solicita `https://www.googleapis.com/auth/youtube.upload` más la identificación de solo lectura de cuenta y canal (`https://www.googleapis.com/auth/youtube.readonly`, `openid`, `email`), suficiente para subidas privadas, miniaturas personalizadas y `update --dry-run` (sin inspección de subtítulos).
- **Seguimiento de ámbitos por paso**: `upload` y `update` rastrean los ámbitos exactos de cada paso (`youtube.readonly` para lecturas, `youtube.upload` para `videos.insert` y `thumbnails.set`, `youtube.force-ssl` para `videos.update`, subtítulos y listas de reproducción) y consideran que `youtube.force-ssl` satisface tanto `youtube.upload` como `youtube.readonly`. Los tokens reducidos de `--upload-only` y los tokens heredados de `youtube.upload` siguen funcionando para subidas privadas y solo solicitan una ampliación incremental cuando un paso exige permisos mayores.
- **Nunca se solicitan ámbitos amplios**: `ytup` nunca solicita `youtube` ni `youtubepartner`.
- **Verificación de las casillas de consentimiento**: dado que la pantalla de consentimiento de Google permite desmarcar ámbitos individuales, `ytup` comprueba los ámbitos concedidos tras iniciar sesión y falla con claridad si falta algún ámbito obligatorio (los ámbitos opcionales de identidad se degradan de forma controlada mostrando una advertencia).
- **Seguridad en modo no interactivo**: en modo `--no-input` (o sin TTY), `ytup` nunca abre el navegador y finaliza con el código de salida `3`.

## Almacenamiento de tokens y estado

- **Una única carpeta de configuración multiplataforma**: todo reside en `~/.ytup` (`%USERPROFILE%/.ytup` en Windows, `$HOME/.ytup` en macOS y Linux) en lugar de rutas divergentes por sistema operativo como `%APPDATA%` o `XDG_CONFIG_HOME`, lo que mantiene uniformes la documentación y los scripts. Se puede anular mediante una ruta absoluta en `YTUP_HOME`.
- **Tokens protegidos**: se almacenan mediante un `IDataStore` personalizado dentro de `tokens/`, con clave basada en el nombre de perfil normalizado (`default` para inicios de sesión anteriores a los perfiles, sin migración). Se cifran con DPAPI de Windows (`CurrentUser`, con entropía derivada de `AppName`) en Windows, y se escriben de forma atómica (archivo temporal + renombrado) con modo `0600` en un directorio `0700` en macOS y Linux. Nunca se escribe nada en el directorio de trabajo actual y nunca se utiliza el `FileDataStore` predeterminado de Google.
- **Configuración y valores predeterminados de perfil**: `~/.ytup/config.json` (perfil activo) y `~/.ytup/profiles/<name>/profile.json` (identidad en caché y valores predeterminados de subida) se escriben de forma atómica con permisos `0600` en directorios `0700` en Unix. Las operaciones de lectura nunca crean archivos ni directorios.
- **Archivos de cliente OAuth (`client_secret.json`)**:
  - Predeterminado compartido: `~/.ytup/client_secret.json`; anulación opcional por perfil: `~/.ytup/profiles/<name>/client_secret.json`.
  - Precedencia de resolución: `--client-secret` > `YTUP_CLIENT_SECRET` > archivo por perfil > archivo compartido.
  - `ytup auth init` lee una sola vez el JSON descargado (con tope de 64 KB), verifica que corresponde a un cliente de aplicación de escritorio, escribe los bytes de forma atómica (archivo temporal `0600` + renombrado) y elimina la descarga salvo que se indique `--keep`. Sin argumento de archivo, propone el `client_secret*.json` más reciente en Descargas (carpeta conocida Downloads de Windows, `XDG_DOWNLOAD_DIR` o `~/Downloads`).
  - El archivo del cliente permanece en JSON sin cifrar (exigido por la biblioteca de Google; el secreto de cliente de una aplicación de escritorio no es confidencial). En Windows se apoya en la ACL del perfil de usuario; en macOS y Linux, `auth init` elimina permisos de grupo y de otros usuarios del archivo, los directorios de perfil y `~/.ytup`. En un `YTUP_HOME` personalizado, `auth init` endurece los permisos del directorio únicamente si contiene en exclusiva entradas propias de `ytup` (`client_secret.json`, `config.json`, `profiles`, `tokens`, `state`, `.DS_Store`) y advierte en caso contrario para no alterar inesperadamente permisos de directorios compartidos.
  - Sustituir un cliente instalado por un ID de cliente distinto exige confirmación o `--force` y elimina únicamente los inicios de sesión locales vinculados a ese cliente (conservando los tokens de perfiles con clientes propios independientes). Actualizar el secreto manteniendo el mismo ID de cliente conserva los inicios de sesión existentes.
  - `ytup auth status` avisa cuando usuarios del grupo u otros usuarios pueden leer el archivo de secreto de cliente resuelto o sus directorios instalados.
- **Carpeta reubicable**: la entropía DPAPI deriva de `AppName` y los nombres de archivo no incrustan la ruta de la carpeta, por lo que trasladar `~/.ytup` mediante `YTUP_HOME` mantiene legibles los inicios de sesión y el progreso guardado en el mismo equipo y cuenta de usuario.

## Sin secretos en la salida

- Nunca se imprimen, registran ni serializan en la salida `--json` tokens, códigos de autorización ni secretos de cliente, ni siquiera con `--verbose`.
- El registrador de la biblioteca cliente de Google permanece en su `NullLogger` predeterminado (evitando el registro en nivel de depuración de códigos de autorización y el volcado en nivel de error de URI de sesión de subida reanudable). Nunca se vuelcan cuerpos de solicitudes ni respuestas HTTP.
- Los errores de análisis en `client_secret.json` o en el almacén de tokens devuelven mensajes genéricos sin reproducir detalles del analizador que pudieran contener valores secretos.
- Toda la salida de error —tanto texto en terminal como envoltorios de error `--json`— pasa por `SecretRedactor`, que enmascara como defensa en profundidad valores con forma de tokens de acceso, tokens de actualización, códigos de autorización o secretos de cliente.

## Archivos de entrada

Cada archivo de entrada suministrado por el usuario (vídeo, miniatura, subtítulos, archivo de descripción, JSON de metadatos) se abre mediante `InputFileGuard`:

- **Lista de extensiones permitidas**: se comprueba frente a listas de extensiones permitidas por tipo tanto en la ruta suministrada por el usuario como en la ruta final resuelta (nunca una lista de denegación).
- **Verificación de identidad del identificador abierto**: tras abrir el archivo, `InputFileGuard` identifica el **archivo realmente abierto**: en Windows mediante `GetFinalPathNameByHandleW` más el número de serie del volumen y el ID de archivo de 128 bits (`GetFileInformationByHandleEx` con `FileIdInfo`, compatible con ReFS y Dev Drive); en Linux mediante `/proc/self/fd`; en macOS y otros sistemas Unix resolviendo enlaces simbólicos.
- **Exclusión de la carpeta de configuración**: rechaza cualquier archivo que resuelva al `client_secret.json` activo o a cualquier archivo dentro de `~/.ytup` (`config.json`, `profiles/`, `tokens/`, `state/`). Comprobar el identificador ya abierto neutraliza puntos o espacios finales, nombres cortos 8.3 de Windows (`YOUTUB~1.JSO`), enlaces simbólicos, junctions de directorio y (en Windows) enlaces duros.
- **Mitigación de TOCTOU y comprobación de bytes mágicos**: las subidas leen desde el mismo identificador abierto (solo compartición de lectura), las miniaturas deben contener una firma JPEG o PNG válida y el paso de subida se cancela si el tamaño o la última fecha de modificación del vídeo cambiaron tras la validación.
