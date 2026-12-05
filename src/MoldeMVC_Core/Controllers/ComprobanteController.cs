using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using MongoDB.Driver;
using MoldeMVC_Core.Data;
using MoldeMVC_Core.Models;

namespace MoldeMVC_Core.Controllers
{
    // Consulta e impresión de comprobantes (pantalla 16). El pasajero solo ve los suyos.
    [Authorize]
    public class ComprobanteController : Controller
    {
        private static readonly string[] CodigosAsiento = { "", "1D", "2D", "2I", "3D", "3I", "4D", "4I" };

        private readonly AerolineaMongoContext _context;
        private readonly UserManager<IdentityUser> _userManager;

        public ComprobanteController(AerolineaMongoContext context, UserManager<IdentityUser> userManager)
        {
            _context = context;
            _userManager = userManager;
        }

        [HttpGet]
        public async Task<IActionResult> Index(DateTime? desde, DateTime? hasta, string? tipo, int? ver)
        {
            string usuarioId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
            bool esPersonal = User.IsInRole("Counter") || User.IsInRole("Administrador") || User.IsInRole("Superusuario");

            if (desde.HasValue && hasta.HasValue && hasta.Value.Date < desde.Value.Date)
            {
                ViewBag.ErrorFiltro = "La fecha «Hasta» no puede ser anterior a la fecha «Desde».";
                hasta = null;
            }
            var tiposValidos = new[] { "CONFIRMACION", "FACTURA", "NOTA_CREDITO" };
            if (!string.IsNullOrEmpty(tipo) && !tiposValidos.Contains(tipo)) tipo = null;

            // Titularidad: el pasajero solo ve las compras de sus reservas
            var reservas = esPersonal
                ? await _context.Reservas.Find(_ => true).ToListAsync()
                : await _context.Reservas.Find(r => r.UsuarioId == usuarioId).ToListAsync();
            var reservasPorId = reservas.ToDictionary(r => r.Id!);
            var ids = reservasPorId.Keys.ToList();
            var compras = await _context.Compras.Find(c => ids.Contains(c.ReservaId)).ToListAsync();

            var comprobantes = new List<Comprobante>();
            foreach (var compra in compras)
            {
                compra.Reserva = reservasPorId[compra.ReservaId];
                foreach (var c in compra.Comprobantes)
                {
                    c.Compra = compra;
                    comprobantes.Add(c);
                }
            }

            var permitidos = comprobantes;
            if (desde.HasValue) comprobantes = comprobantes.Where(c => c.FechaEmision >= desde.Value.Date).ToList();
            if (hasta.HasValue) comprobantes = comprobantes.Where(c => c.FechaEmision < hasta.Value.Date.AddDays(1)).ToList();
            if (!string.IsNullOrEmpty(tipo)) comprobantes = comprobantes.Where(c => c.Tipo == tipo).ToList();
            comprobantes = comprobantes.OrderByDescending(c => c.FechaEmision).ThenBy(c => c.Tipo).ToList();

            // Comprobantes de check-in (MOD-08): asignaciones con check-in de las reservas permitidas
            var conCheckIn = await _context.Asignaciones.Find(a => ids.Contains(a.ReservaId) && a.CheckIn != null).ToListAsync();
            if (desde.HasValue) conCheckIn = conCheckIn.Where(a => a.CheckIn!.FechaRegistro >= desde.Value.Date).ToList();
            if (hasta.HasValue) conCheckIn = conCheckIn.Where(a => a.CheckIn!.FechaRegistro < hasta.Value.Date.AddDays(1)).ToList();
            var vueloIdsCheckIn = conCheckIn.Select(a => a.VueloId).Distinct().ToList();
            var vuelosCheckIn = await _context.Vuelos.Find(v => vueloIdsCheckIn.Contains(v.Id)).ToListAsync();
            var pasajeroIdsCheckIn = conCheckIn.Select(a => a.PasajeroId).Distinct().ToList();
            var pasajerosCheckIn = await _context.Pasajeros.Find(p => pasajeroIdsCheckIn.Contains(p.Id)).ToListAsync();
            foreach (var a in conCheckIn) a.Vuelo = vuelosCheckIn.FirstOrDefault(v => v.Id == a.VueloId);
            ViewBag.CheckIns = string.IsNullOrEmpty(tipo)
                ? conCheckIn.Where(a => a.Vuelo != null).OrderByDescending(a => a.CheckIn!.FechaRegistro).ToList()
                : new List<Asignacion>();
            ViewBag.NombresCheckIn = pasajerosCheckIn.ToDictionary(p => p.Id!, p => p.NombreCompleto);
            ViewBag.ReservasCheckIn = reservas.ToDictionary(r => r.Id!, r => r.Codigo);

            ViewBag.Desde = desde?.ToString("yyyy-MM-dd") ?? "";
            ViewBag.Hasta = hasta?.ToString("yyyy-MM-dd") ?? "";
            ViewBag.Tipo = tipo ?? "";
            ViewBag.HayFiltros = desde.HasValue || hasta.HasValue || !string.IsNullOrEmpty(tipo);

            // Vista previa: solo dentro de los comprobantes permitidos para este usuario
            Comprobante? seleccionado = null;
            if (ver.HasValue)
            {
                seleccionado = permitidos.FirstOrDefault(c => c.IdSql == ver.Value);
                if (seleccionado == null) ViewBag.ErrorFiltro = "No se encontró el comprobante solicitado.";
            }
            ViewBag.Seleccionado = seleccionado;
            ViewBag.SeleccionadoId = seleccionado?.IdSql;
            ViewBag.HayPago = false;

            if (seleccionado != null)
            {
                var compra = seleccionado.Compra!;
                var reserva = compra.Reserva!;
                await _context.CargarDetalleAsync(new[] { reserva });

                ViewBag.Emisor = await _context.DatosEmisor.Find(_ => true).FirstOrDefaultAsync();
                ViewBag.Pago = compra.PagoVigente;
                ViewBag.HayPago = compra.PagoVigente != null;

                var usuario = await _userManager.FindByIdAsync(reserva.UsuarioId);
                ViewBag.ClienteNombre = usuario?.UserName ?? "Usuario de la reserva";
                ViewBag.ClienteCorreo = usuario?.Email ?? "";

                var pasajeroIds = reserva.Asignaciones.Select(a => a.PasajeroId).Distinct().ToList();
                var pasajeros = (await _context.Pasajeros.Find(p => pasajeroIds.Contains(p.Id)).ToListAsync()).ToDictionary(p => p.Id!);
                var vuelos = reserva.Tramos.ToDictionary(v => v.Id!);

                ViewBag.Detalle = reserva.Asignaciones
                    .OrderBy(a => vuelos[a.VueloId].Salida)
                    .ThenBy(a => pasajeros[a.PasajeroId].Apellidos)
                    .ToList();
                ViewBag.Vuelos = vuelos;
                ViewBag.Pasajeros = pasajeros;
                ViewBag.CodigosAsiento = reserva.Asignaciones.ToDictionary(a => a.Id!, a => CodigosAsiento[Math.Clamp(a.NumeroAsiento, 0, 7)]);
            }

            return View(comprobantes);
        }
    }
}
