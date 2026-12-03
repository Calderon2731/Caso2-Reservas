# Hallazgos y Correcciones — Caso 2: Sistema de Reservas de Salas

Este documento detalla los 8 errores fundamentales (de diseño, seguridad y reglas del negocio) identificados y corregidos en el sistema de reservas de salas.

---

## 1. Pérdida de reservas en memoria por ciclo de vida `Transient`

- **Categoría:** Diseño / Inyección de dependencias
- **Dónde estaba:** `Reservas.Datos/RegistroDatos.cs` (línea 12)
- **Qué estaba mal:** `IRepositorioReservas` estaba registrado con `AddTransient<IRepositorioReservas, RepositorioReservas>()` en lugar de `AddSingleton`, a diferencia de `RepositorioSalas` y `RepositorioUsuarios`. Como el repositorio almacena las reservas en una lista en memoria de instancia (`_reservas`), cada vez que se inyectaba se creaba una lista completamente vacía.
- **Qué podría haber pasado si no se corregía:** Ninguna reserva se conservaba entre peticiones HTTP. Al crear una reserva y ser redirigido a *Mis reservas*, la lista aparecía vacía y las validaciones de traslape nunca detectaban reservas anteriores, dejando el sistema inoperante.
- **Cómo se corrigió:** Se cambió el registro a `servicios.AddSingleton<IRepositorioReservas, RepositorioReservas>();` para que todas las peticiones compartan el mismo estado en memoria durante la ejecución de la aplicación.

---

## 2. Credenciales en texto plano dentro de `appsettings.json`

- **Categoría:** Seguridad (Exposición de secretos)
- **Dónde estaba:** `Reservas.Web/appsettings.json` (líneas 9–12) y `Reservas.Web/Program.cs` (líneas 33–35)
- **Qué estaba mal:** Las claves de demostración (`Semilla:ClaveAdmin` y `Semilla:ClaveEstudiante`) estaban escritas directamente en `appsettings.json`, un archivo versionado en Git, contradiciendo las instrucciones del `README.md`. Además, `Program.cs` asumía su existencia usando el operador `!` sin validar si faltaban.
- **Qué podría haber pasado si no se corregía:** Cualquier persona con acceso al repositorio (público o privado) o al historial de Git obtendría inmediatamente las contraseñas de las cuentas de demostración y administración.
- **Cómo se corrigió:** Se eliminó la sección `Semilla` de `appsettings.json`, se configuraron las claves localmente mediante `dotnet user-secrets` y se agregó una validación en `Program.cs` que lanza una `InvalidOperationException` descriptiva si no se han configurado los secretos.

---

## 3. Contraseña registrada en texto plano en los logs

- **Categoría:** Seguridad (Exposición de información sensible en registros)
- **Dónde estaba:** `Reservas.Web/Controllers/CuentaController.cs` (línea 32)
- **Qué estaba mal:** En el método `Ingresar` (POST), el registro de auditoría incluía explícitamente la contraseña ingresada por el usuario:
  `_logger.LogInformation("Intento de inicio de sesión: usuario {Correo}, contraseña {Clave}", vm.Correo, vm.Clave);`
- **Qué podría haber pasado si no se corregía:** Todas las contraseñas (exitosas o fallidas, incluidas las de administradores) quedarían almacenadas en texto plano en la consola, archivos de log o plataformas centralizadas de monitoreo, permitiendo el compromiso masivo de cuentas a cualquiera que pueda leer los logs.
- **Cómo se corrigió:** Se removió el parámetro `{Clave}` del mensaje de log para registrar únicamente el correo del intento de acceso.

---

## 4. Acceso sin restricción de rol en `AdminController`

- **Categoría:** Seguridad (Control de acceso roto / Escalación de privilegios)
- **Dónde estaba:** `Reservas.Web/Controllers/AdminController.cs` (línea 7)
- **Qué estaba mal:** `AdminController` no tenía el atributo `[Authorize(Roles = "Admin")]`. La única protección era ocultar el enlace del menú en `_Layout.cshtml` cuando el usuario no era administrador.
- **Qué podría haber pasado si no se corregía:** Cualquier estudiante autenticado podía escribir directamente `/Admin/Reservas` en el navegador y acceder al listado completo de reservas de todos los usuarios del sistema, rompiendo la separación de privilegios y exponiendo datos de terceros.
- **Cómo se corrigió:** Se agregó `[Authorize(Roles = "Admin")]` a `AdminController` para que ASP.NET Core bloquee el acceso desde el servidor y redirija a `/Cuenta/Denegado` a cualquier usuario sin rol `Admin`.

---

## 5. Cookie de autenticación sin `HttpOnly` y página de excepciones expuesta

- **Categoría:** Seguridad (Configuración insegura y divulgación de información)
- **Dónde estaba:** `Reservas.Web/Program.cs` (líneas 17–20 y línea 39)
- **Qué estaba mal:**
  1. La cookie de sesión se configuró con `o.Cookie.HttpOnly = false;` y una expiración muy larga (`30 días`) sin política explícita de `SameSite`.
  2. `app.UseDeveloperExceptionPage();` estaba habilitado de manera incondicional en cualquier entorno, ignorando la vista de error genérica `Home/Error`.
- **Qué podría haber pasado si no se corregía:**
  1. Con `HttpOnly = false`, cualquier script en el navegador (por ejemplo ante una vulnerabilidad XSS o dependencia externa comprometida) podría leer la cookie mediante `document.cookie` y secuestrar la sesión del usuario.
  2. Con `UseDeveloperExceptionPage()` activo en producción, cualquier error no controlado expondría trazas de pila, rutas del servidor, código fuente y encabezados internos a un atacante.
