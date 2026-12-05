# Matriz de casos de prueba — Aerolínea VIP (Grupo 08, Segundo Parcial)

Esta matriz sigue el enunciado:
- 13.3: pruebas unitarias PU-01 a PU-08;
- 13.7: casos CP-001 a CP-032, con el mismo requerimiento que indica la tabla del enunciado;
- 13.7.1: datos de prueba;
- 13.8: criterio verde/rojo.

No es la matriz de trazabilidad: según 13.9, esa queda para el Tercer Parcial.

**Código de pruebas:** proyecto XUnit `Pruebas/MoldeMVC_Core.Pruebas`, generado con IA.

**Cómo filtrar en el Explorador de pruebas:** agrupar por *Rasgo* (Trait) `Caso`.

**Columna «Resultado»:** se completa al ejecutar.
- **Verde:** el resultado coincide con el esperado.
- **Rojo:** el resultado es distinto, hay una excepción o se supera el tiempo. Anotar la causa.

**Evidencia:** captura del Explorador de pruebas con el caso seleccionado o, en las pruebas manuales, captura de la pantalla.

## Datos de prueba (13.7.1)

La clase `DatosPrueba` los crea en una base temporal de MongoDB.

| Grupo | Datos |
|---|---|
| Aeronaves | AV-01, AV-02 y AV-03 (Embraer Phenom 300E, DISPONIBLE). |
| Capacidad | 7 asientos por aeronave (1D, 2D, 2I, 3D, 3I, 4D, 4I). |
| Ruta Guayaquil | UIO→GYE y GYE→UIO martes, jueves y sábado (09:00, 14:00, 19:00). |
| Ruta Manta | UIO→MEC y MEC→UIO lunes, miércoles y viernes (09:00, 14:00, 19:00). |
| Ruta Galápagos | 4 tramos dominicales: UIO→GYE 09:00, GYE→GPS 11:00, GPS→GYE 15:00, GYE→UIO 18:00. |
| Pasajeros | Personas ficticias con cédulas de prueba válidas (módulo 10). |
| Usuarios | Los mismos usuarios iniciales de la aplicación: SuperUsuario, Administrador, Counter01 y Pasajero01. Además, PasajeroPrueba02 para los casos de reserva ajena. |

## Pruebas unitarias (13.3)

| Código | Componente | Verificación | Resultado esperado | Prueba XUnit | Resultado | Evidencia |
|---|---|---|---|---|---|---|
| PU-01 | Capacidad de aeronave | Ocupación superior a siete | Rechazada | `PU01_CapacidadDeAeronave_OcupacionSuperiorASieteRechazada` | | |
| PU-02 | Validación de itinerario | Fecha incompatible con el día de operación | No es un vuelo programado válido | `PU02_ValidacionDeItinerario_FechaFueraDelDiaDeOperacion` | | |
| PU-03 | Continuidad de tramos | Destino distinto del origen del siguiente tramo | Itinerario rechazado | `PU03_ContinuidadDeTramos_ConexionSinContinuidadRechazada` | | |
| PU-04 | Validación de asiento | Asiento no válido (0 y 8) | No se acepta | `PU04_ValidacionDeAsiento_AsientoNoValido` | | |
| PU-05 | Estado de reserva | Transición no permitida | Estado consistente | `PU05_EstadoDeReserva_TransicionNoPermitida` | | |
| PU-06 | Estado de pago | Pago rechazado tratado como aprobado | No se presenta como pagado | `PU06_EstadoDePago_RechazadoNoSePresentaComoPagado` | | |
| PU-07 | Permisos | Acción fuera del rol | Denegada | `PU07_Permisos_AccionFueraDelRolDenegada` | | |
| PU-08 | Validación de datos | Campos obligatorios ausentes | Se informa el error | `PU08_ValidacionDeDatos_CamposObligatoriosAusentes`, `PU08_ValidacionDeDatos_Cedula` (7 datos) | | |

PU-02 y PU-04 usan la base temporal porque la regla vive en la acción del controlador. PU-07 usa Identity en memoria.

## Casos de prueba (13.7)

