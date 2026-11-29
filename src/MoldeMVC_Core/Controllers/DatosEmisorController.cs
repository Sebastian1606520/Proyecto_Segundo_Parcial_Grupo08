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
    // Datos que se imprimen en los comprobantes académicos (pantalla 16)
    [Authorize]
    public class DatosEmisorController : Controller
    {
        private readonly AerolineaMongoContext _context;
        private readonly RoleManager<IdentityRole> _roleManager;

        public DatosEmisorController(AerolineaMongoContext context, RoleManager<IdentityRole> roleManager)
        {
            _roleManager = roleManager;
            _context = context;
        }

        [AutorizarPermiso(ModulosSistema.Emisor, AccionesPermiso.Ver)]
        public async Task<IActionResult> Index()
        {
            List<DatosEmisor> emisores = await _context.DatosEmisor.Find(_ => true).SortBy(e => e.IdSql).ToListAsync();
            await PermisosRol.CargarEnVistaAsync(this, _roleManager, ModulosSistema.Emisor);
            return View(emisores);
        }

        [AutorizarPermiso(ModulosSistema.Emisor, AccionesPermiso.Ver)]
        public async Task<IActionResult> Details(string? id)
        {
            if (!ObjectId.TryParse(id, out _)) return NotFound();
            DatosEmisor? emisor = await _context.DatosEmisor.Find(e => e.Id == id).FirstOrDefaultAsync();
            if (emisor == null) return NotFound();
            await PermisosRol.CargarEnVistaAsync(this, _roleManager, ModulosSistema.Emisor);
            return View(emisor);
        }

        [AutorizarPermiso(ModulosSistema.Emisor, AccionesPermiso.Crear)]
        public IActionResult Create()
        {
            return View(new DatosEmisor());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [AutorizarPermiso(ModulosSistema.Emisor, AccionesPermiso.Crear)]
        public async Task<IActionResult> Create(string? nombreComercial, string? identificacion, string? direccion,
                                                string? telefono, string? correo, string? leyendaComprobante)
        {
            DatosEmisor emisor = new DatosEmisor();
            AsignarDatos(emisor, nombreComercial, identificacion, direccion, telefono, correo, leyendaComprobante);

            string? error = Validar(emisor);
            if (error != null)
            {
                ModelState.AddModelError("", error);
                return View(emisor);
            }

            try
            {
                emisor.IdSql = await _context.SiguienteIdAsync(_context.DatosEmisor, x => x.IdSql);
                await _context.DatosEmisor.InsertOneAsync(emisor);
                TempData["Exito"] = "Datos del emisor registrados.";
                return RedirectToAction(nameof(Index));
            }
            catch (MongoWriteException ex)
            {
                ModelState.AddModelError("", AerolineaMongoContext.MensajeMongo(ex));
                return View(emisor);
            }
        }

        [AutorizarPermiso(ModulosSistema.Emisor, AccionesPermiso.Actualizar)]
        public async Task<IActionResult> Edit(string? id)
        {
            if (!ObjectId.TryParse(id, out _)) return NotFound();
            DatosEmisor? emisor = await _context.DatosEmisor.Find(e => e.Id == id).FirstOrDefaultAsync();
            if (emisor == null) return NotFound();
            return View(emisor);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [AutorizarPermiso(ModulosSistema.Emisor, AccionesPermiso.Actualizar)]
        public async Task<IActionResult> Edit(string id, string? nombreComercial, string? identificacion, string? direccion,
                                              string? telefono, string? correo, string? leyendaComprobante)
        {
            if (!ObjectId.TryParse(id, out _)) return NotFound();
            DatosEmisor? emisor = await _context.DatosEmisor.Find(e => e.Id == id).FirstOrDefaultAsync();
            if (emisor == null) return NotFound();

            AsignarDatos(emisor, nombreComercial, identificacion, direccion, telefono, correo, leyendaComprobante);
            string? error = Validar(emisor);
            if (error != null)
            {
                ModelState.AddModelError("", error);
                return View(emisor);
            }

            await _context.DatosEmisor.ReplaceOneAsync(e => e.Id == id, emisor);
            TempData["Exito"] = "Datos del emisor actualizados.";
            return RedirectToAction(nameof(Index));
        }

        [AutorizarPermiso(ModulosSistema.Emisor, AccionesPermiso.Eliminar)]
        public async Task<IActionResult> Delete(string? id)
        {
            if (!ObjectId.TryParse(id, out _)) return NotFound();
            DatosEmisor? emisor = await _context.DatosEmisor.Find(e => e.Id == id).FirstOrDefaultAsync();
            if (emisor == null) return NotFound();
            return View(emisor);
        }

        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        [AutorizarPermiso(ModulosSistema.Emisor, AccionesPermiso.Eliminar)]
        public async Task<IActionResult> DeleteConfirmed(string id)
        {
            if (!ObjectId.TryParse(id, out _)) return NotFound();

            // Los comprobantes necesitan al menos un emisor registrado
            if (await _context.DatosEmisor.CountDocumentsAsync(_ => true) <= 1)
            {
                TempData["Error"] = "No se puede eliminar: los comprobantes necesitan al menos un registro del emisor.";
                return RedirectToAction(nameof(Index));
            }

            await _context.DatosEmisor.DeleteOneAsync(e => e.Id == id);
            TempData["Exito"] = "Registro eliminado.";
            return RedirectToAction(nameof(Index));
        }

        // ===================== Métodos de apoyo =====================

        private static void AsignarDatos(DatosEmisor emisor, string? nombreComercial, string? identificacion, string? direccion,
                                         string? telefono, string? correo, string? leyendaComprobante)
        {
            emisor.NombreComercial = (nombreComercial ?? "").Trim();
            emisor.Identificacion = (identificacion ?? "").Trim();
            emisor.Direccion = (direccion ?? "").Trim();
            emisor.Telefono = string.IsNullOrWhiteSpace(telefono) ? null : telefono.Trim();
            emisor.Correo = string.IsNullOrWhiteSpace(correo) ? null : correo.Trim();
            emisor.LeyendaComprobante = (leyendaComprobante ?? "").Trim();
        }

        private static string? Validar(DatosEmisor emisor)
        {
            if (emisor.NombreComercial.Length == 0 || emisor.NombreComercial.Length > 150)
                return "El nombre comercial es obligatorio y admite hasta 150 caracteres.";
            if (emisor.Identificacion.Length == 0 || emisor.Identificacion.Length > 50)
                return "La identificación es obligatoria y admite hasta 50 caracteres.";
            if (emisor.Direccion.Length == 0 || emisor.Direccion.Length > 200)
                return "La dirección es obligatoria y admite hasta 200 caracteres.";
            if (emisor.LeyendaComprobante.Length == 0 || emisor.LeyendaComprobante.Length > 300)
                return "La leyenda del comprobante es obligatoria y admite hasta 300 caracteres.";
            if (emisor.Correo != null && !emisor.Correo.Contains('@'))
                return "El correo no tiene un formato válido.";
            return null;
        }
    }
}
