using Microsoft.AspNetCore.Identity;
using System.Globalization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using MongoDB.Bson;
using MongoDB.Driver;
using MoldeMVC_Core.Data;
using MoldeMVC_Core.Models;
using MoldeMVC_Core.Models.Utilitario;
using MoldeMVC_Core.Utilitario.Permisos;

namespace MoldeMVC_Core.Controllers
{
    // Rutas y sus frecuencias (en MongoDB las frecuencias van dentro de cada ruta)
    [Authorize]
    public class RutaController : Controller
    {
        private readonly AerolineaMongoContext _context;
        private readonly RoleManager<IdentityRole> _roleManager;

        public RutaController(AerolineaMongoContext context, RoleManager<IdentityRole> roleManager)
        {
            _roleManager = roleManager;
            _context = context;
        }

        [AutorizarPermiso(ModulosSistema.Rutas, AccionesPermiso.Ver)]
        public async Task<IActionResult> Index()
        {
            List<Ruta> rutas = await _context.Rutas.Find(_ => true).SortBy(r => r.IdSql).ToListAsync();
            await PermisosRol.CargarEnVistaAsync(this, _roleManager, ModulosSistema.Rutas);
            return View(rutas);
        }

        [AutorizarPermiso(ModulosSistema.Rutas, AccionesPermiso.Ver)]
        public async Task<IActionResult> Details(string? id)
        {
            if (!ObjectId.TryParse(id, out _)) return NotFound();
            Ruta? ruta = await _context.Rutas.Find(r => r.Id == id).FirstOrDefaultAsync();
            if (ruta == null) return NotFound();
            await PermisosRol.CargarEnVistaAsync(this, _roleManager, ModulosSistema.Rutas);
            return View(ruta);
        }