| ID | Req. | Escenario | Prioridad | Tipo | Prueba XUnit | Resultado | Evidencia |
|---|---|---|---|---|---|---|---|
| CP-001 | RF-001 | Registro válido | Alta | Funcional | `CP001_RegistroValido` | | |
| CP-002 | RF-002 | Inicio de sesión válido | **Crítica** | Funcional | `CP002_InicioDeSesionValido` | | |
| CP-003 | RF-002, RF-005 | Credenciales incorrectas | **Crítica** | Funcional | `CP003_CredencialesIncorrectas` | | |
| CP-004 | RF-005 | Acceso administrativo indebido | **Crítica** | Funcional | `CP004_AccesoAdministrativoIndebido` | | |
| CP-005 | RF-009 | Búsqueda por origen, destino y fecha | Alta | Funcional | `CP005_BusquedaPorOrigenDestinoYFecha` | | |
| CP-006 | RF-011 | Día de operación no válido | **Crítica** | Funcional | `CP006_DiaDeOperacionNoValido` | | |
| CP-007 | RF-010, RF-012 | Verificación de horarios | Alta | Funcional | `CP007_VerificacionDeHorarios` | | |
| CP-008 | RF-013, RF-052 | Viaje a Galápagos con escala | **Crítica** | Funcional | `CP008_ViajeAGalapagosConEscala` | | |
| CP-009 | RF-017 | Límite de siete asientos | **Crítica** | Funcional | `CP009_LimiteDeSieteAsientos` | | |
| CP-010 | RF-018, RF-019 | Asignación de aeronave con conflicto horario | **Crítica** | Funcional | `CP010_AsignacionDeAeronaveConConflictoHorario` | | |
| CP-011 | RF-020, RF-047 | Aeronave no disponible | **Crítica** | Funcional | `CP011_AeronaveNoDisponible` | | |
| CP-012 | RF-021, RF-022 | Asiento ya ocupado | **Crítica** | Funcional | `CP012_AsientoYaOcupado` | | |
| CP-013 | RF-050 | Solicitudes concurrentes | **Crítica** | Funcional (concurrencia) | `CP013_SolicitudesConcurrentes` | | |
| CP-014 | RF-024 | Datos obligatorios del pasajero | Alta | Funcional | `CP014_DatosObligatoriosDelPasajero` | | |
| CP-015 | RF-025, RF-026 | Creación de reserva | **Crítica** | Funcional | `CP015_CreacionDeReserva` | | |
| CP-016 | RF-027 | Consulta de reservas propias | Alta | Funcional | `CP016_ConsultaDeReservasPropias` | | |
| CP-017 | RF-029, RF-030 | Compra con pago aprobado | **Crítica** | Funcional | `CP017_CompraConPagoAprobado` | | |
| CP-018 | RF-030 | Pago rechazado | **Crítica** | Funcional | `CP018_PagoRechazado` | | |
| CP-019 | RF-032 | Cancelación | Alta | Funcional | `CP019_Cancelacion` | | |
| CP-020 | RF-035, RF-036 | Check-in válido | Alta | Funcional | `CP020_CheckInValido` | | |
| CP-021 | RF-035, RF-036 | Check-in no autorizado | **Crítica** | Funcional | `CP021_CheckInNoAutorizado` | | |
| CP-022 | RF-031, RF-033 | Consulta de comprobante | Alta | Funcional | `CP022_ConsultaDeComprobante` | | |
| CP-023 | RF-038, RF-039 | Asistencia desde counter | Alta | Funcional | `CP023_AsistenciaDesdeCounter` | | |
| CP-024 | RF-043, RF-044 | Gestión administrativa | Alta | Funcional | `CP024_GestionAdministrativa` | | |
| CP-025 | RF-045, RF-046 | Reporte de ocupación | Media | Funcional | `CP025_ReporteDeOcupacion` | | |
| CP-026 | RF-048 | Integridad referencial | **Crítica** | Funcional | `CP026_IntegridadReferencial` | | |
| CP-027 | RF-051 | Validación en servidor | **Crítica** | Funcional | `CP027_ValidacionEnServidor` | | |
| CP-028 | RF-034 | Solicitud repetida | **Crítica** | Funcional (concurrencia) | `CP028_SolicitudRepetida` | | |
| CP-029 | RNF-009 | Diseño adaptable | Alta | Manual (UI) | `CP029_DisenoAdaptable` (omitida en XUnit) | | |
| CP-030 | RNF-017 | Accesibilidad básica | Media | Manual (UI) | `CP030_AccesibilidadBasica` (omitida en XUnit) | | |
| CP-031 | RNF-013 | Restauración de respaldo | **Crítica** | Manual | `CP031_RestauracionDeRespaldo` (omitida en XUnit) | | |
| CP-032 | RF-049 | Trazabilidad | Alta | Funcional | `CP032_Trazabilidad` | **Rojo esperado** | |

