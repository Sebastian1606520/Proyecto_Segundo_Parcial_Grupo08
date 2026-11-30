using Microsoft.AspNetCore.Identity;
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
    // Itinerarios y sus tramos (en MongoDB los tramos van dentro de cada itinerario)
    [Authorize]
    public class ItinerarioController : Controller
    {
        private readonly AerolineaMongoContext _context;
        private readonly RoleManager<IdentityRole> _roleManager;

        public ItinerarioController(AerolineaMongoContext context, RoleManager<IdentityRole> roleManager)
        {
            _roleManager = roleManager;
            _context = context;
        }

        [AutorizarPermiso(ModulosSistema.Itinerarios, AccionesPermiso.Ver)]
        public async Task<IActionResult> Index()
        {
            List<Itinerario> itinerarios = await _context.Itinerarios.Find(_ => true).SortByDescending(i => i.IdSql).ToListAsync();
            await PermisosRol.CargarEnVistaAsync(this, _roleManager, ModulosSistema.Itinerarios);
            return View(itinerarios);
        }

        [AutorizarPermiso(ModulosSistema.Itinerarios, AccionesPermiso.Ver)]
        public async Task<IActionResult> Details(string? id)
        {
            if (!ObjectId.TryParse(id, out _)) return NotFound();
            Itinerario? itinerario = await _context.Itinerarios.Find(i => i.Id == id).FirstOrDefaultAsync();
            if (itinerario == null) return NotFound();

            // Vuelo de cada tramo, para mostrar ruta y horario
            List<string> ids = itinerario.Tramos.Select(t => t.VueloId).ToList();
            List<Vuelo> vuelos = await _context.Vuelos.Find(v => ids.Contains(v.Id)).ToListAsync();
            foreach (Tramo tramo in itinerario.Tramos)
            {
                tramo.Vuelo = vuelos.FirstOrDefault(v => v.Id == tramo.VueloId);
            }
            itinerario.Tramos = itinerario.Tramos.OrderBy(t => t.Orden).ToList();
            await PermisosRol.CargarEnVistaAsync(this, _roleManager, ModulosSistema.Itinerarios);
            return View(itinerario);
        }

        [AutorizarPermiso(ModulosSistema.Itinerarios, AccionesPermiso.Crear)]
        public async Task<IActionResult> Create()
        {
            await CargarEstadosAsync("ACTIVO");
            return View(new Itinerario());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [AutorizarPermiso(ModulosSistema.Itinerarios, AccionesPermiso.Crear)]
        public async Task<IActionResult> Create(string? referencia, string? nombre, string? estado)
        {
            Itinerario itinerario = new Itinerario
            {
                Referencia = (referencia ?? "").Trim().ToUpper(),
                Nombre = (nombre ?? "").Trim(),
                Estado = estado ?? ""
            };

            string? error = await ValidarAsync(itinerario);
            if (error == null && await _context.Itinerarios.Find(i => i.Referencia == itinerario.Referencia).AnyAsync())
                error = "Ya existe un itinerario con la referencia " + itinerario.Referencia + ".";
            if (error != null)
            {
                ModelState.AddModelError("", error);
                await CargarEstadosAsync(estado);
                return View(itinerario);
            }

            try
            {
                itinerario.IdSql = await _context.SiguienteIdAsync(_context.Itinerarios, x => x.IdSql);
                await _context.Itinerarios.InsertOneAsync(itinerario);
                TempData["Exito"] = "Itinerario " + itinerario.Referencia + " creado. Agregue sus tramos.";
                return RedirectToAction(nameof(Details), new { id = itinerario.Id });
            }
            catch (MongoWriteException ex)
            {
                ModelState.AddModelError("", AerolineaMongoContext.MensajeMongo(ex));
                await CargarEstadosAsync(estado);
                return View(itinerario);
            }
        }

        [AutorizarPermiso(ModulosSistema.Itinerarios, AccionesPermiso.Actualizar)]
        public async Task<IActionResult> Edit(string? id)
        {
            if (!ObjectId.TryParse(id, out _)) return NotFound();
            Itinerario? itinerario = await _context.Itinerarios.Find(i => i.Id == id).FirstOrDefaultAsync();
            if (itinerario == null) return NotFound();
            await CargarEstadosAsync(itinerario.Estado);
            return View(itinerario);
        }

        // La referencia no se cambia
        [HttpPost]
        [ValidateAntiForgeryToken]
        [AutorizarPermiso(ModulosSistema.Itinerarios, AccionesPermiso.Actualizar)]
        public async Task<IActionResult> Edit(string id, string? nombre, string? estado)
        {
            if (!ObjectId.TryParse(id, out _)) return NotFound();
            Itinerario? itinerario = await _context.Itinerarios.Find(i => i.Id == id).FirstOrDefaultAsync();
            if (itinerario == null) return NotFound();

            itinerario.Nombre = (nombre ?? "").Trim();
            itinerario.Estado = estado ?? "";
            string? error = await ValidarAsync(itinerario);
            if (error != null)
            {
                ModelState.AddModelError("", error);
                await CargarEstadosAsync(estado);
                return View(itinerario);
            }

            await _context.Itinerarios.UpdateOneAsync(i => i.Id == id, Builders<Itinerario>.Update
                .Set(i => i.Nombre, itinerario.Nombre)
                .Set(i => i.Estado, itinerario.Estado));
            TempData["Exito"] = "Itinerario " + itinerario.Referencia + " actualizado.";
            return RedirectToAction(nameof(Index));
        }

        [AutorizarPermiso(ModulosSistema.Itinerarios, AccionesPermiso.Eliminar)]
        public async Task<IActionResult> Delete(string? id)
        {
            if (!ObjectId.TryParse(id, out _)) return NotFound();
            Itinerario? itinerario = await _context.Itinerarios.Find(i => i.Id == id).FirstOrDefaultAsync();
            if (itinerario == null) return NotFound();
            return View(itinerario);
        }

        // Ninguna otra colección apunta a los itinerarios: los vuelos no se tocan
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        [AutorizarPermiso(ModulosSistema.Itinerarios, AccionesPermiso.Eliminar)]
        public async Task<IActionResult> DeleteConfirmed(string id)
        {
            if (!ObjectId.TryParse(id, out _)) return NotFound();
            await _context.Itinerarios.DeleteOneAsync(i => i.Id == id);
            TempData["Exito"] = "Itinerario eliminado.";
            return RedirectToAction(nameof(Index));
        }

        // ===================== Tramos del itinerario =====================

        [HttpPost]
        [ValidateAntiForgeryToken]
        [AutorizarPermiso(ModulosSistema.Itinerarios, AccionesPermiso.Actualizar)]
        public async Task<IActionResult> AgregarTramo(string itinerarioId, string? codigoVuelo)
        {
            if (!ObjectId.TryParse(itinerarioId, out _)) return NotFound();
            Itinerario? itinerario = await _context.Itinerarios.Find(i => i.Id == itinerarioId).FirstOrDefaultAsync();
            if (itinerario == null) return NotFound();

            // "VIP00012" o "12"
            string codigo = (codigoVuelo ?? "").Trim().ToUpper().Replace("VIP", "");
            Vuelo? vuelo = null;
            if (int.TryParse(codigo, out int idSqlVuelo))
                vuelo = await _context.Vuelos.Find(v => v.IdSql == idSqlVuelo).FirstOrDefaultAsync();

            string? error = null;
            if (vuelo == null)
            {
                error = "No existe el vuelo " + codigoVuelo + ".";
            }
            else if (itinerario.Tramos.Any(t => t.VueloId == vuelo.Id))
            {
                error = "El vuelo " + vuelo.CodigoVuelo + " ya está en el itinerario.";
            }
            else if (itinerario.Tramos.Count > 0)
            {
                // DP-10: mismo día y continuidad de aeropuerto con el último tramo
                string ultimoId = itinerario.Tramos.OrderBy(t => t.Orden).Last().VueloId;
                Vuelo? ultimo = await _context.Vuelos.Find(v => v.Id == ultimoId).FirstOrDefaultAsync();
                if (ultimo != null && ultimo.FechaOperacion != vuelo.FechaOperacion)
                    error = "El tramo debe ser del mismo día que los anteriores (" + ultimo.FechaOperacion.ToString("dd/MM/yyyy") + ").";
                else if (ultimo != null && ultimo.CodigoDestino != vuelo.CodigoOrigen)
                    error = "El tramo debe salir de " + ultimo.CodigoDestino + ", donde termina el tramo anterior.";
                else if (ultimo != null && (vuelo.Salida - ultimo.Llegada).TotalMinutes < Vuelo.TiempoMinimoEnTierra)
                    error = "Debe haber al menos " + Vuelo.TiempoMinimoEnTierra + " minutos entre la llegada del tramo anterior y la salida.";
            }

            if (error != null)
            {
                TempData["Error"] = error;
                return RedirectToAction(nameof(Details), new { id = itinerarioId });
            }

            // El idSql de los tramos es único entre todos los itinerarios
            List<Itinerario> todos = await _context.Itinerarios.Find(_ => true).ToListAsync();
            List<Tramo> existentes = todos.SelectMany(i => i.Tramos).ToList();
            Tramo tramo = new Tramo
            {
                IdSql = existentes.Count == 0 ? 1 : existentes.Max(t => t.IdSql) + 1,
                Orden = itinerario.Tramos.Count + 1,
                VueloId = vuelo!.Id!
            };

            await _context.Itinerarios.UpdateOneAsync(i => i.Id == itinerarioId, Builders<Itinerario>.Update.Push(i => i.Tramos, tramo));
            TempData["Exito"] = "Tramo " + tramo.Orden + " agregado: " + vuelo.CodigoVuelo + ".";
            return RedirectToAction(nameof(Details), new { id = itinerarioId });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [AutorizarPermiso(ModulosSistema.Itinerarios, AccionesPermiso.Actualizar)]
        public async Task<IActionResult> EliminarTramo(string itinerarioId, int idSql)
        {
            if (!ObjectId.TryParse(itinerarioId, out _)) return NotFound();
            Itinerario? itinerario = await _context.Itinerarios.Find(i => i.Id == itinerarioId).FirstOrDefaultAsync();
            if (itinerario == null) return NotFound();

            itinerario.Tramos.RemoveAll(t => t.IdSql == idSql);

            // Se vuelve a numerar el orden: 1, 2, 3...
            int orden = 1;
            foreach (Tramo tramo in itinerario.Tramos.OrderBy(t => t.Orden))
            {
                tramo.Orden = orden++;
            }

            await _context.Itinerarios.ReplaceOneAsync(i => i.Id == itinerarioId, itinerario);
            TempData["Exito"] = "Tramo eliminado.";
            return RedirectToAction(nameof(Details), new { id = itinerarioId });
        }

        // ===================== Métodos de apoyo =====================

        private async Task CargarEstadosAsync(string? estado)
        {
            ViewBag.Estados = new SelectList(await _context.CatalogoAsync("EstadoItinerario"), "Codigo", "Descripcion", estado);
        }

        private async Task<string?> ValidarAsync(Itinerario itinerario)
        {
            if (itinerario.Referencia.Length == 0 || itinerario.Referencia.Length > 30)
                return "La referencia es obligatoria y admite hasta 30 caracteres (por ejemplo IT-20261201).";
            if (itinerario.Nombre.Length == 0 || itinerario.Nombre.Length > 150)
                return "El nombre es obligatorio y admite hasta 150 caracteres.";
            List<Catalogo> estados = await _context.CatalogoAsync("EstadoItinerario");
            if (!estados.Any(e => e.Codigo == itinerario.Estado))
                return "Seleccione un estado válido.";
            return null;
        }
    }
}
