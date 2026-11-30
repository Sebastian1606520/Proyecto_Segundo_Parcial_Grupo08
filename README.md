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
3. Abrir `MoldeMVC_Core.slnx` en Visual Studio y ejecutar con el perfil **https**.
4. Los vuelos del script llegan hasta el 08/11/2026. Para tener vuelos futuros, ingrese como
   Administrador → **Administración → Administrar vuelos** → **Generar vuelos del rango**.

## Usuarios de prueba (creados por código)

| Rol | Usuario | Contraseña |
|---|---|---|
| Superusuario | `SuperUsuario` | `Superadmin123!` |
| Administrador | `Administrador` | `Admin123!` |
| Counter | `Counter01` | `Counter123!` |
| Pasajero | `Pasajero01` | `Pasajero123!` |

El registro público solo crea cuentas con rol **Pasajero**. Solo el Superusuario puede registrar cuentas con otro rol.

## Login federado (Microsoft y GitHub)

Configurado según la guía de clase. Para esta entrega las claves van en `appsettings.json`:

```json
"MicrosoftClientId": "ID_DE_APLICACION_CLIENTE",
"MicrosoftSecretId": "VALOR_DEL_SECRETO",
"GitHubClientId": "CLIENT_ID_DE_LA_OAUTH_APP",
"GitHubClientSecret": "CLIENT_SECRET_DE_LA_OAUTH_APP",
```

- URI de redirección en Azure (Microsoft Entra ID): `https://localhost:7219/signin-microsoft`
- En GitHub: *Settings → Developer settings → OAuth Apps → New OAuth App*, con Homepage URL `https://localhost:7219` y Authorization callback URL `https://localhost:7219/signin-github`

Los botones de Microsoft y GitHub aparecen en las pantallas de inicio de sesión y de registro. Las cuentas creadas con Microsoft o GitHub reciben el rol **Pasajero**. Si la cuenta de GitHub tiene el correo oculto, el sistema lo pide antes de crear la cuenta.

## Documentación

La documentación de la primera entrega está en `docs/`.
