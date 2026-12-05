using System.Reflection;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using MoldeMVC_Core.Areas.Identity.Pages.Account;
using MoldeMVC_Core.Controllers;
using MoldeMVC_Core.Models.Utilitario;
using MoldeMVC_Core.Pruebas.Infraestructura;
using MoldeMVC_Core.Utilitario.Permisos;
using MoldeMVC_Core.Utilitario.Roles;

namespace MoldeMVC_Core.Pruebas.Funcionales
{
    // MOD-01 / MOD-11: registro, inicio de sesión y control de acceso por rol
    [Collection("Identity")]
    public class CP001_004_Acceso
    {
        private readonly EntornoIdentity E;
        public CP001_004_Acceso(EntornoIdentity entorno) { E = entorno; }

        private async Task<bool> AutorizadoAsync(Type controlador, string accion, string? usuario)
        {
            var servicios = E.NuevoAmbito();
            var principal = await E.PrincipalAsync(usuario, servicios);
            MethodInfo metodo = controlador.GetMethods().First(m => m.Name == accion);
            var reglas = controlador.GetCustomAttributes<AuthorizeAttribute>(true)
                .Concat(metodo.GetCustomAttributes<AuthorizeAttribute>(true))
                .ToList();
            var politica = await AuthorizationPolicy.CombineAsync(servicios.GetRequiredService<IAuthorizationPolicyProvider>(), reglas);
            var resultado = await servicios.GetRequiredService<IAuthorizationService>().AuthorizeAsync(principal, politica!);
            return resultado.Succeeded;
        }

        // CP-001 (RF-001) Registro válido: la cuenta se crea conforme a la política (el registro público solo crea pasajeros)
        [Fact]
        [Trait("Caso", "CP-001")]
        public async Task CP001_RegistroValido()
        {
            var pagina = await E.PaginaAsync<RegisterModel>(null);
            string usuario = "cliente" + Guid.NewGuid().ToString("N").Substring(0, 8);
            pagina.Input = new RegisterModel.InputModel
            {
                UserName = usuario,
                Email = usuario + "@pruebas.ec",
                Password = "ClavePrueba1",
                ConfirmPassword = "ClavePrueba1",
                Rol = RolesUsuarios.Administrador,   // intento de elevar el rol desde el formulario
                AceptoCondiciones = true
            };
            Assert.True(pagina.TryValidateModel(pagina.Input, nameof(pagina.Input)));

            var resultado = await pagina.OnPostAsync("/");

            Assert.IsType<LocalRedirectResult>(resultado);
            var userManager = E.NuevoAmbito().GetRequiredService<UserManager<IdentityUser>>();
            IdentityUser? creado = await userManager.FindByNameAsync(usuario);
            Assert.NotNull(creado);
            Assert.Equal(usuario + "@pruebas.ec", creado!.Email);
            Assert.Equal(new[] { RolesUsuarios.Pasajero }, await userManager.GetRolesAsync(creado));
        }

        // CP-002 (RF-002) Inicio de sesión válido: acceso al área autorizada
        [Fact]
        [Trait("Caso", "CP-002")]
        public async Task CP002_InicioDeSesionValido()
        {
            var pagina = await E.PaginaAsync<LoginModel>(null);
            pagina.Input = new LoginModel.InputModel { UserName = Usuarios.Pasajero, Password = Usuarios.ClavePasajero };

            var resultado = await pagina.OnPostAsync("/Reserva/MisReservas");

            Assert.Equal("/Reserva/MisReservas", Assert.IsType<LocalRedirectResult>(resultado).Url);
            Assert.True(pagina.ModelState.IsValid);
            Assert.Contains(IdentityConstants.ApplicationScheme, pagina.HttpContext.Response.Headers.SetCookie.ToString());

            // Con la sesión iniciada el área del cliente ([Authorize]) está disponible; sin sesión no
            Assert.True(await AutorizadoAsync(typeof(ReservaController), nameof(ReservaController.MisReservas), Usuarios.Pasajero));
            Assert.False(await AutorizadoAsync(typeof(ReservaController), nameof(ReservaController.MisReservas), null));
        }

        // CP-003 (RF-002, RF-005) Credenciales incorrectas: acceso denegado sin revelar información sensible
        [Fact]
        [Trait("Caso", "CP-003")]
        public async Task CP003_CredencialesIncorrectas()
        {
            var claveMala = await E.PaginaAsync<LoginModel>(null);
            claveMala.Input = new LoginModel.InputModel { UserName = Usuarios.OtroPasajero, Password = "ClaveIncorrecta" };
            var r1 = await claveMala.OnPostAsync("/");

            var usuarioInexistente = await E.PaginaAsync<LoginModel>(null);
            usuarioInexistente.Input = new LoginModel.InputModel { UserName = "noexiste" + Guid.NewGuid().ToString("N").Substring(0, 6), Password = "ClaveIncorrecta" };
            var r2 = await usuarioInexistente.OnPostAsync("/");

            Assert.IsType<PageResult>(r1);
            Assert.IsType<PageResult>(r2);
            string mensaje1 = Assert.Single(claveMala.ModelState[string.Empty]!.Errors).ErrorMessage;
            string mensaje2 = Assert.Single(usuarioInexistente.ModelState[string.Empty]!.Errors).ErrorMessage;

            // El mismo mensaje en los dos casos: no se revela si el usuario existe
            Assert.Equal("Usuario o contraseña incorrectos.", mensaje1);
            Assert.Equal(mensaje1, mensaje2);
            Assert.DoesNotContain(IdentityConstants.ApplicationScheme, claveMala.HttpContext.Response.Headers.SetCookie.ToString());
        }

        // CP-004 (RF-005) Acceso administrativo indebido: con sesión de cliente la operación se rechaza
        [Fact]
        [Trait("Caso", "CP-004")]
        public async Task CP004_AccesoAdministrativoIndebido()
        {
            // Funciones del panel administrativo (Superusuario y Administrador)
            Assert.False(await AutorizadoAsync(typeof(AdminController), nameof(AdminController.Gestion), Usuarios.Pasajero));
            Assert.False(await AutorizadoAsync(typeof(AdminController), nameof(AdminController.Reportes), Usuarios.Pasajero));
            Assert.False(await AutorizadoAsync(typeof(AdminController), nameof(AdminController.EliminarUsuario), Usuarios.Pasajero));
            Assert.True(await AutorizadoAsync(typeof(AdminController), nameof(AdminController.Gestion), Usuarios.Administrador));

            // Mantenimiento protegido por permiso: crear vuelos ([AutorizarPermiso("Vuelos", "Crear")])
            MethodInfo crear = typeof(VueloController).GetMethods().First(m => m.Name == nameof(VueloController.Create) && m.GetParameters().Length == 4);
            var permiso = Assert.Single(crear.GetCustomAttributes<AutorizarPermisoAttribute>());
            Assert.Equal(new object[] { ModulosSistema.Vuelos, AccionesPermiso.Crear }, permiso.Arguments);

            var servicios = E.NuevoAmbito();
            var http = new DefaultHttpContext { RequestServices = servicios, User = await E.PrincipalAsync(Usuarios.Pasajero, servicios) };
            var contexto = new AuthorizationFilterContext(new ActionContext(http, new RouteData(), new ActionDescriptor()), new List<IFilterMetadata>());
            var filtro = new AutorizarPermisoFilter(ModulosSistema.Vuelos, AccionesPermiso.Crear, servicios.GetRequiredService<RoleManager<IdentityRole>>());

            await filtro.OnAuthorizationAsync(contexto);

            Assert.IsType<ForbidResult>(contexto.Result);
        }
    }
}
