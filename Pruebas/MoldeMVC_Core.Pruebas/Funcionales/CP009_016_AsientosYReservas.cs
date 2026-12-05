using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using MongoDB.Driver;
using MoldeMVC_Core.Controllers;
using MoldeMVC_Core.Models;
using MoldeMVC_Core.Pruebas.Infraestructura;
using MoldeMVC_Core.Utilitario.Calculos;

namespace MoldeMVC_Core.Pruebas.Funcionales
{
    // MOD-04 / MOD-05: aeronaves, asientos, concurrencia, pasajeros y reservas
    [Collection("Mongo")]
    public class CP009_016_AsientosYReservas
    {
        private readonly EntornoMongo E;
        private DatosPrueba D => E.Datos;
        public CP009_016_AsientosYReservas(EntornoMongo entorno) { E = entorno; }

        private async Task<Vuelo> VueloCargadoAsync(string id)
        {
            Vuelo vuelo = await E.Contexto.Vuelos.Find(v => v.Id == id).FirstOrDefaultAsync();
            await E.Contexto.CargarOcupacionesAsync(new List<Vuelo> { vuelo });
            return vuelo;
        }

        // CP-009 (RF-017) Límite de siete asientos: una octava ocupación se rechaza
        [Fact]
        [Trait("Caso", "CP-009")]
        public async Task CP009_LimiteDeSieteAsientos()
        {
            Vuelo vuelo = await D.CrearVueloAsync(DatosPrueba.UioGyeJueves0900, DatosPrueba.FechaLibre(DayOfWeek.Thursday));
            await D.CrearReservaAsync(await E.IdUsuarioAsync(Usuarios.OtroPasajero), vuelo, Enumerable.Range(1, 7), "CONFIRMADA");

            var octavoAsiento = await E.ControladorAsync<ReservaController>(Usuarios.Pasajero);
            var r1 = await octavoAsiento.SeleccionAsiento(vuelo.Id!, 1, new List<int> { 8 }, new List<int>());
            Assert.Equal("SeleccionAsiento", Assert.IsType<RedirectToActionResult>(r1).ActionName);
            Assert.Equal("El asiento no existe en la distribución de la aeronave asignada.", Flujo.Mensaje(octavoAsiento, "Error"));

            var asientoOcupado = await E.ControladorAsync<ReservaController>(Usuarios.Pasajero);
            var r2 = await asientoOcupado.SeleccionAsiento(vuelo.Id!, 1, new List<int> { 1 }, new List<int>());
            Assert.Equal("SeleccionAsiento", Assert.IsType<RedirectToActionResult>(r2).ActionName);

            Vuelo lleno = await VueloCargadoAsync(vuelo.Id!);
            Assert.Equal(7, lleno.AsientosOcupados);
            Assert.Equal(0, lleno.AsientosDisponibles);
            Assert.False(lleno.EsVendible(1));
        }

        // CP-010 (RF-018, RF-019) Asignación de aeronave con conflicto horario: se rechaza
        [Fact]
        [Trait("Caso", "CP-010")]
        public async Task CP010_AsignacionDeAeronaveConConflictoHorario()
        {
            DateTime martes = DatosPrueba.FechaLibre(DayOfWeek.Tuesday);
            await D.CrearVueloAsync(DatosPrueba.UioGyeMartes0900, martes, "AV-01");                         // AV-01 llega a GYE a las 10:00
            Vuelo sinAeronave = await D.CrearVueloEnHorarioAsync("GYE", "UIO", martes, "10:15:00", "11:15:00", null); // solo 15 min en tierra

            var admin = await E.ControladorAsync<VueloController>(Usuarios.Administrador);
            var resultado = await admin.Edit(sinAeronave.Id!, D.Aeronaves["AV-01"].Id, "PROGRAMADO");

            Assert.IsType<ViewResult>(resultado);
            Assert.Contains(Flujo.Errores(admin), e => e.StartsWith("Conflicto operativo: la aeronave AV-01"));
            Assert.Null((await VueloCargadoAsync(sinAeronave.Id!)).Aeronave);

            // Control: otra aeronave sin conflicto sí se acepta
            var admin2 = await E.ControladorAsync<VueloController>(Usuarios.Administrador);
            Assert.IsType<RedirectToActionResult>(await admin2.Edit(sinAeronave.Id!, D.Aeronaves["AV-02"].Id, "PROGRAMADO"));
            Assert.Equal("AV-02", (await VueloCargadoAsync(sinAeronave.Id!)).Aeronave!.Matricula);
        }

