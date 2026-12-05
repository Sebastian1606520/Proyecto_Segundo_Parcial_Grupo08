using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using MongoDB.Bson;
using MongoDB.Driver;
using MoldeMVC_Core.Controllers;
using MoldeMVC_Core.Models;
using MoldeMVC_Core.Models.Utilitario;
using MoldeMVC_Core.Pruebas.Infraestructura;
using MoldeMVC_Core.Utilitario.Calculos;
using MoldeMVC_Core.Utilitario.Permisos;

namespace MoldeMVC_Core.Pruebas.Funcionales
{
    // MOD-09 / MOD-10 / MOD-12 y requisitos de integridad: counter, administración, reportes y validación en servidor
    [Collection("Mongo")]
    public class CP023_027_PersonalEIntegridad
    {
        private readonly EntornoMongo E;
        private DatosPrueba D => E.Datos;
        public CP023_027_PersonalEIntegridad(EntornoMongo entorno) { E = entorno; }

        private async Task<Vuelo> VueloCargadoAsync(string id)
        {
            Vuelo vuelo = await E.Contexto.Vuelos.Find(v => v.Id == id).FirstOrDefaultAsync();
            await E.Contexto.CargarOcupacionesAsync(new List<Vuelo> { vuelo });
            return vuelo;
        }

        // CP-023 (RF-038, RF-039) Asistencia desde counter: consulta una reserva y realiza una acción permitida
        [Fact]
        [Trait("Caso", "CP-023")]
        public async Task CP023_AsistenciaDesdeCounter()
        {
            Vuelo vuelo = await D.CrearVueloAsync(DatosPrueba.UioGyeJueves0900, DatosPrueba.FechaLibre(DayOfWeek.Thursday));
            string cliente = await E.IdUsuarioAsync(Usuarios.Pasajero);
            Reserva delCliente = await D.CrearReservaAsync(cliente, vuelo, new[] { 1 });

            // Consulta de la reserva de un cliente
            var consulta = await E.ControladorAsync<ReservaController>(Usuarios.Counter);
            var vista = Assert.IsType<ViewResult>(await consulta.Gestionar(delCliente.Id));
            Assert.Equal(delCliente.Id, Assert.IsType<Reserva>(vista.Model).Id);

            // Acción permitida: cancelarla a pedido del cliente
            var cancelar = await E.ControladorAsync<ReservaController>(Usuarios.Counter);
            await cancelar.Gestionar(delCliente.Id!, null);
            Assert.Equal("CANCELADA", (await D.ReservaAsync(delCliente.Id!)).Estado);
            Assert.Equal("disponible", (await VueloCargadoAsync(vuelo.Id!)).EstadoAsiento(1));

            // Acción permitida: reservar a nombre del cliente (queda registrada con el cliente como titular)
            SesionMemoria sesion = await Flujo.PrepararReservaAsync(E, Usuarios.Counter, vuelo, new List<int> { 2 });
            string? id = Flujo.IdReserva(await Flujo.ConfirmarAsync(E, Usuarios.Counter, sesion, Usuarios.CorreoPasajero));
            Assert.NotNull(id);
            Assert.Equal(cliente, (await D.ReservaAsync(id!)).UsuarioId);
        }

        // CP-024 (RF-043, RF-044) Gestión administrativa: el cambio queda registrado y respeta las restricciones
        [Fact]
        [Trait("Caso", "CP-024")]
        public async Task CP024_GestionAdministrativa()
        {
            Vuelo vuelo = await D.CrearVueloAsync(DatosPrueba.UioGyeJueves1900, DatosPrueba.FechaLibre(DayOfWeek.Thursday), "AV-01");
            string av01 = D.Aeronaves["AV-01"].Id!;

            // El Administrador tiene el permiso Vuelos.Actualizar
            var servicios = E.NuevoAmbito();
            var http = new DefaultHttpContext { RequestServices = servicios, User = await E.PrincipalAsync(Usuarios.Administrador, servicios) };
            var contexto = new AuthorizationFilterContext(new ActionContext(http, new RouteData(), new ActionDescriptor()), new List<IFilterMetadata>());
            await new AutorizarPermisoFilter(ModulosSistema.Vuelos, AccionesPermiso.Actualizar, servicios.GetRequiredService<RoleManager<IdentityRole>>())
                .OnAuthorizationAsync(contexto);
            Assert.Null(contexto.Result);

            // Actualización permitida: confirmar el vuelo
            var admin = await E.ControladorAsync<VueloController>(Usuarios.Administrador);
            Assert.IsType<RedirectToActionResult>(await admin.Edit(vuelo.Id!, av01, "CONFIRMADO"));
            Assert.Equal("CONFIRMADO", (await VueloCargadoAsync(vuelo.Id!)).Estado);

            // Restricción: un vuelo con asientos vendidos no puede quedar sin aeronave
            await D.CrearReservaAsync(await E.IdUsuarioAsync(Usuarios.Pasajero), vuelo, new[] { 1 }, "CONFIRMADA");
            var admin2 = await E.ControladorAsync<VueloController>(Usuarios.Administrador);
            Assert.IsType<ViewResult>(await admin2.Edit(vuelo.Id!, null, "CONFIRMADO"));
            Assert.Contains(Flujo.Errores(admin2), e => e.Contains("no puede quedar sin aeronave"));
            Assert.Equal("AV-01", (await VueloCargadoAsync(vuelo.Id!)).Aeronave!.Matricula);
        }

