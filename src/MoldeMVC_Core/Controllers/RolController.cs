using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MoldeMVC_Core.Utilitario.Roles;

namespace MoldeMVC_Core.Controllers
{
    // MOD-11: CRUD de la tabla AspNetRoles. La asignación de roles a usuarios está en Admin/Gestion.
    [Authorize(Roles = RolesUsuarios.Superusuario + "," + RolesUsuarios.Administrador)]
    public class RolController : Controller
    {
        private readonly RoleManager<IdentityRole> _roleManager;
        private readonly UserManager<IdentityUser> _userManager;

        public RolController(RoleManager<IdentityRole> roleManager, UserManager<IdentityUser> userManager)
        {
            _roleManager = roleManager;
            _userManager = userManager;
        }

        public async Task<IActionResult> Index()
        {
            var roles = await _roleManager.Roles.OrderBy(r => r.Name).ToListAsync();
            var usuariosPorRol = new Dictionary<string, int>();
            foreach (var rol in roles)
            {
                usuariosPorRol[rol.Id] = (await _userManager.GetUsersInRoleAsync(rol.Name!)).Count;
            }
            ViewBag.UsuariosPorRol = usuariosPorRol;
            return View(roles);
        }

        public IActionResult Create()
        {
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(string? nombre)
        {
            nombre = (nombre ?? "").Trim();
            if (nombre.Length < 3 || nombre.Length > 50)
                ModelState.AddModelError("", "El nombre del rol debe tener entre 3 y 50 caracteres.");
            else if (await _roleManager.RoleExistsAsync(nombre))
                ModelState.AddModelError("", "Ya existe un rol con ese nombre.");

            if (!ModelState.IsValid)
            {
                ViewBag.Nombre = nombre;
                return View();
            }

            await _roleManager.CreateAsync(new IdentityRole(nombre));
            TempData["Exito"] = "Rol " + nombre + " creado.";
            return RedirectToAction(nameof(Index));
        }

        public async Task<IActionResult> Edit(string? id)
        {
            var rol = await _roleManager.FindByIdAsync(id ?? "");
            if (rol == null) return NotFound();
            if (RolesUsuarios.Todos.Contains(rol.Name))
            {
                TempData["Error"] = "Los roles del sistema no se pueden renombrar.";
                return RedirectToAction(nameof(Index));
            }
            return View(rol);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(string id, string? nombre)
        {
            var rol = await _roleManager.FindByIdAsync(id);
            if (rol == null) return NotFound();
            if (RolesUsuarios.Todos.Contains(rol.Name))
            {
                TempData["Error"] = "Los roles del sistema no se pueden renombrar.";
                return RedirectToAction(nameof(Index));
            }

            nombre = (nombre ?? "").Trim();
            if (nombre.Length < 3 || nombre.Length > 50)
                ModelState.AddModelError("", "El nombre del rol debe tener entre 3 y 50 caracteres.");
            else if (nombre != rol.Name && await _roleManager.RoleExistsAsync(nombre))
                ModelState.AddModelError("", "Ya existe un rol con ese nombre.");

            if (!ModelState.IsValid) return View(rol);

            rol.Name = nombre;
            await _roleManager.UpdateAsync(rol);
            TempData["Exito"] = "Rol actualizado.";
            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(string id)
        {
            var rol = await _roleManager.FindByIdAsync(id);
            if (rol == null) return NotFound();

            if (RolesUsuarios.Todos.Contains(rol.Name))
                TempData["Error"] = "Los roles del sistema no se pueden eliminar.";
            else if ((await _userManager.GetUsersInRoleAsync(rol.Name!)).Count > 0)
                TempData["Error"] = "No se puede eliminar: el rol tiene usuarios asignados.";
            else
            {
                await _roleManager.DeleteAsync(rol);
                TempData["Exito"] = "Rol " + rol.Name + " eliminado.";
            }
            return RedirectToAction(nameof(Index));
        }
    }
}