- **Cómo se corrigió:** Se estableció `o.Cookie.HttpOnly = true;`, `o.Cookie.SameSite = SameSiteMode.Lax;` y una expiración más prudente (`8 horas`). Además, se restringió `app.UseDeveloperExceptionPage()` al entorno `Development` y se configuró `app.UseExceptionHandler("/Home/Error")` para entornos productivos.

---

## 6. Redirección abierta (`Open Redirect`) después del inicio de sesión

- **Categoría:** Seguridad (Redirecciones no validadas)
- **Dónde estaba:** `Reservas.Web/Controllers/CuentaController.cs` (líneas 54–55)
- **Qué estaba mal:** Tras autenticar al usuario, el controlador redirigía directamente a `vm.ReturnUrl` (`return Redirect(vm.ReturnUrl);`) sin comprobar si la URL pertenecía al propio sitio.
- **Qué podría haber pasado si no se corregía:** Un atacante podría distribuir un enlace legítimo del sistema como `/Cuenta/Ingresar?returnUrl=https://sitio-malicioso.com`. Al iniciar sesión, la víctima sería redirigida automáticamente a una página fraudulenta (phishing) aprovechando la confianza en el dominio real.
- **Cómo se corrigió:** Se validó que la URL sea local mediante `Url.IsLocalUrl(vm.ReturnUrl)` y se reemplazó `Redirect(...)` por `LocalRedirect(vm.ReturnUrl)`.

---

## 7. Enumeración de usuarios en el inicio de sesión

- **Categoría:** Seguridad (Divulgación de cuentas existentes)
- **Dónde estaba:** `Reservas.Flujo/ServicioCuentas.cs` (líneas 13–17)
- **Qué estaba mal:** El método `Validar` devolvía mensajes distintos según el motivo del fallo: `"El usuario no existe."` cuando el correo no se encontraba y `"La contraseña es incorrecta."` cuando el correo sí existía pero la clave fallaba.
- **Qué podría haber pasado si no se corregía:** Un atacante podría probar listas de correos electrónicos contra el formulario de login para determinar con certeza qué usuarios están registrados en el sistema y luego concentrar ataques de fuerza bruta o ingeniería social únicamente sobre cuentas válidas.
- **Cómo se corrigió:** Se unificó la respuesta de error en ambos casos con el mensaje genérico `"Correo o contraseña incorrectos."`.

---

## 8. Validaciones faltantes y detección incompleta de traslapes al crear reservas

- **Categoría:** Reglas del negocio
- **Dónde estaba:** `Reservas.Web/Controllers/ReservasController.cs` (líneas 30–54)
- **Qué estaba mal:**
  1. El método `Crear` (POST) no comprobaba `ModelState.IsValid`, permitiendo crear reservas con `Motivo` vacío o inválido y `SalaId` fuera de rango.
  2. No validaba en el servidor que la sala seleccionada existiera ni que estuviera activa (`Activa == true`), por lo que era posible enviar `SalaId=4` (*Auditorio en mantenimiento*) o un ID inexistente.
  3. No validaba que la hora de fin fuera posterior a la de inicio (`Fin > Inicio`), permitiendo reservas con duración cero o negativa.
  4. La verificación de traslape (`reserva.Inicio >= r.Inicio && reserva.Inicio < r.Fin`) solo comprobaba si la hora de inicio caía dentro de una reserva existente. No detectaba reservas que comenzaran antes y terminaran dentro de otra (ej. existente `10:00–12:00` y nueva `09:00–11:00`) ni reservas que envolvieran por completo una existente (ej. `09:00–13:00`).
- **Qué podría haber pasado si no se corregía:** Se habrían registrado reservas inválidas, reservas en salas fuera de servicio y dobles reservas simultáneas en una misma sala, violando directamente las reglas principales del sistema.
- **Cómo se corrigió:** Se incorporó la validación de `ModelState.IsValid` (excluyendo `UsuarioCorreo`, que se asigna en el servidor), se verificó que la sala exista y tenga `Activa == true`, se exigió `reserva.Fin > reserva.Inicio` y se corrigió la condición de traslape de intervalos a `reserva.Inicio < r.Fin && reserva.Fin > r.Inicio` (bloqueando cualquier solapamiento y permitiendo reservas contiguas).

---

## Verificación realizada

- Compilación completa de la solución (`dotnet build Reservas.slnx`) con **0 errores y 0 advertencias**.
- Pruebas funcionales y de abuso sobre la aplicación en ejecución comprobando:
  - Persistencia de reservas tras crearlas y listarlas.
  - Arranque usando únicamente `dotnet user-secrets` (sin credenciales en `appsettings.json`).
  - Ausencia de contraseñas en los logs del servidor.
  - Bloqueo de `/Admin/Reservas` para cuentas `Estudiante` y acceso correcto para `Admin`.
  - Bandera `HttpOnly` presente en la cookie de autenticación.
  - Rechazo de redirecciones externas en `ReturnUrl`.
  - Mensaje de error genérico idéntico para correo inexistente y contraseña incorrecta.
  - Rechazo de motivo vacío, sala inactiva (`SalaId=4`), `Fin <= Inicio`, traslape parcial y traslape envolvente, permitiendo reservas contiguas válidas.
