using Microsoft.AspNetCore.Mvc;
using MongoDB.Driver;
using MoldeMVC_Core.Controllers;
using MoldeMVC_Core.Models;
using MoldeMVC_Core.Pruebas.Infraestructura;
using MoldeMVC_Core.Utilitario.Calculos;

namespace MoldeMVC_Core.Pruebas.Funcionales
{
    // MOD-06 / MOD-07 / MOD-08: compra y pago simulado, cancelación, check-in y comprobantes
    [Collection("Mongo")]
    public class CP017_022_CompraCheckIn
    {
        private readonly EntornoMongo E;
        private DatosPrueba D => E.Datos;
        public CP017_022_CompraCheckIn(EntornoMongo entorno) { E = entorno; }

        private async Task<Vuelo> VueloFuturoAsync() =>
            await D.CrearVueloAsync(DatosPrueba.UioMecViernes0900, DatosPrueba.FechaLibre(DayOfWeek.Friday));

        // Mañana a las 23:00: dentro de la ventana de check-in (abre 48 h antes y cierra 90 min antes)
        private async Task<Vuelo> VueloDeMananaAsync() =>
            await D.CrearVueloEnHorarioAsync("UIO", "GYE", DateTime.Today.AddDays(1), "23:00:00", "23:59:00", "AV-02");

        private async Task<Vuelo> VueloCargadoAsync(string id)
        {
            Vuelo vuelo = await E.Contexto.Vuelos.Find(v => v.Id == id).FirstOrDefaultAsync();
            await E.Contexto.CargarOcupacionesAsync(new List<Vuelo> { vuelo });
            return vuelo;
        }

        // CP-017 (RF-029, RF-030) Compra con pago aprobado: la compra y el pago reflejan estados coherentes
        [Fact]
        [Trait("Caso", "CP-017")]
        public async Task CP017_CompraConPagoAprobado()
        {
            Vuelo vuelo = await VueloFuturoAsync();
            string id = await Flujo.ReservarAsync(E, Usuarios.Pasajero, vuelo, 1);

            var resultado = await Flujo.PagarAsync(E, Usuarios.Pasajero, id);

            Assert.Equal("Confirmacion", Assert.IsType<RedirectToActionResult>(resultado).ActionName);
            Assert.Equal("CONFIRMADA", (await D.ReservaAsync(id)).Estado);
            Compra compra = Assert.Single(await D.ComprasDeAsync(id));
            Assert.Equal("PAGADA", compra.Estado);
            Pago pago = Assert.Single(compra.Pagos);
            Assert.Equal("APROBADO", pago.Estado);
            Assert.Equal(450m, compra.Importe);
            Assert.Equal(compra.Importe, compra.Aprobado);
            Assert.True(compra.Cuadra);
            Assert.Equal("1111", pago.UltimosCuatroDigitos);   // no se guarda el número completo
            Assert.Contains(compra.Comprobantes, c => c.Tipo == "FACTURA");
            Assert.Contains(compra.Comprobantes, c => c.Tipo == "CONFIRMACION");
            Assert.All(await D.AsignacionesDeAsync(id), a => Assert.Equal("CONFIRMADA", a.Estado));
        }

        // CP-018 (RF-030) Pago rechazado: no se presenta la compra como pagada
        [Fact]
        [Trait("Caso", "CP-018")]
        public async Task CP018_PagoRechazado()
        {
            Vuelo vuelo = await VueloFuturoAsync();
            string id = await Flujo.ReservarAsync(E, Usuarios.Pasajero, vuelo, 2);

            var pantalla11 = await E.ControladorAsync<CompraController>(Usuarios.Pasajero);
            var resultado = await pantalla11.Pagar(id, "TARJETA_CREDITO", "VISA", "4111111111110000", "ANA PRUEBA", "12/30", "123");

            Assert.Equal("Pagar", Assert.IsType<RedirectToActionResult>(resultado).ActionName);
            Assert.Contains("rechazado", Flujo.Mensaje(pantalla11, "Error"));
            Assert.Equal("PENDIENTE", (await D.ReservaAsync(id)).Estado);
            Assert.DoesNotContain(await D.ComprasDeAsync(id), c => c.Estado == "PAGADA");
            Assert.All(await D.AsignacionesDeAsync(id), a => Assert.Equal("PENDIENTE", a.Estado));

            var pantalla12 = await E.ControladorAsync<CompraController>(Usuarios.Pasajero);
            Assert.IsType<ViewResult>(await pantalla12.Confirmacion(id));
            Assert.False((bool)pantalla12.ViewData["EsPagada"]!);
            Assert.NotEqual("PAGADA", pantalla12.ViewData["EstadoCompraTexto"]);
        }