        // CP-011 (RF-020, RF-047) Aeronave no disponible: la asignación a un vuelo nuevo no se acepta
        [Fact]
        [Trait("Caso", "CP-011")]
        public async Task CP011_AeronaveNoDisponible()
        {
            Aeronave av03 = D.Aeronaves["AV-03"];
            await E.Contexto.Aeronaves.UpdateOneAsync(a => a.Id == av03.Id, Builders<Aeronave>.Update.Set(a => a.Estado, "NO_DISPONIBLE"));
            try
            {
                DateTime martes = DatosPrueba.FechaLibre(DayOfWeek.Tuesday);
                var admin = await E.ControladorAsync<VueloController>(Usuarios.Administrador);

                var resultado = await admin.Create(DatosPrueba.GyeUioMartes1400, martes, av03.Id, "PROGRAMADO");

                Assert.IsType<ViewResult>(resultado);
                Assert.Contains("La aeronave seleccionada no está disponible para nuevas asignaciones.", Flujo.Errores(admin));
                DateTime fecha = Fechas.ParaMongo(martes.Date);
                Assert.False(await E.Contexto.Vuelos.Find(v => v.Frecuencia.IdSql == DatosPrueba.GyeUioMartes1400 && v.FechaOperacion == fecha).AnyAsync());
            }
            finally
            {
                await E.Contexto.Aeronaves.UpdateOneAsync(a => a.Id == av03.Id, Builders<Aeronave>.Update.Set(a => a.Estado, "DISPONIBLE"));
            }
        }

        // CP-012 (RF-021, RF-022) Asiento ya ocupado: la segunda asignación se rechaza
        [Fact]
        [Trait("Caso", "CP-012")]
        public async Task CP012_AsientoYaOcupado()
        {
            Vuelo vuelo = await D.CrearVueloAsync(DatosPrueba.UioGyeSabado0900, DatosPrueba.FechaLibre(DayOfWeek.Saturday));
            string otro = await E.IdUsuarioAsync(Usuarios.OtroPasajero);
            await D.CrearReservaAsync(otro, vuelo, new[] { 3 });

            // Pantalla 8: el asiento 3 ya está reservado
            var c = await E.ControladorAsync<ReservaController>(Usuarios.Pasajero);
            var r1 = await c.SeleccionAsiento(vuelo.Id!, 1, new List<int> { 3 }, new List<int>());
            Assert.Equal("SeleccionAsiento", Assert.IsType<RedirectToActionResult>(r1).ActionName);
            Assert.Equal("Uno de los asientos elegidos acaba de ser reservado. Por favor seleccione otro.", Flujo.Mensaje(c, "Error"));
            Assert.Single(await D.OcupantesAsync(vuelo.Id!, 3));

            // Pantalla 10: el asiento 5 estaba libre al elegirlo, pero otro cliente lo tomó antes de confirmar
            SesionMemoria sesion = await Flujo.PrepararReservaAsync(E, Usuarios.Pasajero, vuelo, new List<int> { 5 });
            await D.CrearReservaAsync(otro, vuelo, new[] { 5 });
            var r2 = await Flujo.ConfirmarAsync(E, Usuarios.Pasajero, sesion);
            Assert.Equal("SeleccionAsiento", Assert.IsType<RedirectToActionResult>(r2).ActionName);
            Assert.Single(await D.OcupantesAsync(vuelo.Id!, 5));
        }

