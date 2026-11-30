using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MoldeMVC_Core.Utilitario.Roles;
using MoldeMVC_Core.Utilitario.Permisos;

namespace MoldeMVC_Core.Controllers
{
    // Permisos de los CRUD por rol (Crear, Ver, Actualizar, Eliminar); solo el Superusuario
    [Authorize(Roles = RolesUsuarios.Superusuario + "," + RolesUsuarios.Administrador)]
    public class PermisoController : Controller
    {
        private readonly RoleManager<IdentityRole> _roleManager;

        public PermisoController(RoleManager<IdentityRole> roleManager)
        {
            _roleManager = roleManager;
        }

        // Roles a configurar; el Superusuario no aparece porque siempre tiene todos los permisos
        public async Task<IActionResult> Index()
        {
            var roles = await _roleManager.Roles
                .Where(r => r.Name != RolesUsuarios.Superusuario)
                .OrderBy(r => r.Name)
                .ToListAsync();

            var cantidad = new Dictionary<string, int>();
            foreach (var rol in roles)
            {
                cantidad[rol.Id] = (await PermisosRol.PermisosDelRolAsync(_roleManager, rol)).Count;
            }
            ViewBag.CantidadPermisos = cantidad;
            return View(roles);
        }

        public async Task<IActionResult> Editar(string? id)
        {
            var rol = await _roleManager.FindByIdAsync(id ?? "");
            if (rol == null || rol.Name == RolesUsuarios.Superusuario) return NotFound();

            ViewBag.Marcados = await PermisosRol.PermisosDelRolAsync(_roleManager, rol);
            return View(rol);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Editar(string id, string[]? permisos)
        {
            var rol = await _roleManager.FindByIdAsync(id);
            if (rol == null || rol.Name == RolesUsuarios.Superusuario) return NotFound();

            await PermisosRol.GuardarPermisosRolAsync(_roleManager, rol, permisos ?? Array.Empty<string>());
            TempData["Exito"] = "Permisos de " + rol.Name + " guardados. Se aplican en la próxima página que abran sus usuarios.";
            return RedirectToAction(nameof(Index));
        }
    }
}
