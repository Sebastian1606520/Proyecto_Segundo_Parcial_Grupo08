using Microsoft.AspNetCore.Identity;
using MongoDB.Bson;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using MongoDB.Driver;
using MoldeMVC_Core.Data;
using MoldeMVC_Core.Models;
using MoldeMVC_Core.Models.Utilitario;
using MoldeMVC_Core.Utilitario.Permisos;
using MoldeMVC_Core.Utilitario.Calculos;

namespace MoldeMVC_Core.Controllers
{
    public class VueloController : Controller
    {
        private readonly AerolineaMongoContext _context;
        private readonly RoleManager<IdentityRole> _roleManager;

        public VueloController(AerolineaMongoContext context, RoleManager<IdentityRole> roleManager)
        {
            _roleManager = roleManager;
            _context = context;
        }

        // GET: Vuelo/Buscar (Pantalla 5)
        public async Task<IActionResult> Buscar(string? origenId, string? destinoId, DateTime? fecha, int pasajeros = 1)
        {
            if (!ObjectId.TryParse(origenId, out _)) origenId = null;
            if (!ObjectId.TryParse(destinoId, out _)) destinoId = null;
            var aeropuertos = await _context.Aeropuertos.Find(a => a.Activo).SortBy(a => a.Localidad).ToListAsync();
            var lista = aeropuertos.Select(a => new { a.Id, Texto = a.Localidad + " (" + a.CodigoIATA + ")" });

            ViewBag.Aeropuertos = new SelectList(lista, "Id", "Texto", origenId);
            ViewBag.AeropuertosDestino = new SelectList(lista, "Id", "Texto", destinoId);
            ViewBag.FechaSeleccionada = fecha?.ToString("yyyy-MM-dd");
            ViewBag.PasajerosSeleccionados = Math.Clamp(pasajeros, 1, 7);
            return View();
        }

        // GET: Vuelo/Resultados (Pantalla 6)
        public async Task<IActionResult> Resultados(string? origenId, string? destinoId, DateTime? fecha, int pasajeros = 1)
        {
            fecha = Fechas.ParaMongo(fecha);
            if (!ObjectId.TryParse(origenId, out _)) origenId = null;
            if (!ObjectId.TryParse(destinoId, out _)) destinoId = null;
            if (string.IsNullOrEmpty(origenId) || string.IsNullOrEmpty(destinoId) || fecha == null)
            {
                TempData["Error"] = "Debe especificar origen, destino y fecha para consultar vuelos.";
                return RedirectToAction(nameof(Buscar));
            }
            if (origenId == destinoId)
            {
                TempData["Error"] = "El aeropuerto de origen y destino deben ser diferentes.";
                return RedirectToAction(nameof(Buscar));
            }

            var origen = await _context.Aeropuertos.Find(a => a.Id == origenId).FirstOrDefaultAsync();
            var destino = await _context.Aeropuertos.Find(a => a.Id == destinoId).FirstOrDefaultAsync();
            if (origen == null || destino == null)
            {
                TempData["Error"] = "Uno de los aeropuertos seleccionados no es válido.";
                return RedirectToAction(nameof(Buscar));
            }

            bool esItinerario = (origen.CodigoIATA == "UIO" && destino.CodigoIATA == "GPS")
                             || (origen.CodigoIATA == "GPS" && destino.CodigoIATA == "UIO");
            bool esDomingo = fecha.Value.DayOfWeek == DayOfWeek.Sunday;

            if (esItinerario && !esDomingo)
            {
                TempData["Error"] = "La ruta con escala técnica Quito – Galápagos opera exclusivamente los domingos.";
                return RedirectToAction(nameof(Buscar));
            }
            if (!esItinerario && esDomingo)
            {
                TempData["Error"] = "Los vuelos directos operan de lunes a sábado. Los domingos están reservados para Galápagos.";
                return RedirectToAction(nameof(Buscar));
            }

            var vuelosDelDia = await _context.Vuelos.Find(v => v.FechaOperacion == fecha.Value.Date).ToListAsync();
            var vuelos = new List<Vuelo>();

            if (esItinerario)
            {
                var primero = vuelosDelDia.FirstOrDefault(v => v.CodigoOrigen == origen.CodigoIATA);
                var tramos = primero == null ? null : Vuelo.TramosDelItinerario(primero, vuelosDelDia);
                if (tramos != null) vuelos = tramos;
            }
            else
            {
                vuelos = vuelosDelDia
                    .Where(v => v.Ruta.Origen.AeropuertoId == origenId && v.Ruta.Destino.AeropuertoId == destinoId)
                    .OrderBy(v => v.HoraSalida)
                    .ToList();
            }

            await _context.CargarOcupacionesAsync(vuelos);

            ViewBag.EsItinerarioEscala = esItinerario;
            ViewBag.OrigenId = origenId;
            ViewBag.DestinoId = destinoId;
            ViewBag.CiudadOrigen = origen.Localidad + " (" + origen.CodigoIATA + ")";
            ViewBag.CiudadDestino = destino.Localidad + " (" + destino.CodigoIATA + ")";
            ViewBag.Fecha = fecha.Value.Date;
            ViewBag.Pasajeros = Math.Clamp(pasajeros, 1, 7);
            return View(vuelos);
        }