        // CP-013 (RF-050) Solicitudes concurrentes: con un único asiento disponible, solo una reserva lo obtiene
        [Fact]
        [Trait("Caso", "CP-013")]
        public async Task CP013_SolicitudesConcurrentes()
        {
            Vuelo vuelo = await D.CrearVueloAsync(DatosPrueba.UioMecLunes0900, DatosPrueba.FechaLibre(DayOfWeek.Monday));
            string idA = await E.IdUsuarioAsync(Usuarios.Pasajero);
            string idB = await E.IdUsuarioAsync(Usuarios.OtroPasajero);
            await D.CrearReservaAsync(await E.IdUsuarioAsync(Usuarios.Counter), vuelo, Enumerable.Range(1, 6), "CONFIRMADA");   // solo queda el asiento 7

            // Los dos clientes eligen el asiento 7 y llegan a la pantalla de confirmación
            SesionMemoria sesionA = await Flujo.PrepararReservaAsync(E, Usuarios.Pasajero, vuelo, new List<int> { 7 });
            SesionMemoria sesionB = await Flujo.PrepararReservaAsync(E, Usuarios.OtroPasajero, vuelo, new List<int> { 7 });
            var clienteA = await E.ControladorAsync<ReservaController>(Usuarios.Pasajero, sesionA);
            var clienteB = await E.ControladorAsync<ReservaController>(Usuarios.OtroPasajero, sesionB);
            long reservasAntes = await E.Contexto.Reservas.CountDocumentsAsync(r => r.UsuarioId == idA || r.UsuarioId == idB);

            // Confirman al mismo tiempo
            IActionResult[] resultados = await Task.WhenAll(
                Task.Run(() => clienteA.Confirmar(true, "Reservar", null)),
                Task.Run(() => clienteB.Confirmar(true, "Reservar", null)));

            Assert.Single(resultados, r => Flujo.IdReserva(r) != null);
            Assert.Single(await D.OcupantesAsync(vuelo.Id!, 7));
            long reservasDespues = await E.Contexto.Reservas.CountDocumentsAsync(r => r.UsuarioId == idA || r.UsuarioId == idB);
            Assert.Equal(reservasAntes + 1, reservasDespues);   // la solicitud perdedora no deja una reserva a medias
            Assert.Equal(0, (await VueloCargadoAsync(vuelo.Id!)).AsientosDisponibles);
        }

        // CP-014 (RF-024) Datos obligatorios del pasajero: se informa el error y no se registra una asignación inválida
        [Fact]
        [Trait("Caso", "CP-014")]
        public async Task CP014_DatosObligatoriosDelPasajero()
        {
            Vuelo vuelo = await D.CrearVueloAsync(DatosPrueba.UioGyeJueves1900, DatosPrueba.FechaLibre(DayOfWeek.Thursday));
            var sesion = new SesionMemoria();
            var pantalla8 = await E.ControladorAsync<ReservaController>(Usuarios.Pasajero, sesion);
            await pantalla8.SeleccionAsiento(vuelo.Id!, 1, new List<int> { 2 }, new List<int>());

            Pasajero sinNombres = DatosPrueba.PasajeroFormulario("", "Prueba");
            var pantalla9 = await E.ControladorAsync<ReservaController>(Usuarios.Pasajero, sesion);
            var formulario = new List<Pasajero> { sinNombres };
            pantalla9.TryValidateModel(formulario, "pasajeros");   // como lo hace el enlace de modelos al recibir el POST

            var resultado = await pantalla9.Pasajeros(formulario);

            Assert.IsType<ViewResult>(resultado);
            Assert.False(pantalla9.ModelState.IsValid);
            Assert.Contains(Flujo.ErroresYMensaje(pantalla9), e => e.Contains("nombres", StringComparison.OrdinalIgnoreCase));
            string documento = sinNombres.NumeroDocumento;
            Assert.False(await E.Contexto.Pasajeros.Find(p => p.NumeroDocumento == documento).AnyAsync());
            Assert.False(await E.Contexto.Asignaciones.Find(a => a.VueloId == vuelo.Id).AnyAsync());
            Assert.Null(sesion.GetString("Reserva_PasajerosIds"));
        }

