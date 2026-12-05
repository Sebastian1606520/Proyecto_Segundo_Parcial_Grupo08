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
using MoldeMVC_Core.Utilitario.Calculos;

namespace MoldeMVC_Core.Controllers
{
    [Authorize]
    public class AeronaveController : Controller
    {
        private readonly AerolineaMongoContext _context;
        private readonly RoleManager<IdentityRole> _roleManager;

        public AeronaveController(AerolineaMongoContext context, RoleManager<IdentityRole> roleManager)
        {
            _roleManager = roleManager;
            _context = context;
        }

        [AutorizarPermiso(ModulosSistema.Aeronaves, AccionesPermiso.Ver)]
        public async Task<IActionResult> Index()
        {
            List<Aeronave> aeronaves = await _context.Aeronaves.Find(_ => true).SortBy(a => a.Matricula).ToListAsync();
            await PermisosRol.CargarEnVistaAsync(this, _roleManager, ModulosSistema.Aeronaves);
            return View(aeronaves);
        }

        [AutorizarPermiso(ModulosSistema.Aeronaves, AccionesPermiso.Ver)]
        public async Task<IActionResult> Details(string? id)
        {
            if (!ObjectId.TryParse(id, out _)) return NotFound();
            Aeronave? aeronave = await _context.Aeronaves.Find(a => a.Id == id).FirstOrDefaultAsync();
            if (aeronave == null) return NotFound();
            await PermisosRol.CargarEnVistaAsync(this, _roleManager, ModulosSistema.Aeronaves);
            return View(aeronave);
        }

        [AutorizarPermiso(ModulosSistema.Aeronaves, AccionesPermiso.Crear)]
        public async Task<IActionResult> Create()
        {
            await CargarListasAsync(null, "DISPONIBLE");
            return View(new Aeronave());
        }

        // Los siete asientos se crean solos con la nomenclatura de DP-11
        [HttpPost]
        [ValidateAntiForgeryToken]
        [AutorizarPermiso(ModulosSistema.Aeronaves, AccionesPermiso.Crear)]
        public async Task<IActionResult> Create(string? matricula, int modeloIdSql, string? estado)
        {
            Aeronave aeronave = new Aeronave { Matricula = (matricula ?? "").Trim().ToUpper(), Estado = estado ?? "" };
            ModeloAeronave? modelo = (await ModelosAsync()).FirstOrDefault(m => m.IdSql == modeloIdSql);

            string? error = await ValidarAsync(aeronave, null, modelo);
            if (error != null)
            {
                ModelState.AddModelError("", error);
                await CargarListasAsync(modeloIdSql, estado);
                return View(aeronave);
            }

            aeronave.Modelo = modelo!;
            aeronave.Asientos = Aeronave.AsientosEstandar();
            try
            {
                aeronave.IdSql = await _context.SiguienteIdAsync(_context.Aeronaves, x => x.IdSql);
                await _context.Aeronaves.InsertOneAsync(aeronave);
                TempData["Exito"] = "Aeronave " + aeronave.Matricula + " creada con sus 7 asientos.";
                return RedirectToAction(nameof(Index));
            }
            catch (MongoWriteException ex)
            {
                ModelState.AddModelError("", AerolineaMongoContext.MensajeMongo(ex));
                await CargarListasAsync(modeloIdSql, estado);
                return View(aeronave);
            }
        }

