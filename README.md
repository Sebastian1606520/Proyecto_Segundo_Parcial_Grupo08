# Aerolínea VIP · Segundo Parcial (ASP.NET Core 9)

Sistema web monolítico MVC para la compra, reserva y administración de pasajes de la Aerolínea VIP.

- **SQL Server**: solo identidad (ASP.NET Core Identity), base `AerolineaVIP_Core_Identity`.
- **MongoDB**: todos los datos operacionales, base `AerolineaVIP_MongoBD` (11 colecciones).
- Todas las operaciones de datos son asíncronas (`async/await`, RT-09).

## Estructura

| Carpeta | Contenido |
|---|---|
| `Data/` | `ApplicationDbContext` (Identity) y `AerolineaMongoContext` (colecciones de Mongo) |
| `Models/` | Una clase por colección con solo los campos (`Vuelo.cs`) y su clase parcial (`Vuelo_Partial.cs`) con `[ModelMetadataType]` (Display, Required, etc.) y los cálculos; `MongoDbSettings.cs` |
| `Models/Utilitario/` | `PermisoRolModelos.cs`: módulos y acciones de los permisos |
| `Utilitario/Roles/` | `RolesUsuarios.cs`: roles, usuarios y permisos iniciales creados por código |
| `Utilitario/Permisos/` | `PermisosRol.cs`: consulta y guarda los permisos (claims) de cada rol; `AutorizarPermisoAttribute`: protege cada acción de los CRUD según el permiso del rol |
| `Utilitario/Validaciones/` | `Cedula.cs`: validación de la cédula ecuatoriana (módulo 10) |
| `Controllers/` | En singular: `Home`, `Admin`, `Rol`, `Permiso`, `CheckIn`, `Comprobante` y los CRUD `Aeropuerto`, `Ruta`, `Aeronave`, `Vuelo`, `Itinerario`, `Pasajero`, `Reserva`, `Asignacion`, `Compra`, `Catalogo`, `DatosEmisor` |
| `Views/` | Cada vista con `@using MoldeMVC_Core.Models`, `@model` y `Layout`; sin variables locales (los cálculos vienen del controlador por `ViewBag` o de la clase parcial) |
| `Areas/Identity/` | Login por usuario, registro con rol, login federado y acceso denegado |

## Roles y permisos

- **Superusuario** y **Administrador**: en *Seguridad → Roles* crean, renombran y eliminan roles (los 4 del sistema no se eliminan); en *Seguridad → Permisos por rol* activan Crear, Ver, Actualizar y Eliminar de cada mantenimiento (los 11 CRUD) para cada rol; en la gestión de usuarios asignan el rol de cada usuario.
- El **Administrador** no puede asignar el rol Superusuario ni modificar cuentas administrativas.
- Con «Ver» en un módulo, el mantenimiento aparece en el menú *Mantenimiento*. Sin «Actualizar», el botón «Editar» no aparece ni en la lista ni en el detalle, y la URL directa lleva a *Acceso denegado*.
- Permisos iniciales: Administrador con Crear, Ver y Actualizar en todos los módulos (Asignaciones solo Ver); Counter con Ver en Vuelos, Reservas, Compras, Pasajeros y Asignaciones. Se cargan una sola vez; después mandan los que configure el Superusuario.

## Puesta en marcha

1. **MongoDB** (servicio en `localhost:27017`):
   ```
   mongosh --file database/01_Estructura_AerolineaVIP_Mongo.js
   mongosh --file database/02_Datos_AerolineaVIP_Mongo.js
   ```
2. **SQL Server**: la aplicación crea la base `AerolineaVIP_Core_Identity` al arrancar (migración del molde). También está el script `database/Core_AerolineaVipIdentity.sql`.
   Debe ser una base nueva: si ya existe una con tablas AspNet de otro proyecto (por ejemplo del primer parcial), la migración falla.
   La cadena usa `Trusted_Connection=True`; si su servidor tiene nombre de instancia, cambie `Server=.` por `Server=.\\SQLEXPRESS`.
3. Abrir `src/MoldeMVC_Core.slnx` en Visual Studio. La solución tiene dos proyectos: la aplicación (`MoldeMVC_Core`) y las pruebas (`MoldeMVC_Core.Pruebas`).
   Al abrirla por primera vez después de descomprimir, Visual Studio puede tomar el proyecto de pruebas como principal y entonces no abre la página.
   Para evitarlo: en el **Explorador de soluciones**, clic derecho sobre **MoldeMVC_Core** → **Establecer como proyecto de inicio**.
   Después ejecutar con el perfil **https**.
4. Los vuelos del script llegan hasta el 08/11/2026. Para tener vuelos futuros, ingrese como
   Administrador → **Administración → Administrar vuelos** → **Generar vuelos del rango**.