### Qué hace cada caso automático

- **CP-001.** Envía el formulario de registro, intentando elegir el rol Administrador. Se espera que la cuenta quede creada solo con el rol Pasajero.
- **CP-002.** Inicia sesión con Pasajero01. Se espera la redirección, la cookie de sesión y el acceso a «Mis reservas». Sin sesión, ese acceso se niega.
- **CP-003.** Prueba una contraseña incorrecta y un usuario inexistente. Se espera el mismo mensaje, «Usuario o contraseña incorrectos.», sin cookie.
- **CP-004.** Con sesión de Pasajero intenta abrir Gestion, Reportes y EliminarUsuario del panel admin y crear vuelos. El acceso se deniega: en el permiso de crear vuelos el resultado es ForbidResult.
- **CP-005.** Busca UIO→GYE un martes. Se esperan solo los vuelos de esa ruta y fecha, ordenados por hora.
- **CP-006.** Prueba tres casos:
  - Galápagos un martes: se rechaza.
  - Directo un domingo: se rechaza.
  - UIO→GYE un miércoles: no se puede programar y la búsqueda no lo muestra.
- **CP-007.** En la ida UIO→GYE se esperan 09:00–10:00, Quito→Guayaquil. En la vuelta, 14:00–15:00, Guayaquil→Quito.
- **CP-008.** Busca Galápagos un domingo. Se esperan los 4 tramos en orden UIO→GYE→GPS y GPS→GYE→UIO, con continuidad y tiempo en tierra.
- **CP-009.**
  - Vuelo con los 7 asientos ocupados: el asiento 8 y un asiento ocupado se rechazan.
  - El vuelo queda con 0 disponibles y no se vende.
- **CP-010.** AV-01 llega a GYE a las 10:00. Se le asigna un vuelo que sale de GYE a las 10:15: se rechaza por conflicto operativo. AV-02 sí se acepta.
- **CP-011.** Con AV-03 marcada NO_DISPONIBLE, se intenta crear un vuelo con ella. Se rechaza y el vuelo no se crea.
- **CP-012.** Dos situaciones con asiento ocupado:
  - El asiento ya está reservado en la pantalla 8: se rechaza.
  - Otro cliente lo toma entre la pantalla 8 y la 10: la confirmación vuelve a la selección de asiento.
- **CP-013.** Queda un solo asiento y dos clientes confirman a la vez. Una sola reserva lo obtiene y la otra no deja datos a medias.
- **CP-014.** Pasajero sin nombres: se espera el error, sin pasajero ni asignación guardados.
- **CP-015.** Recorre las pantallas 8, 9 y 10. Se espera una reserva RV######## en estado PENDIENTE, con titular, expiración y una asignación por pasajero.
- **CP-016.** «Mis reservas» muestra solo las del usuario. Abrir una reserva ajena da un mensaje neutral.
- **CP-017.** Pago VISA aprobado. Se espera:
  - reserva CONFIRMADA;
  - compra PAGADA con un pago APROBADO;
  - importe cuadrado;
  - factura y confirmación emitidas;
  - solo los 4 últimos dígitos guardados.