        [AutorizarPermiso(ModulosSistema.Aeronaves, AccionesPermiso.Actualizar)]
        public async Task<IActionResult> Edit(string? id)
        {
            if (!ObjectId.TryParse(id, out _)) return NotFound();
            Aeronave? aeronave = await _context.Aeronaves.Find(a => a.Id == id).FirstOrDefaultAsync();
            if (aeronave == null) return NotFound();
            await CargarListasAsync(aeronave.Modelo.IdSql, aeronave.Estado);
            return View(aeronave);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [AutorizarPermiso(ModulosSistema.Aeronaves, AccionesPermiso.Actualizar)]
        public async Task<IActionResult> Edit(string id, string? matricula, int modeloIdSql, string? estado)
        {
            if (!ObjectId.TryParse(id, out _)) return NotFound();
            Aeronave? aeronave = await _context.Aeronaves.Find(a => a.Id == id).FirstOrDefaultAsync();
            if (aeronave == null) return NotFound();

            aeronave.Matricula = (matricula ?? "").Trim().ToUpper();
            aeronave.Estado = estado ?? "";
            ModeloAeronave? modelo = (await ModelosAsync()).FirstOrDefault(m => m.IdSql == modeloIdSql);

            string? error = await ValidarAsync(aeronave, id, modelo);
            if (error != null)
            {
                ModelState.AddModelError("", error);
                await CargarListasAsync(modeloIdSql, estado);
                return View(aeronave);
            }

            aeronave.Modelo = modelo!;
            await _context.Aeronaves.ReplaceOneAsync(a => a.Id == id, aeronave);

            // La copia embebida en los vuelos futuros se actualiza con la nueva matrícula
            await _context.Vuelos.UpdateManyAsync(v => v.Aeronave != null && v.Aeronave.AeronaveId == id && v.FechaOperacion >= Fechas.Hoy,
                Builders<Vuelo>.Update.Set(v => v.Aeronave!.Matricula, aeronave.Matricula));

            TempData["Exito"] = "Aeronave " + aeronave.Matricula + " actualizada.";
            return RedirectToAction(nameof(Index));
        }

        [AutorizarPermiso(ModulosSistema.Aeronaves, AccionesPermiso.Eliminar)]
        public async Task<IActionResult> Delete(string? id)
        {
            if (!ObjectId.TryParse(id, out _)) return NotFound();
            Aeronave? aeronave = await _context.Aeronaves.Find(a => a.Id == id).FirstOrDefaultAsync();
            if (aeronave == null) return NotFound();
            return View(aeronave);
        }

        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        [AutorizarPermiso(ModulosSistema.Aeronaves, AccionesPermiso.Eliminar)]
        public async Task<IActionResult> DeleteConfirmed(string id)
        {
            if (!ObjectId.TryParse(id, out _)) return NotFound();

            // Integridad: no se elimina una aeronave que tiene vuelos
            if (await _context.Vuelos.Find(v => v.Aeronave != null && v.Aeronave.AeronaveId == id).AnyAsync())
            {
                TempData["Error"] = "No se puede eliminar: la aeronave tiene vuelos asignados. Puede marcarla como no disponible.";
                return RedirectToAction(nameof(Index));
            }

            await _context.Aeronaves.DeleteOneAsync(a => a.Id == id);
            TempData["Exito"] = "Aeronave eliminada.";
            return RedirectToAction(nameof(Index));
        }

        // ===================== Métodos de apoyo =====================

        // Modelos que ya existen en la flota (en MongoDB el modelo va dentro de cada aeronave)
        private async Task<List<ModeloAeronave>> ModelosAsync()
        {
            List<Aeronave> flota = await _context.Aeronaves.Find(_ => true).ToListAsync();
            List<ModeloAeronave> modelos = flota.Select(a => a.Modelo).GroupBy(m => m.IdSql).Select(g => g.First()).ToList();
            if (modelos.Count == 0)
                modelos.Add(new ModeloAeronave { IdSql = 1, Fabricante = "Embraer", Nombre = "Phenom 300E", CapacidadAsientos = 7 });
            return modelos;
        }

        private async Task CargarListasAsync(int? modeloIdSql, string? estado)
        {
            List<ModeloAeronave> modelos = await ModelosAsync();
            ViewBag.Modelos = new SelectList(modelos.Select(m => new { m.IdSql, Texto = m.Fabricante + " " + m.Nombre + " (" + m.CapacidadAsientos + " asientos)" }),
                                             "IdSql", "Texto", modeloIdSql);
            ViewBag.Estados = new SelectList(await _context.CatalogoAsync("EstadoAeronave"), "Codigo", "Descripcion", estado);
        }

        // Devuelve el primer error o null. idActual = null al crear.
        private async Task<string?> ValidarAsync(Aeronave aeronave, string? idActual, ModeloAeronave? modelo)
        {
            if (aeronave.Matricula.Length == 0 || aeronave.Matricula.Length > 15)
                return "La matrícula es obligatoria y admite hasta 15 caracteres.";
            if (await _context.Aeronaves.Find(a => a.Matricula == aeronave.Matricula && a.Id != idActual).AnyAsync())
                return "Ya existe otra aeronave con la matrícula " + aeronave.Matricula + ".";
            if (modelo == null || modelo.CapacidadAsientos > Vuelo.CapacidadMaximaVIP)
                return "Seleccione un modelo válido (capacidad máxima de siete asientos, RN-03).";
            List<Catalogo> estados = await _context.CatalogoAsync("EstadoAeronave");
            if (!estados.Any(e => e.Codigo == aeronave.Estado))
                return "Seleccione un estado operativo válido.";
            return null;
        }
    }
}