        [AutorizarPermiso(ModulosSistema.Rutas, AccionesPermiso.Crear)]
        public async Task<IActionResult> Create()
        {
            await CargarAeropuertosAsync(null, null);
            return View(new Ruta());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [AutorizarPermiso(ModulosSistema.Rutas, AccionesPermiso.Crear)]
        public async Task<IActionResult> Create(string? origenId, string? destinoId, string? tarifa, bool activa)
        {
            if (!ObjectId.TryParse(origenId, out _)) origenId = null;
            if (!ObjectId.TryParse(destinoId, out _)) destinoId = null;

            Aeropuerto? origen = origenId == null ? null : await _context.Aeropuertos.Find(a => a.Id == origenId).FirstOrDefaultAsync();
            Aeropuerto? destino = destinoId == null ? null : await _context.Aeropuertos.Find(a => a.Id == destinoId).FirstOrDefaultAsync();
            decimal? valor = LeerTarifa(tarifa);

            if (origen == null || destino == null)
                ModelState.AddModelError("", "Seleccione el aeropuerto de origen y el de destino.");
            else if (origen.Id == destino.Id)
                ModelState.AddModelError("", "El origen y el destino deben ser distintos.");
            else if (await _context.Rutas.Find(r => r.Origen.AeropuertoId == origenId && r.Destino.AeropuertoId == destinoId).AnyAsync())
                ModelState.AddModelError("", "Ya existe la ruta " + origen.CodigoIATA + " → " + destino.CodigoIATA + ".");
            if (valor == null)
                ModelState.AddModelError("", "Ingrese una tarifa válida (número mayor o igual a 0, por ejemplo 450.00).");

            Ruta ruta = new Ruta { TarifaReferencial = valor ?? 0, Activa = activa };
            if (ModelState.ErrorCount > 0)
            {
                await CargarAeropuertosAsync(origenId, destinoId);
                return View(ruta);
            }

            ruta.Origen = Resumen(origen!);
            ruta.Destino = Resumen(destino!);
            try
            {
                ruta.IdSql = await _context.SiguienteIdAsync(_context.Rutas, x => x.IdSql);
                await _context.Rutas.InsertOneAsync(ruta);
                TempData["Exito"] = "Ruta " + ruta.Origen.CodigoIATA + " → " + ruta.Destino.CodigoIATA + " creada. Agregue sus frecuencias.";
                return RedirectToAction(nameof(Details), new { id = ruta.Id });
            }
            catch (MongoWriteException ex)
            {
                ModelState.AddModelError("", AerolineaMongoContext.MensajeMongo(ex));
                await CargarAeropuertosAsync(origenId, destinoId);
                return View(ruta);
            }
        }

        [AutorizarPermiso(ModulosSistema.Rutas, AccionesPermiso.Actualizar)]
        public async Task<IActionResult> Edit(string? id)
        {
            if (!ObjectId.TryParse(id, out _)) return NotFound();
            Ruta? ruta = await _context.Rutas.Find(r => r.Id == id).FirstOrDefaultAsync();
            if (ruta == null) return NotFound();
            return View(ruta);
        }

        // Origen y destino no se cambian (los usan los vuelos); la tarifa nueva aplica a los vuelos que se generen después
        [HttpPost]
        [ValidateAntiForgeryToken]
        [AutorizarPermiso(ModulosSistema.Rutas, AccionesPermiso.Actualizar)]
        public async Task<IActionResult> Edit(string id, string? tarifa, bool activa)
        {
            if (!ObjectId.TryParse(id, out _)) return NotFound();
            Ruta? ruta = await _context.Rutas.Find(r => r.Id == id).FirstOrDefaultAsync();
            if (ruta == null) return NotFound();

            decimal? valor = LeerTarifa(tarifa);
            if (valor == null)
            {
                ModelState.AddModelError("", "Ingrese una tarifa válida (número mayor o igual a 0, por ejemplo 450.00).");
                return View(ruta);
            }

            await _context.Rutas.UpdateOneAsync(r => r.Id == id, Builders<Ruta>.Update
                .Set(r => r.TarifaReferencial, valor.Value)
                .Set(r => r.Activa, activa));
            TempData["Exito"] = "Ruta actualizada.";
            return RedirectToAction(nameof(Index));
        }

        [AutorizarPermiso(ModulosSistema.Rutas, AccionesPermiso.Eliminar)]
        public async Task<IActionResult> Delete(string? id)
        {
            if (!ObjectId.TryParse(id, out _)) return NotFound();
            Ruta? ruta = await _context.Rutas.Find(r => r.Id == id).FirstOrDefaultAsync();
            if (ruta == null) return NotFound();
            return View(ruta);
        }

        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        [AutorizarPermiso(ModulosSistema.Rutas, AccionesPermiso.Eliminar)]
        public async Task<IActionResult> DeleteConfirmed(string id)
        {
            if (!ObjectId.TryParse(id, out _)) return NotFound();

            // Integridad: no se elimina una ruta que ya tiene vuelos
            if (await _context.Vuelos.Find(v => v.Ruta.RutaId == id).AnyAsync())
            {
                TempData["Error"] = "No se puede eliminar: la ruta tiene vuelos programados o históricos. Puede desactivarla.";
                return RedirectToAction(nameof(Index));
            }

            await _context.Rutas.DeleteOneAsync(r => r.Id == id);
            TempData["Exito"] = "Ruta eliminada.";
            return RedirectToAction(nameof(Index));
        }

        // ===================== Frecuencias de la ruta =====================

        [HttpPost]
        [ValidateAntiForgeryToken]
        [AutorizarPermiso(ModulosSistema.Rutas, AccionesPermiso.Actualizar)]
        public async Task<IActionResult> AgregarFrecuencia(string rutaId, int diaSemana, string? horaSalida, string? horaLlegada)
        {
            if (!ObjectId.TryParse(rutaId, out _)) return NotFound();
            Ruta? ruta = await _context.Rutas.Find(r => r.Id == rutaId).FirstOrDefaultAsync();
            if (ruta == null) return NotFound();

            if (diaSemana < 1 || diaSemana > 7
                || !TimeSpan.TryParse(horaSalida, out TimeSpan salida) || !TimeSpan.TryParse(horaLlegada, out TimeSpan llegada))
            {
                TempData["Error"] = "Seleccione el día y las horas de salida y llegada.";
                return RedirectToAction(nameof(Details), new { id = rutaId });
            }
            if (llegada <= salida)
            {
                TempData["Error"] = "La hora de llegada debe ser posterior a la de salida.";
                return RedirectToAction(nameof(Details), new { id = rutaId });
            }

            string textoSalida = salida.ToString(@"hh\:mm") + ":00";
            if (ruta.Frecuencias.Any(f => f.DiaSemana == diaSemana && f.HoraSalida == textoSalida))
            {
                TempData["Error"] = "La ruta ya tiene una frecuencia ese día a esa hora.";
                return RedirectToAction(nameof(Details), new { id = rutaId });
            }

            // El idSql de las frecuencias es único entre todas las rutas
            List<Ruta> todas = await _context.Rutas.Find(_ => true).ToListAsync();
            List<Frecuencia> existentes = todas.SelectMany(r => r.Frecuencias).ToList();
            Frecuencia frecuencia = new Frecuencia
            {
                IdSql = existentes.Count == 0 ? 1 : existentes.Max(f => f.IdSql) + 1,
                DiaSemana = diaSemana,
                HoraSalida = textoSalida,
                HoraLlegada = llegada.ToString(@"hh\:mm") + ":00",
                Activa = true
            };

            await _context.Rutas.UpdateOneAsync(r => r.Id == rutaId, Builders<Ruta>.Update.Push(r => r.Frecuencias, frecuencia));
            TempData["Exito"] = "Frecuencia agregada: " + frecuencia.DiaTexto + " " + frecuencia.Horario + ".";
            return RedirectToAction(nameof(Details), new { id = rutaId });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [AutorizarPermiso(ModulosSistema.Rutas, AccionesPermiso.Actualizar)]
        public async Task<IActionResult> CambiarEstadoFrecuencia(string rutaId, int idSql)
        {
            if (!ObjectId.TryParse(rutaId, out _)) return NotFound();
            Ruta? ruta = await _context.Rutas.Find(r => r.Id == rutaId).FirstOrDefaultAsync();
            Frecuencia? frecuencia = ruta?.Frecuencias.FirstOrDefault(f => f.IdSql == idSql);
            if (ruta == null || frecuencia == null) return NotFound();

            frecuencia.Activa = !frecuencia.Activa;
            await _context.Rutas.ReplaceOneAsync(r => r.Id == rutaId, ruta);
            TempData["Exito"] = "Frecuencia " + (frecuencia.Activa ? "activada." : "desactivada: no se generarán vuelos nuevos con ella.");
            return RedirectToAction(nameof(Details), new { id = rutaId });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [AutorizarPermiso(ModulosSistema.Rutas, AccionesPermiso.Actualizar)]
        public async Task<IActionResult> EliminarFrecuencia(string rutaId, int idSql)
        {
            if (!ObjectId.TryParse(rutaId, out _)) return NotFound();
            Ruta? ruta = await _context.Rutas.Find(r => r.Id == rutaId).FirstOrDefaultAsync();
            if (ruta == null) return NotFound();

            if (await _context.Vuelos.Find(v => v.Frecuencia.IdSql == idSql).AnyAsync())
            {
                TempData["Error"] = "No se puede eliminar: la frecuencia ya tiene vuelos. Puede desactivarla.";
                return RedirectToAction(nameof(Details), new { id = rutaId });
            }

            ruta.Frecuencias.RemoveAll(f => f.IdSql == idSql);
            await _context.Rutas.ReplaceOneAsync(r => r.Id == rutaId, ruta);
            TempData["Exito"] = "Frecuencia eliminada.";
            return RedirectToAction(nameof(Details), new { id = rutaId });
        }

        // ===================== Métodos de apoyo =====================

        private async Task CargarAeropuertosAsync(string? origenId, string? destinoId)
        {
            List<Aeropuerto> aeropuertos = await _context.Aeropuertos.Find(a => a.Activo).SortBy(a => a.CodigoIATA).ToListAsync();
            List<SelectListItem> opciones = aeropuertos
                .Select(a => new SelectListItem { Value = a.Id, Text = a.CodigoIATA + " – " + a.Localidad })
                .ToList();
            ViewBag.Origenes = new SelectList(opciones, "Value", "Text", origenId);
            ViewBag.Destinos = new SelectList(opciones, "Value", "Text", destinoId);
        }

        private static AeropuertoResumen Resumen(Aeropuerto aeropuerto)
        {
            return new AeropuertoResumen
            {
                AeropuertoId = aeropuerto.Id!,
                CodigoIATA = aeropuerto.CodigoIATA,
                Nombre = aeropuerto.Nombre,
                Localidad = aeropuerto.Localidad
            };
        }

        // Acepta "450.50" o "450,50" sin depender de la configuración regional del equipo
        private static decimal? LeerTarifa(string? texto)
        {
            string limpio = (texto ?? "").Trim().Replace(",", ".");
            if (decimal.TryParse(limpio, NumberStyles.Number, CultureInfo.InvariantCulture, out decimal valor) && valor >= 0)
                return valor;
            return null;
        }
    }
}
