using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MongoDB.Bson;
using MongoDB.Driver;
using MoldeMVC_Core.Data;
using MoldeMVC_Core.Models;
using MoldeMVC_Core.Models.Utilitario;
using MoldeMVC_Core.Utilitario.Permisos;

namespace MoldeMVC_Core.Controllers
{
    // Consulta de asientos asignados (pasajero, vuelo y asiento por reserva). Se crean y cambian
    // solo desde el flujo de reserva, pago, cancelación y check-in.
    [Authorize]
    public class AsignacionController : Controller
    {
        private static readonly string[] CodigosAsiento = { "", "1D", "2D", "2I", "3D", "3I", "4D", "4I" };

        private readonly AerolineaMongoContext _context;

        public AsignacionController(AerolineaMongoContext context)
        {
            _context = context;
        }

        [AutorizarPermiso(ModulosSistema.Asignaciones, AccionesPermiso.Ver)]
        public async Task<IActionResult> Index(string? codigoReserva)
        {
            List<Asignacion> asignaciones = await _context.Asignaciones.Find(_ => true).SortByDescending(a => a.IdSql).ToListAsync();

            Dictionary<string, string> codigosReserva = await CodigosReservaAsync();
            if (!string.IsNullOrWhiteSpace(codigoReserva))
            {
                string buscado = codigoReserva.Trim().ToUpper();
                asignaciones = asignaciones.Where(a => codigosReserva.ContainsKey(a.ReservaId) && codigosReserva[a.ReservaId] == buscado).ToList();
            }

            await CargarRelacionadosAsync(asignaciones, codigosReserva);
            ViewBag.CodigoReserva = codigoReserva;
            return View(asignaciones);
        }

        [AutorizarPermiso(ModulosSistema.Asignaciones, AccionesPermiso.Ver)]
        public async Task<IActionResult> Details(string? id)
        {
            if (!ObjectId.TryParse(id, out _)) return NotFound();
            Asignacion? asignacion = await _context.Asignaciones.Find(a => a.Id == id).FirstOrDefaultAsync();
            if (asignacion == null) return NotFound();

            await CargarRelacionadosAsync(new List<Asignacion> { asignacion }, await CodigosReservaAsync());
            return View(asignacion);
        }

        // ===================== Métodos de apoyo =====================

        private async Task<Dictionary<string, string>> CodigosReservaAsync()
        {
            List<Reserva> reservas = await _context.Reservas.Find(_ => true).ToListAsync();
            return reservas.ToDictionary(r => r.Id!, r => r.Codigo);
        }

        // Textos de reserva, pasajero, vuelo y asiento para la vista
        private async Task CargarRelacionadosAsync(List<Asignacion> asignaciones, Dictionary<string, string> codigosReserva)
        {
            List<string> pasajeroIds = asignaciones.Select(a => a.PasajeroId).Distinct().ToList();
            List<string> vueloIds = asignaciones.Select(a => a.VueloId).Distinct().ToList();
            List<Pasajero> pasajeros = await _context.Pasajeros.Find(p => pasajeroIds.Contains(p.Id)).ToListAsync();
            List<Vuelo> vuelos = await _context.Vuelos.Find(v => vueloIds.Contains(v.Id)).ToListAsync();

            ViewBag.CodigosReserva = codigosReserva;
            ViewBag.Pasajeros = pasajeros.ToDictionary(p => p.Id!, p => p.NombreCompleto);
            ViewBag.Vuelos = vuelos.ToDictionary(v => v.Id!, v => v.CodigoVuelo + " · " + v.CodigoOrigen + " → " + v.CodigoDestino
                                                               + " · " + v.FechaOperacion.ToString("dd/MM/yyyy"));
            ViewBag.Asientos = CodigosAsiento;
        }
    }
}
