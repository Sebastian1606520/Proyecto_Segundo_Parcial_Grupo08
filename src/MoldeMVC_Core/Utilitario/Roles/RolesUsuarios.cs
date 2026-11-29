using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using MoldeMVC_Core.Models.Utilitario;

namespace MoldeMVC_Core.Utilitario.Roles
{
    // Roles, usuarios iniciales y asignación de roles creados por código al arrancar
    public static class RolesUsuarios
    {
        public const string Superusuario = "Superusuario";
        public const string Administrador = "Administrador";
        public const string Counter = "Counter";
        public const string Pasajero = "Pasajero";

        public static readonly string[] Todos = { Superusuario, Administrador, Counter, Pasajero };

        public static async Task InicializarAsync(IServiceProvider services)
        {
            var roleManager = services.GetRequiredService<RoleManager<IdentityRole>>();
            var userManager = services.GetRequiredService<UserManager<IdentityUser>>();

            foreach (var rol in Todos)
            {
                if (!await roleManager.RoleExistsAsync(rol))
                {
                    await roleManager.CreateAsync(new IdentityRole(rol));
                }
            }

            // Permisos iniciales de los mantenimientos (CRUD). El Administrador crea, ve y actualiza
            // (sin eliminar, como en el parcial 1); el Counter solo consulta lo que usa en su trabajo.
            string[] crearVerActualizar = { AccionesPermiso.Crear, AccionesPermiso.Ver, AccionesPermiso.Actualizar };
            string[] soloVer = { AccionesPermiso.Ver };
            string[] counterVe = { ModulosSistema.Vuelos, ModulosSistema.Reservas, ModulosSistema.Compras,
                                   ModulosSistema.Pasajeros, ModulosSistema.Asignaciones };
            foreach (string modulo in ModulosSistema.Todos)
            {
                await PermisosInicialesAsync(roleManager, Administrador, modulo,
                    modulo == ModulosSistema.Asignaciones ? soloVer : crearVerActualizar);
                if (counterVe.Contains(modulo))
                    await PermisosInicialesAsync(roleManager, Counter, modulo, soloVer);
            }

            var usuarios = new[]
            {
                new { Usuario = "SuperUsuario", Correo = "superusuario@aerolineavip.ec", Clave = "Superadmin123!", Rol = Superusuario },
                new { Usuario = "Administrador", Correo = "admin@aerolineavip.ec", Clave = "Admin123!", Rol = Administrador },
                new { Usuario = "Counter01", Correo = "counter@aerolineavip.ec", Clave = "Counter123!", Rol = Counter },
                new { Usuario = "Pasajero01", Correo = "pasajero@aerolineavip.ec", Clave = "Pasajero123!", Rol = Pasajero }
            };

            foreach (var u in usuarios)
            {
                var user = await userManager.FindByNameAsync(u.Usuario);
                if (user == null)
                {
                    user = new IdentityUser { UserName = u.Usuario, Email = u.Correo, EmailConfirmed = true };
                    var resultado = await userManager.CreateAsync(user, u.Clave);
                    if (!resultado.Succeeded)
                    {
                        throw new InvalidOperationException("No se pudo crear " + u.Usuario + ": "
                            + string.Join(" ", resultado.Errors.Select(e => e.Description)));
                    }
                }

                if (!await userManager.IsInRoleAsync(user, u.Rol))
                {
                    await userManager.AddToRoleAsync(user, u.Rol);
                }
            }
        }

        // Cada módulo se carga una sola vez (marca "PermisosIniciales" = módulo), para no pisar
        // lo que después configure el Superusuario en la pantalla de permisos.
        private static async Task PermisosInicialesAsync(RoleManager<IdentityRole> roleManager, string nombreRol, string modulo, string[] acciones)
        {
            IdentityRole? rol = await roleManager.FindByNameAsync(nombreRol);
            if (rol == null) return;

            IList<Claim> claims = await roleManager.GetClaimsAsync(rol);
            // La marca "1" de la versión anterior ya cubría Vuelos, Reservas y Compras
            bool marcaAnterior = claims.Any(c => c.Type == "PermisosIniciales" && c.Value == "1")
                && (modulo == ModulosSistema.Vuelos || modulo == ModulosSistema.Reservas || modulo == ModulosSistema.Compras);
            if (marcaAnterior || claims.Any(c => c.Type == "PermisosIniciales" && c.Value == modulo)) return;

            foreach (string accion in acciones)
            {
                await roleManager.AddClaimAsync(rol, new Claim(AccionesPermiso.TipoClaim, AccionesPermiso.Valor(modulo, accion)));
            }
            await roleManager.AddClaimAsync(rol, new Claim("PermisosIniciales", modulo));
        }
    }
}