        // CP-019 (RF-032) Cancelación: se aplica la transición permitida y se actualiza el inventario
        [Fact]
        [Trait("Caso", "CP-019")]
        public async Task CP019_Cancelacion()
        {
            Vuelo vuelo = await VueloFuturoAsync();

            // Reserva pendiente
            string pendiente = await Flujo.ReservarAsync(E, Usuarios.Pasajero, vuelo, 3);
            var c1 = await E.ControladorAsync<ReservaController>(Usuarios.Pasajero);
            Assert.IsType<RedirectToActionResult>(await c1.Gestionar(pendiente, null));
            Assert.Equal("CANCELADA", (await D.ReservaAsync(pendiente)).Estado);
            Assert.All(await D.AsignacionesDeAsync(pendiente), a => Assert.Equal("CANCELADA", a.Estado));

            // Reserva pagada con más de 48 horas para el vuelo: reembolso simulado y nota de crédito
            string pagada = await Flujo.ReservarAsync(E, Usuarios.Pasajero, vuelo, 4);
            await Flujo.PagarAsync(E, Usuarios.Pasajero, pagada);
            var c2 = await E.ControladorAsync<ReservaController>(Usuarios.Pasajero);
            Assert.IsType<RedirectToActionResult>(await c2.Gestionar(pagada, "Cambio de planes del pasajero"));
            Assert.Equal("CANCELADA", (await D.ReservaAsync(pagada)).Estado);
            Compra compra = Assert.Single(await D.ComprasDeAsync(pagada));
            Assert.Equal("ANULADA", compra.Estado);
            Assert.Equal("REVERSADO", Assert.Single(compra.Pagos).Estado);
            Assert.Contains(compra.Comprobantes, c => c.Tipo == "NOTA_CREDITO");

            // Inventario: los dos asientos vuelven a estar disponibles
            Vuelo actualizado = await VueloCargadoAsync(vuelo.Id!);
            Assert.Equal("disponible", actualizado.EstadoAsiento(3));
            Assert.Equal("disponible", actualizado.EstadoAsiento(4));
        }

        // CP-020 (RF-035, RF-036) Check-in válido: se registra el estado correcto
        [Fact]
        [Trait("Caso", "CP-020")]
        public async Task CP020_CheckInValido()
        {
            Vuelo vuelo = await VueloDeMananaAsync();
            Reserva reserva = await D.CrearReservaAsync(await E.IdUsuarioAsync(Usuarios.Pasajero), vuelo, new[] { 1 }, "CONFIRMADA");
            Asignacion asignacion = Assert.Single(await D.AsignacionesDeAsync(reserva.Id!));
            Pasajero pasajero = await D.PasajeroDeAsync(asignacion.PasajeroId);
            Assert.Equal("ELEGIBLE", asignacion.EvaluarCheckIn(vuelo));

            var c = await E.ControladorAsync<CheckInController>(Usuarios.Pasajero);
            var resultado = await c.Index(reserva.CodigoReserva, pasajero.NumeroDocumento, new List<string> { asignacion.Id! });

            Assert.IsType<RedirectToActionResult>(resultado);
            Assert.StartsWith("Check-in completado", Flujo.Mensaje(c, "Exito"));
            Asignacion registrada = Assert.Single(await D.AsignacionesDeAsync(reserva.Id!));
            Assert.NotNull(registrada.CheckIn);
            Assert.Equal("COMPLETADO", registrada.CheckIn!.Estado);
        }

        // CP-021 (RF-035, RF-036) Check-in no autorizado: reserva ajena o no elegible
        [Fact]
        [Trait("Caso", "CP-021")]
        public async Task CP021_CheckInNoAutorizado()
        {
            Vuelo vuelo = await VueloDeMananaAsync();
            string titular = await E.IdUsuarioAsync(Usuarios.Pasajero);

            // No elegible: la reserva no está pagada
            Reserva sinPagar = await D.CrearReservaAsync(titular, vuelo, new[] { 2 }, "PENDIENTE");
            Asignacion a1 = Assert.Single(await D.AsignacionesDeAsync(sinPagar.Id!));
            Pasajero p1 = await D.PasajeroDeAsync(a1.PasajeroId);
            var c1 = await E.ControladorAsync<CheckInController>(Usuarios.Pasajero);
            await c1.Index(sinPagar.CodigoReserva, p1.NumeroDocumento, new List<string> { a1.Id! });
            Assert.Contains("no es elegible", Flujo.Mensaje(c1, "Error"));
            Assert.Null(Assert.Single(await D.AsignacionesDeAsync(sinPagar.Id!)).CheckIn);

            // Ajena: otro cliente conoce el código y el documento, pero la reserva no es suya
            Reserva pagada = await D.CrearReservaAsync(titular, vuelo, new[] { 3 }, "CONFIRMADA");
            Asignacion a2 = Assert.Single(await D.AsignacionesDeAsync(pagada.Id!));
            Pasajero p2 = await D.PasajeroDeAsync(a2.PasajeroId);
            var c2 = await E.ControladorAsync<CheckInController>(Usuarios.OtroPasajero);
            await c2.Index(pagada.CodigoReserva, p2.NumeroDocumento, new List<string> { a2.Id! });
            Assert.Equal("No se encontró una reserva con esos datos.", Flujo.Mensaje(c2, "Error"));
            Assert.Null(Assert.Single(await D.AsignacionesDeAsync(pagada.Id!)).CheckIn);
        }

