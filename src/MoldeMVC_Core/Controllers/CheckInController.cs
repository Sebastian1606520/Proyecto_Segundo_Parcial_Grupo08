using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MongoDB.Driver;
using MoldeMVC_Core.Data;
using MoldeMVC_Core.Models;
using System.Text.RegularExpressions;
using MoldeMVC_Core.Utilitario.Calculos;

namespace MoldeMVC_Core.Controllers
{
    // Check-in en línea (pantalla 15)
    [Authorize]
    public class CheckInController : Controller
    {
        private static readonly string[] CodigosAsiento = { "", "1D", "2D", "2I", "3D", "3I", "4D", "4I" };

        private readonly AerolineaMongoContext _context;
        public CheckInController(AerolineaMongoContext context)
        {
            _context = context;
        }

        // Titular de la reserva o personal autorizado
        private bool PuedeGestionar(Reserva reserva)
        {
            return reserva.UsuarioId == User.FindFirstValue(ClaimTypes.NameIdentifier)
                || User.IsInRole("Counter") || User.IsInRole("Administrador") || User.IsInRole("Superusuario");
        }

        private async Task<Dictionary<string, Pasajero>> PasajerosDeAsync(Reserva reserva)
        {
            var ids = reserva.Asignaciones.Select(a => a.PasajeroId).Distinct().ToList();
            var lista = await _context.Pasajeros.Find(p => ids.Contains(p.Id)).ToListAsync();
            return lista.ToDictionary(p => p.Id!);
        }

