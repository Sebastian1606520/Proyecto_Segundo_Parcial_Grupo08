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
    public class PasajeroController : Controller
    {
        private readonly AerolineaMongoContext _context;
        private readonly RoleManager<IdentityRole> _roleManager;

        public PasajeroController(AerolineaMongoContext context, RoleManager<IdentityRole> roleManager)
        {
            _roleManager = roleManager;
            _context = context;
        }

        [AutorizarPermiso(ModulosSistema.Pasajeros, AccionesPermiso.Ver)]
        public async Task<IActionResult> Index(string? buscar)
        {
            List<Pasajero> pasajeros = await _context.Pasajeros.Find(_ => true).SortBy(p => p.Apellidos).ToListAsync();
            if (!string.IsNullOrWhiteSpace(buscar))
            {
                string texto = buscar.Trim().ToUpper();
                pasajeros = pasajeros.Where(p => p.NumeroDocumento.Contains(texto) || p.NombreCompleto.ToUpper().Contains(texto)).ToList();
            }
            ViewBag.Buscar = buscar;
            await PermisosRol.CargarEnVistaAsync(this, _roleManager, ModulosSistema.Pasajeros);
            return View(pasajeros);
        }

        [AutorizarPermiso(ModulosSistema.Pasajeros, AccionesPermiso.Ver)]
        public async Task<IActionResult> Details(string? id)
        {
            if (!ObjectId.TryParse(id, out _)) return NotFound();
            Pasajero? pasajero = await _context.Pasajeros.Find(p => p.Id == id).FirstOrDefaultAsync();
            if (pasajero == null) return NotFound();
            await PermisosRol.CargarEnVistaAsync(this, _roleManager, ModulosSistema.Pasajeros);
            return View(pasajero);
        }

        [AutorizarPermiso(ModulosSistema.Pasajeros, AccionesPermiso.Crear)]
        public async Task<IActionResult> Create()
        {
            await CargarTiposAsync("CEDULA");
            return View(new Pasajero());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [AutorizarPermiso(ModulosSistema.Pasajeros, AccionesPermiso.Crear)]
        public async Task<IActionResult> Create(string? tipoDocumentoCodigo, string? numeroDocumento, string? nombres, string? apellidos,
                                                DateTime? fechaNacimiento, string? correo, string? telefono)
        {
            Pasajero pasajero = new Pasajero { FechaRegistro = Fechas.Ahora };
            AsignarDatos(pasajero, tipoDocumentoCodigo, numeroDocumento, nombres, apellidos, fechaNacimiento, correo, telefono);

            string? error = await ValidarAsync(pasajero);
            if (error != null)
            {
                ModelState.AddModelError("", error);
                await CargarTiposAsync(tipoDocumentoCodigo);
                return View(pasajero);
            }

            try
            {
                pasajero.IdSql = await _context.SiguienteIdAsync(_context.Pasajeros, x => x.IdSql);
                await _context.Pasajeros.InsertOneAsync(pasajero);
                TempData["Exito"] = "Pasajero " + pasajero.NombreCompleto + " registrado.";
                return RedirectToAction(nameof(Index));
            }
            catch (MongoWriteException ex)
            {
                ModelState.AddModelError("", AerolineaMongoContext.MensajeMongo(ex));
                await CargarTiposAsync(tipoDocumentoCodigo);
                return View(pasajero);
            }
        }

        [AutorizarPermiso(ModulosSistema.Pasajeros, AccionesPermiso.Actualizar)]
        public async Task<IActionResult> Edit(string? id)
        {
            if (!ObjectId.TryParse(id, out _)) return NotFound();
            Pasajero? pasajero = await _context.Pasajeros.Find(p => p.Id == id).FirstOrDefaultAsync();
            if (pasajero == null) return NotFound();
            await CargarTiposAsync(pasajero.TipoDocumento.Codigo);
            return View(pasajero);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [AutorizarPermiso(ModulosSistema.Pasajeros, AccionesPermiso.Actualizar)]
        public async Task<IActionResult> Edit(string id, string? tipoDocumentoCodigo, string? numeroDocumento, string? nombres, string? apellidos,
                                              DateTime? fechaNacimiento, string? correo, string? telefono)
        {
            if (!ObjectId.TryParse(id, out _)) return NotFound();
            Pasajero? pasajero = await _context.Pasajeros.Find(p => p.Id == id).FirstOrDefaultAsync();
            if (pasajero == null) return NotFound();

            AsignarDatos(pasajero, tipoDocumentoCodigo, numeroDocumento, nombres, apellidos, fechaNacimiento, correo, telefono);
            string? error = await ValidarAsync(pasajero);
            if (error != null)
            {
                ModelState.AddModelError("", error);
                await CargarTiposAsync(tipoDocumentoCodigo);
                return View(pasajero);
            }

            await _context.Pasajeros.ReplaceOneAsync(p => p.Id == id, pasajero);
            TempData["Exito"] = "Datos de " + pasajero.NombreCompleto + " actualizados.";
            return RedirectToAction(nameof(Index));
        }

        [AutorizarPermiso(ModulosSistema.Pasajeros, AccionesPermiso.Eliminar)]
        public async Task<IActionResult> Delete(string? id)
        {
            if (!ObjectId.TryParse(id, out _)) return NotFound();
            Pasajero? pasajero = await _context.Pasajeros.Find(p => p.Id == id).FirstOrDefaultAsync();
            if (pasajero == null) return NotFound();
            return View(pasajero);
        }

        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        [AutorizarPermiso(ModulosSistema.Pasajeros, AccionesPermiso.Eliminar)]
        public async Task<IActionResult> DeleteConfirmed(string id)
        {
            if (!ObjectId.TryParse(id, out _)) return NotFound();

            // Integridad: no se elimina un pasajero que tiene asientos en alguna reserva
            if (await _context.Asignaciones.Find(a => a.PasajeroId == id).AnyAsync())
            {
                TempData["Error"] = "No se puede eliminar: el pasajero tiene asientos en una o más reservas.";
                return RedirectToAction(nameof(Index));
            }

            await _context.Pasajeros.DeleteOneAsync(p => p.Id == id);
            TempData["Exito"] = "Pasajero eliminado.";
            return RedirectToAction(nameof(Index));
        }

        // ===================== Métodos de apoyo =====================

        private async Task CargarTiposAsync(string? seleccionado)
        {
            ViewBag.TiposDocumento = new SelectList(await _context.CatalogoAsync("TipoDocumentoIdentidad"), "Codigo", "Descripcion", seleccionado);
        }

        private static void AsignarDatos(Pasajero pasajero, string? tipoDocumentoCodigo, string? numeroDocumento, string? nombres, string? apellidos,
                                         DateTime? fechaNacimiento, string? correo, string? telefono)
        {
            pasajero.TipoDocumento = new TipoDocumento
            {
                Codigo = tipoDocumentoCodigo ?? "",
                Descripcion = tipoDocumentoCodigo == "PASAPORTE" ? "Pasaporte" : "Cédula de identidad"
            };
            pasajero.NumeroDocumento = numeroDocumento ?? "";
            pasajero.Nombres = nombres ?? "";
            pasajero.Apellidos = apellidos ?? "";
            pasajero.FechaNacimiento = Fechas.ParaMongo(fechaNacimiento);
            pasajero.Correo = correo;
            pasajero.Telefono = telefono;
        }

        // Mismas reglas de la pantalla 9 (cédula con módulo 10) y documento único
        private async Task<string?> ValidarAsync(Pasajero pasajero)
        {
            string? error = pasajero.ValidarDatosCompletos(1);
            if (error != null)
            {
                error = error.Replace("Pasajero 1: ", "");
                return char.ToUpper(error[0]) + error.Substring(1);
            }
            if (await _context.Pasajeros.Find(p => p.TipoDocumento.Codigo == pasajero.TipoDocumento.Codigo
                    && p.NumeroDocumento == pasajero.NumeroDocumento && p.Id != pasajero.Id).AnyAsync())
                return "Ya existe un pasajero con ese documento.";
            return null;
        }
    }
}