        // GET: Vuelo/Disponibilidad/5 (Pantalla 7)
        public async Task<IActionResult> Disponibilidad(string? id, int pasajeros = 1)
        {
            if (!ObjectId.TryParse(id, out _)) return NotFound();
            var vuelo = await _context.Vuelos.Find(v => v.Id == id).FirstOrDefaultAsync();
            if (vuelo == null || vuelo.Estado == "CANCELADO")
            {
                TempData["Error"] = "El vuelo seleccionado no está disponible o ha sido cancelado.";
                return RedirectToAction(nameof(Buscar));
            }

            // RNP-01: no se comercializan vuelos sin aeronave asignada
            if (vuelo.Aeronave == null)
            {
                TempData["Error"] = "Este vuelo aún no tiene aeronave asignada; sus asientos no pueden consultarse.";
                return RedirectToAction(nameof(Buscar));
            }

            await _context.CargarOcupacionesAsync(new[] { vuelo });
            var aeronave = await _context.Aeronaves.Find(a => a.Id == vuelo.Aeronave.AeronaveId).FirstOrDefaultAsync();
            vuelo.CargarCabina(aeronave);

            // «Regresar a resultados»: un tramo del domingo vuelve a la búsqueda del itinerario completo
            string origenBusqueda = vuelo.Ruta.Origen.AeropuertoId;
            string destinoBusqueda = vuelo.Ruta.Destino.AeropuertoId;
            if (vuelo.Frecuencia.DiaSemana == 7)
            {
                var uio = await _context.Aeropuertos.Find(a => a.CodigoIATA == "UIO").FirstOrDefaultAsync();
                var gps = await _context.Aeropuertos.Find(a => a.CodigoIATA == "GPS").FirstOrDefaultAsync();
                if (uio != null && gps != null)
                {
                    bool esIda = vuelo.CodigoOrigen == "UIO" || vuelo.CodigoDestino == "GPS";
                    origenBusqueda = esIda ? uio.Id! : gps.Id!;
                    destinoBusqueda = esIda ? gps.Id! : uio.Id!;
                }
            }

            ViewBag.HoraCorte = DateTime.Now.ToString("HH:mm");
            ViewBag.Pasajeros = Math.Clamp(pasajeros, 1, 7);
            ViewBag.OrigenBusqueda = origenBusqueda;
            ViewBag.DestinoBusqueda = destinoBusqueda;
            return View(vuelo);
        }

        // =========================== CRUD ===========================

        [AutorizarPermiso(ModulosSistema.Vuelos, AccionesPermiso.Ver)]
        public async Task<IActionResult> Index()
        {
            var vuelos = await _context.Vuelos.Find(_ => true).SortByDescending(v => v.FechaOperacion).ToListAsync();
            await PermisosRol.CargarEnVistaAsync(this, _roleManager, ModulosSistema.Vuelos);
            return View(vuelos);
        }

