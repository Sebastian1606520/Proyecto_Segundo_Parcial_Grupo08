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
    // Los 14 catálogos del primer parcial (estados, monedas, marcas...) viven en la colección "catalogos"
    [Authorize]
    public class CatalogoController : Controller
    {
        private readonly AerolineaMongoContext _context;
        private readonly RoleManager<IdentityRole> _roleManager;

        public CatalogoController(AerolineaMongoContext context, RoleManager<IdentityRole> roleManager)
        {
            _roleManager = roleManager;
            _context = context;
        }

        [AutorizarPermiso(ModulosSistema.Catalogos, AccionesPermiso.Ver)]
        public async Task<IActionResult> Index(string? tipo)
        {
            List<Catalogo> catalogos = await _context.Catalogos.Find(_ => true).SortBy(c => c.Tipo).ThenBy(c => c.Codigo).ToListAsync();
            if (!string.IsNullOrEmpty(tipo))
                catalogos = catalogos.Where(c => c.Tipo == tipo).ToList();
            await CargarTiposAsync(tipo);
            ViewBag.Tipo = tipo;
            await PermisosRol.CargarEnVistaAsync(this, _roleManager, ModulosSistema.Catalogos);
            return View(catalogos);
        }

        [AutorizarPermiso(ModulosSistema.Catalogos, AccionesPermiso.Ver)]
        public async Task<IActionResult> Details(string? id)
        {
            if (!ObjectId.TryParse(id, out _)) return NotFound();
            Catalogo? catalogo = await _context.Catalogos.Find(c => c.Id == id).FirstOrDefaultAsync();
            if (catalogo == null) return NotFound();
            await PermisosRol.CargarEnVistaAsync(this, _roleManager, ModulosSistema.Catalogos);
            return View(catalogo);
        }

        [AutorizarPermiso(ModulosSistema.Catalogos, AccionesPermiso.Crear)]
        public async Task<IActionResult> Create(string? tipo)
        {
            await CargarTiposAsync(tipo);
            return View(new Catalogo { Tipo = tipo ?? "" });
        }

        // Solo se agregan valores a los tipos de catálogo que ya existen
        [HttpPost]
        [ValidateAntiForgeryToken]
        [AutorizarPermiso(ModulosSistema.Catalogos, AccionesPermiso.Crear)]
        public async Task<IActionResult> Create(string? tipo, string? codigo, string? descripcion)
        {
            Catalogo catalogo = new Catalogo
            {
                Tipo = tipo ?? "",
                Codigo = (codigo ?? "").Trim().ToUpper(),
                Descripcion = (descripcion ?? "").Trim()
            };

            List<string> tipos = await TiposAsync();
            if (!tipos.Contains(catalogo.Tipo))
                ModelState.AddModelError("", "Seleccione el tipo de catálogo.");
            else if (catalogo.Codigo.Length == 0 || catalogo.Codigo.Length > 30 || !catalogo.Codigo.All(ch => char.IsLetterOrDigit(ch) || ch == '_'))
                ModelState.AddModelError("", "El código es obligatorio: hasta 30 letras, números o guion bajo.");
            else if (await _context.Catalogos.Find(c => c.Tipo == catalogo.Tipo && c.Codigo == catalogo.Codigo).AnyAsync())
                ModelState.AddModelError("", "Ya existe el código " + catalogo.Codigo + " en " + catalogo.Tipo + ".");
            if (catalogo.Descripcion.Length == 0 || catalogo.Descripcion.Length > 100)
                ModelState.AddModelError("", "La descripción es obligatoria y admite hasta 100 caracteres.");

            if (ModelState.ErrorCount > 0)
            {
                await CargarTiposAsync(tipo);
                return View(catalogo);
            }

            try
            {
                await _context.Catalogos.InsertOneAsync(catalogo);
                TempData["Exito"] = "Valor " + catalogo.Codigo + " agregado a " + catalogo.Tipo + ".";
                return RedirectToAction(nameof(Index), new { tipo = catalogo.Tipo });
            }
            catch (MongoWriteException ex)
            {
                ModelState.AddModelError("", AerolineaMongoContext.MensajeMongo(ex));
                await CargarTiposAsync(tipo);
                return View(catalogo);
            }
        }

        [AutorizarPermiso(ModulosSistema.Catalogos, AccionesPermiso.Actualizar)]
        public async Task<IActionResult> Edit(string? id)
        {
            if (!ObjectId.TryParse(id, out _)) return NotFound();
            Catalogo? catalogo = await _context.Catalogos.Find(c => c.Id == id).FirstOrDefaultAsync();
            if (catalogo == null) return NotFound();
            return View(catalogo);
        }

        // Tipo y código no se cambian (los usan los demás documentos); sí la descripción y si está activo
        [HttpPost]
        [ValidateAntiForgeryToken]
        [AutorizarPermiso(ModulosSistema.Catalogos, AccionesPermiso.Actualizar)]
        public async Task<IActionResult> Edit(string id, string? descripcion, bool activo)
        {
            if (!ObjectId.TryParse(id, out _)) return NotFound();
            Catalogo? catalogo = await _context.Catalogos.Find(c => c.Id == id).FirstOrDefaultAsync();
            if (catalogo == null) return NotFound();

            catalogo.Descripcion = (descripcion ?? "").Trim();
            if (catalogo.Descripcion.Length == 0 || catalogo.Descripcion.Length > 100)
            {
                ModelState.AddModelError("", "La descripción es obligatoria y admite hasta 100 caracteres.");
                return View(catalogo);
            }

            // Solo algunos catálogos tienen el campo activo (métodos de pago) o activa (marcas de tarjeta)
            if (catalogo.Activo != null) catalogo.Activo = activo;
            if (catalogo.Activa != null) catalogo.Activa = activo;

            await _context.Catalogos.ReplaceOneAsync(c => c.Id == id, catalogo);
            TempData["Exito"] = "Valor " + catalogo.Codigo + " actualizado.";
            return RedirectToAction(nameof(Index), new { tipo = catalogo.Tipo });
        }

        [AutorizarPermiso(ModulosSistema.Catalogos, AccionesPermiso.Eliminar)]
        public async Task<IActionResult> Delete(string? id)
        {
            if (!ObjectId.TryParse(id, out _)) return NotFound();
            Catalogo? catalogo = await _context.Catalogos.Find(c => c.Id == id).FirstOrDefaultAsync();
            if (catalogo == null) return NotFound();
            return View(catalogo);
        }

        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        [AutorizarPermiso(ModulosSistema.Catalogos, AccionesPermiso.Eliminar)]
        public async Task<IActionResult> DeleteConfirmed(string id)
        {
            if (!ObjectId.TryParse(id, out _)) return NotFound();
            Catalogo? catalogo = await _context.Catalogos.Find(c => c.Id == id).FirstOrDefaultAsync();
            if (catalogo == null) return NotFound();

            // Integridad: no se elimina un valor que ya usan los documentos
            if (await EnUsoAsync(catalogo))
            {
                TempData["Error"] = "No se puede eliminar: el valor " + catalogo.Codigo + " ya se usa en el sistema.";
                return RedirectToAction(nameof(Index), new { tipo = catalogo.Tipo });
            }

            await _context.Catalogos.DeleteOneAsync(c => c.Id == id);
            TempData["Exito"] = "Valor " + catalogo.Codigo + " eliminado.";
            return RedirectToAction(nameof(Index), new { tipo = catalogo.Tipo });
        }

        // ===================== Métodos de apoyo =====================

        private async Task<List<string>> TiposAsync()
        {
            List<Catalogo> todos = await _context.Catalogos.Find(_ => true).ToListAsync();
            return todos.Select(c => c.Tipo).Distinct().OrderBy(t => t).ToList();
        }

        private async Task CargarTiposAsync(string? tipo)
        {
            ViewBag.Tipos = new SelectList(await TiposAsync(), tipo);
        }

        // Busca el código en la colección que corresponde a cada tipo de catálogo
        private async Task<bool> EnUsoAsync(Catalogo c)
        {
            switch (c.Tipo)
            {
                case "EstadoVuelo":
                    return await _context.Vuelos.Find(v => v.Estado == c.Codigo).AnyAsync();
                case "EstadoAeronave":
                    return await _context.Aeronaves.Find(a => a.Estado == c.Codigo).AnyAsync();
                case "EstadoItinerario":
                    return await _context.Itinerarios.Find(i => i.Estado == c.Codigo).AnyAsync();
                case "EstadoReserva":
                    return await _context.Reservas.Find(r => r.Estado == c.Codigo).AnyAsync();
                case "EstadoAsignacion":
                    return await _context.Asignaciones.Find(a => a.Estado == c.Codigo).AnyAsync();
                case "EstadoCheckIn":
                    return await _context.Asignaciones.Find(a => a.CheckIn != null && a.CheckIn.Estado == c.Codigo).AnyAsync();
                case "TipoDocumentoIdentidad":
                    return await _context.Pasajeros.Find(p => p.TipoDocumento.Codigo == c.Codigo).AnyAsync();
                case "EstadoCompra":
                    return await _context.Compras.Find(x => x.Estado == c.Codigo).AnyAsync();
                case "Moneda":
                    return await _context.Compras.Find(x => x.Moneda == c.Codigo).AnyAsync();
                case "EstadoPago":
                    return await _context.Compras.Find(x => x.Pagos.Any(p => p.Estado == c.Codigo)).AnyAsync();
                case "MetodoPago":
                    return await _context.Compras.Find(x => x.Pagos.Any(p => p.MetodoPago == c.Codigo)).AnyAsync();
                case "MarcaTarjeta":
                    return await _context.Compras.Find(x => x.Pagos.Any(p => p.MarcaTarjeta == c.Codigo)).AnyAsync();
                case "TipoComprobante":
                    return await _context.Compras.Find(x => x.Comprobantes.Any(k => k.Tipo == c.Codigo)).AnyAsync();
                case "EstadoComprobante":
                    return await _context.Compras.Find(x => x.Comprobantes.Any(k => k.Estado == c.Codigo)).AnyAsync();
                default:
                    return false;
            }
        }
    }
}