        // CP-022 (RF-031, RF-033) Consulta de comprobante: se muestra el documento correcto y su estado
        [Fact]
        [Trait("Caso", "CP-022")]
        public async Task CP022_ConsultaDeComprobante()
        {
            // Comprobante de compra
            Vuelo vuelo = await VueloFuturoAsync();
            string id = await Flujo.ReservarAsync(E, Usuarios.Pasajero, vuelo, 5);
            await Flujo.PagarAsync(E, Usuarios.Pasajero, id);
            Comprobante factura = Assert.Single(await D.ComprasDeAsync(id)).Comprobantes.Single(c => c.Tipo == "FACTURA");

            var propio = await E.ControladorAsync<ComprobanteController>(Usuarios.Pasajero);
            Assert.IsType<ViewResult>(await propio.Index(null, null, null, factura.IdSql));
            var seleccionado = Assert.IsType<Comprobante>(propio.ViewData["Seleccionado"]);
            Assert.Equal(factura.Numero, seleccionado.Numero);
            Assert.Equal("EMITIDO", seleccionado.Estado);
            Assert.Equal(id, seleccionado.Compra!.ReservaId);
            Assert.Equal("APROBADO", Assert.IsType<Pago>(propio.ViewData["Pago"]).Estado);

            // Otro cliente no puede abrirlo
            var ajeno = await E.ControladorAsync<ComprobanteController>(Usuarios.OtroPasajero);
            await ajeno.Index(null, null, null, factura.IdSql);
            Assert.Null(ajeno.ViewData["Seleccionado"]);
            Assert.Equal("No se encontró el comprobante solicitado.", ajeno.ViewData["ErrorFiltro"]);

            // Comprobante de check-in (MOD-08)
            Vuelo manana = await VueloDeMananaAsync();
            Reserva reserva = await D.CrearReservaAsync(await E.IdUsuarioAsync(Usuarios.Pasajero), manana, new[] { 6 }, "CONFIRMADA");
            Asignacion asignacion = Assert.Single(await D.AsignacionesDeAsync(reserva.Id!));
            Pasajero pasajero = await D.PasajeroDeAsync(asignacion.PasajeroId);
            var checkIn = await E.ControladorAsync<CheckInController>(Usuarios.Pasajero);
            await checkIn.Index(reserva.CodigoReserva, pasajero.NumeroDocumento, new List<string> { asignacion.Id! });

            var lista = await E.ControladorAsync<ComprobanteController>(Usuarios.Pasajero);
            await lista.Index(null, null, null, null);
            var conCheckIn = Assert.IsAssignableFrom<List<Asignacion>>(lista.ViewData["CheckIns"]);
            Assert.Contains(conCheckIn, a => a.Id == asignacion.Id && a.CheckIn!.Estado == "COMPLETADO");

            var pase = await E.ControladorAsync<CheckInController>(Usuarios.Pasajero);
            var vista = Assert.IsType<ViewResult>(await pase.Pase(asignacion.Id));
            Assert.Equal(asignacion.Id, Assert.IsType<Asignacion>(vista.Model).Id);
        }

        // CP-028 (RF-034) Solicitud repetida: no se genera una operación duplicada incompatible
        [Fact]
        [Trait("Caso", "CP-028")]
        public async Task CP028_SolicitudRepetida()
        {
            Vuelo vuelo = await VueloFuturoAsync();
            SesionMemoria sesion = await Flujo.PrepararReservaAsync(E, Usuarios.Pasajero, vuelo, new List<int> { 6 });
            string titular = await E.IdUsuarioAsync(Usuarios.Pasajero);
            long reservasAntes = await E.Contexto.Reservas.CountDocumentsAsync(r => r.UsuarioId == titular);
            string id = Flujo.IdReserva(await Flujo.ConfirmarAsync(E, Usuarios.Pasajero, sesion))!;

            // Confirmación repetida con la misma sesión: no crea otra reserva
            var segundaConfirmacion = await Flujo.ConfirmarAsync(E, Usuarios.Pasajero, sesion);
            Assert.Null(Flujo.IdReserva(segundaConfirmacion));
            Assert.Equal(reservasAntes + 1, await E.Contexto.Reservas.CountDocumentsAsync(r => r.UsuarioId == titular));

            // Dos envíos simultáneos del mismo pago (doble clic)
            await Task.WhenAll(
                Task.Run(() => Flujo.PagarAsync(E, Usuarios.Pasajero, id)),
                Task.Run(() => Flujo.PagarAsync(E, Usuarios.Pasajero, id)));

            // Un tercer envío después
            var repetido = await E.ControladorAsync<CompraController>(Usuarios.Pasajero);
            var r3 = await repetido.Pagar(id, "TARJETA_CREDITO", "VISA", "4111111111111111", "ANA PRUEBA", "12/30", "123");
            Assert.Equal("Confirmacion", Assert.IsType<RedirectToActionResult>(r3).ActionName);
            Assert.Equal("Esta reserva ya fue pagada.", Flujo.Mensaje(repetido, "Error"));

            Compra compra = Assert.Single(await D.ComprasDeAsync(id));
            Assert.Single(compra.Pagos, p => p.Estado == "APROBADO");
            Assert.Equal(compra.Importe, compra.Aprobado);
        }
    }
}
