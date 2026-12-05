using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using MongoDB.Driver;
using MoldeMVC_Core.Controllers;
using MoldeMVC_Core.Models;
using MoldeMVC_Core.Models.Utilitario;
using MoldeMVC_Core.Pruebas.Infraestructura;
using MoldeMVC_Core.Utilitario.Calculos;
using MoldeMVC_Core.Utilitario.Permisos;

namespace MoldeMVC_Core.Pruebas.Unitarias
{
    // PU-02 y PU-04: la regla está en la acción del controlador, por eso se prueban con la base temporal
    [Collection("Mongo")]
    public class PruebasUnitariasConBase
    {
        private readonly EntornoMongo E;
        public PruebasUnitariasConBase(EntornoMongo entorno) { E = entorno; }

        // PU-02 Validación de itinerario: una fecha incompatible con el día de operación no es un vuelo programado válido
        [Fact]
        [Trait("Caso", "PU-02")]
        public async Task PU02_ValidacionDeItinerario_FechaFueraDelDiaDeOperacion()
        {
            DateTime lunes = DatosPrueba.FechaLibre(DayOfWeek.Monday);   // la frecuencia 1 (UIO → GYE) opera los martes
            var c = await E.ControladorAsync<VueloController>(Usuarios.Administrador);

            var resultado = await c.Create(DatosPrueba.UioGyeMartes0900, lunes, null, "PROGRAMADO");

            Assert.IsType<ViewResult>(resultado);
            Assert.Contains("La fecha del vuelo no corresponde al día de operación autorizado para esa frecuencia.", Flujo.Errores(c));
            DateTime fecha = Fechas.ParaMongo(lunes.Date);
            Assert.False(await E.Contexto.Vuelos.Find(v => v.Frecuencia.IdSql == DatosPrueba.UioGyeMartes0900 && v.FechaOperacion == fecha).AnyAsync());
        }

        // PU-04 Validación de asiento: una asignación a un asiento que no existe no se acepta
        [Fact]
        [Trait("Caso", "PU-04")]
        public async Task PU04_ValidacionDeAsiento_AsientoNoValido()
        {
            Assert.Equal(new[] { 1, 2, 3, 4, 5, 6, 7 }, Aeronave.AsientosEstandar().Select(a => a.NumeroAsiento));
            Assert.DoesNotContain(Aeronave.AsientosEstandar(), a => a.Codigo == "1I");   // DP-11: puerta de acceso

            Vuelo vuelo = await E.Datos.CrearVueloAsync(DatosPrueba.UioGyeJueves0900, DatosPrueba.FechaLibre(DayOfWeek.Thursday));

            foreach (int asiento in new[] { 0, 8 })
            {
                var c = await E.ControladorAsync<ReservaController>(Usuarios.Pasajero);
                var resultado = await c.SeleccionAsiento(vuelo.Id!, 1, new List<int> { asiento }, new List<int>());

                Assert.Equal("SeleccionAsiento", Assert.IsType<RedirectToActionResult>(resultado).ActionName);
                Assert.Equal("El asiento no existe en la distribución de la aeronave asignada.", Flujo.Mensaje(c, "Error"));
            }
            Assert.False(await E.Contexto.Asignaciones.Find(a => a.VueloId == vuelo.Id).AnyAsync());
        }
    }

    // PU-07: permisos por rol guardados como claims en Identity
    [Collection("Identity")]
    public class PruebasUnitariasPermisos
    {
        private readonly EntornoIdentity E;
        public PruebasUnitariasPermisos(EntornoIdentity entorno) { E = entorno; }

        // PU-07 Permisos: una acción fuera del rol asignado es denegada
        [Fact]
        [Trait("Caso", "PU-07")]
        public async Task PU07_Permisos_AccionFueraDelRolDenegada()
        {
            var servicios = E.NuevoAmbito();
            var roles = servicios.GetRequiredService<RoleManager<IdentityRole>>();

            var counter = await E.PrincipalAsync(Usuarios.Counter, servicios);
            var pasajero = await E.PrincipalAsync(Usuarios.Pasajero, servicios);
            var administrador = await E.PrincipalAsync(Usuarios.Administrador, servicios);
            var anonimo = await E.PrincipalAsync(null, servicios);

            Assert.False(await PermisosRol.TienePermisoAsync(counter, roles, ModulosSistema.Vuelos, AccionesPermiso.Crear));
            Assert.False(await PermisosRol.TienePermisoAsync(pasajero, roles, ModulosSistema.Reservas, AccionesPermiso.Ver));
            Assert.False(await PermisosRol.TienePermisoAsync(administrador, roles, ModulosSistema.Vuelos, AccionesPermiso.Eliminar));
            Assert.False(await PermisosRol.TienePermisoAsync(anonimo, roles, ModulosSistema.Vuelos, AccionesPermiso.Ver));

            // Control: dentro de su rol sí está permitido
            Assert.True(await PermisosRol.TienePermisoAsync(counter, roles, ModulosSistema.Vuelos, AccionesPermiso.Ver));
            Assert.True(await PermisosRol.TienePermisoAsync(administrador, roles, ModulosSistema.Vuelos, AccionesPermiso.Crear));
        }
    }
}