        // CP-025 (RF-045, RF-046) Reporte de ocupación por fecha y ruta: coincide con lo guardado
        [Fact]
        [Trait("Caso", "CP-025")]
        public async Task CP025_ReporteDeOcupacion()
        {
            DateTime miercoles = DatosPrueba.FechaLibre(DayOfWeek.Wednesday);
            Vuelo vuelo = await D.CrearVueloAsync(DatosPrueba.UioMecMiercoles0900, miercoles);
            await D.CrearReservaAsync(await E.IdUsuarioAsync(Usuarios.Pasajero), vuelo, new[] { 1, 2 }, "PENDIENTE");
            await D.CrearReservaAsync(await E.IdUsuarioAsync(Usuarios.OtroPasajero), vuelo, new[] { 3 }, "CONFIRMADA");

            var admin = await E.ControladorAsync<AdminController>(Usuarios.Administrador);
            Assert.IsType<ViewResult>(await admin.Reportes("ocupacion", miercoles, miercoles, vuelo.Ruta.RutaId, null, null));

            var ocupacion = Assert.IsAssignableFrom<List<Vuelo>>(admin.ViewData["Ocupacion"]);
            Assert.Equal(vuelo.Id, Assert.Single(ocupacion).Id);

            // Lo mismo contado directamente en la base
            long reservados = await E.Contexto.Asignaciones.CountDocumentsAsync(a => a.VueloId == vuelo.Id && a.Estado == "PENDIENTE");
            long confirmados = await E.Contexto.Asignaciones.CountDocumentsAsync(a => a.VueloId == vuelo.Id && a.Estado == "CONFIRMADA");
            Assert.Equal((int)reservados, (int)admin.ViewData["TotalReservados"]!);
            Assert.Equal((int)confirmados, (int)admin.ViewData["TotalConfirmados"]!);
            Assert.Equal(7, (int)admin.ViewData["TotalCapacidad"]!);
            Assert.Equal(7 - (int)(reservados + confirmados), (int)admin.ViewData["TotalDisponibles"]!);
        }

        // CP-026 (RF-048) Integridad referencial: una reserva asociada a un vuelo inexistente se rechaza
        [Fact]
        [Trait("Caso", "CP-026")]
        public async Task CP026_IntegridadReferencial()
        {
            string inexistente = ObjectId.GenerateNewId().ToString();
            long reservasAntes = await E.Contexto.Reservas.CountDocumentsAsync(_ => true);

            // Pantalla 8 con un vuelo que no existe
            var c1 = await E.ControladorAsync<ReservaController>(Usuarios.Pasajero);
            var r1 = await c1.SeleccionAsiento(inexistente, 1, new List<int> { 1 }, new List<int>());
            Assert.Equal("Buscar", Assert.IsType<RedirectToActionResult>(r1).ActionName);
            Assert.Equal("Debe seleccionar un vuelo válido para continuar.", Flujo.Mensaje(c1, "Error"));

            // Pantalla 10 con una sesión que apunta a un vuelo inexistente
            Pasajero pasajero = await D.CrearPasajeroAsync("Luis", "Prueba");
            var sesion = new SesionMemoria();
            sesion.SetString("Reserva_Tramos", inexistente);
            sesion.SetString("Reserva_Asientos", "1");
            sesion.SetString("Reserva_AsientosTramo2", "");
            sesion.SetString("Reserva_PasajerosIds", pasajero.Id!);
            var r2 = await Flujo.ConfirmarAsync(E, Usuarios.Pasajero, sesion);
            Assert.Equal("Buscar", Assert.IsType<RedirectToActionResult>(r2).ActionName);

            Assert.Equal(reservasAntes, await E.Contexto.Reservas.CountDocumentsAsync(_ => true));
            Assert.False(await E.Contexto.Asignaciones.Find(a => a.VueloId == inexistente).AnyAsync());
        }

        // CP-027 (RF-051) Validación en servidor: datos inválidos enviados sin la validación del navegador se rechazan
        [Fact]
        [Trait("Caso", "CP-027")]
        public async Task CP027_ValidacionEnServidor()
        {
            // Pantalla 9: cédula que no cumple el módulo 10 y nombre con números
            Vuelo vuelo = await D.CrearVueloAsync(DatosPrueba.MecUioViernes1400, DatosPrueba.FechaLibre(DayOfWeek.Friday));
            var sesion = new SesionMemoria();
            await (await E.ControladorAsync<ReservaController>(Usuarios.Pasajero, sesion))
                .SeleccionAsiento(vuelo.Id!, 1, new List<int> { 1 }, new List<int>());

            var formulario = new List<Pasajero> { DatosPrueba.PasajeroFormulario("Ana3", "Prueba", "1234567890") };
            var pantalla9 = await E.ControladorAsync<ReservaController>(Usuarios.Pasajero, sesion);
            pantalla9.TryValidateModel(formulario, "pasajeros");
            Assert.IsType<ViewResult>(await pantalla9.Pasajeros(formulario));
            Assert.Contains("Pasajero 1: la cédula ingresada no es válida.", Flujo.ErroresYMensaje(pantalla9));
            Assert.False(await E.Contexto.Pasajeros.Find(p => p.NumeroDocumento == "1234567890").AnyAsync());

            // Mantenimiento de aeropuertos: Data Annotations evaluadas en el servidor
            var aeropuerto = new Aeropuerto { CodigoIATA = "U1", Nombre = "", Localidad = "" };
            var admin = await E.ControladorAsync<AeropuertoController>(Usuarios.Administrador);
            admin.TryValidateModel(aeropuerto);
            Assert.IsType<ViewResult>(await admin.Create(aeropuerto));
            Assert.False(admin.ModelState.IsValid);
            Assert.Contains("El nombre es obligatorio.", Flujo.Errores(admin));
            Assert.Contains("El código IATA son 3 letras.", Flujo.Errores(admin));
            Assert.False(await E.Contexto.Aeropuertos.Find(a => a.CodigoIATA == "U1").AnyAsync());
        }
    }
}