- **CP-018.** Tarjeta terminada en 0000 (rechazo simulado). Se espera la reserva PENDIENTE, sin compra PAGADA, y la pantalla 12 no la muestra como pagada.
- **CP-019.** Dos cancelaciones:
  - Una pendiente se cancela.
  - Una pagada con más de 48 h queda con la compra ANULADA, el pago REVERSADO y una nota de crédito.

  En los dos casos el asiento vuelve a estar disponible.
- **CP-020.** Reserva pagada con vuelo dentro de la ventana de check-in. Se espera el check-in COMPLETADO.
- **CP-021.** Dos intentos de check-in que se deniegan sin registrar nada:
  - reserva sin pagar;
  - reserva ajena, aunque el otro cliente conozca el código y el documento.
- **CP-022.** Factura del titular con su número, estado EMITIDO y pago APROBADO. Otro cliente no la ve. El comprobante de check-in aparece y el pase se abre.
- **CP-023.** El counter hace dos acciones:
  - consulta y cancela la reserva de un cliente;
  - reserva a nombre del cliente con su correo: el titular queda registrado.
- **CP-024.** El Administrador tiene el permiso y confirma un vuelo. No puede dejar sin aeronave un vuelo con asientos vendidos.
- **CP-025.** El reporte de ocupación de una fecha y ruta coincide con los conteos guardados en MongoDB.
- **CP-026.** Se intenta reservar en un vuelo inexistente, desde la pantalla 8 y desde una sesión manipulada. No se crea ninguna reserva ni asignación.
- **CP-027.** POST directo sin validación del navegador, en dos formularios:
  - cédula inválida en la pantalla 9;
  - aeropuerto sin nombre y con IATA inválido.

  Se espera el rechazo y nada guardado.
- **CP-028.** Se repite la confirmación de la reserva y se envía el mismo pago dos veces a la vez y una tercera después. Se espera una sola reserva, una compra y un solo pago aprobado.
- **CP-032.** Tras modificar un vuelo, busca un registro de auditoría. **Queda en rojo:** RF-049 (colección de auditoría) no está implementado. Agregar esa colección cambiaría la base, y eso no está permitido. Se reporta como rojo con esa causa (instructivo 5.4).

### Pasos de las pruebas manuales

**CP-029 Diseño adaptable (RNF-009).**
1. Ejecutar la aplicación.
2. En el navegador, abrir las herramientas de desarrollo (F12) y activar el modo dispositivo.
3. Revisar Inicio, Buscar vuelos, Selección de asiento, Pasajeros, Confirmar y Check-in en tres anchos:
   - escritorio: 1366 px;
   - tablet: 768 px;
   - móvil: 375 px.
4. **Esperado:** controles usables, sin desplazamiento horizontal y sin perder información esencial.
5. **Evidencia:** una captura por pantalla y ancho.

**CP-030 Accesibilidad básica (RNF-017).**
1. Recorrer con Tab y Shift+Tab los formularios de Login, Buscar vuelos, Pasajeros y Pago.
2. **Esperado:** foco visible, orden lógico, cada campo con su etiqueta y mensajes de error legibles junto al campo.
3. **Evidencia:** capturas con el foco visible y con un mensaje de error.

**CP-031 Restauración de respaldo (RNF-013).**
1. En un entorno controlado, sin tocar la base del proyecto:
   `mongodump --db AerolineaVIP_MongoBD --out respaldo`
2. Restaurar con:
   `mongorestore --nsFrom "AerolineaVIP_MongoBD.*" --nsTo "AerolineaVIP_Restaurada.*" respaldo`
3. Comparar con `countDocuments()` el número de documentos de cada colección en las dos bases.
4. **Esperado:** mismos conteos.
5. **Evidencia:** captura de los comandos y los conteos.
6. Al terminar, se puede borrar `AerolineaVIP_Restaurada`.

## Informe de resultados

| Total | Verdes | Rojos | Omitidas (manuales) | Críticas en rojo |
|---|---|---|---|---|
| | | | 3 | |

Causas de los casos en rojo:

| Caso | Causa |
|---|---|
| CP-032 | RF-049 (auditoría) no implementado en esta entrega. |
| | |