        [AutorizarPermiso(ModulosSistema.Vuelos, AccionesPermiso.Ver)]
        public async Task<IActionResult> Details(string? id)
        {
            if (!ObjectId.TryParse(id, out _)) return NotFound();
            var vuelo = await _context.Vuelos.Find(v => v.Id == id).FirstOrDefaultAsync();
            if (vuelo == null) return NotFound();
            await PermisosRol.CargarEnVistaAsync(this, _roleManager, ModulosSistema.Vuelos);
            return View(vuelo);
        }

        [AutorizarPermiso(ModulosSistema.Vuelos, AccionesPermiso.Crear)]
        public async Task<IActionResult> Create()
        {
            await CargarListasAsync(null, null, "PROGRAMADO");
            return View(new Vuelo { FechaOperacion = DateTime.Today });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [AutorizarPermiso(ModulosSistema.Vuelos, AccionesPermiso.Crear)]
        public async Task<IActionResult> Create(int frecuenciaIdSql, DateTime fechaOperacion, string? aeronaveId, string estado)
        {
            fechaOperacion = Fechas.ParaMongo(fechaOperacion);
            if (!ObjectId.TryParse(aeronaveId, out _)) aeronaveId = null;
            var ruta = await _context.Rutas.Find(r => r.Frecuencias.Any(f => f.IdSql == frecuenciaIdSql)).FirstOrDefaultAsync();
            var frecuencia = ruta?.Frecuencias.First(f => f.IdSql == frecuenciaIdSql);
            var vuelo = new Vuelo { FechaOperacion = fechaOperacion.Date, Estado = estado };

            if (ruta == null || frecuencia == null)
            {
                ModelState.AddModelError("", "Seleccione una frecuencia válida.");
            }
            else
            {
                vuelo.Ruta = new RutaVuelo { RutaId = ruta.Id!, TarifaReferencial = ruta.TarifaReferencial, Origen = ruta.Origen, Destino = ruta.Destino };
                vuelo.Frecuencia = frecuencia;

                // RN-04/05/06: la fecha debe coincidir con el día de la frecuencia
                int dia = fechaOperacion.DayOfWeek == DayOfWeek.Sunday ? 7 : (int)fechaOperacion.DayOfWeek;
                if (dia != frecuencia.DiaSemana)
                    ModelState.AddModelError("", "La fecha del vuelo no corresponde al día de operación autorizado para esa frecuencia.");
                if (!frecuencia.Activa)
                    ModelState.AddModelError("", "No se puede programar un vuelo sobre una frecuencia inactiva.");
                if (await _context.Vuelos.Find(v => v.Frecuencia.IdSql == frecuenciaIdSql && v.FechaOperacion == vuelo.FechaOperacion).AnyAsync())
                    ModelState.AddModelError("", "Ya existe un vuelo para esa frecuencia en la fecha indicada.");

                if (!string.IsNullOrEmpty(aeronaveId) && ModelState.ErrorCount == 0)
                {
                    var aeronave = await _context.Aeronaves.Find(a => a.Id == aeronaveId).FirstOrDefaultAsync();
                    string? conflicto = aeronave == null || aeronave.Estado != "DISPONIBLE"
                        ? "La aeronave seleccionada no está disponible para nuevas asignaciones."
                        : await _context.ValidarAsignacionAsync(vuelo, aeronave);
                    if (conflicto != null) ModelState.AddModelError("", conflicto);
                    else vuelo.Aeronave = Vuelo.EmbeberAeronave(aeronave!);
                }
            }

            if (ModelState.ErrorCount > 0)
            {
                await CargarListasAsync(frecuenciaIdSql, aeronaveId, estado);
                return View(vuelo);
            }

            try
            {
                vuelo.IdSql = await _context.SiguienteIdAsync(_context.Vuelos, x => x.IdSql);
                await _context.Vuelos.InsertOneAsync(vuelo);
                TempData["Exito"] = "Vuelo " + vuelo.CodigoVuelo + " creado.";
                return RedirectToAction(nameof(Index));
            }
            catch (MongoWriteException ex)
            {
                ModelState.AddModelError("", AerolineaMongoContext.MensajeMongo(ex));
                await CargarListasAsync(frecuenciaIdSql, aeronaveId, estado);
                return View(vuelo);
            }
        }

        [AutorizarPermiso(ModulosSistema.Vuelos, AccionesPermiso.Actualizar)]
        public async Task<IActionResult> Edit(string? id)
        {
            if (!ObjectId.TryParse(id, out _)) return NotFound();
            var vuelo = await _context.Vuelos.Find(v => v.Id == id).FirstOrDefaultAsync();
            if (vuelo == null) return NotFound();
            await CargarListasAsync(vuelo.Frecuencia.IdSql, vuelo.Aeronave?.AeronaveId, vuelo.Estado);
            return View(vuelo);
        }

        // La ruta y la fecha no cambian: un vuelo es una frecuencia en una fecha. Se edita aeronave y estado.
        [HttpPost]
        [ValidateAntiForgeryToken]
        [AutorizarPermiso(ModulosSistema.Vuelos, AccionesPermiso.Actualizar)]
        public async Task<IActionResult> Edit(string id, string? aeronaveId, string? estado)
        {
            if (!ObjectId.TryParse(id, out _)) return NotFound();
            if (!ObjectId.TryParse(aeronaveId, out _)) aeronaveId = null;
            string? error = await _context.ActualizarVueloAsync(id, aeronaveId, estado);
            if (error == null)
            {
                TempData["Exito"] = "Cambios guardados en el vuelo.";
                return RedirectToAction(nameof(Index));
            }

            var vuelo = await _context.Vuelos.Find(v => v.Id == id).FirstOrDefaultAsync();
            if (vuelo == null) return NotFound();
            ModelState.AddModelError("", error);
            await CargarListasAsync(vuelo.Frecuencia.IdSql, aeronaveId, estado);
            return View(vuelo);
        }

        [AutorizarPermiso(ModulosSistema.Vuelos, AccionesPermiso.Eliminar)]
        public async Task<IActionResult> Delete(string? id)
        {
            if (!ObjectId.TryParse(id, out _)) return NotFound();
            var vuelo = await _context.Vuelos.Find(v => v.Id == id).FirstOrDefaultAsync();
            if (vuelo == null) return NotFound();
            return View(vuelo);
        }

        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        [AutorizarPermiso(ModulosSistema.Vuelos, AccionesPermiso.Eliminar)]
        public async Task<IActionResult> DeleteConfirmed(string id)
        {
            if (!ObjectId.TryParse(id, out _)) return NotFound();
            // Integridad referencial que antes daba la FK: no se borra un vuelo con asientos o tramos
            bool tieneAsientos = await _context.Asignaciones.Find(a => a.VueloId == id).AnyAsync();
            bool tieneTramos = await _context.Itinerarios.Find(i => i.Tramos.Any(t => t.VueloId == id)).AnyAsync();
            if (tieneAsientos || tieneTramos)
            {
                TempData["Error"] = "No se puede eliminar: el vuelo tiene reservas o tramos asociados.";
                return RedirectToAction(nameof(Index));
            }

            await _context.Vuelos.DeleteOneAsync(v => v.Id == id);
            TempData["Exito"] = "Vuelo eliminado.";
            return RedirectToAction(nameof(Index));
        }

        private async Task CargarListasAsync(int? frecuenciaIdSql, string? aeronaveId, string? estado)
        {
            var rutas = await _context.Rutas.Find(_ => true).ToListAsync();
            var dias = new[] { "", "Lunes", "Martes", "Miércoles", "Jueves", "Viernes", "Sábado", "Domingo" };
            var frecuencias = rutas
                .SelectMany(r => r.Frecuencias.Select(f => new
                {
                    f.IdSql,
                    Texto = r.Origen.CodigoIATA + " → " + r.Destino.CodigoIATA + " · " + dias[f.DiaSemana] + " " + f.HoraSalida.Substring(0, 5)
                }))
                .OrderBy(f => f.Texto);

            var aeronaves = await _context.Aeronaves.Find(_ => true).SortBy(a => a.Matricula).ToListAsync();
            var estados = await _context.CatalogoAsync("EstadoVuelo");

            ViewBag.Frecuencias = new SelectList(frecuencias, "IdSql", "Texto", frecuenciaIdSql);
            ViewBag.Aeronaves = new SelectList(aeronaves, "Id", "Matricula", aeronaveId);
            ViewBag.Estados = new SelectList(estados, "Codigo", "Descripcion", estado);
        }
    }
}
