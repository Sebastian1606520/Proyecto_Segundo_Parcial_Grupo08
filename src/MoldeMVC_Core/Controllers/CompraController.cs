using Microsoft.AspNetCore.Identity;
using MongoDB.Bson;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using MongoDB.Driver;
using MoldeMVC_Core.Data;
using MoldeMVC_Core.Models;
using System.Text.RegularExpressions;
using MoldeMVC_Core.Models.Utilitario;
using MoldeMVC_Core.Utilitario.Permisos;
using MoldeMVC_Core.Utilitario.Calculos;

namespace MoldeMVC_Core.Controllers
{
    [Authorize]
    public class CompraController : Controller
    {
        private static readonly string[] CodigosAsiento = { "", "1D", "2D", "2I", "3D", "3I", "4D", "4I" };

        private readonly AerolineaMongoContext _context;
        private readonly RoleManager<IdentityRole> _roleManager;
        public CompraController(AerolineaMongoContext context, RoleManager<IdentityRole> roleManager)
        {
            _roleManager = roleManager;
            _context = context;
        }

        private string UsuarioId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

        // RG-16: paga el titular de la reserva o un counter
        private bool PuedePagar(Reserva r) => r.UsuarioId == UsuarioId || User.IsInRole("Counter");

        private bool PuedeVer(Reserva r) => PuedePagar(r) || User.IsInRole("Administrador") || User.IsInRole("Superusuario");

        private async Task<Reserva?> BuscarReservaAsync(string? id)
        {
            var reserva = await _context.Reservas.Find(r => r.Id == id).FirstOrDefaultAsync();
            if (reserva != null) await _context.CargarDetalleAsync(new[] { reserva });
            return reserva;
        }

        // Datos del itinerario completo (uno o varios tramos) para las vistas
        private void CargarResumen(Reserva r)
        {
            var primero = r.PrimerTramo;
            var ultimo = r.UltimoTramo;
            if (primero != null && ultimo != null)
            {
                ViewBag.CodigoRuta = primero.CodigoOrigen + " → " + ultimo.CodigoDestino;
                ViewBag.RutaStr = primero.CiudadOrigen + " (" + primero.CodigoOrigen + ") → " + ultimo.CiudadDestino + " (" + ultimo.CodigoDestino + ")";
                ViewBag.FechaVuelo = primero.FechaOperacion.ToString("dd/MM/yyyy");
                ViewBag.HorarioStr = primero.HoraSalida.ToString(@"hh\:mm") + " – " + ultimo.HoraLlegada.ToString(@"hh\:mm")
                                   + (r.Tramos.Count > 1 ? " (" + r.Tramos.Count + " tramos, escala en GYE)" : "");
            }
            else
            {
                ViewBag.CodigoRuta = "—";
                ViewBag.RutaStr = "—";
                ViewBag.FechaVuelo = "—";
                ViewBag.HorarioStr = "—";
            }

            ViewBag.TramosIds = r.Tramos.Select(t => t.Id!).ToList();
            ViewBag.NumTramos = r.Tramos.Count;
            ViewBag.NumPasajeros = r.NumPasajeros;
            ViewBag.TotalPagar = r.ImporteTotal;
        }

        // ===================== Pantalla 11: compra y pago =====================

