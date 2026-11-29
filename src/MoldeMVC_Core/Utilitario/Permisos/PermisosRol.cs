using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using MoldeMVC_Core.Models.Utilitario;
using MoldeMVC_Core.Utilitario.Roles;

namespace MoldeMVC_Core.Utilitario.Permisos
{
    // Permisos de cada rol guardados como claims en AspNetRoleClaims ("Permiso" = "Modulo.Accion")
    public static class PermisosRol
    {
        public static async Task<bool> TienePermisoAsync(ClaimsPrincipal usuario, RoleManager<IdentityRole> roleManager, string modulo, string accion)
        {
            if (usuario.Identity?.IsAuthenticated != true) return false;

            // El Superusuario tiene todos los permisos
            if (usuario.IsInRole(RolesUsuarios.Superusuario)) return true;

            string valor = AccionesPermiso.Valor(modulo, accion);
            foreach (Claim rolDelUsuario in usuario.FindAll(ClaimTypes.Role))
            {
                IdentityRole? rol = await roleManager.FindByNameAsync(rolDelUsuario.Value);
                if (rol != null && (await PermisosDelRolAsync(roleManager, rol)).Contains(valor)) return true;
            }
            return false;
        }

        // Para el menú: true si el usuario puede ver al menos un mantenimiento
        public static async Task<bool> VeAlgunMantenimientoAsync(ClaimsPrincipal usuario, RoleManager<IdentityRole> roleManager)
        {
            foreach (string[] m in ModulosSistema.Mantenimientos)
            {
                if (await TienePermisoAsync(usuario, roleManager, m[1], AccionesPermiso.Ver)) return true;
            }
            return false;
        }

        // Deja en ViewBag.PuedeCrear, PuedeEditar y PuedeEliminar lo que el usuario puede hacer en el módulo
        public static async Task CargarEnVistaAsync(Controller controlador, RoleManager<IdentityRole> roleManager, string modulo)
        {
            ClaimsPrincipal usuario = controlador.User;
            controlador.ViewBag.PuedeCrear = await TienePermisoAsync(usuario, roleManager, modulo, AccionesPermiso.Crear);
            controlador.ViewBag.PuedeEditar = await TienePermisoAsync(usuario, roleManager, modulo, AccionesPermiso.Actualizar);
            controlador.ViewBag.PuedeEliminar = await TienePermisoAsync(usuario, roleManager, modulo, AccionesPermiso.Eliminar);
        }

        public static async Task<HashSet<string>> PermisosDelRolAsync(RoleManager<IdentityRole> roleManager, IdentityRole rol)
        {
            IList<Claim> claims = await roleManager.GetClaimsAsync(rol);
            return claims.Where(c => c.Type == AccionesPermiso.TipoClaim).Select(c => c.Value).ToHashSet();
        }

        // Reemplaza los permisos del rol por los marcados; ignora valores que no sean módulo.acción válidos
        public static async Task GuardarPermisosRolAsync(RoleManager<IdentityRole> roleManager, IdentityRole rol, IEnumerable<string> marcados)
        {
            HashSet<string> validos = ModulosSistema.Todos
                .SelectMany(m => AccionesPermiso.Todas.Select(a => AccionesPermiso.Valor(m, a)))
                .ToHashSet();

            foreach (Claim claim in (await roleManager.GetClaimsAsync(rol)).Where(c => c.Type == AccionesPermiso.TipoClaim))
            {
                await roleManager.RemoveClaimAsync(rol, claim);
            }
            foreach (string valor in marcados.Where(validos.Contains).Distinct())
            {
                await roleManager.AddClaimAsync(rol, new Claim(AccionesPermiso.TipoClaim, valor));
            }
        }
    }
}
