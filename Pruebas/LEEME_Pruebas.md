# Pruebas XUnit — cómo agregarlas y ejecutarlas

## Qué hay en el zip

| Ruta | Qué es |
|---|---|
| `Pruebas/MoldeMVC_Core.Pruebas/` | Proyecto XUnit (.NET 9) |
| `Pruebas/Matriz_Casos_Prueba.md` | Matriz PU-01..PU-08 y CP-001..CP-032, pasos manuales e informe |
| `src/MoldeMVC_Core.slnx` | Solución con el proyecto de pruebas agregado (una línea nueva) |

Copie la carpeta `Pruebas` en la **raíz del repositorio**, al lado de `src` y `database`, y reemplace `src/MoldeMVC_Core.slnx`.

**El proyecto de la aplicación no se modifica.**

## Requisitos para ejecutar
1. MongoDB corriendo en `mongodb://localhost:27017`, con la base `AerolineaVIP_MongoBD` ya creada con los scripts de `database/`.
2. Nada más. SQL Server **no** se usa en las pruebas.

## Qué bases usan las pruebas (la base del proyecto no se modifica)

**Identity.** Usa una base **en memoria** (EF Core InMemory). Al arrancar, se ejecuta `RolesUsuarios.InicializarAsync`, igual que la aplicación: crea los mismos roles, permisos y usuarios. La base `AerolineaVIP_Core_Identity` de SQL Server no se toca.

**MongoDB.** Usa una base **temporal** llamada `AerolineaVIP_Pruebas_<fecha_hora>`.
- De `AerolineaVIP_MongoBD` solo **lee**: el `$jsonSchema` de cada colección, sus índices, los catálogos y los datos del emisor.
- Con eso arma la base temporal y carga los datos de prueba del enunciado (13.7.1).
- Al terminar la ejecución, la base temporal se borra.

**Conexión distinta.** Si la conexión o el nombre de la base son otros, defina estas variables de entorno antes de abrir Visual Studio:
- `AEROLINEA_PRUEBAS_MONGO`, por ejemplo `mongodb://localhost:27017`;
- `AEROLINEA_PRUEBAS_BD_ORIGEN`, por ejemplo `AerolineaVIP_MongoBD`.

## Ejecutar
1. Abrir `src/MoldeMVC_Core.slnx` en Visual Studio. La primera compilación descarga los paquetes NuGet: xunit, el runner y EF Core InMemory.
2. Ir a **Prueba > Explorador de pruebas** y pulsar **Ejecutar todas**.
3. Para verlas por caso: **Agrupar por > Rasgos**. Cada prueba tiene el rasgo `Caso` (PU-01 … CP-032).

**Resultado esperado:**
- Todas en verde, salvo CP-032.
- CP-032 queda en rojo porque RF-049 (auditoría) no está implementado.
- CP-029, CP-030 y CP-031 aparecen como omitidas: son manuales. Sus pasos están en la matriz.

## Evidencia
- Una captura del Explorador de pruebas con el resumen (verdes / rojas / omitidas).
- Una captura por caso crítico.
- Las capturas de las pruebas manuales.
- Las causas de los rojos, anotadas en el informe de la matriz.
