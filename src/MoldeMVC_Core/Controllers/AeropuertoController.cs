using Microsoft.AspNetCore.Identity;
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
    [Authorize]
    public class AeropuertoController : Controller
    {
        private readonly AerolineaMongoContext _context;
        private readonly RoleManager<IdentityRole> _roleManager;

        public AeropuertoController(AerolineaMongoContext context, RoleManager<IdentityRole> roleManager)
        {
            _roleManager = roleManager;
            _context = context;
        }

        [AutorizarPermiso(ModulosSistema.Aeropuertos, AccionesPermiso.Ver)]
        public async Task<IActionResult> Index()
        {
            List<Aeropuerto> aeropuertos = await _context.Aeropuertos.Find(_ => true).SortBy(a => a.CodigoIATA).ToListAsync();
            await PermisosRol.CargarEnVistaAsync(this, _roleManager, ModulosSistema.Aeropuertos);
            return View(aeropuertos);
        }

        [AutorizarPermiso(ModulosSistema.Aeropuertos, AccionesPermiso.Ver)]
        public async Task<IActionResult> Details(string? id)
        {
            if (!ObjectId.TryParse(id, out _)) return NotFound();
            Aeropuerto? aeropuerto = await _context.Aeropuertos.Find(a => a.Id == id).FirstOrDefaultAsync();
            if (aeropuerto == null) return NotFound();
            await PermisosRol.CargarEnVistaAsync(this, _roleManager, ModulosSistema.Aeropuertos);
            return View(aeropuerto);
        }

        [AutorizarPermiso(ModulosSistema.Aeropuertos, AccionesPermiso.Crear)]
        public IActionResult Create()
        {
            return View(new Aeropuerto());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [AutorizarPermiso(ModulosSistema.Aeropuertos, AccionesPermiso.Crear)]
        public async Task<IActionResult> Create([Bind("CodigoIATA,Nombre,Localidad,Activo")] Aeropuerto aeropuerto)
        {
            // El código se guarda en mayúsculas aunque se escriba en minúsculas
            aeropuerto.CodigoIATA = (aeropuerto.CodigoIATA ?? "").Trim().ToUpper();
            ModelState.Remove("CodigoIATA");
            if (aeropuerto.CodigoIATA.Length != 3 || !aeropuerto.CodigoIATA.All(char.IsLetter))
                ModelState.AddModelError("CodigoIATA", "El código IATA son 3 letras.");
            else if (await _context.Aeropuertos.Find(a => a.CodigoIATA == aeropuerto.CodigoIATA).AnyAsync())
                ModelState.AddModelError("CodigoIATA", "Ya existe un aeropuerto con el código " + aeropuerto.CodigoIATA + ".");

            if (!ModelState.IsValid) return View(aeropuerto);

            try
            {
                aeropuerto.IdSql = await _context.SiguienteIdAsync(_context.Aeropuertos, x => x.IdSql);
                await _context.Aeropuertos.InsertOneAsync(aeropuerto);
                TempData["Exito"] = "Aeropuerto " + aeropuerto.CodigoIATA + " creado.";
                return RedirectToAction(nameof(Index));
            }
            catch (MongoWriteException ex)
            {
                ModelState.AddModelError("", AerolineaMongoContext.MensajeMongo(ex));
                return View(aeropuerto);
            }
        }

        [AutorizarPermiso(ModulosSistema.Aeropuertos, AccionesPermiso.Actualizar)]
        public async Task<IActionResult> Edit(string? id)
        {
            if (!ObjectId.TryParse(id, out _)) return NotFound();
            Aeropuerto? aeropuerto = await _context.Aeropuertos.Find(a => a.Id == id).FirstOrDefaultAsync();
            if (aeropuerto == null) return NotFound();
            return View(aeropuerto);
        }

        // El código IATA no se cambia: lo usan las rutas y los vuelos
        [HttpPost]
        [ValidateAntiForgeryToken]
        [AutorizarPermiso(ModulosSistema.Aeropuertos, AccionesPermiso.Actualizar)]
        public async Task<IActionResult> Edit(string id, [Bind("Nombre,Localidad,Activo")] Aeropuerto datos)
        {
            if (!ObjectId.TryParse(id, out _)) return NotFound();
            Aeropuerto? aeropuerto = await _context.Aeropuertos.Find(a => a.Id == id).FirstOrDefaultAsync();
            if (aeropuerto == null) return NotFound();

            aeropuerto.Nombre = datos.Nombre;
            aeropuerto.Localidad = datos.Localidad;
            aeropuerto.Activo = datos.Activo;
            ModelState.Remove("CodigoIATA");
            if (!ModelState.IsValid) return View(aeropuerto);

            await _context.Aeropuertos.ReplaceOneAsync(a => a.Id == id, aeropuerto);

            // Las rutas guardan una copia del aeropuerto: se actualiza para los próximos vuelos
            await _context.Rutas.UpdateManyAsync(r => r.Origen.AeropuertoId == id, Builders<Ruta>.Update
                .Set(r => r.Origen.Nombre, aeropuerto.Nombre)
                .Set(r => r.Origen.Localidad, aeropuerto.Localidad));
            await _context.Rutas.UpdateManyAsync(r => r.Destino.AeropuertoId == id, Builders<Ruta>.Update
                .Set(r => r.Destino.Nombre, aeropuerto.Nombre)
                .Set(r => r.Destino.Localidad, aeropuerto.Localidad));

            TempData["Exito"] = "Aeropuerto " + aeropuerto.CodigoIATA + " actualizado.";
            return RedirectToAction(nameof(Index));
        }

        [AutorizarPermiso(ModulosSistema.Aeropuertos, AccionesPermiso.Eliminar)]
        public async Task<IActionResult> Delete(string? id)
        {
            if (!ObjectId.TryParse(id, out _)) return NotFound();
            Aeropuerto? aeropuerto = await _context.Aeropuertos.Find(a => a.Id == id).FirstOrDefaultAsync();
            if (aeropuerto == null) return NotFound();
            return View(aeropuerto);
        }

        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        [AutorizarPermiso(ModulosSistema.Aeropuertos, AccionesPermiso.Eliminar)]
        public async Task<IActionResult> DeleteConfirmed(string id)
        {
            if (!ObjectId.TryParse(id, out _)) return NotFound();

            // Integridad: no se elimina un aeropuerto que usan las rutas
            if (await _context.Rutas.Find(r => r.Origen.AeropuertoId == id || r.Destino.AeropuertoId == id).AnyAsync())
            {
                TempData["Error"] = "No se puede eliminar: el aeropuerto está en una o más rutas. Puede desactivarlo.";
                return RedirectToAction(nameof(Index));
            }

            await _context.Aeropuertos.DeleteOneAsync(a => a.Id == id);
            TempData["Exito"] = "Aeropuerto eliminado.";
            return RedirectToAction(nameof(Index));
        }
    }
}