5. Pruebas XUnit: **Prueba → Explorador de pruebas → Ejecutar todas**. Los requisitos y el informe de resultados están en `Pruebas/LEEME_Pruebas.md` y `Pruebas/Matriz_Casos_Prueba.md`.

## Usuarios de prueba (creados por código)

| Rol | Usuario | Contraseña |
|---|---|---|
| Superusuario | `SuperUsuario` | `Superadmin123!` |
| Administrador | `Administrador` | `Admin123!` |
| Counter | `Counter01` | `Counter123!` |
| Pasajero | `Pasajero01` | `Pasajero123!` |

El registro público solo crea cuentas con rol **Pasajero**. Solo el Superusuario puede registrar cuentas con otro rol.

## Login federado (Microsoft y GitHub)

Los botones de Microsoft y GitHub aparecen en las pantallas de inicio de sesión y de registro. Las cuentas creadas con Microsoft o GitHub reciben el rol **Pasajero**. Si la cuenta de GitHub tiene el correo oculto, el sistema lo pide antes de crear la cuenta.

### Dónde están las claves

Las claves reales **no se suben a GitHub**. `appsettings.json` solo trae valores de relleno:

```json
"MicrosoftClientId": "SIN_CONFIGURAR_USAR_USER_SECRETS",
"MicrosoftSecretId": "SIN_CONFIGURAR_USAR_USER_SECRETS",
"GitHubClientId": "SIN_CONFIGURAR_USAR_USER_SECRETS",
"GitHubClientSecret": "SIN_CONFIGURAR_USAR_USER_SECRETS",
```

Las claves reales van en **User Secrets**, que se guardan fuera del proyecto, en el perfil de Windows de cada desarrollador. ASP.NET Core lee primero `appsettings.json` y después User Secrets (en el entorno Development, que es el que usa Visual Studio). Cuando una clave está en los dos, gana User Secrets:

- **Con User Secrets configurados:** se usan las claves reales y el login federado funciona.
- **Sin User Secrets:** se usan los valores de relleno. La aplicación abre y funciona completa; solo el ingreso con Microsoft o GitHub muestra un error del proveedor al pulsar su botón.

Para cargarlas en Visual Studio: clic derecho en el proyecto `MoldeMVC_Core` → **Administrar secretos de usuario**, y pegar:

```json
{
  "MicrosoftClientId": "ID_DE_APLICACION_CLIENTE",
  "MicrosoftSecretId": "VALOR_DEL_SECRETO",
  "GitHubClientId": "CLIENT_ID_DE_LA_OAUTH_APP",
  "GitHubClientSecret": "CLIENT_SECRET_DE_LA_OAUTH_APP"
}
```

O desde la terminal, en `src/MoldeMVC_Core`:

```
dotnet user-secrets set "MicrosoftClientId" "ID_DE_APLICACION_CLIENTE"
dotnet user-secrets set "MicrosoftSecretId" "VALOR_DEL_SECRETO"
dotnet user-secrets set "GitHubClientId" "CLIENT_ID_DE_LA_OAUTH_APP"
dotnet user-secrets set "GitHubClientSecret" "CLIENT_SECRET_DE_LA_OAUTH_APP"
```

### Cómo obtener las credenciales de Microsoft

1. Entrar a [portal.azure.com](https://portal.azure.com) → **Microsoft Entra ID** → **Registros de aplicaciones** → **Nuevo registro**.
2. Poner un nombre y, en tipos de cuenta, elegir **Cuentas en cualquier directorio organizativo y cuentas personales de Microsoft**.
3. En **URI de redirección**, elegir **Web** y escribir `https://localhost:7219/signin-microsoft`. Pulsar **Registrar**.
4. En **Información general**, copiar el **Id. de aplicación (cliente)**: es `MicrosoftClientId`.
5. En **Certificados y secretos** → **Nuevo secreto de cliente**, crear el secreto y copiar su **Valor** (no el «Id. de secreto»): es `MicrosoftSecretId`. El valor solo se muestra una vez.

### Cómo obtener las credenciales de GitHub

1. En GitHub: **Settings** → **Developer settings** → **OAuth Apps** → **New OAuth App**.
2. Completar:
   - **Homepage URL:** `https://localhost:7219`
   - **Authorization callback URL:** `https://localhost:7219/signin-github`
3. Pulsar **Register application** y copiar el **Client ID**: es `GitHubClientId`.
4. Pulsar **Generate a new client secret** y copiar el secreto: es `GitHubClientSecret`. Solo se muestra una vez.

Las dos direcciones usan el puerto 7219 del perfil **https** de `launchSettings.json`. Si se cambia el puerto, hay que cambiarlo también en Azure y en GitHub.

### Entrega al docente

En el ZIP compartido con el docente, `appsettings.json` ya tiene puestas las claves reales en lugar de los valores de relleno, para que pueda probar el login federado sin configurar User Secrets. Esas claves no están en este repositorio.

## Documentación

La documentación de la primera entrega está en `docs/`.