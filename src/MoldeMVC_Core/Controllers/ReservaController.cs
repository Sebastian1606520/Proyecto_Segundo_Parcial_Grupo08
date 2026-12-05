using MongoDB.Bson;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using MongoDB.Driver;
using MoldeMVC_Core.Data;
using MoldeMVC_Core.Models;
using Microsoft.AspNetCore.Identity;
using MoldeMVC_Core.Models.Utilitario;
using MoldeMVC_Core.Utilitario.Permisos;
using MoldeMVC_Core.Utilitario.Calculos;

namespace MoldeMVC_Core.Controllers
{
    [Authorize]
    public class ReservaController : Controller
    {
        private readonly AerolineaMongoContext _context;
        private readonly RoleManager<IdentityRole> _roleManager;
        private readonly UserManager<IdentityUser> _userManager;

        public ReservaController(AerolineaMongoContext context, UserManager<IdentityUser> userManager, RoleManager<IdentityRole> roleManager)
        {
            _roleManager = roleManager;
            _context = context;
            _userManager = userManager;
        }

        private string UsuarioId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

        // DP-11: número de asiento guardado en la base → código de cabina
        private static readonly string[] CodigosAsiento = { "", "1D", "2D", "2I", "3D", "3I", "4D", "4I" };

        private static string CodigoAsiento(int numero) => numero >= 1 && numero <= 7 ? CodigosAsiento[numero] : numero.ToString();

        // ===================== Selección temporal en sesión =====================
        // No es una reserva hasta que se confirma en la pantalla 10.

        private static string Unir<T>(IEnumerable<T> valores) => string.Join(",", valores);

        private static List<int> Numeros(string? texto) =>
            string.IsNullOrEmpty(texto) ? new List<int>() : texto.Split(',').Select(int.Parse).ToList();

        private static List<string> Textos(string? texto) =>
            string.IsNullOrEmpty(texto) ? new List<string>() : texto.Split(',').ToList();

        private async Task<List<Vuelo>?> TramosDeSesionAsync()
        {
            var ids = Textos(HttpContext.Session.GetString("Reserva_Tramos"));
            if (ids.Count == 0) return null;

            var vuelos = await _context.Vuelos.Find(v => ids.Contains(v.Id)).ToListAsync();
            return vuelos.Count == ids.Count ? ids.Select(id => vuelos.First(v => v.Id == id)).ToList() : null;
        }

        private List<List<int>> AsientosDeSesion(int tramos)
        {
            var lista = new List<List<int>> { Numeros(HttpContext.Session.GetString("Reserva_Asientos")) };
            if (tramos > 1) lista.Add(Numeros(HttpContext.Session.GetString("Reserva_AsientosTramo2")));
            return lista;
        }

        private void LimpiarOperacion()
        {
            foreach (var clave in new[] { "Reserva_Tramos", "Reserva_Asientos", "Reserva_AsientosTramo2", "Reserva_PasajerosIds" })
            {
                HttpContext.Session.Remove(clave);
            }
        }

        // ===================== Pantalla 8: selección de asiento =====================

