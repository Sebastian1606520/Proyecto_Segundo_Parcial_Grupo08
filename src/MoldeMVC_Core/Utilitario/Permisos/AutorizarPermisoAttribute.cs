using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Identity;

namespace MoldeMVC_Core.Utilitario.Permisos
{
    // Protege una acción según el permiso del módulo, por ejemplo [AutorizarPermiso("Vuelos", "Actualizar")]
    [AttributeUsage(AttributeTargets.Method | AttributeTargets.Class, AllowMultiple = true)]
    public class AutorizarPermisoAttribute : TypeFilterAttribute
    {
        public AutorizarPermisoAttribute(string modulo, string accion) : base(typeof(AutorizarPermisoFilter))
        {
            Arguments = new object[] { modulo, accion };
        }
    }

    public class AutorizarPermisoFilter : IAsyncAuthorizationFilter
    {
        private readonly string _modulo;
        private readonly string _accion;
        private readonly RoleManager<IdentityRole> _roleManager;

        public AutorizarPermisoFilter(string modulo, string accion, RoleManager<IdentityRole> roleManager)
        {
            _modulo = modulo;
            _accion = accion;
            _roleManager = roleManager;
        }

        public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
        {
            var usuario = context.HttpContext.User;
            if (usuario.Identity?.IsAuthenticated != true)
            {
                context.Result = new ChallengeResult();
                return;
            }
            if (!await PermisosRol.TienePermisoAsync(usuario, _roleManager, _modulo, _accion))
            {
                // Lleva a la pantalla de acceso denegado
                context.Result = new ForbidResult();
            }
        }
    }
}