        // GET: /CheckIn?codigo=RV00000006&documento=1710000015
        [HttpGet]
        public async Task<IActionResult> Index(string? codigo, string? documento)
        {
            codigo = (codigo ?? "").Trim().ToUpper();
            documento = (documento ?? "").Trim().ToUpper();
            ViewBag.Codigo = codigo;
            ViewBag.Documento = documento;
            ViewBag.Elegibles = 0;

            // Sin datos todavía: solo el formulario
            if (codigo == "" && documento == "") return View((Reserva?)null);

            string? error = ValidarFormato(codigo, documento);
            if (error != null)
            {
                ViewBag.ErrorBusqueda = error;
                return View((Reserva?)null);
            }

            var reserva = await BuscarReservaAsync(codigo, documento);
            if (reserva == null || !PuedeGestionar(reserva))
            {
                // Mensaje neutral: no se revela si la reserva existe
                ViewBag.ErrorBusqueda = "No se encontró una reserva con esos datos.";
                return View((Reserva?)null);
            }

            var pasajeros = await PasajerosDeAsync(reserva);
            var vuelos = reserva.Tramos.ToDictionary(v => v.Id!);
            var elegibilidad = reserva.Asignaciones.ToDictionary(a => a.Id!, a => a.EvaluarCheckIn(vuelos[a.VueloId]));

            foreach (var a in reserva.Asignaciones) a.Elegibilidad = elegibilidad[a.Id!];
            ViewBag.Elegibles = elegibilidad.Values.Count(e => e == "ELEGIBLE");
            ViewBag.Asignaciones = reserva.Asignaciones
                .OrderBy(a => vuelos[a.VueloId].Salida)
                .ThenBy(a => pasajeros[a.PasajeroId].Apellidos)
                .ToList();
            ViewBag.Vuelos = vuelos;
            ViewBag.Pasajeros = pasajeros;
            ViewBag.CodigosAsiento = reserva.Asignaciones.ToDictionary(a => a.Id!, a => CodigosAsiento[Math.Clamp(a.NumeroAsiento, 0, 7)]);
            return View(reserva);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Index(string? codigo, string? documento, List<string> asignaciones)
        {
            codigo = (codigo ?? "").Trim().ToUpper();
            documento = (documento ?? "").Trim().ToUpper();

            var reserva = await BuscarReservaAsync(codigo, documento);
            if (reserva == null || !PuedeGestionar(reserva))
            {
                TempData["Error"] = "No se encontró una reserva con esos datos.";
                return RedirectToAction(nameof(Index));
            }

            if (asignaciones == null || asignaciones.Count == 0)
            {
                TempData["Error"] = "Seleccione al menos un pasajero para registrar el check-in.";
                return RedirectToAction(nameof(Index), new { codigo, documento });
            }

            // Cada asignación se vuelve a validar en el servidor (la ventana pudo cerrarse)
            Dictionary<string, Pasajero> pasajeros = await PasajerosDeAsync(reserva);
            List<string> registrados = new List<string>();
            List<string> rechazados = new List<string>();

            foreach (string id in asignaciones.Distinct())
            {
                // Solo asignaciones que pertenecen a esta reserva
                Asignacion? a = reserva.Asignaciones.FirstOrDefault(x => x.Id == id);
                if (a == null) continue;

                Vuelo vuelo = reserva.Tramos.First(v => v.Id == a.VueloId);
                string nombre = pasajeros[a.PasajeroId].NombreCompleto + " en " + vuelo.CodigoVuelo;

                if (a.EvaluarCheckIn(vuelo) != "ELEGIBLE")
                {
                    rechazados.Add(nombre);
                    continue;
                }

                // Uso de Fechas.Ahora para guardar en UTC en MongoDB sin desfases
                CheckIn checkIn = new CheckIn
                {
                    IdSql = await _context.SiguienteIdCheckInAsync(),
                    FechaRegistro = Fechas.Ahora,
                    Estado = "COMPLETADO"
                };
                // Solo si aún no tiene check-in (un segundo envío no registra otro)
                UpdateResult resultado = await _context.Asignaciones.UpdateOneAsync(x => x.Id == a.Id && x.CheckIn == null,
                    Builders<Asignacion>.Update.Set(x => x.CheckIn, checkIn));
                if (resultado.ModifiedCount == 0)
                {
                    rechazados.Add(nombre);
                    continue;
                }
                registrados.Add(nombre);
            }

            if (registrados.Any())
                TempData["Exito"] = "Check-in completado para " + string.Join(", ", registrados) + ".";
            if (rechazados.Any())
                TempData["Error"] = "No se pudo registrar el check-in de " + string.Join(", ", rechazados) + " porque ya no es elegible.";

            return RedirectToAction(nameof(Index), new { codigo, documento });
        }

        // ===================== Comprobante de check-in (MOD-08) =====================

        // GET: /CheckIn/Pase/{id de la asignación}
        [HttpGet]
        public async Task<IActionResult> Pase(string? id)
        {
            if (!MongoDB.Bson.ObjectId.TryParse(id, out _)) return NotFound();
            Asignacion? asignacion = await _context.Asignaciones.Find(a => a.Id == id).FirstOrDefaultAsync();
            if (asignacion == null || !asignacion.TieneCheckIn) return NotFound();

            Reserva? reserva = await _context.Reservas.Find(r => r.Id == asignacion.ReservaId).FirstOrDefaultAsync();
            if (reserva == null || !PuedeGestionar(reserva)) return NotFound();

            asignacion.Vuelo = await _context.Vuelos.Find(v => v.Id == asignacion.VueloId).FirstOrDefaultAsync();
            if (asignacion.Vuelo == null) return NotFound();

            ViewBag.Reserva = reserva;
            ViewBag.Pasajero = await _context.Pasajeros.Find(p => p.Id == asignacion.PasajeroId).FirstOrDefaultAsync();
            ViewBag.CodigoAsiento = CodigosAsiento[Math.Clamp(asignacion.NumeroAsiento, 0, 7)];
            ViewBag.Emisor = await _context.DatosEmisor.Find(_ => true).FirstOrDefaultAsync();
            return View(asignacion);
        }

        // ===================== Métodos de apoyo =====================

        private static string? ValidarFormato(string codigo, string documento)
        {
            if (!Regex.IsMatch(codigo, @"^RV\d{8}$"))
                return "El código de reserva debe tener el formato RV seguido de 8 dígitos.";
            if (documento.Length < 5 || documento.Length > 20)
                return "El número de documento debe tener entre 5 y 20 caracteres.";
            return null;
        }

        // RG-37: el código y el documento deben corresponder a la misma reserva
        private async Task<Reserva?> BuscarReservaAsync(string codigo, string documento)
        {
            Reserva? reserva = await _context.Reservas.Find(r => r.CodigoReserva == codigo).FirstOrDefaultAsync();
            if (reserva == null) return null;

            await _context.CargarDetalleAsync(new List<Reserva> { reserva });
            List<string> pasajeroIds = reserva.Asignaciones.Select(a => a.PasajeroId).Distinct().ToList();
            bool coincide = await _context.Pasajeros.Find(p => pasajeroIds.Contains(p.Id) && p.NumeroDocumento == documento).AnyAsync();
            return coincide ? reserva : null;
        }
    }
}