        [HttpGet]
        public async Task<IActionResult> SeleccionAsiento(string? id, int pasajeros = 1)
        {
            if (!ObjectId.TryParse(id, out _)) return NotFound();
            var vuelo = await _context.Vuelos.Find(v => v.Id == id).FirstOrDefaultAsync();
            if (vuelo == null)
            {
                TempData["Error"] = "El vuelo seleccionado no está disponible o ha sido cancelado.";
                return RedirectToAction("Buscar", "Vuelo");
            }

            var vuelosDelDia = await _context.Vuelos.Find(v => v.FechaOperacion == vuelo.FechaOperacion).ToListAsync();
            var tramos = Vuelo.TramosDelItinerario(vuelo, vuelosDelDia);
            if (tramos == null)
            {
                TempData["Error"] = "El itinerario de este vuelo no está completo; no puede reservarse.";
                return RedirectToAction("Buscar", "Vuelo");
            }

            int cantidad = Math.Clamp(pasajeros, 1, 7);
            await _context.CargarOcupacionesAsync(tramos);

            // Misma regla que usa Resultados, repetida en el servidor
            if (tramos.Any(t => !t.EsVendible(cantidad)))
            {
                TempData["Error"] = "Este vuelo ya no está disponible para " + cantidad + " pasajero(s): está cancelado, sin aeronave, sin cupo suficiente o muy próximo a salir.";
                return RedirectToAction("Resultados", "Vuelo", new
                {
                    origenId = tramos.First().Ruta.Origen.AeropuertoId,
                    destinoId = tramos.Last().Ruta.Destino.AeropuertoId,
                    fecha = vuelo.FechaOperacion.ToString("yyyy-MM-dd"),
                    pasajeros = cantidad
                });
            }

            foreach (var t in tramos)
            {
                var aeronave = await _context.Aeronaves.Find(a => a.Id == t.Aeronave!.AeronaveId).FirstOrDefaultAsync();
                t.CargarCabina(aeronave);
            }

            ViewBag.Tramos = tramos;
            ViewBag.Pasajeros = cantidad;
            ViewBag.EsItinerario = tramos.Count > 1;
            ViewBag.UltimoTramo = tramos.Last();
            return View(tramos.First());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SeleccionAsiento(string vueloId, int pasajeros, List<int> asientosSeleccionados, List<int> asientosTramo2)
        {
            if (!ObjectId.TryParse(vueloId, out _)) return NotFound();
            var vuelo = await _context.Vuelos.Find(v => v.Id == vueloId).FirstOrDefaultAsync();
            var tramos = vuelo == null ? null
                : Vuelo.TramosDelItinerario(vuelo, await _context.Vuelos.Find(v => v.FechaOperacion == vuelo.FechaOperacion).ToListAsync());
            if (tramos == null)
            {
                TempData["Error"] = "Debe seleccionar un vuelo válido para continuar.";
                return RedirectToAction("Buscar", "Vuelo");
            }

            await _context.CargarOcupacionesAsync(tramos);
            var seleccionPorTramo = new List<List<int>> { asientosSeleccionados, asientosTramo2 };

            // RNP-04: cada tramo se valida en el servidor
            for (int k = 0; k < tramos.Count; k++)
            {
                var seleccion = seleccionPorTramo[k] ?? new List<int>();
                string tramoTexto = tramos.Count > 1 ? " en el tramo " + (k + 1) : "";
                string? error = null;

                if (seleccion.Count != pasajeros)
                    error = "Debe asignar un asiento a cada pasajero" + tramoTexto + " antes de continuar.";
                else if (seleccion.Distinct().Count() != pasajeros)
                    error = "No puede asignar el mismo asiento a más de un pasajero" + tramoTexto + ".";
                else if (seleccion.Any(n => n < 1 || n > tramos[k].Capacidad))
                    error = "El asiento no existe en la distribución de la aeronave asignada.";
                else if (seleccion.Any(n => tramos[k].Ocupaciones.Any(o => o.NumeroAsiento == n)))
                    error = "Uno de los asientos elegidos" + tramoTexto + " acaba de ser reservado. Por favor seleccione otro.";

                if (error != null)
                {
                    TempData["Error"] = error;
                    return RedirectToAction(nameof(SeleccionAsiento), new { id = vueloId, pasajeros });
                }
            }

            HttpContext.Session.SetString("Reserva_Tramos", Unir(tramos.Select(t => t.Id)));
            HttpContext.Session.SetString("Reserva_Asientos", Unir(asientosSeleccionados ?? new List<int>()));
            HttpContext.Session.SetString("Reserva_AsientosTramo2", tramos.Count > 1 ? Unir(asientosTramo2 ?? new List<int>()) : "");
            HttpContext.Session.Remove("Reserva_PasajerosIds");

            return RedirectToAction(nameof(Pasajeros));
        }

        // ===================== Pantalla 9: datos de pasajeros =====================

        [HttpGet]
        public async Task<IActionResult> Pasajeros()
        {
            var tramos = await TramosDeSesionAsync();
            if (tramos == null)
            {
                TempData["Error"] = "No hay una selección activa de asientos. Por favor elija sus asientos.";
                return RedirectToAction("Buscar", "Vuelo");
            }

            return VistaPasajeros(tramos, null);
        }

        // Carga la pantalla 9. Si hubo un error, conserva lo que el usuario escribió y muestra el mensaje
        private IActionResult VistaPasajeros(List<Vuelo> tramos, List<Pasajero>? ingresados)
        {
            var asientos = AsientosDeSesion(tramos.Count);
            var codigosPorPasajero = new List<List<string>>();
            for (int i = 0; i < asientos[0].Count; i++)
            {
                codigosPorPasajero.Add(asientos.Where(a => i < a.Count).Select(a => CodigoAsiento(a[i])).ToList());
            }

            ViewBag.Tramos = tramos;
            ViewBag.UltimoTramo = tramos.Last();
            ViewBag.EsItinerario = tramos.Count > 1;
            ViewBag.CodigosPorPasajero = codigosPorPasajero;
            ViewBag.TotalPasajeros = codigosPorPasajero.Count;
            ViewBag.PasajerosIngresados = ingresados;
            return View("Pasajeros", tramos.First());
        }

        // Vuelve a la pantalla 9 (sin redirigir) con el mensaje de error
        private IActionResult VolverAPasajeros(List<Vuelo> tramos, List<Pasajero> pasajeros, string mensaje)
        {
            TempData["Error"] = mensaje;
            return VistaPasajeros(tramos, pasajeros);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Pasajeros(List<Pasajero> pasajeros)
        {
            var tramos = await TramosDeSesionAsync();
            if (tramos == null)
            {
                TempData["Error"] = "La sesión ha expirado. Por favor realice su búsqueda nuevamente.";
                return RedirectToAction("Buscar", "Vuelo");
            }

            var asientos = AsientosDeSesion(tramos.Count);
            if (pasajeros == null || pasajeros.Count != asientos[0].Count)
                return VolverAPasajeros(tramos, pasajeros ?? new List<Pasajero>(), "Debe completar la información de todos los pasajeros.");

            // Data Annotations (PasajeroMetadata): los mensajes se listan arriba del formulario
            if (!ModelState.IsValid)
                return VolverAPasajeros(tramos, pasajeros, "Revise los datos de los pasajeros.");

            // Reglas adicionales: cédula con módulo 10, solo letras, fecha de nacimiento
            for (int i = 0; i < pasajeros.Count; i++)
            {
                string? error = pasajeros[i].ValidarDatosCompletos(i + 1);
                if (error != null) return VolverAPasajeros(tramos, pasajeros, error);
            }

            var documentos = pasajeros.Select(p => p.TipoDocumento.Codigo + "|" + p.NumeroDocumento).ToList();
            if (documentos.Distinct().Count() != documentos.Count)
                return VolverAPasajeros(tramos, pasajeros, "No puede ingresar el mismo número de documento para más de un pasajero.");

            // Se reutiliza el pasajero si ya existe ese documento; si no, se registra
            var ids = new List<string>();
            foreach (var p in pasajeros)
            {
                var existente = await _context.Pasajeros
                    .Find(x => x.TipoDocumento.Codigo == p.TipoDocumento.Codigo && x.NumeroDocumento == p.NumeroDocumento)
                    .FirstOrDefaultAsync();

                if (existente != null)
                {
                    var cambios = Builders<Pasajero>.Update.Set(x => x.Correo, p.Correo ?? existente.Correo)
                                                           .Set(x => x.Telefono, p.Telefono ?? existente.Telefono);
                    await _context.Pasajeros.UpdateOneAsync(x => x.Id == existente.Id, cambios);
                    ids.Add(existente.Id!);
                }
                else
                {
                    p.Id = null;
                    p.IdSql = await _context.SiguienteIdAsync(_context.Pasajeros, x => x.IdSql);
                    p.TipoDocumento.Descripcion = p.TipoDocumento.Codigo == "CEDULA" ? "Cédula de identidad" : "Pasaporte";
                    p.FechaRegistro = Fechas.Ahora;
                    p.FechaNacimiento = Fechas.ParaMongo(p.FechaNacimiento);
                    await _context.Pasajeros.InsertOneAsync(p);
                    ids.Add(p.Id!);
                }
            }

            HttpContext.Session.SetString("Reserva_PasajerosIds", Unir(ids));
            return RedirectToAction(nameof(Confirmar));
        }

        // ===================== Pantalla 10: confirmación =====================

        [HttpGet]
        public async Task<IActionResult> Confirmar()
        {
            var tramos = await TramosDeSesionAsync();
            var pasajerosIds = Textos(HttpContext.Session.GetString("Reserva_PasajerosIds"));
            if (tramos == null || pasajerosIds.Count == 0)
            {
                TempData["Error"] = "La sesión de reserva no está completa o ha expirado.";
                return RedirectToAction("Buscar", "Vuelo");
            }

            var asientos = AsientosDeSesion(tramos.Count);
            var lista = await _context.Pasajeros.Find(p => pasajerosIds.Contains(p.Id)).ToListAsync();
            var pasajeros = pasajerosIds.Select(id => lista.First(p => p.Id == id)).ToList();

            var codigos = new List<List<string>>();
            for (int i = 0; i < pasajeros.Count; i++)
            {
                codigos.Add(asientos.Select(a => CodigoAsiento(a[i])).ToList());
            }

            decimal importePorPasajero = tramos.Sum(t => t.Ruta.TarifaReferencial);

            ViewBag.Tramos = tramos;
            ViewBag.Pasajeros = pasajeros;
            ViewBag.CodigosPorPasajero = codigos;
            ViewBag.TarifasTramo = tramos.Select(t => t.Ruta.TarifaReferencial).ToList();
            ViewBag.DetalleTarifa = string.Join(" + ", tramos.Select(t => t.Ruta.TarifaReferencial.ToString("N2")));
            ViewBag.EsItinerario = tramos.Count > 1;
            ViewBag.ImportePorPasajero = importePorPasajero;
            ViewBag.TotalPagar = importePorPasajero * pasajeros.Count;
            ViewBag.RetencionMin = Reserva.RetencionReservaMin;
            ViewBag.EsCounter = User.IsInRole("Counter");
            ViewBag.CorreoCliente = TempData["CorreoCliente"] as string ?? "";
            return View(tramos.First());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Confirmar(bool? aceptarCondiciones, string? accionBoton, string? correoCliente)
        {
            var tramos = await TramosDeSesionAsync();
            var pasajerosIds = Textos(HttpContext.Session.GetString("Reserva_PasajerosIds"));
            if (tramos == null || pasajerosIds.Count == 0)
            {
                TempData["Error"] = "La sesión ha expirado. Por favor realice su búsqueda nuevamente.";
                return RedirectToAction("Buscar", "Vuelo");
            }

            if (aceptarCondiciones != true)
            {
                TempData["Error"] = "Debe aceptar las condiciones de la reserva para continuar.";
                return RedirectToAction(nameof(Confirmar));
            }

            var asientos = AsientosDeSesion(tramos.Count);
            if (asientos.Any(a => a.Count != pasajerosIds.Count))
            {
                TempData["Error"] = "La sesión de reserva no está completa o ha expirado.";
                return RedirectToAction("Buscar", "Vuelo");
            }

            // 1. Revalidación de cada tramo (control de sobreventa)
            string? volverA = await RevalidarTramosAsync(tramos, asientos, pasajerosIds);
            if (volverA != null)
            {
                if (volverA == "Buscar") return RedirectToAction("Buscar", "Vuelo");
                if (volverA == "SeleccionAsiento") return RedirectToAction(nameof(SeleccionAsiento), new { id = tramos[0].Id, pasajeros = pasajerosIds.Count });
                return RedirectToAction(nameof(Confirmar));
            }

            // 2. Vencimiento de la retención
            var ahora = Fechas.Ahora;
            DateTime? expiracion = Reserva.CalcularExpiracion(tramos, ahora);
            if (expiracion == null)
            {
                TempData["Error"] = "El vuelo sale muy pronto y ya no admite reservas.";
                return RedirectToAction("Buscar", "Vuelo");
            }

            // Titular: el usuario autenticado, o el cliente que indica el counter
            string titular = UsuarioId;
            if (User.IsInRole("Counter"))
            {
                string? clienteId = await BuscarClienteParaCounterAsync(correoCliente);
                if (clienteId == null)
                {
                    TempData["CorreoCliente"] = (correoCliente ?? "").Trim();
                    return RedirectToAction(nameof(Confirmar));
                }
                titular = clienteId;
            }

            // 3. Reserva y asientos
            Reserva? reserva = await CrearReservaAsync(titular, tramos, asientos, pasajerosIds, ahora, expiracion.Value);
            if (reserva == null)
            {
                string mensaje = _conflictoAsiento
                    ? "Otro cliente acaba de reservar uno de los asientos elegidos. Elija otros asientos."
                    : "No se pudo registrar la reserva. Intente nuevamente.";
                TempData["Error"] = mensaje;
                return _conflictoAsiento
                    ? RedirectToAction(nameof(SeleccionAsiento), new { id = tramos[0].Id, pasajeros = pasajerosIds.Count })
                    : RedirectToAction(nameof(Confirmar));
            }

            LimpiarOperacion();

            // «Confirmar y pagar» → pantalla 11 · «Confirmar reserva» → pantalla 12
            return accionBoton == "Pagar"
                ? RedirectToAction("Pagar", "Compra", new { id = reserva.Id })
                : RedirectToAction("Confirmacion", "Compra", new { id = reserva.Id });
        }

        // ===================== Pantalla 13: mis reservas =====================

        [HttpGet]
        public async Task<IActionResult> MisReservas(DateTime? desde, DateTime? hasta, string? estado, int pagina = 1)
        {
            if (desde.HasValue && hasta.HasValue && hasta.Value.Date < desde.Value.Date)
            {
                ViewBag.ErrorFiltro = "La fecha «Hasta» no puede ser anterior a la fecha «Desde».";
                hasta = null;
            }
            var estadosValidos = new[] { "PENDIENTE", "CONFIRMADA", "CANCELADA", "EXPIRADA" };
            if (!string.IsNullOrEmpty(estado) && !estadosValidos.Contains(estado)) estado = null;

            // Siempre se filtra por el usuario autenticado, nunca por un parámetro de la URL
            var reservas = await _context.Reservas.Find(r => r.UsuarioId == UsuarioId)
                .SortByDescending(r => r.FechaCreacion).ToListAsync();
            await _context.CargarDetalleAsync(reservas);

            if (desde.HasValue) reservas = reservas.Where(r => r.PrimerTramo != null && r.PrimerTramo.FechaOperacion >= desde.Value.Date).ToList();
            if (hasta.HasValue) reservas = reservas.Where(r => r.PrimerTramo != null && r.PrimerTramo.FechaOperacion <= hasta.Value.Date).ToList();
            if (!string.IsNullOrEmpty(estado)) reservas = reservas.Where(r => r.EstadoEfectivo == estado).ToList();

            const int tamanoPagina = 8;
            int totalPaginas = Math.Max(1, (int)Math.Ceiling(reservas.Count / (double)tamanoPagina));
            pagina = Math.Clamp(pagina, 1, totalPaginas);

            ViewBag.Desde = desde?.ToString("yyyy-MM-dd") ?? "";
            ViewBag.Hasta = hasta?.ToString("yyyy-MM-dd") ?? "";
            ViewBag.Estado = estado ?? "";
            ViewBag.HayFiltros = desde.HasValue || hasta.HasValue || !string.IsNullOrEmpty(estado);
            ViewBag.Pagina = pagina;
            ViewBag.TotalPaginas = totalPaginas;
            ViewBag.TotalRegistros = reservas.Count;
            return View(reservas.Skip((pagina - 1) * tamanoPagina).Take(tamanoPagina).ToList());
        }

        // ===================== Pantalla 14: gestión y cancelación =====================

        private bool PuedeGestionar(Reserva reserva)
        {
            return reserva.UsuarioId == UsuarioId
                || User.IsInRole("Counter") || User.IsInRole("Administrador") || User.IsInRole("Superusuario");
        }

        [HttpGet]
        public async Task<IActionResult> Gestionar(string? id)
        {
            if (!ObjectId.TryParse(id, out _)) return NotFound();
            var reserva = await _context.Reservas.Find(r => r.Id == id).FirstOrDefaultAsync();
            if (reserva == null || !PuedeGestionar(reserva))
            {
                // Mensaje neutral: no se revela si la reserva existe
                TempData["Error"] = "No se encontró la reserva solicitada.";
                return RedirectToAction(nameof(MisReservas));
            }

            await _context.CargarDetalleAsync(new[] { reserva });
            var pasajeroIds = reserva.Asignaciones.Select(a => a.PasajeroId).Distinct().ToList();
            var pasajeros = await _context.Pasajeros.Find(p => pasajeroIds.Contains(p.Id)).ToListAsync();

            string? motivo = reserva.MotivoNoCancelable();
            ViewBag.Pasajeros = pasajeros.ToDictionary(p => p.Id!);
            ViewBag.CodigosAsiento = reserva.Asignaciones.ToDictionary(a => a.Id!, a => CodigoAsiento(a.NumeroAsiento));
            ViewBag.PuedeCancelar = motivo == null;
            ViewBag.MotivoNoCancelable = motivo;
            ViewBag.ConReembolso = reserva.CancelacionConReembolso;
            ViewBag.HorasRestantes = reserva.HorasParaSalida;

            // Asignaciones ordenadas por tramo y apellido del pasajero
            foreach (var a in reserva.Asignaciones) a.Vuelo = reserva.Tramos.First(v => v.Id == a.VueloId);
            ViewBag.Asignaciones = reserva.Asignaciones
                .OrderBy(a => reserva.Tramos.IndexOf(a.Vuelo!))
                .ThenBy(a => pasajeros.First(p => p.Id == a.PasajeroId).Apellidos)
                .ToList();

            // Asientos que se liberarían al cancelar
            List<string> activos = reserva.Asignaciones
                .Where(a => a.Estado == "PENDIENTE" || a.Estado == "CONFIRMADA")
                .Select(a => CodigoAsiento(a.NumeroAsiento))
                .Distinct()
                .ToList();
            ViewBag.TextoAsientos = activos.Count == 0 ? ""
                : (activos.Count == 1 ? "el asiento " + activos[0]
                : "los asientos " + string.Join(", ", activos.Take(activos.Count - 1)) + " y " + activos.Last());
            return View(reserva);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Gestionar(string id, string? motivo)
        {
            if (!ObjectId.TryParse(id, out _)) return NotFound();
            var reserva = await _context.Reservas.Find(r => r.Id == id).FirstOrDefaultAsync();
            if (reserva == null || !PuedeGestionar(reserva))
            {
                TempData["Error"] = "No se encontró la reserva solicitada.";
                return RedirectToAction(nameof(MisReservas));
            }

            await CancelarReservaAsync(reserva, motivo);
            return RedirectToAction(nameof(Gestionar), new { id });
        }

        // =========================== CRUD ===========================

        [AutorizarPermiso(ModulosSistema.Reservas, AccionesPermiso.Ver)]
        public async Task<IActionResult> Index()
        {
            var reservas = await _context.Reservas.Find(_ => true).SortByDescending(r => r.FechaCreacion).ToListAsync();
            await PermisosRol.CargarEnVistaAsync(this, _roleManager, ModulosSistema.Reservas);
            return View(reservas);
        }

        [AutorizarPermiso(ModulosSistema.Reservas, AccionesPermiso.Ver)]
        public async Task<IActionResult> Details(string? id)
        {
            if (!ObjectId.TryParse(id, out _)) return NotFound();
            var reserva = await _context.Reservas.Find(r => r.Id == id).FirstOrDefaultAsync();
            if (reserva == null) return NotFound();
            await _context.CargarDetalleAsync(new[] { reserva });
            await PermisosRol.CargarEnVistaAsync(this, _roleManager, ModulosSistema.Reservas);
            return View(reserva);
        }

        [AutorizarPermiso(ModulosSistema.Reservas, AccionesPermiso.Crear)]
        public async Task<IActionResult> Create()
        {
            ViewBag.Estados = new SelectList(await _context.CatalogoAsync("EstadoReserva"), "Codigo", "Descripcion", "PENDIENTE");
            return View(new Reserva { FechaCreacion = DateTime.Now, FechaExpiracion = DateTime.Now.AddMinutes(Reserva.RetencionReservaMin) });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [AutorizarPermiso(ModulosSistema.Reservas, AccionesPermiso.Crear)]
        public async Task<IActionResult> Create([Bind("UsuarioId,FechaExpiracion,Estado")] Reserva reserva)
        {
            reserva.FechaExpiracion = Fechas.ParaMongo(reserva.FechaExpiracion);
            if (string.IsNullOrWhiteSpace(reserva.UsuarioId))
                ModelState.AddModelError("UsuarioId", "El usuario titular es obligatorio.");
            if (reserva.FechaExpiracion.HasValue && reserva.FechaExpiracion <= DateTime.Now)
                ModelState.AddModelError("FechaExpiracion", "La expiración debe ser posterior a la fecha de creación.");

            if (!ModelState.IsValid)
            {
                ViewBag.Estados = new SelectList(await _context.CatalogoAsync("EstadoReserva"), "Codigo", "Descripcion", reserva.Estado);
                return View(reserva);
            }

            try
            {
                reserva.IdSql = await _context.SiguienteIdAsync(_context.Reservas, x => x.IdSql);
                reserva.CodigoReserva = "RV" + reserva.IdSql.ToString("D8");
                reserva.FechaCreacion = Fechas.Ahora;
                await _context.Reservas.InsertOneAsync(reserva);
                TempData["Exito"] = "Reserva " + reserva.CodigoReserva + " creada.";
                return RedirectToAction(nameof(Index));
            }
            catch (MongoWriteException ex)
            {
                ModelState.AddModelError("", AerolineaMongoContext.MensajeMongo(ex));
                ViewBag.Estados = new SelectList(await _context.CatalogoAsync("EstadoReserva"), "Codigo", "Descripcion", reserva.Estado);
                return View(reserva);
            }
        }

        [AutorizarPermiso(ModulosSistema.Reservas, AccionesPermiso.Actualizar)]
        public async Task<IActionResult> Edit(string? id)
        {
            if (!ObjectId.TryParse(id, out _)) return NotFound();
            var reserva = await _context.Reservas.Find(r => r.Id == id).FirstOrDefaultAsync();
            if (reserva == null) return NotFound();
            ViewBag.Estados = new SelectList(await _context.CatalogoAsync("EstadoReserva"), "Codigo", "Descripcion", reserva.Estado);
            return View(reserva);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [AutorizarPermiso(ModulosSistema.Reservas, AccionesPermiso.Actualizar)]
        public async Task<IActionResult> Edit(string id, DateTime? fechaExpiracion, string estado)
        {
            fechaExpiracion = Fechas.ParaMongo(fechaExpiracion);
            if (!ObjectId.TryParse(id, out _)) return NotFound();
            var reserva = await _context.Reservas.Find(r => r.Id == id).FirstOrDefaultAsync();
            if (reserva == null) return NotFound();

            if (fechaExpiracion.HasValue && fechaExpiracion <= reserva.FechaCreacion)
            {
                ModelState.AddModelError("FechaExpiracion", "La expiración debe ser posterior a la fecha de creación.");
                ViewBag.Estados = new SelectList(await _context.CatalogoAsync("EstadoReserva"), "Codigo", "Descripcion", estado);
                return View(reserva);
            }

            await _context.Reservas.UpdateOneAsync(r => r.Id == id, Builders<Reserva>.Update
                .Set(r => r.FechaExpiracion, fechaExpiracion)
                .Set(r => r.Estado, estado));
            TempData["Exito"] = "Cambios guardados.";
            return RedirectToAction(nameof(Index));
        }

        [AutorizarPermiso(ModulosSistema.Reservas, AccionesPermiso.Eliminar)]
        public async Task<IActionResult> Delete(string? id)
        {
            if (!ObjectId.TryParse(id, out _)) return NotFound();
            var reserva = await _context.Reservas.Find(r => r.Id == id).FirstOrDefaultAsync();
            if (reserva == null) return NotFound();
            return View(reserva);
        }

        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        [AutorizarPermiso(ModulosSistema.Reservas, AccionesPermiso.Eliminar)]
        public async Task<IActionResult> DeleteConfirmed(string id)
        {
            if (!ObjectId.TryParse(id, out _)) return NotFound();
            bool tieneAsientos = await _context.Asignaciones.Find(a => a.ReservaId == id).AnyAsync();
            bool tieneCompras = await _context.Compras.Find(c => c.ReservaId == id).AnyAsync();
            if (tieneAsientos || tieneCompras)
            {
                TempData["Error"] = "No se puede eliminar: la reserva tiene asientos o compras asociados.";
                return RedirectToAction(nameof(Index));
            }

            await _context.Reservas.DeleteOneAsync(r => r.Id == id);
            TempData["Exito"] = "Reserva eliminada.";
            return RedirectToAction(nameof(Index));
        }

        // ===================== Métodos de apoyo =====================

        // RNP-04: revalida en el servidor cada tramo antes de guardar.
        // Devuelve null si todo está bien, o la pantalla a la que se debe volver ("Buscar", "SeleccionAsiento" o "Confirmar").
        private async Task<string?> RevalidarTramosAsync(List<Vuelo> tramos, List<List<int>> asientosPorTramo, List<string> pasajerosIds)
        {
            await _context.CargarOcupacionesAsync(tramos);

            for (int k = 0; k < tramos.Count; k++)
            {
                Vuelo t = tramos[k];
                if ((t.Estado != "PROGRAMADO" && t.Estado != "CONFIRMADO") || t.Aeronave == null)
                {
                    TempData["Error"] = "El vuelo " + t.CodigoVuelo + " ya no admite reservas.";
                    return "Buscar";
                }

                if (asientosPorTramo[k].Any(n => t.Ocupaciones.Any(o => o.NumeroAsiento == n)))
                {
                    TempData["Error"] = "Uno de los asientos elegidos en el vuelo " + t.CodigoVuelo + " acaba de ser reservado. Elija otros asientos.";
                    return "SeleccionAsiento";
                }

                string? repetido = pasajerosIds.FirstOrDefault(pid => t.Ocupaciones.Any(o => o.PasajeroId == pid));
                if (repetido != null)
                {
                    Pasajero? pasajero = await _context.Pasajeros.Find(p => p.Id == repetido).FirstOrDefaultAsync();
                    TempData["Error"] = "El pasajero " + pasajero?.NombreCompleto + " ya tiene un asiento reservado o comprado en el vuelo " + t.CodigoVuelo + ".";
                    return "Confirmar";
                }
            }
            return null;
        }

        // Reserva hecha por un counter: solo a nombre de cuentas con rol Pasajero. Devuelve el id del cliente o null.
        private async Task<string?> BuscarClienteParaCounterAsync(string? correoCliente)
        {
            correoCliente = (correoCliente ?? "").Trim();
            if (correoCliente == "")
            {
                TempData["Error"] = "Ingrese el correo del cliente al que pertenece la reserva.";
                return null;
            }

            IdentityUser? cliente = await _userManager.FindByEmailAsync(correoCliente);
            if (cliente == null || !await _userManager.IsInRoleAsync(cliente, "Pasajero"))
            {
                TempData["Error"] = "No existe un cliente registrado con el correo " + correoCliente + ". Si no tiene cuenta, primero debe registrarse.";
                return null;
            }
            return cliente.Id;
        }

        // true si CrearReservaAsync se deshizo porque otra solicitud ganó el asiento (RF-050)
        private bool _conflictoAsiento;

        // Una asignación por pasajero y por tramo (DP-09), en morado (PENDIENTE).
        // MongoDB sin réplica no tiene transacciones: si fallan los asientos se elimina la reserva.
        private async Task<Reserva?> CrearReservaAsync(string usuarioId, List<Vuelo> tramos,
            List<List<int>> asientosPorTramo, List<string> pasajerosIds, DateTime ahora, DateTime expiracion)
        {
            Reserva reserva = new Reserva
            {
                IdSql = await _context.SiguienteIdAsync(_context.Reservas, x => x.IdSql),
                UsuarioId = usuarioId,
                FechaCreacion = ahora,
                FechaExpiracion = expiracion,
                Estado = "PENDIENTE"
            };
            reserva.CodigoReserva = "RV" + reserva.IdSql.ToString("D8");

            try
            {
                await _context.Reservas.InsertOneAsync(reserva);

                int siguienteId = await _context.SiguienteIdAsync(_context.Asignaciones, x => x.IdSql);
                List<Asignacion> asignaciones = new List<Asignacion>();
                for (int k = 0; k < tramos.Count; k++)
                {
                    for (int i = 0; i < pasajerosIds.Count; i++)
                    {
                        asignaciones.Add(new Asignacion
                        {
                            IdSql = siguienteId++,
                            ReservaId = reserva.Id!,
                            PasajeroId = pasajerosIds[i],
                            VueloId = tramos[k].Id!,
                            NumeroAsiento = asientosPorTramo[k][i],
                            ImporteTramo = tramos[k].Ruta.TarifaReferencial,
                            Estado = "PENDIENTE",
                            FechaAsignacion = ahora
                        });
                    }
                }
                await _context.Asignaciones.InsertManyAsync(asignaciones);

                // RF-050 (CP-013): si otra solicitud tomó el mismo asiento o el mismo pasajero en ese vuelo
                // casi al mismo tiempo, se queda la que se guardó primero (menor idSql) y esta se deshace
                foreach (Asignacion mia in asignaciones)
                {
                    bool ganoOtra = await _context.Asignaciones.Find(a => a.VueloId == mia.VueloId
                            && a.ReservaId != reserva.Id
                            && (a.NumeroAsiento == mia.NumeroAsiento || a.PasajeroId == mia.PasajeroId)
                            && (a.Estado == "PENDIENTE" || a.Estado == "CONFIRMADA")
                            && a.IdSql < mia.IdSql).AnyAsync();
                    if (ganoOtra)
                    {
                        await _context.Asignaciones.DeleteManyAsync(a => a.ReservaId == reserva.Id);
                        await _context.Reservas.DeleteOneAsync(r => r.Id == reserva.Id);
                        _conflictoAsiento = true;
                        return null;
                    }
                }
                return reserva;
            }
            catch (MongoException)
            {
                await _context.Asignaciones.DeleteManyAsync(a => a.ReservaId == reserva.Id);
                await _context.Reservas.DeleteOneAsync(r => r.Id == reserva.Id);
                return null;
            }
        }

        // DP-08: libera asientos, trata la compra y el pago simulado y emite la nota de crédito.
        // Deja el resultado en TempData["Exito"] o TempData["Error"].
        private async Task CancelarReservaAsync(Reserva reserva, string? motivo)
        {
            await _context.CargarDetalleAsync(new List<Reserva> { reserva });

            // Se vuelve a evaluar en el servidor: el estado pudo cambiar mientras se revisaba
            string? noCancelable = reserva.MotivoNoCancelable();
            if (noCancelable != null)
            {
                TempData["Error"] = noCancelable;
                return;
            }

            motivo = (motivo ?? "").Trim();
            if (reserva.RequiereMotivoCancelacion && (motivo.Length < 10 || motivo.Length > 300))
            {
                TempData["Error"] = "Describa el motivo de la cancelación (entre 10 y 300 caracteres).";
                return;
            }

            bool conReembolso = reserva.CancelacionConReembolso;
            Compra? compra = reserva.Compra;
            bool estabaPagada = compra?.Estado == "PAGADA";

            // 1. Asientos liberados (vuelven a verde)
            await _context.Asignaciones.UpdateManyAsync(
                a => a.ReservaId == reserva.Id && (a.Estado == "PENDIENTE" || a.Estado == "CONFIRMADA"),
                Builders<Asignacion>.Update.Set(a => a.Estado, "CANCELADA"));

            // 2. Compra y pago simulado
            if (compra != null)
            {
                if (compra.Estado == "PENDIENTE")
                {
                    compra.Estado = "ANULADA";
                }
                else if (compra.Estado == "PAGADA" && conReembolso)
                {
                    Pago? aprobado = compra.Pagos.FirstOrDefault(p => p.Estado == "APROBADO");
                    if (aprobado != null)
                    {
                        string mensaje = "Reembolso simulado por cancelación: " + motivo;
                        aprobado.Estado = "REVERSADO";
                        aprobado.MensajeResultado = mensaje.Length > 200 ? mensaje.Substring(0, 200) : mensaje;
                    }
                    compra.Estado = "ANULADA";

                    // Nota de crédito académica (DP-05)
                    long notas = await _context.Compras.CountDocumentsAsync(c => c.Comprobantes.Any(x => x.Tipo == "NOTA_CREDITO"));
                    compra.Comprobantes.Add(new Comprobante
                    {
                        IdSql = await _context.SiguienteIdComprobanteAsync(),
                        Tipo = "NOTA_CREDITO",
                        Numero = "NC-ACAD-" + (notas + 1).ToString("D6"),
                        FechaEmision = Fechas.Ahora,
                        Estado = "EMITIDO"
                    });
                }
                // PAGADA sin reembolso (< 48 h): la compra se mantiene PAGADA como penalidad
                await _context.Compras.ReplaceOneAsync(c => c.Id == compra.Id, compra);
            }

            // 3. Reserva cancelada
            await _context.Reservas.UpdateOneAsync(r => r.Id == reserva.Id, Builders<Reserva>.Update.Set(r => r.Estado, "CANCELADA"));

            string detalle = "";
            if (estabaPagada)
            {
                detalle = conReembolso
                    ? " Se registró un reembolso simulado total y una nota de crédito académica."
                    : " Por la cercanía del vuelo, la cancelación no genera reembolso.";
            }
            TempData["Exito"] = "Reserva " + reserva.Codigo + " cancelada. Los asientos fueron liberados." + detalle;
        }
    }
}