        // CP-015 (RF-025, RF-026) Creación de reserva: se registra una reserva identificable con su estado
        [Fact]
        [Trait("Caso", "CP-015")]
        public async Task CP015_CreacionDeReserva()
        {
            Vuelo vuelo = await D.CrearVueloAsync(DatosPrueba.GyeUioMartes1400, DatosPrueba.FechaLibre(DayOfWeek.Tuesday));
            SesionMemoria sesion = await Flujo.PrepararReservaAsync(E, Usuarios.Pasajero, vuelo, new List<int> { 1, 2 });

            var resultado = await Flujo.ConfirmarAsync(E, Usuarios.Pasajero, sesion);

            var destino = Assert.IsType<RedirectToActionResult>(resultado);
            Assert.Equal("Confirmacion", destino.ActionName);
            string id = Flujo.IdReserva(resultado)!;
            Reserva reserva = await D.ReservaAsync(id);
            Assert.Matches(new Regex(@"^RV\d{8}$"), reserva.CodigoReserva);
            Assert.Equal("PENDIENTE", reserva.Estado);
            Assert.Equal(await E.IdUsuarioAsync(Usuarios.Pasajero), reserva.UsuarioId);
            Assert.NotNull(reserva.FechaExpiracion);

            List<Asignacion> asignaciones = await D.AsignacionesDeAsync(id);
            Assert.Equal(new[] { 1, 2 }, asignaciones.Select(a => a.NumeroAsiento).OrderBy(n => n));
            Assert.All(asignaciones, a => { Assert.Equal("PENDIENTE", a.Estado); Assert.Equal(vuelo.Id, a.VueloId); });
            Assert.Equal(2, asignaciones.Select(a => a.PasajeroId).Distinct().Count());
            Assert.Null(sesion.GetString("Reserva_Tramos"));   // la selección temporal se limpia
        }

        // CP-016 (RF-027) Consulta de reservas propias: solo se muestran las operaciones autorizadas
        [Fact]
        [Trait("Caso", "CP-016")]
        public async Task CP016_ConsultaDeReservasPropias()
        {
            Vuelo vuelo = await D.CrearVueloAsync(DatosPrueba.UioMecMiercoles0900, DatosPrueba.FechaLibre(DayOfWeek.Wednesday));
            string propio = await E.IdUsuarioAsync(Usuarios.Pasajero);
            Reserva mia = await D.CrearReservaAsync(propio, vuelo, new[] { 1 });
            Reserva ajena = await D.CrearReservaAsync(await E.IdUsuarioAsync(Usuarios.OtroPasajero), vuelo, new[] { 2 });

            var c = await E.ControladorAsync<ReservaController>(Usuarios.Pasajero);
            var lista = Assert.IsAssignableFrom<List<Reserva>>(Assert.IsType<ViewResult>(await c.MisReservas(null, null, null, 1)).Model);

            Assert.Contains(lista, r => r.Id == mia.Id);
            Assert.DoesNotContain(lista, r => r.Id == ajena.Id);
            Assert.All(lista, r => Assert.Equal(propio, r.UsuarioId));
            long totalPropias = await E.Contexto.Reservas.CountDocumentsAsync(r => r.UsuarioId == propio);
            Assert.Equal((int)totalPropias, (int)c.ViewData["TotalRegistros"]!);

            // Abrir la reserva ajena por su id: mensaje neutral, sin mostrarla
            var c2 = await E.ControladorAsync<ReservaController>(Usuarios.Pasajero);
            var r2 = await c2.Gestionar(ajena.Id);
            Assert.Equal("MisReservas", Assert.IsType<RedirectToActionResult>(r2).ActionName);
            Assert.Equal("No se encontró la reserva solicitada.", Flujo.Mensaje(c2, "Error"));
        }
    }
}