        [HttpGet]
        public async Task<IActionResult> Pagar(string? id)
        {
            if (!ObjectId.TryParse(id, out _)) return NotFound();
            var reserva = await BuscarReservaAsync(id);
            if (reserva == null || !PuedePagar(reserva))
            {
                TempData["Error"] = "No se encontró la reserva solicitada.";
                return RedirectToAction("MisReservas", "Reserva");
            }

            string? motivo = await MotivoNoPagableAsync(reserva);
            if (motivo != null)
            {
                TempData["Error"] = motivo;
                return reserva.Estado == "CONFIRMADA"
                    ? RedirectToAction(nameof(Confirmacion), new { id = reserva.Id })
                    : RedirectToAction("MisReservas", "Reserva");
            }

            CargarResumen(reserva);
            return View(reserva);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Pagar(string reservaId, string? metodoPago, string? marcaTarjeta, string? numeroTarjeta,
                                               string? titularTarjeta, string? vencimiento, string? codigoSeguridad)
        {
            if (!ObjectId.TryParse(reservaId, out _)) return NotFound();
            var reserva = await BuscarReservaAsync(reservaId);
            if (reserva == null || !PuedePagar(reserva))
            {
                TempData["Error"] = "No se encontró la reserva solicitada.";
                return RedirectToAction("MisReservas", "Reserva");
            }

            // No se paga dos veces ni una reserva expirada
            string? motivo = await MotivoNoPagableAsync(reserva);
            if (motivo != null)
            {
                TempData["Error"] = motivo;
                return reserva.Estado == "CONFIRMADA"
                    ? RedirectToAction(nameof(Confirmacion), new { id = reservaId })
                    : RedirectToAction("MisReservas", "Reserva");
            }

            string? error = await ProcesarPagoAsync(reserva, metodoPago, marcaTarjeta, numeroTarjeta, titularTarjeta, vencimiento, codigoSeguridad);
            if (error != null)
            {
                // Los datos de la tarjeta nunca se reenvían a la vista
                TempData["Error"] = error;
                return error == YaPagada
                    ? RedirectToAction(nameof(Confirmacion), new { id = reservaId })
                    : RedirectToAction(nameof(Pagar), new { id = reservaId });
            }


            return RedirectToAction(nameof(Confirmacion), new { id = reservaId });
        }

        // ===================== Pantalla 12: confirmación =====================

        [HttpGet]
        public async Task<IActionResult> Confirmacion(string? id)
        {
            if (!ObjectId.TryParse(id, out _)) return NotFound();
            var reserva = await BuscarReservaAsync(id);
            if (reserva == null || !PuedeVer(reserva))
            {
                TempData["Error"] = "No se encontró la operación solicitada.";
                return RedirectToAction("MisReservas", "Reserva");
            }

            var compra = reserva.Compra;
            var ultimoPago = compra?.Pagos.OrderByDescending(p => p.FechaPago).FirstOrDefault();

            bool esPagada = compra?.Estado == "PAGADA" && ultimoPago?.Estado == "APROBADO";
            bool esRechazada = !esPagada && ultimoPago?.Estado == "RECHAZADO";

            ViewBag.EsPagada = esPagada;
            ViewBag.EsRechazada = esRechazada;
            ViewBag.EsSoloReserva = !esPagada && !esRechazada && reserva.EstadoEfectivo == "PENDIENTE";
            ViewBag.PuedePagar = PuedePagar(reserva) && reserva.PuedePagar && reserva.Asignaciones.Any();

            ViewBag.EstadoReservaTexto = reserva.EstadoEfectivo;
            ViewBag.EstadoCompraTexto = compra?.Estado ?? "SIN COMPRA";
            ViewBag.EstadoPagoTexto = ultimoPago?.Estado ?? "SIN PAGO";

            ViewBag.TienePago = ultimoPago != null;
            ViewBag.CodigoOperacion = ultimoPago?.CodigoOperacion ?? "";
            ViewBag.MetodoPagoTexto = ultimoPago == null ? "" : ultimoPago.MetodoPago == "TARJETA_DEBITO" ? "Tarjeta de débito" : "Tarjeta de crédito";
            ViewBag.TarjetaTexto = ultimoPago == null ? "" : ultimoPago.MarcaTarjeta + " **** " + ultimoPago.UltimosCuatroDigitos;

            // Comprobante de venta para el botón «Consultar comprobante»
            var comprobante = compra?.Comprobantes.Where(c => c.Tipo == "FACTURA").OrderByDescending(c => c.FechaEmision).FirstOrDefault();
            ViewBag.ComprobanteId = comprobante?.IdSql;

            var pasajeroIds = reserva.Asignaciones.Select(a => a.PasajeroId).Distinct().ToList();
            var pasajeros = await _context.Pasajeros.Find(p => pasajeroIds.Contains(p.Id)).ToListAsync();
            var pasajerosPorId = pasajeros.ToDictionary(p => p.Id!);
            var vuelosPorId = reserva.Tramos.ToDictionary(v => v.Id!);

            // Detalle por tramo y pasajero, con el código del asiento
            ViewBag.Detalle = reserva.Asignaciones
                .OrderBy(a => vuelosPorId[a.VueloId].Salida)
                .ThenBy(a => pasajerosPorId[a.PasajeroId].Apellidos)
                .ToList();
            ViewBag.VuelosPorId = vuelosPorId;
            ViewBag.PasajerosPorId = pasajerosPorId;
            ViewBag.CodigosAsiento = reserva.Asignaciones.ToDictionary(a => a.Id!, a => CodigosAsiento[Math.Clamp(a.NumeroAsiento, 0, 7)]);

            CargarResumen(reserva);
            return View(reserva);
        }

        // =========================== CRUD ===========================

        [AutorizarPermiso(ModulosSistema.Compras, AccionesPermiso.Ver)]
        public async Task<IActionResult> Index()
        {
            var compras = await _context.Compras.Find(_ => true).SortByDescending(c => c.FechaCompra).ToListAsync();
            await CargarReservasAsync(compras);
            await PermisosRol.CargarEnVistaAsync(this, _roleManager, ModulosSistema.Compras);
            return View(compras);
        }

        [AutorizarPermiso(ModulosSistema.Compras, AccionesPermiso.Ver)]
        public async Task<IActionResult> Details(string? id)
        {
            if (!ObjectId.TryParse(id, out _)) return NotFound();
            var compra = await _context.Compras.Find(c => c.Id == id).FirstOrDefaultAsync();
            if (compra == null) return NotFound();
            await CargarReservasAsync(new List<Compra> { compra });
            await PermisosRol.CargarEnVistaAsync(this, _roleManager, ModulosSistema.Compras);
            return View(compra);
        }

        [AutorizarPermiso(ModulosSistema.Compras, AccionesPermiso.Crear)]
        public async Task<IActionResult> Create()
        {
            await CargarListasAsync(null, "PENDIENTE");
            return View(new Compra { FechaCompra = DateTime.Now });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [AutorizarPermiso(ModulosSistema.Compras, AccionesPermiso.Crear)]
        public async Task<IActionResult> Create(string reservaId, string estado)
        {
            if (!ObjectId.TryParse(reservaId, out _)) return NotFound();
            var compra = new Compra { ReservaId = reservaId, Estado = estado, FechaCompra = Fechas.Ahora };

            // El importe no se escribe a mano: es la suma de los tramos de la reserva
            var reserva = await _context.Reservas.Find(r => r.Id == reservaId).FirstOrDefaultAsync();
            if (reserva == null)
            {
                ModelState.AddModelError("", "Seleccione una reserva válida.");
            }
            else
            {
                await _context.CargarDetalleAsync(new List<Reserva> { reserva });
                compra.Importe = reserva.ImporteTotal;
            }
            // Una sola compra vigente (pendiente o pagada) por reserva
            if (await _context.Compras.Find(c => c.ReservaId == reservaId && (c.Estado == "PENDIENTE" || c.Estado == "PAGADA")).AnyAsync())
                ModelState.AddModelError("", "La reserva ya tiene una compra vigente.");

            if (ModelState.ErrorCount > 0)
            {
                await CargarListasAsync(reservaId, estado);
                return View(compra);
            }

            try
            {
                compra.IdSql = await _context.SiguienteIdAsync(_context.Compras, x => x.IdSql);
                await _context.Compras.InsertOneAsync(compra);
                TempData["Exito"] = "Compra creada.";
                return RedirectToAction(nameof(Index));
            }
            catch (MongoWriteException ex)
            {
                ModelState.AddModelError("", AerolineaMongoContext.MensajeMongo(ex));
                await CargarListasAsync(reservaId, estado);
                return View(compra);
            }
        }

        [AutorizarPermiso(ModulosSistema.Compras, AccionesPermiso.Actualizar)]
        public async Task<IActionResult> Edit(string? id)
        {
            if (!ObjectId.TryParse(id, out _)) return NotFound();
            var compra = await _context.Compras.Find(c => c.Id == id).FirstOrDefaultAsync();
            if (compra == null) return NotFound();
            await CargarListasAsync(compra.ReservaId, compra.Estado);
            return View(compra);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [AutorizarPermiso(ModulosSistema.Compras, AccionesPermiso.Actualizar)]
        public async Task<IActionResult> Edit(string id, string estado)
        {
            if (!ObjectId.TryParse(id, out _)) return NotFound();
            var compra = await _context.Compras.Find(c => c.Id == id).FirstOrDefaultAsync();
            if (compra == null) return NotFound();

            var estados = await _context.CatalogoAsync("EstadoCompra");
            if (!estados.Any(e => e.Codigo == estado))
            {
                ModelState.AddModelError("", "Seleccione un estado válido.");
                await CargarListasAsync(compra.ReservaId, estado);
                return View(compra);
            }

            await _context.Compras.UpdateOneAsync(c => c.Id == id, Builders<Compra>.Update.Set(c => c.Estado, estado));
            TempData["Exito"] = "Cambios guardados.";
            return RedirectToAction(nameof(Index));
        }

        [AutorizarPermiso(ModulosSistema.Compras, AccionesPermiso.Eliminar)]
        public async Task<IActionResult> Delete(string? id)
        {
            if (!ObjectId.TryParse(id, out _)) return NotFound();
            var compra = await _context.Compras.Find(c => c.Id == id).FirstOrDefaultAsync();
            if (compra == null) return NotFound();
            await CargarReservasAsync(new List<Compra> { compra });
            return View(compra);
        }

        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        [AutorizarPermiso(ModulosSistema.Compras, AccionesPermiso.Eliminar)]
        public async Task<IActionResult> DeleteConfirmed(string id)
        {
            if (!ObjectId.TryParse(id, out _)) return NotFound();
            var compra = await _context.Compras.Find(c => c.Id == id).FirstOrDefaultAsync();
            if (compra != null && (compra.Pagos.Any() || compra.Comprobantes.Any()))
            {
                TempData["Error"] = "No se puede eliminar: la compra tiene pagos o comprobantes asociados.";
                return RedirectToAction(nameof(Index));
            }

            await _context.Compras.DeleteOneAsync(c => c.Id == id);
            TempData["Exito"] = "Compra eliminada.";
            return RedirectToAction(nameof(Index));
        }

        private async Task CargarReservasAsync(List<Compra> compras)
        {
            var ids = compras.Select(c => c.ReservaId).Distinct().ToList();
            var reservas = await _context.Reservas.Find(r => ids.Contains(r.Id)).ToListAsync();
            ViewBag.CodigosReserva = reservas.ToDictionary(r => r.Id!, r => r.Codigo);
        }

        private async Task CargarListasAsync(string? reservaId, string? estado)
        {
            var reservas = await _context.Reservas.Find(_ => true).SortByDescending(r => r.FechaCreacion).ToListAsync();
            ViewBag.Reservas = new SelectList(reservas, "Id", "Codigo", reservaId);
            ViewBag.Estados = new SelectList(await _context.CatalogoAsync("EstadoCompra"), "Codigo", "Descripcion", estado);
        }

        // ===================== Métodos de apoyo: pago SIMULADO (DP-06) =====================
        // No se guardan el número completo, el vencimiento ni el código de seguridad de la tarjeta.

        // Devuelve null si la reserva puede pagarse, o el motivo por el que no (RG-16 y RG-17)
        private async Task<string?> MotivoNoPagableAsync(Reserva r)
        {
            if (r.Estado == "CONFIRMADA") return YaPagada;
            if (r.Estado != "PENDIENTE") return "Esta reserva no se encuentra pendiente de pago.";

            if (r.EstaVencida)
            {
                await _context.LiberarVencidasAsync();
                return "El plazo de retención para pagar esta reserva venció el " + r.FechaExpiracion!.Value.ToString("dd/MM/yyyy HH:mm")
                     + ". Los asientos fueron liberados; realice una nueva reserva.";
            }

            if (!r.Asignaciones.Any()) return "La reserva no tiene pasajeros asignados.";
            return null;
        }

        // Devuelve null si el pago fue aprobado, o el mensaje de error
        private async Task<string?> ProcesarPagoAsync(Reserva reserva, string? metodoPago, string? marcaTarjeta, string? numeroTarjeta,
                                                      string? titularTarjeta, string? vencimiento, string? codigoSeguridad)
        {
            Catalogo? metodo = await _context.Catalogos.Find(c => c.Tipo == "MetodoPago" && c.Codigo == metodoPago).FirstOrDefaultAsync();
            if (metodo == null || metodo.Activo == false)
                return "Seleccione el método de pago.";

            Catalogo? marca = await _context.Catalogos.Find(c => c.Tipo == "MarcaTarjeta" && c.Codigo == marcaTarjeta).FirstOrDefaultAsync();
            if (marca == null || marca.Activa == false)
                return "Seleccione la marca de la tarjeta.";

            string numero = (numeroTarjeta ?? "").Replace(" ", "").Trim();
            if (numero.Length != marca.LongitudNumero || !numero.All(char.IsDigit))
                return "El número de tarjeta debe tener " + marca.LongitudNumero + " dígitos para " + marca.Descripcion + ".";

            string titular = (titularTarjeta ?? "").Trim();
            if (!Regex.IsMatch(titular, @"^[A-Za-zÁÉÍÓÚáéíóúÑñÜü ]{2,100}$"))
                return "Ingrese el nombre del titular (solo letras y espacios).";

            Match vence = Regex.Match((vencimiento ?? "").Trim(), @"^(0[1-9]|1[0-2])/(\d{2})$");
            if (!vence.Success)
                return "El vencimiento debe tener el formato MM/AA.";

            DateTime finDeMes = new DateTime(2000 + int.Parse(vence.Groups[2].Value), int.Parse(vence.Groups[1].Value), 1).AddMonths(1);
            if (finDeMes <= DateTime.Today)
                return "La tarjeta está vencida.";

            if (!Regex.IsMatch((codigoSeguridad ?? "").Trim(), @"^\d{" + marca.LongitudCodigoSeguridad + "}$"))
                return "El código de seguridad debe tener " + marca.LongitudCodigoSeguridad + " dígitos.";

            // DP-06: rechazo simulado si termina en 0000. La reserva sigue PENDIENTE para reintentar
            if (numero.EndsWith("0000"))
                return "Pago simulado rechazado. La reserva sigue pendiente; puede intentar con otra tarjeta.";

            // RF-034 (CP-028): si llegó un segundo envío del mismo pago, no se cobra dos veces
            if (!await RegistrarPagoAprobadoAsync(reserva, metodo.Codigo, marca.Codigo, numero, titular))
                return YaPagada;
            return null;
        }

        private const string YaPagada = "Esta reserva ya fue pagada.";

        // Compra + pago + reserva confirmada + comprobantes (RG-18).
        // Primero se confirma la reserva solo si sigue PENDIENTE: si dos envíos llegan juntos, solo uno la cambia
        // y el otro devuelve false sin registrar un segundo pago.
        private async Task<bool> RegistrarPagoAprobadoAsync(Reserva reserva, string metodo, string marca, string numero, string titular)
        {
            UpdateResult confirmada = await _context.Reservas.UpdateOneAsync(r => r.Id == reserva.Id && r.Estado == "PENDIENTE",
                Builders<Reserva>.Update.Set(r => r.Estado, "CONFIRMADA"));
            if (confirmada.ModifiedCount == 0) return false;

            DateTime ahora = Fechas.Ahora;
            decimal total = reserva.ImporteTotal;

            // Se reutiliza la compra PENDIENTE si ya existía
            Compra? compra = reserva.Compra?.Estado == "PENDIENTE" ? reserva.Compra : null;
            if (compra == null)
            {
                compra = new Compra
                {
                    IdSql = await _context.SiguienteIdAsync(_context.Compras, x => x.IdSql),
                    ReservaId = reserva.Id!,
                    FechaCompra = ahora
                };
            }
            compra.Importe = total;
            compra.Moneda = "USD";
            compra.Estado = "PAGADA";

            compra.Pagos.Add(new Pago
            {
                IdSql = await _context.SiguienteIdPagoAsync(),
                FechaPago = ahora,
                Importe = total,
                Estado = "APROBADO",
                MetodoPago = metodo,
                MarcaTarjeta = marca,
                UltimosCuatroDigitos = numero.Substring(numero.Length - 4),
                NombreTitular = titular.ToUpper(),
                CodigoOperacion = "SIM-" + reserva.Codigo + "-" + (compra.Pagos.Count + 1).ToString("D2"),
                EsSimulado = true,
                MensajeResultado = "Pago simulado aprobado."
            });

            // Comprobantes académicos (DP-05)
            int idComprobante = await _context.SiguienteIdComprobanteAsync();
            compra.Comprobantes.Add(new Comprobante
            {
                IdSql = idComprobante,
                Tipo = "CONFIRMACION",
                Numero = "CNF-" + (await ContarComprobantesAsync("CONFIRMACION") + 1).ToString("D6"),
                FechaEmision = ahora
            });
            compra.Comprobantes.Add(new Comprobante
            {
                IdSql = idComprobante + 1,
                Tipo = "FACTURA",
                Numero = "ACAD-" + (await ContarComprobantesAsync("FACTURA") + 1).ToString("D6"),
                FechaEmision = ahora
            });

            if (compra.Id == null) await _context.Compras.InsertOneAsync(compra);
            else await _context.Compras.ReplaceOneAsync(c => c.Id == compra.Id, compra);

            // Asientos confirmados (asientos en rojo)
            await _context.Asignaciones.UpdateManyAsync(a => a.ReservaId == reserva.Id && a.Estado == "PENDIENTE",
                Builders<Asignacion>.Update.Set(a => a.Estado, "CONFIRMADA"));
            return true;
        }

        private async Task<int> ContarComprobantesAsync(string tipo)
        {
            List<Compra> compras = await _context.Compras.Find(c => c.Comprobantes.Any(x => x.Tipo == tipo)).ToListAsync();
            return compras.SelectMany(c => c.Comprobantes).Count(x => x.Tipo == tipo);
        }
    }
}
